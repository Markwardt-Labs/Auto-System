namespace Markwardt.ControlScript.Tests;

internal sealed class HostFixture : IDisposable
{
    public HostFixture(string runtimeName = "default", ISessionControl? session = null, IDesktopOpener? opener = null, string systemRoot = "/", IClock? clock = null)
    {
        Home = Folder.Combine("home");
        Work = Folder.Combine("work");
        Directory.CreateDirectory(Home);
        Directory.CreateDirectory(Work);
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
        Services = new HostServices(Folders, clock ?? new SystemClock(), runtimeName, session, opener, systemRoot);
        Registry = new IBuiltinRegistry.Factory().Create();
        new CoreLibraries(new ValueOperations(Registry), new SystemClock(), Services.Output, Services.PathContext).Register(Registry);
        Services.Libraries.Register(Registry);
        new DesktopUiMembers().Register(Registry);
    }

    public TemporaryFolder Folder { get; } = new();

    public string Home { get; }

    public string Work { get; }

    public IRuntimeFolders Folders { get; }

    public HostServices Services { get; }

    public IBuiltinRegistry Registry { get; }

    public List<IInstanceContext> Contexts { get; } = [];

    public IInstanceContext Context(PermissionGrant? grant = null, string name = "i1", string application = "TestApp", IConsole? console = null)
    {
        IInstanceContext context = Services.CreateContext(name, Work, (grant ?? new PermissionGrant()) with { ApplicationName = (grant ?? new PermissionGrant()).ApplicationName.Length > 0 ? grant!.ApplicationName : application }, console);
        Contexts.Add(context);
        return context;
    }

    public async Task<ScriptValue> Call(IInstanceContext context, string owner, string name, params ScriptValue[] arguments)
        => await Call(context, owner, name, CallArguments.Of(arguments));

    public async Task<ScriptValue> Call(IInstanceContext context, string owner, string name, CallArguments arguments)
    {
        BuiltinFunction function = Registry.FindFunction(owner, name) ?? throw new InvalidOperationException($"{owner}.{name} is not registered");
        using IDisposable scope = Services.Accessor.Enter(context);
        return await function.Invoke(null, arguments);
    }

    public async Task<ScriptValue> Method(IInstanceContext context, ScriptValue receiver, string name, params ScriptValue[] arguments)
        => await Method(context, receiver, name, CallArguments.Of(arguments));

    public async Task<ScriptValue> Method(IInstanceContext context, ScriptValue receiver, string name, CallArguments arguments)
    {
        BuiltinFunction function = Registry.FindMethod(receiver.TypeName, name) ?? throw new InvalidOperationException($"{receiver.TypeName}.{name} is not registered");
        using IDisposable scope = Services.Accessor.Enter(context);
        return await function.Invoke(receiver, arguments);
    }

    public ScriptValue Property(ScriptValue receiver, string name)
        => (Registry.FindInstanceProperty(receiver.TypeName, name) ?? throw new InvalidOperationException($"{receiver.TypeName}.{name} is not registered")).Getter(receiver);

    public CallArguments Named(ScriptValue[] positional, params (string Name, ScriptValue Value)[] named)
        => new() { Positional = positional, Named = [.. named.Select(pair => new KeyValuePair<string, ScriptValue>(pair.Name, pair.Value))] };

    public void Dispose()
    {
        foreach (IInstanceContext context in Contexts)
        {
            context.Stop().AsTask().GetAwaiter().GetResult();
        }

        Services.Store.DisposeAsync().AsTask().GetAwaiter().GetResult();
        Folder.Dispose();
    }
}
