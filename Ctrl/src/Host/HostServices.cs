namespace Markwardt.ControlScript;

/// <summary>
/// The wired host layer of one runtime: the shared store, change feed and log, the per-instance context factory and the libraries to register.
/// </summary>
internal interface IHostServices
{
    /// <summary>
    /// Gets the accessor of the instance running the current call; the runtime enters each instance's context through it.
    /// </summary>
    IInstanceContextAccessor Accessor { get; }

    /// <summary>
    /// Gets the runtime's folders.
    /// </summary>
    IRuntimeFolders Folders { get; }

    /// <summary>
    /// Gets the data store change feed shared by all instances.
    /// </summary>
    IStoreChangeFeed Feed { get; }

    /// <summary>
    /// Gets the data store engine of the runtime.
    /// </summary>
    IDataStore Store { get; }

    /// <summary>
    /// Gets the script-level store access.
    /// </summary>
    IStoreAccess StoreAccess { get; }

    /// <summary>
    /// Gets the factory of the state stores behind <c>persisted</c> and <c>shared</c> states.
    /// </summary>
    IPersistentStateStore.IFactory StateStores { get; }

    /// <summary>
    /// Gets the application name claims.
    /// </summary>
    IApplicationClaims Claims { get; }

    /// <summary>
    /// Gets the instance log.
    /// </summary>
    ILogSink Log { get; }

    /// <summary>
    /// Gets where <c>Print</c> writes.
    /// </summary>
    IOutput Output { get; }

    /// <summary>
    /// Gets the per-instance path context for the core <c>Path</c> library.
    /// </summary>
    IPathContext PathContext { get; }

    /// <summary>
    /// Gets the protected location rules.
    /// </summary>
    IProtectedLocations ProtectedLocations { get; }

    /// <summary>
    /// Gets the process runner.
    /// </summary>
    IProcessRunner Runner { get; }

    /// <summary>
    /// Gets the desktop, D-Bus and accessibility services.
    /// </summary>
    IDesktopServices Desktop { get; }

    /// <summary>
    /// Gets every host library.
    /// </summary>
    IBuiltinLibrary Libraries { get; }

    /// <summary>
    /// Creates the context of an instance.
    /// </summary>
    /// <param name="name">The instance identifier.</param>
    /// <param name="workingDirectory">The directory relative paths resolve against.</param>
    /// <param name="grant">What the instance may do.</param>
    /// <param name="console">The attached terminal, or <see langword="null" />.</param>
    /// <returns>The context, which the runtime enters around everything the instance evaluates and disposes with <see cref="IInstanceContext.Resources"/> and <see cref="IInstanceContext.Children"/> when the instance stops.</returns>
    IInstanceContext CreateContext(string name, string workingDirectory, PermissionGrant grant, IConsole? console = null);
}

