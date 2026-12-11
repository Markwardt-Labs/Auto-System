#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the runtime runs on

namespace Markwardt.ControlScript.Tests;

internal sealed class FakeApproval : IApprovalPrompt
{
    public List<ApprovalRequest> Requests { get; } = [];

    public bool Answer { get; set; } = true;

    public TaskCompletionSource<bool>? Gate { get; set; }

    public async ValueTask<bool> Ask(ApprovalRequest request, CancellationToken cancellation = default)
    {
        Requests.Add(request);
        return Gate is null ? Answer : await Gate.Task;
    }
}

internal sealed class FakeTrayHost : ITrayHost
{
    public bool IsSupported { get; set; } = true;

    public List<FakeTrayIcon> Icons { get; } = [];

    public ITrayIcon Create(TrayModel model, Action<TrayEvent> events)
    {
        FakeTrayIcon icon = new(model, events);
        Icons.Add(icon);
        return icon;
    }
}

internal sealed class FakeTrayIcon(TrayModel model, Action<TrayEvent> events) : ITrayIcon
{
    public TrayModel Model { get; private set; } = model;

    public bool IsDisposed { get; private set; }

    public int Updates { get; private set; }

    public void Raise(TrayEvent trayEvent)
        => events(trayEvent);

    public void Update(TrayModel updated)
    {
        Model = updated;
        Updates++;
    }

    public void Dispose()
        => IsDisposed = true;
}

internal sealed class RuntimeFixture : IAsyncDisposable
{
    public static string Examples()
        => UiHarness.Examples();

    public RuntimeFixture(bool headlessRuntime = false, bool approve = true, IReadOnlySet<string>? allow = null, string runtimeName = "default")
    {
        Home = Folder.Combine("home");
        Work = Folder.Combine("work");
        Directory.CreateDirectory(Home);
        Directory.CreateDirectory(Work);
        File.SetUnixFileMode(Work, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Dictionary<string, string> variables = new()
        {
            ["HOME"] = Home,
            ["XDG_CONFIG_HOME"] = Folder.Combine("home", ".config"),
            ["XDG_DATA_HOME"] = Folder.Combine("home", ".local", "share"),
            ["XDG_STATE_HOME"] = Folder.Combine("home", ".local", "state"),
            ["XDG_CACHE_HOME"] = Folder.Combine("home", ".cache"),
            ["XDG_RUNTIME_DIR"] = Folder.Combine("run"),
        };
        Folders = new SystemRuntimeFolders(name => variables.GetValueOrDefault(name));
        Approval.Answer = approve;
        Options = new InstanceManagerOptions { RuntimeName = runtimeName, Headless = headlessRuntime, Allow = allow ?? new HashSet<string>(), Folders = Folders, Approval = Approval, Trays = Trays, WatchFiles = false };
        Router = new InstanceContextRouter();
        Extra.Add(registry =>
        {
            registry.Function("Probe", "Has(permission)", "Tells whether the instance holds a permission.", arguments => ConditionValue.Of(Router.Current.Permissions.Has(arguments.Text(0))));
        });
    }

    private IInstanceManager? manager;

    private int counter;

    public TemporaryFolder Folder { get; } = new();

    public string Home { get; }

    public string Work { get; }

    public IRuntimeFolders Folders { get; }

    public FakeApproval Approval { get; } = new();

    public FakeTrayHost Trays { get; } = new();

    public InstanceManagerOptions Options { get; set; }

    public InstanceContextRouter Router { get; }

    public List<Action<IBuiltinRegistry>> Extra { get; } = [];

    public IClock Clock { get; set; } = new SystemClock();

    public IInstanceManager Manager => manager ??= Create();

    private IInstanceManager Create()
    {
        HostServices host = new(Folders, Clock, Options.RuntimeName, accessor: Router, desktop: new DesktopServices(Router, new ProcessRunner(new SignalSender()), Clock, new Dictionary<string, string>(), prober: new FixedDesktopProber(), notifier: new MemoryNotifier()));
        return new IInstanceManager.Factory().Create(Options with { Folders = Folders, Approval = Approval, Trays = Trays, Host = host, Router = Router, Clock = Clock, ExtraLibraries = [.. Options.ExtraLibraries, .. Extra] });
    }

    public string Write(string relative, string content)
    {
        string path = Folder.Write(Path.Combine("work", relative), content);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
        return path;
    }

    public void TrustDirectory(string directory, params string[] maximum)
    {
        string path = Folder.Combine("home", ".config", "ctrl", "config.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string permissions = maximum.Length == 0 ? "null" : JsonSerializer.Serialize(maximum);
        File.WriteAllText(path, $"{{\"trustedDirs\":[{{\"path\":{JsonSerializer.Serialize(directory)}{(maximum.Length == 0 ? string.Empty : ",\"maximumPermissions\":" + permissions)}}}]}}");
    }

    public async Task<IInstance> Start(string file, params string[] arguments)
        => await Manager.Start(new StartRequest { File = file, Arguments = arguments, Headless = true });

    public async Task<InstanceOutcome> Run(string file, params string[] arguments)
    {
        IInstance instance = await Start(file, arguments);
        return await instance.Wait().AsTask().WaitAsync(TimeSpan.FromSeconds(20));
    }

    public async Task<InstanceOutcome> RunText(string text, params string[] arguments)
        => await Run(Write($"Script{Interlocked.Increment(ref counter)}.ctrl", text), arguments);

    public async Task<IReadOnlyList<LogEntry>> Logs(IInstance instance)
        => await instance.Logs(200);

    public async Task WaitFor(Func<bool> condition, int seconds = 10)
    {
        DateTime end = DateTime.UtcNow.AddSeconds(seconds);
        while (!condition())
        {
            if (DateTime.UtcNow > end)
            {
                throw new TimeoutException("The condition did not become true");
            }

            await Task.Delay(20);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (manager is not null)
        {
            await manager.DisposeAsync();
        }

        Folder.Dispose();
    }
}
