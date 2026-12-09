namespace Markwardt.ControlScript.Tests;

/// <summary>
/// What a harness run needs besides the script: library additions, the platform dialogs, the permission grant (which also brings the real host libraries), the runtime header and the notifier.
/// </summary>
internal sealed record UiHarnessOptions
{
    public Action<IBuiltinRegistry>? Extra { get; init; }

    public IPlatformDialogs? Dialogs { get; init; }

    public PermissionGrant? Grant { get; init; }

    public bool UseHost { get; init; }

    public string? InstanceLabel { get; init; }

    public Func<bool>? ApprovalPending { get; init; }

    public double Scale { get; init; } = 1;

    public INotifier? Notifier { get; init; }

    public bool UseDisplay { get; init; }

    /// <summary>
    /// Gets the bounds of what each window may hold; small ones keep tests of runaway UI small.
    /// </summary>
    public BuildLimits Limits { get; init; } = new();
}

/// <summary>
/// Runs a script end to end with its windows on an offscreen platform: real parser, evaluator, reactive graph, scheduler, UI runtime, window host, controllers and renderer, with fakes for the machine.
/// </summary>
internal sealed class UiHarness : IAsyncDisposable
{
    public static string Examples()
    {
        string? directory = AppContext.BaseDirectory;
        while (directory is not null && !Directory.Exists(Path.Combine(directory, "Examples")))
        {
            directory = Path.GetDirectoryName(directory);
        }

        return Path.Combine(directory ?? throw new InvalidOperationException("The repository root was not found"), "Examples");
    }

    public static async Task<UiHarness> Example(string relative, UiHarnessOptions? options = null)
        => await Start(Path.Combine(Examples(), relative), null, options ?? new UiHarnessOptions());

    public static async Task<UiHarness> Script(string text, UiHarnessOptions? options = null)
    {
        InMemoryModuleSource source = new();
        source.Add("/app/Main.ctrl", text);
        return await Start("/app/Main.ctrl", source, options ?? new UiHarnessOptions());
    }

    public static async Task<UiHarness> Modules(string main, params (string Name, string Text)[] modules)
    {
        InMemoryModuleSource source = new();
        source.Add("/app/Main.ctrl", main);
        foreach ((string name, string text) in modules)
        {
            source.Add($"/app/{name}.ctrl", text);
        }

        return await Start("/app/Main.ctrl", source, new UiHarnessOptions());
    }

    private static async Task<UiHarness> Start(string path, IModuleSource? source, UiHarnessOptions options)
    {
        UiHarness harness = new();
        await harness.Boot(path, source ?? new FileModuleSource(), options);
        return harness;
    }

    private UiHarness()
    {
    }

    private HostFixture? fixture;

    public InstanceScheduler Scheduler { get; } = new();

    public IBuiltinRegistry Registry { get; } = new IBuiltinRegistry.Factory().Create();

    public OffscreenPlatform Platform { get; } = new();

    public MemoryNotifier Notifier { get; } = new();

    public List<string> Printed { get; } = [];

    public List<TaskFailure> Failures { get; } = [];

    public UiRuntimeAccessor Accessor { get; } = new();

    public IInstanceContext Context { get; private set; } = null!;

    public Mock<IPermissionGate> Gate { get; } = new();

    public HostFixture Host => fixture ?? throw new InvalidOperationException("The harness runs without the host libraries");

    public ReactiveGraph Graph { get; private set; } = null!;

    public ValueOperations Operations { get; private set; } = null!;

    public IScriptProgram Program { get; private set; } = null!;

    public IUiRuntime Runtime { get; private set; } = null!;

    public WindowHost Windows { get; private set; } = null!;

    public bool IsDisplay { get; private set; }

    public IOffscreenWindow Window(int index = 0)
        => Platform.OffscreenWindows[index];

    public SdlPlatformWindow DisplayWindow(int index = 0)
        => (SdlPlatformWindow)Windows.Platform.Windows[index];

