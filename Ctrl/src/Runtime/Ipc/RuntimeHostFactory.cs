namespace Markwardt.ControlScript;

/// <summary>
/// Composes runtimes.
/// </summary>
internal interface IRuntimeHostFactory
{
    /// <summary>
    /// Composes a runtime without starting to listen or run anything.
    /// </summary>
    /// <param name="options">What to compose for.</param>
    /// <returns>The runtime.</returns>
    IRuntimeHost Create(RuntimeHostOptions options);
}

/// <inheritdoc />
internal sealed class RuntimeHostFactory(Func<InstanceManagerOptions, IInstanceManager>? createManager = null) : IRuntimeHostFactory
{
    private readonly Func<InstanceManagerOptions, IInstanceManager> create = createManager ?? (options => new IInstanceManager.Factory().Create(options));

    /// <inheritdoc />
    public IRuntimeHost Create(RuntimeHostOptions options)
    {
        IRuntimeFolders folders = options.Folders ?? new SystemRuntimeFolders();
        IInstanceContextRouter router = new InstanceContextRouter();
        IHostServices host = new HostServices(folders, new SystemClock(), options.RuntimeName, accessor: router);
        IBuiltinRegistry registry = new RegistryComposer().Analysis(host);
        IToolingServices tooling = new IToolingServices.Factory().Create(registry, new FileModuleSource(), new ScriptCatalog());
        IInstanceManager manager = create(new InstanceManagerOptions
        {
            RuntimeName = options.RuntimeName,
            Headless = options.Headless,
            Allow = new HashSet<string>(options.Allow, StringComparer.Ordinal),
            Folders = folders,
            Host = host,
            Router = router,
            LibraryDirectory = Path.Combine(folders.ConfigurationHome, "ctrl", "lib"),
        });
        IJsonFormat json = new JsonFormat();
        IIpcEncoder encoder = new IpcEncoder(tooling.Diagnostics, json);
        IRuntimeLocations locations = new RuntimeLocations(folders, new PeerCredentials());
        IInstanceGateway gateway = new InstanceManagerGateway(manager, encoder, json, folders, locations);
        IStoreAdmin store = new StoreAdmin(host.Store, host.StoreAccess, new StoreKeys());
        return new RuntimeHost(manager, host, registry, tooling, gateway, store, encoder);
    }
}
