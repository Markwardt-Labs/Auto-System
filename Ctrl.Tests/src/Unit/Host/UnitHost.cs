namespace Markwardt.ControlScript.Tests;

internal sealed class UnitHost
{
    public static HashSet<string> Set(params string[] items)
        => [.. items];

    public UnitHost()
    {
        Locations.Setup(item => item.RequiredForRead(It.IsAny<string>())).Returns([]);
        Locations.Setup(item => item.RequiredForWrite(It.IsAny<string>())).Returns([]);
        Paths.SetupGet(item => item.WorkingDirectory).Returns("/work");
        Paths.SetupGet(item => item.HomeDirectory).Returns("/home/user");
        Paths.Setup(item => item.ResolveSymbolicLinks(It.IsAny<string>())).Returns<string>(path => path);
    }

    public InstanceContextAccessor Accessor { get; } = new();

    public Mock<IProtectedLocations> Locations { get; } = new();

    public Mock<IPathContext> Paths { get; } = new();

    public PermissionGate Gate(PermissionGrant? grant = null)
        => new(grant ?? new PermissionGrant(), Locations.Object, Paths.Object);

    public IInstanceContext Context(PermissionGrant? grant = null, string name = "i1", IConsole? console = null)
        => new InstanceContext(name, "/work", Gate(grant), new InstanceEnvironment(new EnvironmentFilter(), new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin", ["HOME"] = "/home/user", ["SECRET_KEY"] = "s" }), new ChildProcessScope(), new ResourceScope(), console);

    public IBuiltinRegistry Registry(params IBuiltinLibrary[] libraries)
    {
        IBuiltinRegistry registry = new IBuiltinRegistry.Factory().Create();
        foreach (IBuiltinLibrary library in libraries)
        {
            library.Register(registry);
        }

        return registry;
    }

    public async Task<ScriptValue> Call(IBuiltinRegistry registry, IInstanceContext context, string owner, string name, CallArguments arguments)
    {
        BuiltinFunction function = registry.FindFunction(owner, name) ?? throw new InvalidOperationException($"{owner}.{name} is not registered");
        using IDisposable scope = Accessor.Enter(context);
        return await function.Invoke(null, arguments);
    }

    public Task<ScriptValue> Call(IBuiltinRegistry registry, IInstanceContext context, string owner, string name, params ScriptValue[] arguments)
        => Call(registry, context, owner, name, CallArguments.Of(arguments));

    public CallArguments Named(ScriptValue[] positional, params (string Name, ScriptValue Value)[] named)
        => new() { Positional = positional, Named = [.. named.Select(pair => new KeyValuePair<string, ScriptValue>(pair.Name, pair.Value))] };
}
