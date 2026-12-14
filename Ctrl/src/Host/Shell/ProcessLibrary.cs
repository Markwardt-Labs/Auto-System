namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Process</c> namespace and the <c>Process</c> handle.
/// </summary>
/// <param name="accessor">Finds the calling instance.</param>
/// <param name="runner">Starts processes.</param>
/// <param name="sink">Takes the warning that streamed output was lost, or <see langword="null" /> to give none.</param>
/// <param name="clock">Dates that warning.</param>
internal sealed class ProcessLibrary(IInstanceContextAccessor accessor, IProcessRunner runner, ILogSink? sink = null, IClock? clock = null) : IBuiltinLibrary
{
    private readonly string options = "workingDirectory = null, environment = null, input = null, timeout = null, throwOnFailure = false, mergeErrorOutput = false, detached = false, maximumOutput = 16777216";

    private IReadOnlyList<string> CommandOf(BoundArguments arguments)
    {
        switch (arguments[0])
        {
            case TextValue text:
                return ["/bin/sh", "-c", text.Text];
            case CommandValue command:
                return ["/bin/sh", "-c", command.Text];
            case ListValue list:
                if (list.Count == 0)
                {
                    throw ScriptException.ValueError("The command list is empty");
                }

                return [.. list.Items.Select(item => item is TextValue part ? part.Text : item is IntegerValue or NumberValue ? item.ToText() : throw ScriptException.TypeError($"A command argument must be Text but is {item.TypeName}"))];
            default:
                throw arguments.Mismatch(0, "Text, a Command or a List of Text");
        }
    }

    private ProcessSpec SpecOf(BoundArguments arguments)
    {
        IInstanceContext context = accessor.Current;
        context.RequireMachine("Starting a process");
        Dictionary<string, string> environment = new(context.Environment.Snapshot(), StringComparer.Ordinal);
        if (!arguments.IsNull(2))
        {
            foreach (KeyValuePair<string, ScriptValue> pair in arguments.As<MapValue>(2).Entries)
            {
                if (pair.Value is NullValue)
                {
                    environment.Remove(pair.Key);
                }
                else
                {
                    environment[pair.Key] = pair.Value.ToText();
                }
            }
        }

        string workingDirectory = arguments.IsNull(1) ? context.WorkingDirectory : Path.GetFullPath(arguments.Text(1), context.WorkingDirectory);
        return new ProcessSpec
        {
            Command = CommandOf(arguments),
            WorkingDirectory = workingDirectory,
            Environment = environment,
            Input = arguments.OptionalText(3),
            Timeout = arguments.IsNull(4) ? null : arguments.As<DurationValue>(4).ToTimeSpan(),
            MergeErrorOutput = arguments.Condition(6),
            Detached = arguments.Condition(7),
            MaximumOutput = arguments.Integer(8),
            Overflowed = OverflowWarning(context.Name),
        };
    }

    private Action<string>? OverflowWarning(string instance)
        => sink is null || clock is null
            ? null
            : message => _ = sink.Write(new LogEntry { Time = clock.Now, Instance = instance, Level = "Warning", Message = message }).AsTask();

    private ScriptValue ResultOf(ProcessOutcome outcome)
        => HostRecords.ProcessResult.Create(
        [
            outcome.ExitCode == 0 && outcome.Signal is null,
            outcome.ExitCode,
            outcome.Output,
            outcome.ErrorOutput,
            outcome.Signal is null ? NullValue.Instance : BuiltinEnumerations.Find("Signal")!.Member(outcome.Signal),
            DurationValue.FromTimeSpan(outcome.Duration),
        ], []);

    private async ValueTask<ProcessOutcome> Execute(BoundArguments arguments, CancellationToken cancellation = default)
    {
        ProcessSpec spec = SpecOf(arguments);
        ProcessOutcome outcome = await runner.Run(spec, accessor.Current.Children, cancellation);
        if (outcome.TimedOut)
        {
            throw ScriptException.TimeoutError($"The process timed out after {spec.Timeout}", ResultOf(outcome));
        }

        if (arguments.Condition(5) && (outcome.ExitCode != 0 || outcome.Signal is not null))
        {
            throw Failure(outcome);
        }

        return outcome;
    }

    private ScriptException Failure(ProcessOutcome outcome)
        => ScriptException.ProcessError(outcome.Signal is null ? $"The process exited with code {outcome.ExitCode}" : $"The process was ended by the signal {outcome.Signal}", ResultOf(outcome));

    private ScriptValue Start(BoundArguments arguments)
    {
        ProcessSpec spec = SpecOf(arguments);
        IRunningProcess process = runner.Start(spec, accessor.Current.Children);
        if (spec.Timeout is TimeSpan timeout)
        {
            _ = Task.Delay(timeout).ContinueWith(_ =>
            {
                if (process.IsRunning)
                {
                    process.Kill("Kill");
                }
            }, TaskScheduler.Default);
        }

        return new ProcessValue(process, ResultOf);
    }

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Process";
        registry.Register(HostRecords.ProcessResult);
        registry.FunctionTaskSlot(owner, $"Run(command, {options})", "Runs a command to its end and returns a ProcessResult.", async (arguments, cancellation) => ResultOf(await Execute(arguments, cancellation)), true);
        registry.FunctionTaskSlot(owner, $"Output(command, {options})", "Runs a command and returns its trimmed standard output; a non-zero exit is a ProcessError.", async (arguments, cancellation) =>
        {
            ProcessOutcome outcome = await Execute(arguments, cancellation);
            return outcome.ExitCode != 0 || outcome.Signal is not null ? throw Failure(outcome) : outcome.Output.Trim();
        }, true);
        registry.Function(owner, $"Start(command, {options})", "Starts a command without waiting and returns a Process handle.", Start);
        registry.FunctionSlot(owner, "FindExecutable(name)", "The absolute path of an executable on PATH, or null.", arguments => runner.FindExecutable(arguments.Text(0), accessor.Current.Environment.Get("PATH")));

        registry.Property("Process", "ProcessId", "The operating system process id.", value => ((ProcessValue)value).Process.ProcessId);
        registry.Property("Process", "IsRunning", "Whether the process has not exited yet.", value => ((ProcessValue)value).Process.IsRunning);
        registry.Property("Process", "ExitCode", "The exit code, or null while it runs.", value => ((ProcessValue)value).Process.ExitCode is int code ? (ScriptValue)code : NullValue.Instance);
        registry.Property("Process", "Lines", "A Stream of output lines.", value => ((ProcessValue)value).Lines);
        registry.Property("Process", "ErrorLines", "A Stream of error output lines.", value => ((ProcessValue)value).ErrorLines);
        registry.MethodTaskSlot("Process", "Write(text)", "Writes text to standard input.", async (arguments, cancellation) =>
        {
            await arguments.Self<ProcessValue>().Process.Write(arguments.Text(0), cancellation);
            return NullValue.Instance;
        });
        registry.MethodSlot("Process", "CloseInput()", "Closes standard input.", arguments =>
        {
            arguments.Self<ProcessValue>().Process.CloseInput();
            return NullValue.Instance;
        });
        registry.MethodTaskSlot("Process", "Wait()", "Waits for the process to exit and returns its ProcessResult without collected output.", async (arguments, cancellation) => await arguments.Self<ProcessValue>().Wait(cancellation));
        registry.MethodSlot("Process", "Kill(signalToSend = Signal.Terminate)", "Sends a signal to the process.", arguments =>
        {
            arguments.Self<ProcessValue>().Process.Kill(arguments.Member(0, BuiltinEnumerations.Find("Signal")!).Name);
            return NullValue.Instance;
        });
    }
}