    public async Task OnScheduler(Func<ValueTask> work)
    {
        TaskHandle task = Scheduler.Start(async token =>
        {
            using IDisposable scope = Enter();
            await work();
            return NullValue.Instance;
        });
        await task.Wait();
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

    public ValueTask Settle()
        => Windows.Settle(Scheduler);

    public async Task<string> Outline(int index = 0)
    {
        await Settle();
        return await Runtime.Inspector.Outline(Runtime.Windows.Registry.Windows[index]);
    }

    public IWindowInstance WindowInstance(int index = 0)
        => Runtime.Windows.Registry.Windows[index];

    public async Task Click(string target, int window = 0)
        => await Runtime.Inspector.Input(WindowInstance(window), new UiInputAction { Kind = UiInputKind.Click, Target = target });

    public async Task Inject(int window, Action<IOffscreenWindow> action)
    {
        IOffscreenWindow target = Window(window);
        await Windows.Invoke(() => action(target));
        await Settle();
    }

    public async Task ClickAt(SceneNode node, int window = 0, MouseButton button = MouseButton.Left)
    {
        await Outline(window);
        await Inject(window, target => target.InjectClick(node.Bounds.X + (node.Bounds.Width / 2), node.Bounds.Y + (node.Bounds.Height / 2), button));
    }

    public async Task Input(UiInputKind kind, string target, string? text = null, int window = 0)
        => await Runtime.Inspector.Input(WindowInstance(window), new UiInputAction { Kind = kind, Target = target, Text = text });

    public async Task Type(string target, string text, bool replace = true, int window = 0)
        => await Runtime.Inspector.Input(WindowInstance(window), new UiInputAction { Kind = UiInputKind.Type, Target = target, Text = text, Replace = replace });

    public async Task Press(Key key, ModifierKey modifiers = ModifierKey.None, int window = 0)
        => await Runtime.Inspector.Input(WindowInstance(window), new UiInputAction { Kind = UiInputKind.Key, Key = key, Modifiers = modifiers });

    public async Task<ReadOnlyMemory<byte>> Screenshot(int window = 0)
        => await Runtime.Inspector.Screenshot(WindowInstance(window));

    public ScriptValue State(string name)
        => Program.Entry.Scope.FindLocal(name)?.Read() ?? throw new InvalidOperationException($"No top-level name {name}");

    public SceneNode Node(string name, int window = 0)
        => WindowInstance(window).Names.Find(name).FirstOrDefault() ?? throw new InvalidOperationException($"No node {name}");

    public string? Text(string name, int window = 0)
        => Node(name, window).Text;

    public async Task Call(string function, params ScriptValue[] arguments)
    {
        await OnScheduler(async () =>
        {
            await Program.CallFunction(function, CallArguments.Of(arguments));
        });
        await Settle();
    }

    public IDisposable Enter()
    {
        IDisposable? host = fixture?.Services.Accessor.Enter(Context);
        IDisposable ui = Accessor.Enter(Runtime);
        return new ActionDisposable(() =>
        {
            ui.Dispose();
            host?.Dispose();
        });
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await Runtime.Stop();
        }
        catch (ObjectDisposedException)
        {
        }

        await Windows.Stop();
        await Scheduler.Shutdown(TimeSpan.FromSeconds(1));
        Platform.Dispose();
        fixture?.Dispose();
    }

    private async Task Boot(string path, IModuleSource source, UiHarnessOptions options)
    {
        Scheduler.Failed += failure => Failures.Add(failure);
        Graph = new ReactiveGraph(Scheduler);
        Operations = new ValueOperations(Registry);
        CapturingOutput output = new(Printed);
        SystemClock clock = new();
        if (options.UseHost || options.Grant is not null)
        {
            fixture = new HostFixture();
            new CoreLibraries(Operations, clock, output, fixture.Services.PathContext).Register(Registry);
            fixture.Services.Libraries.Register(Registry);
            Context = fixture.Context(options.Grant ?? new PermissionGrant());
        }
        else
        {
            new CoreLibraries(Operations, clock, output, new SystemPathContext()).Register(Registry);
            Gate.Setup(gate => gate.Has(It.IsAny<string>())).Returns(true);
            Mock<IInstanceContext> context = new();
            context.SetupGet(instance => instance.Permissions).Returns(Gate.Object);
            context.SetupGet(instance => instance.Name).Returns("test");
            context.SetupGet(instance => instance.WorkingDirectory).Returns("/app");
            Context = context.Object;
        }

        new InterpreterLibrary().Register(Registry);
        new ConcurrencyLibrary(Scheduler, Graph, new TaskCombinators(Scheduler, clock)).Register(Registry);
        new UiLibrary(Accessor).Register(Registry);
        options.Extra?.Invoke(Registry);
        Platform.Scale = options.Scale;
        if (options.Dialogs is not null)
        {
            Platform.Dialogs = options.Dialogs;
        }

        SystemPathContext paths = new();
        ProgramLoader loader = new(source, new ISourceParser.Factory().Create(), Registry, Operations, new ImportResolver(source, paths), paths);
        Program = await loader.Load(path, new ProgramLoadOptions { Reactive = Graph, LibraryDirectory = "/tmp/lib" });
        GuiServices services = new();
        IsDisplay = options.UseDisplay;
        Windows = options.UseDisplay ? new WindowHost(() => new SdlPlatform(), new IWindowController.Factory(services)) : new WindowHost(Platform, new IWindowController.Factory(services));
        Windows.Start();
        Runtime = new UiRuntime(new UiRuntimeOptions
        {
            Program = Program,
            Scheduler = Scheduler,
            Graph = Graph,
            Operations = Operations,
            Host = Windows,
            Services = services,
            Notifier = options.Notifier ?? Notifier,
            Context = Context,
            InstanceLabel = options.InstanceLabel,
            ApprovalPending = options.ApprovalPending,
            EnterInstance = Enter,
            Limits = options.Limits,
        });
        Accessor.Fallback = Runtime;
        await OnScheduler(async () => await Program.Initialize());
        await OnScheduler(async () => await Runtime.Start());
        await Settle();
    }

    private sealed class CapturingOutput(List<string> lines) : IOutput
    {
        public ValueTask Print(string line, CancellationToken cancellation = default)
        {
            lines.Add(line);
            return ValueTask.CompletedTask;
        }
    }
}
