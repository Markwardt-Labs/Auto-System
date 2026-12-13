namespace Markwardt.ControlScript;

/// <summary>
/// Runs a script file like a command line program: starts it, shows its log on a terminal until it ends and gives its exit code.
/// </summary>
internal interface IProgramRunner
{
    /// <summary>
    /// Runs a file to its end.
    /// </summary>
    /// <param name="request">The instance to start.</param>
    /// <param name="terminal">Where the output goes.</param>
    /// <param name="interrupted">Cancelled to stop the instance; its remaining output is still shown.</param>
    /// <returns>The exit code, from 0 to 255.</returns>
    /// <exception cref="OperationCanceledException">Interrupted before the instance had started.</exception>
    ValueTask<int> Run(StartRequest request, ProgramTerminal terminal, CancellationToken interrupted = default);
}

/// <inheritdoc />
internal sealed class ProgramRunner(IInstanceManager manager, ILogSink log, IToolingServices tooling, ITextFiles files) : IProgramRunner
{
    /// <inheritdoc />
    public async ValueTask<int> Run(StartRequest request, ProgramTerminal terminal, CancellationToken interrupted = default)
    {
        Lock gate = new();
        List<LogEntry> early = [];
        HashSet<string> printed = new(StringComparer.Ordinal);
        string? identifier = null;

        // Subscribed before the start so nothing is missed. The log files are not read back: other processes write instances of the same identifier to them.
        using IDisposable subscription = log.Subscribe(entry =>
        {
            lock (gate)
            {
                if (identifier is null)
                {
                    early.Add(entry);
                }
                else if (entry.Instance == identifier)
                {
                    Write(terminal, printed, entry);
                }
            }
        });
        void Follow(string id)
        {
            lock (gate)
            {
                identifier = id;
                foreach (LogEntry entry in early.Where(entry => entry.Instance == id))
                {
                    Write(terminal, printed, entry);
                }

                early.Clear();
            }
        }

        // Followed from before its code runs: top-level code finishes before the start does, and a prompt it prints has to be seen before it reads the answer.
        IInstance instance;
        try
        {
            instance = await manager.Start(request with { Beginning = Follow }, interrupted);
        }
        catch (InstanceStartException failure)
        {
            return await Refused(request, terminal, printed, failure);
        }

        // A singleton that was already running is another instance than the one that was about to begin.
        Follow(instance.Id);
        InstanceOutcome outcome;
        try
        {
            outcome = await instance.Wait(interrupted);
        }
        catch (OperationCanceledException) when (interrupted.IsCancellationRequested)
        {
            await instance.Stop(CancellationToken.None);
            outcome = await instance.Wait(CancellationToken.None);
        }

        // Reading waits for the entries still being written, which the subscription then has seen.
        await instance.Logs(1, CancellationToken.None);
        lock (gate)
        {
            if (outcome.Error is { } error && outcome.ExitCode != 0 && !printed.Contains(error.Message))
            {
                terminal.Error.WriteLine(error.ToText());
            }
        }

        await terminal.Output.FlushAsync(CancellationToken.None);

        // A runtime keeps ended instances for listing, which costs megabytes each; a program run reports its own end.
        manager.Forget(instance);
        return Math.Clamp(outcome.ExitCode, 0, 255);
    }

    private void Write(ProgramTerminal terminal, HashSet<string> printed, LogEntry entry)
    {
        printed.Add(entry.Message);
        if (entry.Level.Equals("print", StringComparison.OrdinalIgnoreCase))
        {
            terminal.Output.WriteLine(entry.Message);
            terminal.Output.Flush();
        }
        else if (!entry.Level.Equals("debug", StringComparison.OrdinalIgnoreCase))
        {
            string location = entry.File is null ? string.Empty : $" ({entry.File}:{entry.Line}:{entry.Column})";
            terminal.Error.WriteLine(entry.Level.Equals("error", StringComparison.OrdinalIgnoreCase) ? $"error: {(entry.Kind is null ? string.Empty : entry.Kind + ": ")}{entry.Message}{location}" : $"{entry.Level.ToLowerInvariant()}: {entry.Message}");
        }
    }

    private async ValueTask<int> Refused(StartRequest request, ProgramTerminal terminal, HashSet<string> printed, InstanceStartException failure)
    {
        switch (failure.Failure)
        {
            case InstanceStartFailure.Diagnostics:
                DiagnosticReport report = new() { File = request.File, Diagnostics = failure.Diagnostics, Sources = new Dictionary<string, string> { [request.File] = await files.ReadText(request.File) ?? string.Empty }, RelativeTo = request.WorkingDirectory };
                terminal.Error.WriteLine(tooling.Diagnostics.Render(report, terminal.Format == OutputFormat.Json ? OutputFormat.Compact : terminal.Format));
                return (int)ExitCode.Failure;
            case InstanceStartFailure.ApprovalDeclined:
                terminal.Error.WriteLine(failure.Message);
                return (int)ExitCode.Declined;
            default:
                if (!printed.Contains(failure.Message))
                {
                    terminal.Error.WriteLine(failure.Message);
                }

                return (int)ExitCode.Failure;
        }
    }
}
