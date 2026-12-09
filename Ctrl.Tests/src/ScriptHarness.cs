namespace Markwardt.ControlScript.Tests;

/// <summary>
/// Loads and runs scripts end to end for interpreter tests: real parser, real evaluator, the core libraries with a fake clock and captured output.
/// </summary>
internal sealed class ScriptHarness
{
    public ScriptHarness(InMemoryModuleSource? source = null, IModuleSource? moduleSource = null)
    {
        Source = source ?? new InMemoryModuleSource();
        Clock.SetupGet(clock => clock.Now).Returns(new DateTimeOffset(2026, 11, 21, 14, 30, 5, TimeSpan.Zero));
        Clock.SetupGet(clock => clock.TimeZone).Returns(TimeZoneInfo.Utc);
        Clock.SetupGet(clock => clock.Monotonic).Returns(TimeSpan.FromSeconds(42));
        Clock.Setup(clock => clock.Sleep(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>())).Returns<TimeSpan, CancellationToken>((duration, _) =>
        {
            Slept.Add(duration);
            return ValueTask.CompletedTask;
        });
        Output.Setup(output => output.Print(It.IsAny<string>(), It.IsAny<CancellationToken>())).Callback<string, CancellationToken>((line, _) => Printed.Add(line)).Returns(ValueTask.CompletedTask);
        Paths.SetupGet(paths => paths.WorkingDirectory).Returns("/app");
        Paths.SetupGet(paths => paths.HomeDirectory).Returns("/home/user");
        Paths.Setup(paths => paths.ResolveSymbolicLinks(It.IsAny<string>())).Returns<string>(path => path);
        Registry = new IBuiltinRegistry.Factory().Create();
        Operations = new ValueOperations(Registry);
        new CoreLibraries(Operations, Clock.Object, Output.Object, Paths.Object).Register(Registry);
        new InterpreterLibrary().Register(Registry);
        Registry.Function("Console", "WriteError(message)", "Writes to the error stream.", arguments =>
        {
            Errors.Add(arguments[0].ToText());
            return NullValue.Instance;
        });
        Loader = new ProgramLoader(moduleSource ?? Source, new ISourceParser.Factory().Create(), Registry, Operations, new ImportResolver(moduleSource ?? Source, Paths.Object), Paths.Object);
    }

    public InMemoryModuleSource Source { get; }

    public Mock<IClock> Clock { get; } = new();

    public Mock<IOutput> Output { get; } = new();

    public Mock<IPathContext> Paths { get; } = new();

    public List<string> Printed { get; } = [];

    public List<string> Errors { get; } = [];

    public List<TimeSpan> Slept { get; } = [];

    public FakeReactiveFactory Reactive { get; } = new();

    public IBuiltinRegistry Registry { get; }

    public ValueOperations Operations { get; }

    public IProgramLoader Loader { get; }

    public ProgramLoadOptions Options(params string[] arguments)
        => new() { Reactive = Reactive, Arguments = arguments, LibraryDirectory = "/home/user/.config/ctrl/lib" };

    public async Task<IScriptProgram> Load(string path, params string[] arguments)
        => await Loader.Load(path, Options(arguments));

    public async Task<IScriptProgram> LoadText(string text, params string[] arguments)
    {
        Source.Add("/app/Main.ctrl", text);
        IScriptProgram program = await Load("/app/Main.ctrl", arguments);
        await program.Initialize();
        return program;
    }

    public async Task<ScriptValue> Call(string text, string function = "Main", params ScriptValue[] arguments)
    {
        IScriptProgram program = await LoadText(text);
        return await program.CallFunction(function, CallArguments.Of(arguments));
    }

    public async Task<ScriptValue> Run(string body, params string[] extraDeclarations)
    {
        string indented = string.Join('\n', body.Split('\n').Select(line => line.Length == 0 ? line : "  " + line));
        return await Call(string.Join('\n', extraDeclarations.Append("function Main()\n" + indented)) + "\n");
    }

    public async Task<string> Eval(string expression, params string[] extraDeclarations)
        => (await Run(expression, extraDeclarations)).Describe();

    public async Task<ScriptException> Fails(string body, params string[] extraDeclarations)
        => await Assert.ThrowsAsync<ScriptException>(async () => await Run(body, extraDeclarations));

    public async Task<string> FailureKind(string body, params string[] extraDeclarations)
        => (await Fails(body, extraDeclarations)).Error.Kind.Name;

    public async Task<IReadOnlyList<string>> Output_(string body, params string[] extraDeclarations)
    {
        await Run(body, extraDeclarations);
        return Printed;
    }
}
