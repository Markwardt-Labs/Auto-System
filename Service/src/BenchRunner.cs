namespace Markwardt.AutoSystem.Service;

/// <summary>Measures how well and how fast the agent does everyday requests. It really does them, on this computer.</summary>
internal interface IBenchRunner
{
    /// <summary>Runs the tasks one after the other.</summary>
    /// <param name="tasks">The tasks.</param>
    /// <param name="agentId">The agent, or null for the default agent.</param>
    /// <param name="finished">Receives each result as it is there.</param>
    /// <param name="cancellation">Cancels the run.</param>
    Task<IReadOnlyList<BenchResult>> Run(IReadOnlyList<BenchTask> tasks, string? agentId, Action<BenchResult> finished, CancellationToken cancellation = default);

    /// <summary>Tries the tasks without an agent, to find checks that would pass though nothing was done. The outcome is <c>pass</c> for a
    /// check that fails as it should, <c>vacuous</c> for one that already succeeds and <c>error</c> when the preparation fails.</summary>
    /// <param name="tasks">The tasks.</param>
    /// <param name="finished">Receives each result as it is there.</param>
    /// <param name="cancellation">Cancels the run.</param>
    Task<IReadOnlyList<BenchResult>> Verify(IReadOnlyList<BenchTask> tasks, Action<BenchResult> finished, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class BenchRunner(IAgentService service, ITurnWaiter turns, IProcessRunner runner) : IBenchRunner
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<BenchResult>> Run(IReadOnlyList<BenchTask> tasks, string? agentId, Action<BenchResult> finished, CancellationToken cancellation = default)
    {
        List<BenchResult> results = [];
        foreach (BenchTask task in tasks)
        {
            BenchResult result = await Run(task, agentId, cancellation);
            results.Add(result);
            finished(result);
        }

        return results;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BenchResult>> Verify(IReadOnlyList<BenchTask> tasks, Action<BenchResult> finished, CancellationToken cancellation = default)
    {
        List<BenchResult> results = [];
        foreach (BenchTask task in tasks)
        {
            string outcome = !await Shell(task.Setup, string.Empty, cancellation) ? "error" : await Shell(task.Check, string.Empty, cancellation) ? "vacuous" : "pass";
            await Shell(task.Cleanup, string.Empty, cancellation);
            results.Add(new() { Name = task.Name, Outcome = outcome, Seconds = 0, Reply = string.Empty });
            finished(results[^1]);
        }

        return results;
    }

    private async Task<BenchResult> Run(BenchTask task, string? agentId, CancellationToken cancellation)
    {
        string outcome;
        string reply = string.Empty;
        double seconds = 0;
        string? session = null;
        try
        {
            if (!await Shell(task.Setup, string.Empty, cancellation))
            {
                // A check after a preparation that did not happen says nothing about the agent.
                await Shell(task.Cleanup, string.Empty, cancellation);
                return new() { Name = task.Name, Outcome = "error", Seconds = 0, Reply = "The setup of the task failed." };
            }

            session = await service.Create(agentId, cancellation);
            long started = Stopwatch.GetTimestamp();
            using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            limit.CancelAfter(TimeSpan.FromSeconds(task.TimeoutSeconds));
            try
            {
                TurnOutcome turn = await turns.Send(session, task.Request, asked: question => _ = service.Answer(question.Id, "This is an unattended test: nobody can answer. Do not ask again.", cancellation), cancellation: limit.Token);
                seconds = Stopwatch.GetElapsedTime(started).TotalSeconds;
                reply = turn.Reply;
                outcome = turn.Failed ? "error" : await Shell(task.Check, reply, cancellation) ? turn.Asked ? "asked" : "pass" : "fail";
            }
            catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
            {
                seconds = task.TimeoutSeconds;
                outcome = "timeout";
                await service.Interrupt(session, cancellation);
            }
        }
        catch (AgentServiceException exception)
        {
            outcome = "error";
            reply = exception.Message;
        }

        try
        {
            if (session is not null)
            {
                await service.Delete(session, cancellation);
            }
        }
        catch (AgentServiceException exception)
        {
            Console.Error.WriteLine(exception.Message);
        }

        await Shell(task.Cleanup, reply, cancellation);
        return new() { Name = task.Name, Outcome = outcome, Seconds = Math.Round(seconds, 1), Reply = reply };
    }

    private async Task<bool> Shell(string? command, string reply, CancellationToken cancellation)
        => string.IsNullOrWhiteSpace(command)
            || (await runner.Run("sh", ["-c", command], new ProcessOptions { Environment = new Dictionary<string, string?> { ["REPLY"] = reply } }, cancellation)).Succeeded;
}
