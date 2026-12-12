namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Terminal</c> namespace and the <c>TerminalSession</c> handle: a program on a pseudo-terminal whose screen scripts read as snapshots and drive with encoded keys. Drawing it is a script component.
/// </summary>
/// <param name="accessor">Finds the calling instance.</param>
/// <param name="runner">Finds executables.</param>
/// <param name="runtimeEnvironment">The environment of the runtime, which the child would inherit and the instance's own filtered copy replaces.</param>
/// <param name="sessions">Starts sessions.</param>
/// <param name="converter">Converts snapshots to records.</param>
internal sealed class TerminalLibrary(IInstanceContextAccessor accessor, IProcessRunner runner, IReadOnlyDictionary<string, string> runtimeEnvironment, ITerminalSession.IFactory sessions, ITerminalSnapshotConverter converter) : IBuiltinLibrary
{
    private readonly int maximumSize = 1000;

    private ScriptValue Open(BoundArguments arguments)
    {
        IInstanceContext context = accessor.Current;
        context.Permissions.Require("Shell", "Starting a terminal program");
        IReadOnlyList<string> command = CommandOf(arguments);
        int columns = Size(arguments, 1, "columns");
        int rows = Size(arguments, 2, "rows");
        string workingDirectory = arguments.IsNull(3) ? context.WorkingDirectory : Path.GetFullPath(arguments.Text(3), context.WorkingDirectory);
        string program = command[0].Contains('/', StringComparison.Ordinal)
            ? Path.GetFullPath(command[0], workingDirectory)
            : runner.FindExecutable(command[0], context.Environment.Get("PATH")) ?? throw ScriptException.ProcessError($"The program '{command[0]}' was not found");
        TerminalLaunch launch = new()
        {
            Program = program,
            Arguments = [.. command.Skip(1)],
            WorkingDirectory = workingDirectory,
            Environment = EnvironmentOf(context, arguments),
            Columns = columns,
            Rows = rows,
        };
        ITerminalSession session;
        try
        {
            session = sessions.Open(launch);
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        {
            throw ScriptException.ProcessError($"The terminal program could not be started: {exception.Message}");
        }

        TerminalSessionValue value = new(session, context.Resources);
        context.Resources.Track(value);
        return value;
    }

    private IReadOnlyList<string> CommandOf(BoundArguments arguments)
    {
        ListValue list = arguments.As<ListValue>(0);
        if (list.Count == 0)
        {
            throw ScriptException.ValueError("The command list is empty");
        }

        return [.. list.Items.Select(item => item is TextValue part ? part.Text : throw ScriptException.TypeError($"A command argument must be Text but is {item.TypeName}"))];
    }

    private int Size(BoundArguments arguments, int index, string name)
    {
        long value = arguments.Integer(index);
        return value >= 1 && value <= maximumSize ? (int)value : throw ScriptException.ValueError($"The terminal {name} must be between 1 and {maximumSize} but is {value}");
    }

    private Dictionary<string, string?> EnvironmentOf(IInstanceContext context, BoundArguments arguments)
    {
        Dictionary<string, string?> environment = new(StringComparer.Ordinal);
        IReadOnlyDictionary<string, string> own = context.Environment.Snapshot();
        foreach (string name in runtimeEnvironment.Keys.Where(name => !own.ContainsKey(name)))
        {
            environment[name] = null;
        }

        foreach (KeyValuePair<string, string> pair in own)
        {
            environment[pair.Key] = pair.Value;
        }

        if (!arguments.IsNull(4))
        {
            foreach (KeyValuePair<string, ScriptValue> pair in arguments.As<MapValue>(4).Entries)
            {
                environment[pair.Key] = pair.Value is NullValue ? null : pair.Value.ToText();
            }
        }

        environment["TERM"] = "xterm-256color";
        environment["COLORTERM"] = "truecolor";
        return environment;
    }

    private ITerminalSession SessionOf(BoundArguments arguments)
        => arguments.Self<TerminalSessionValue>().Session;

    private string? KeyOf(BoundArguments arguments)
        => arguments.IsNull(0) ? null : arguments.Member(0, BuiltinEnumerations.Key).Name;

    private TerminalModifiers ModifiersOf(BoundArguments arguments)
    {
        TerminalModifiers modifiers = TerminalModifiers.None;
        if (arguments.IsNull(1))
        {
            return modifiers;
        }

        EnumerationType type = BuiltinEnumerations.Find("ModifierKey")!;
        foreach (ScriptValue item in arguments.As<ListValue>(1).Items)
        {
            modifiers |= item is EnumerationMember { Name: string name } member && ReferenceEquals(member.Type, type)
                ? name switch
                {
                    "Control" => TerminalModifiers.Control,
                    "Shift" => TerminalModifiers.Shift,
                    "Alternate" => TerminalModifiers.Alternate,
                    _ => TerminalModifiers.Super,
                }
                : throw ScriptException.TypeError($"TerminalSession.SendKey takes ModifierKey members as modifiers but got {item.TypeName}");
        }

        return modifiers;
    }

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Terminal";
        foreach (RecordType record in TerminalRecords.All)
        {
            registry.Register(record);
        }

        registry.Function(owner, "Open(command, columns = 80, rows = 24, workingDirectory = null, environment = null)", "Starts a program, given as a list of the program and its arguments, on a new pseudo-terminal with TERM xterm-256color and COLORTERM truecolor, and returns a TerminalSession handle that is closed with the instance.", Open, "Shell");

        string type = "TerminalSession";
        registry.Property(type, "IsRunning", "Whether the program has not exited yet.", value => ((TerminalSessionValue)value).Session.IsRunning);
        registry.Property(type, "ExitCode", "The exit code, or null while the program runs.", value => ((TerminalSessionValue)value).Session.ExitCode is int code ? (ScriptValue)code : NullValue.Instance);
        registry.Property(type, "Title", "The window title the program set.", value => ((TerminalSessionValue)value).Session.Title);
        registry.Property(type, "Columns", "The number of columns.", value => ((TerminalSessionValue)value).Session.Columns);
        registry.Property(type, "Rows", "The number of rows.", value => ((TerminalSessionValue)value).Session.Rows);
        registry.MethodSlot(type, "Write(text)", "Writes text to the program as typed, without translating anything.", arguments =>
        {
            SessionOf(arguments).Write(Encoding.UTF8.GetBytes(arguments.Text(0)));
            return NullValue.Instance;
        });
        registry.MethodSlot(type, "SendKey(key, modifiers = [], text = null)", "Sends a key press as the byte sequence an xterm sends, following the program's cursor key mode, and scrolls to the bottom. Text is what the press typed; key may be null to send only text.", arguments =>
        {
            SessionOf(arguments).SendKey(KeyOf(arguments), ModifiersOf(arguments), arguments.OptionalText(2));
            return NullValue.Instance;
        });
        registry.MethodSlot(type, "Paste(text)", "Sends pasted text, inside bracketed paste markers when the program enabled that mode.", arguments =>
        {
            SessionOf(arguments).Paste(arguments.Text(0));
            return NullValue.Instance;
        });
        registry.MethodSlot(type, "Resize(columns, rows)", "Changes the size of the terminal and tells the program.", arguments =>
        {
            SessionOf(arguments).Resize(Size(arguments, 0, "columns"), Size(arguments, 1, "rows"));
            return NullValue.Instance;
        });
        registry.MethodSlot(type, "ScrollBack(lines)", "Scrolls the view back through the history by that many lines, or forward when negative. At least 5000 lines are kept.", arguments =>
        {
            SessionOf(arguments).ScrollBack((int)Math.Clamp(arguments.Integer(0), int.MinValue, int.MaxValue));
            return NullValue.Instance;
        });
        registry.MethodSlot(type, "Snapshot()", "The visible rows as a TerminalSnapshot record.", arguments => converter.Convert(SessionOf(arguments).Snapshot()));
        registry.MethodTaskSlot(type, "Wait(timeout = null)", "Suspends until the screen changed since the previous Wait or the program exited. Returns true when something changed, and false on timeout or when the program exited without further change.", async (arguments, cancellation) =>
            ConditionValue.Of(await SessionOf(arguments).Wait(arguments.IsNull(0) ? null : arguments.As<DurationValue>(0).ToTimeSpan(), cancellation)));
        registry.MethodTaskSlot(type, "Close()", "Ends the program and releases the terminal.", async (arguments, _) =>
        {
            await arguments.Self<TerminalSessionValue>().DisposeAsync();
            return NullValue.Instance;
        });
    }
}
