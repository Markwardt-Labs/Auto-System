namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl &lt;file&gt; [args...]</c>: runs a file in the foreground like a program, in this process, streaming its output and exiting with the instance's exit code.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class ForegroundCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "<file>",
        Usage = "[--headless] [--allow <Permission>,...] <file.ctrl> [args...]",
        Summary = "Runs a file in the foreground; everything after the file goes to the script (--help asks it for its usage)",
        MinimumPositionals = 1,
        PassThroughAfterFirst = true,
        Flags =
        [
            new() { Name = "headless", Description = "render windows only offscreen" },
            new() { Name = "allow", TakesValue = true, Repeatable = true, Description = "permissions a headless run may grant" },
        ],
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        string file = invocation.Resolve(invocation.Arguments.Positionals[0]);
        bool headless = invocation.Arguments.Has("headless") || !services.Environment.HasDisplay;
        string[] allow = [.. invocation.Arguments.Values("allow").SelectMany(value => value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))];
        await using IRuntimeHost host = services.Hosts.Create(new RuntimeHostOptions { RuntimeName = invocation.Options.Runtime, Headless = headless, Allow = allow });
        using CancellationTokenSource interrupted = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        int signal = 0;
        using PosixSignalRegistration interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, context =>
        {
            context.Cancel = true;
            signal = 130;
            interrupted.Cancel();
        });
        using PosixSignalRegistration terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, context =>
        {
            context.Cancel = true;
            signal = 143;
            interrupted.Cancel();
        });
        IInstance instance;
        try
        {
            instance = await host.Manager.Start(
                new StartRequest
                {
                    File = file,
                    Arguments = invocation.Arguments.Rest,
                    Headless = headless,
                    StartedBy = "cli",
                    Console = new StreamConsole(invocation.Streams.Input, invocation.Error),
                    WorkingDirectory = invocation.WorkingDirectory,
                },
                interrupted.Token);
        }
        catch (InstanceStartException failure)
        {
            return await Refused(invocation, file, failure, cancellation);
        }
        catch (OperationCanceledException) when (interrupted.IsCancellationRequested)
        {
            return signal;
        }

        HashSet<string> printed = new(StringComparer.Ordinal);
        List<LogEntry> early = [];
        bool live = false;
        using IDisposable subscription = instance.SubscribeLogs(entry =>
        {
            lock (early)
            {
                if (live)
                {
                    WriteEntry(invocation, printed, entry);
                }
                else
                {
                    early.Add(entry);
                }
            }
        });
        IReadOnlyList<LogEntry> replay = await Replay(instance);
        lock (early)
        {
            foreach (LogEntry entry in replay.Concat(early).OrderBy(entry => entry.Sequence))
            {
                WriteEntry(invocation, printed, entry);
            }

            live = true;
        }

        InstanceOutcome outcome;
        try
        {
            outcome = await instance.Wait(interrupted.Token);
        }
        catch (OperationCanceledException) when (interrupted.IsCancellationRequested)
        {
            await instance.Stop(CancellationToken.None);
            outcome = await instance.Wait(CancellationToken.None);
        }

        IReadOnlyList<LogEntry> remaining = await Replay(instance);
        lock (early)
        {
            foreach (LogEntry entry in remaining)
            {
                WriteEntry(invocation, printed, entry);
            }
        }

        if (outcome.Error is { } error && outcome.ExitCode != 0 && !printed.Contains(ErrorKey(error)))
        {
            invocation.Error.WriteLine(error.ToText());
        }

        await invocation.Output.FlushAsync(CancellationToken.None);
        return signal != 0 ? signal : Math.Clamp(outcome.ExitCode, 0, 255);
    }

    private async ValueTask<IReadOnlyList<LogEntry>> Replay(IInstance instance)
    {
        DateTimeOffset start = instance.StartedAt;
        start = start.AddTicks(-(start.Ticks % TimeSpan.TicksPerMillisecond));
        return [.. (await instance.Logs(1000, CancellationToken.None)).Where(entry => entry.Time >= start)];
    }

    private string EntryKey(LogEntry entry)
        => entry.Sequence != 0 ? $"#{entry.Sequence}" : $"{entry.Time.UtcTicks}|{entry.Level}|{entry.Message}";

    private string ErrorKey(ErrorValue error)
        => $"error|{error.Message}";

    private void WriteEntry(CommandInvocation invocation, HashSet<string> printed, LogEntry entry)
    {
        string key = EntryKey(entry);
        lock (printed)
        {
            if (!printed.Add(key))
            {
                return;
            }

            printed.Add($"error|{entry.Message}");
            if (entry.Level.Equals("print", StringComparison.OrdinalIgnoreCase))
            {
                invocation.Output.WriteLine(entry.Message);
                invocation.Output.Flush();
            }
            else if (!entry.Level.Equals("debug", StringComparison.OrdinalIgnoreCase))
            {
                string location = entry.File is null ? string.Empty : $" ({entry.File}:{entry.Line}:{entry.Column})";
                invocation.Error.WriteLine(entry.Level.Equals("error", StringComparison.OrdinalIgnoreCase) ? $"error: {(entry.Kind is null ? string.Empty : entry.Kind + ": ")}{entry.Message}{location}" : $"{entry.Level.ToLowerInvariant()}: {entry.Message}");
            }
        }
    }

    private async ValueTask<int> Refused(CommandInvocation invocation, string file, InstanceStartException failure, CancellationToken cancellation = default)
    {
        switch (failure.Failure)
        {
            case InstanceStartFailure.Diagnostics:
                DiagnosticReport report = new() { File = file, Diagnostics = failure.Diagnostics, Sources = new Dictionary<string, string> { [file] = await services.Files.ReadText(file, cancellation) ?? string.Empty }, RelativeTo = invocation.WorkingDirectory };
                invocation.Error.WriteLine(services.Tooling.Diagnostics.Render(report, invocation.Format == OutputFormat.Json ? OutputFormat.Compact : invocation.Format));
                return (int)ExitCode.Failure;
            case InstanceStartFailure.ApprovalDeclined:
                invocation.Error.WriteLine(failure.Message);
                return (int)ExitCode.Declined;
            default:
                invocation.Error.WriteLine(failure.Message);
                return (int)ExitCode.Failure;
        }
    }
}