/// <summary>
/// The default wiring.
/// </summary>
internal sealed class HostServices : IHostServices
{
    /// <summary>
    /// Wires the host layer.
    /// </summary>
    /// <param name="folders">The runtime's folders.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="runtimeName">The runtime name, which names the data store file.</param>
    /// <param name="session">Session and power control, or <see langword="null" /> for <c>loginctl</c> and <c>systemctl</c>.</param>
    /// <param name="opener">The default application opener, or <see langword="null" /> for <c>xdg-open</c>.</param>
    /// <param name="systemRoot">The folder that stands for <c>/</c> when reading <c>/proc</c> and <c>/sys</c>.</param>
    /// <param name="accessor">Finds the instance running the current call, or <see langword="null" /> for an <see cref="InstanceContextAccessor"/>; a runtime that hosts several instances supplies one that also resolves the instance from the scheduler of the calling slice.</param>
    /// <param name="desktop">The desktop, D-Bus and accessibility services, or <see langword="null" /> for the real session.</param>
    public HostServices(IRuntimeFolders folders, IClock clock, string runtimeName = "default", ISessionControl? session = null, IDesktopOpener? opener = null, string systemRoot = "/", IInstanceContextAccessor? accessor = null, IDesktopServices? desktop = null)
    {
        Folders = folders;
        IJsonFormat json = new JsonFormat();
        IPathContext resolver = new SystemPathContext();
        Accessor = accessor ?? new InstanceContextAccessor();
        PathContext = new InstancePathContext(Accessor, folders);
        ProtectedLocations = new ProtectedLocations(folders);
        ISignalSender signals = new SignalSender();
        Runner = new ProcessRunner(signals);
        IStorePaths storePaths = new StorePaths(folders, runtimeName);
        IStoreKeys keys = new StoreKeys();
        Feed = new StoreChangeFeed();
        Store = new SqliteDataStore(storePaths, Feed);
        StoreAccess = new StoreAccess(Store, Feed, json, keys);
        StateStores = new IPersistentStateStore.Factory(StoreAccess, Feed, keys, clock);
        Claims = new ApplicationClaims(StoreAccess, keys);
        Log = new FileLogSink(folders, json);
        Output = new LogSinkOutput(Accessor, Log, clock);
        IFileOperations files = new FileOperations(new FileTrash(folders, clock), new GlobMatcher());
        Dictionary<string, string> processEnvironment = Environment.GetEnvironmentVariables().Cast<DictionaryEntry>().ToDictionary(entry => (string)entry.Key, entry => (string?)entry.Value ?? string.Empty, StringComparer.Ordinal);
        Desktop = desktop ?? new DesktopServices(Accessor, Runner, clock, processEnvironment);
        resolverContext = resolver;
        environmentFilter = new EnvironmentFilter();
        Libraries = new HostLibraries(
        [
            new FileSystemLibrary(Accessor, files),
            new FileDataLibrary(Accessor, files, json, new YamlFormat(), new TomlFormat(), new CsvFormat(), new XmlFormat()),
            new ProcessLibrary(Accessor, Runner),
            new HttpLibrary(Accessor, new HttpFetcher(new AddressPolicy()), json),
            new DatabaseLibrary(Accessor, new DatabaseFactory()),
            new DataStoreLibrary(Accessor, StoreAccess, keys),
            new StorageLibrary(Accessor, StoreAccess, keys, storePaths),
            new SystemLibrary(Accessor, new ProcSystemProbe(systemRoot, clock), session ?? new LoginctlSessionControl(Runner, folders), opener ?? new XdgDesktopOpener(Runner, folders), signals, folders, clock),
            new EnvironmentLibrary(Accessor),
            new ConsoleLibrary(Accessor),
            new LogLibrary(Accessor, Log, clock),
            new StreamLibrary(),
            new TerminalLibrary(Accessor, Runner, processEnvironment, new ITerminalSession.Factory(), new TerminalSnapshotConverter()),
            new AutoSystemLibraries(Accessor, new Lazy<IAutoSystemServices>(() => new AutoSystemServices())),
            .. Desktop.Libraries,
        ]);
    }

    private readonly IPathContext resolverContext;
    private readonly IEnvironmentFilter environmentFilter;

    /// <inheritdoc />
    public IInstanceContextAccessor Accessor { get; }

    /// <inheritdoc />
    public IRuntimeFolders Folders { get; }

    /// <inheritdoc />
    public IStoreChangeFeed Feed { get; }

    /// <inheritdoc />
    public IDataStore Store { get; }

    /// <inheritdoc />
    public IStoreAccess StoreAccess { get; }

    /// <inheritdoc />
    public IPersistentStateStore.IFactory StateStores { get; }

    /// <inheritdoc />
    public IApplicationClaims Claims { get; }

    /// <inheritdoc />
    public ILogSink Log { get; }

    /// <inheritdoc />
    public IOutput Output { get; }

    /// <inheritdoc />
    public IPathContext PathContext { get; }

    /// <inheritdoc />
    public IProtectedLocations ProtectedLocations { get; }

    /// <inheritdoc />
    public IProcessRunner Runner { get; }

    /// <inheritdoc />
    public IDesktopServices Desktop { get; }

    /// <inheritdoc />
    public IBuiltinLibrary Libraries { get; }

    /// <inheritdoc />
    public IInstanceContext CreateContext(string name, string workingDirectory, PermissionGrant grant, IConsole? console = null)
    {
        Dictionary<string, string> runtime = Environment.GetEnvironmentVariables().Cast<DictionaryEntry>().ToDictionary(entry => (string)entry.Key, entry => (string?)entry.Value ?? string.Empty, StringComparer.Ordinal);
        return new InstanceContext(name, workingDirectory, new PermissionGate(grant, ProtectedLocations, resolverContext), new InstanceEnvironment(environmentFilter, runtime), new ChildProcessScope(), new ResourceScope(), console);
    }
}
