namespace Markwardt.AutoSystem;

/// <summary>Walks the agent through the setup instructions, one request per step.</summary>
public interface ISetupOrchestrator
{
    /// <summary>Raised as steps start, report, finish or fail.</summary>
    event Action<SetupProgress>? Progress;

    /// <summary>Gets how far the whole setup is, from 0 to 100, from the estimated durations of the steps.</summary>
    int Percent { get; }

    /// <summary>Runs the steps that have not finished yet.</summary>
    /// <param name="session">The agent session that carries them out.</param>
    /// <param name="cancellation">Cancels the run.</param>
    Task<SetupOutcome> Run(IPromptSession session, CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class SetupOrchestrator(ISetupInstructions instructions, ISetupStateStore store, IProcessRunner runner, IProgressEstimator estimator, int attempts = 2) : ISetupOrchestrator
{
    /// <summary>Reads a progress line of an install script, which has the form <c>@progress 40 Text</c>.</summary>
    /// <param name="line">The line.</param>
    /// <param name="fraction">The fraction done, from 0 to 1, when the line is a progress line.</param>
    /// <returns>What the script is doing, or null when the line is not a progress line.</returns>
    public static string? ParseProgressLine(string line, out double fraction)
    {
        fraction = 0;
        Match match = Regex.Match(line, @"^@progress\s+(\d{1,3})\s*(.*)$");
        if (!match.Success)
        {
            return null;
        }

        fraction = Math.Clamp(int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), 0, 100) / 100.0;
        return match.Groups[2].Value.Trim();
    }

    internal static string BuildPrompt(SetupInstruction step, int index, int total, string? previousFailure)
    {
        StringBuilder prompt = new();
        prompt.Append("Setup step ").Append(index).Append('/').Append(total).Append(": ").AppendLine(step.Title).AppendLine();
        prompt.AppendLine(step.Body.Trim()).AppendLine();
        if (previousFailure is not null)
        {
            prompt.Append("An earlier attempt at this step did not succeed: ").AppendLine(previousFailure).AppendLine("Look at what state the machine is in and finish the job.").AppendLine();
        }

        prompt.Append("Carry out this step on this machine now, fully and in a way that is safe to repeat. Call report_progress as you go so the user sees how far you are. When you have finished and verified it, answer with succeeded (true only if the verification passed), summary (one or two sentences for the user) and rebootRequired (true if the machine must restart before the next step).");
        return prompt.ToString();
    }

    /// <inheritdoc />
    public event Action<SetupProgress>? Progress;

    /// <inheritdoc />
    public int Percent => estimator.Percent;

    /// <inheritdoc />
    public async Task<SetupOutcome> Run(IPromptSession session, CancellationToken cancellation = default)
    {
        SetupState state = await store.Load(cancellation);
        IReadOnlyList<SetupInstruction> steps = await instructions.Load(cancellation);
        state.SessionId = session.Id;
        state.RebootPending = false;
        state.FailedStep = null;
        state.FailureSummary = null;
        await store.Save(state, cancellation);

        estimator.Reset([.. steps.Select(step => step.Seconds)]);
        SetupInstruction? running = null;
        int runningIndex = 0;
        PromptTool tool = PromptTool.Create<ReportProgressInput, ReportProgressOutput>(
            "report_progress",
            "Tells the user how far the current setup step is. Call it each time you finish a part of the work, with the percentage of this step that is done and a few words about what you do next.",
            (input, _) =>
            {
                estimator.Report(Math.Clamp(input.PercentDone, 0, 100) / 100.0);
                if (running is not null)
                {
                    Progress?.Invoke(new SetupProgress(runningIndex + 1, steps.Count, running.Id, running.Title, SetupPhase.Working, null, input.Activity));
                }

                return Task.FromResult(new ReportProgressOutput(true));
            });
        bool added = !session.Configuration.Tools.Any(t => t.Name == tool.Name);
        if (added)
        {
            session.Configuration.Tools.Add(tool);
        }

        try
        {
            for (int i = 0; i < steps.Count; i++)
            {
                SetupInstruction step = steps[i];
                if (state.CompletedSteps.Contains(step.Id))
                {
                    continue;
                }

                running = step;
                runningIndex = i;
                estimator.Begin(i);
                Progress?.Invoke(new SetupProgress(i + 1, steps.Count, step.Id, step.Title, SetupPhase.Started, null));
                StepResult? result = null;
                string? failure = null;
                for (int attempt = 1; attempt <= attempts && result?.Succeeded != true; attempt++)
                {
                    try
                    {
                        result = step.File is null
                            ? await session.Request<StepResult>(BuildPrompt(step, i + 1, steps.Count, failure), null, cancellation)
                            : await RunScript(step, i, steps.Count, cancellation);
                        failure = result.Succeeded ? null : result.Summary;
                    }
                    catch (PromptSessionException exception)
                    {
                        result = null;
                        failure = exception.Message;
                    }
                }

                if (result?.Succeeded != true)
                {
                    state.FailedStep = step.Id;
                    state.FailureSummary = failure ?? "The agent did not finish the step.";
                    await store.Save(state, cancellation);
                    Progress?.Invoke(new SetupProgress(i + 1, steps.Count, step.Id, step.Title, SetupPhase.Failed, state.FailureSummary));
                    return SetupOutcome.Failed;
                }

                state.CompletedSteps.Add(step.Id);
                state.RebootPending = result.RebootRequired;
                await store.Save(state, cancellation);
                Progress?.Invoke(new SetupProgress(i + 1, steps.Count, step.Id, step.Title, SetupPhase.Succeeded, result.Summary));
                if (result.RebootRequired)
                {
                    return SetupOutcome.RebootRequired;
                }
            }
        }
        finally
        {
            running = null;
            if (added)
            {
                session.Configuration.Tools.Remove(tool);
            }
        }

        estimator.Finish();
        state.Complete = true;
        await store.Save(state, cancellation);
        return SetupOutcome.Completed;
    }

    private async Task<StepResult> RunScript(SetupInstruction step, int index, int total, CancellationToken cancellation)
    {
        string last = string.Empty;
        ProcessResult result = await runner.Run(
            "sudo",
            ["-n", "bash", step.File!],
            new ProcessOptions
            {
                OnLine = line =>
                {
                    string? activity = ParseProgressLine(line, out double fraction);
                    if (activity is not null)
                    {
                        estimator.Report(fraction);
                        Progress?.Invoke(new SetupProgress(index + 1, total, step.Id, step.Title, SetupPhase.Working, null, activity.Length > 0 ? activity : null));
                    }
                    else if (!string.IsNullOrWhiteSpace(line))
                    {
                        last = line.Trim();
                        Progress?.Invoke(new SetupProgress(index + 1, total, step.Id, step.Title, SetupPhase.Working, null, null, last));
                    }
                },
            },
            cancellation);
        return result.Succeeded
            ? new StepResult(true, step.Title, Regex.IsMatch(result.Output, @"^@reboot\s*$", RegexOptions.Multiline))
            : new StepResult(false, string.IsNullOrWhiteSpace(last) ? $"{step.Title} failed with exit code {result.ExitCode}." : last, false);
    }
}
