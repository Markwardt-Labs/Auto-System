namespace Markwardt.ControlScript.Tests;

internal sealed class EntityHarness : IEntityContext, IAsyncDisposable
{
    public EntityHarness()
    {
        Paths.SetupGet(paths => paths.WorkingDirectory).Returns("/app");
        Paths.SetupGet(paths => paths.HomeDirectory).Returns("/home/user");
        Paths.Setup(paths => paths.ResolveSymbolicLinks(It.IsAny<string>())).Returns<string>(path => path);
        Output.Setup(output => output.Print(It.IsAny<string>(), It.IsAny<CancellationToken>())).Callback<string, CancellationToken>((line, _) => Printed.Add(line)).Returns(ValueTask.CompletedTask);
        Graph = new ReactiveGraph(Scheduler);
        Clock.Settlement = Scheduler;
        Registry = new IBuiltinRegistry.Factory().Create();
        Operations = new ValueOperations(Registry);
        new CoreLibraries(Operations, Clock, Output.Object, Paths.Object).Register(Registry);
        new InterpreterLibrary().Register(Registry);
        Loader = new ProgramLoader(Source, new ISourceParser.Factory().Create(), Registry, Operations, new ImportResolver(Source, Paths.Object), Paths.Object);
        Host = new EntityHost(this);
        Scheduler.Failed += failure => Failures.Add(failure);
    }

    public InstanceScheduler Scheduler { get; } = new();

    public ReactiveGraph Graph { get; }

    public VirtualClock Clock { get; } = new(new DateTimeOffset(2026, 11, 21, 9, 0, 0, TimeSpan.Zero));

    public InMemoryModuleSource Source { get; } = new();

    public Mock<IPathContext> Paths { get; } = new();

    public Mock<IOutput> Output { get; } = new();

    public IBuiltinRegistry Registry { get; }

    public ValueOperations Operations { get; }

    public IProgramLoader Loader { get; }

    public EntityHost Host { get; }

    public IScriptProgram Program { get; private set; } = null!;

    public List<string> Printed { get; } = [];

    public List<TaskFailure> Failures { get; } = [];

    public List<(string Source, Exception Error)> Errors { get; } = [];

    public List<string> Warnings { get; } = [];

    public ITrayHost? Trays { get; set; }

    IInstanceScheduler IEntityContext.Scheduler => Scheduler;

    IReactiveGraph IEntityContext.Graph => Graph;

    IClock IEntityContext.Clock => Clock;

    IValueOperations IEntityContext.Operations => Operations;

    public IEvaluator Evaluator => Program.Evaluator;

    public async Task<IScriptProgram> Load(string text, string path = "/app/Main.ctrl")
    {
        Source.Add(path, text);
        IScriptProgram program = await Loader.Load(path, new ProgramLoadOptions { Reactive = Graph, LibraryDirectory = "/lib" });
        await OnScheduler(async () => await program.Initialize());
        Program = program;
        return program;
    }

    public async Task Attach(string text)
    {
        await Load(text);
        await OnScheduler(async () => await Host.Attach(Program));
    }

    public async Task OnScheduler(Func<ValueTask> work)
    {
        TaskHandle task = Scheduler.Start(async _ =>
        {
            await work();
            return NullValue.Instance;
        });
        await task.Wait();
    }

    public async Task OnScheduler(Action work)
        => await OnScheduler(() =>
        {
            work();
            return ValueTask.CompletedTask;
        });

    public async Task<T> OnScheduler<T>(Func<ValueTask<T>> work)
    {
        T result = default!;
        await OnScheduler(async () =>
        {
            result = await work();
        });
        return result;
    }

    public async Task<T> OnScheduler<T>(Func<T> work)
    {
        T result = default!;
        await OnScheduler(() =>
        {
            result = work();
            return ValueTask.CompletedTask;
        });
        return result;
    }

    public ScriptValue State(string name)
        => Program.Entry.Scope.FindLocal(name)?.Read() ?? throw new InvalidOperationException($"No top-level name {name}");

    public ScriptValue Member(string entity, string member)
        => Host.Find(entity)!.GetMember(member);

    public TaskHandle StartTask(Func<CancellationToken, ValueTask<ScriptValue>> body, string name)
        => Scheduler.Start(body, name);

    public IDisposable Enter()
        => new ActionDisposable(() => { });

    public void ReportError(string source, Exception error)
        => Errors.Add((source, error));

    public void Warn(string message)
        => Warnings.Add(message);

    public async ValueTask DisposeAsync()
    {
        Host.Dispose();
        await Scheduler.Shutdown(TimeSpan.FromSeconds(1));
    }
}
