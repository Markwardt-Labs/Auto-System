namespace Markwardt.ControlScript;

/// <summary>
/// The services the commands share, created on first use so that a command that needs none of them (such as <c>--version</c>) starts fast.
/// </summary>
internal interface ICliServices : IAsyncDisposable
{
    /// <summary>
    /// Gets the process environment.
    /// </summary>
    ICommandEnvironment Environment { get; }

    /// <summary>
    /// Gets the locations of the runtime's files.
    /// </summary>
    IRuntimeLocations Locations { get; }

    /// <summary>
    /// Gets the connector to the runtime socket.
    /// </summary>
    IRuntimeConnector Connector { get; }

    /// <summary>
    /// Gets the JSON printer.
    /// </summary>
    IJsonPrinter Json { get; }

    /// <summary>
    /// Gets the opener of runtime connections.
    /// </summary>
    IRuntimeAccess Runtime { get; }

    /// <summary>
    /// Gets the language tooling.
    /// </summary>
    IToolingServices Tooling { get; }

    /// <summary>
    /// Gets the formatter, which needs no registry of built-ins, so formatting does not pay for creating one.
    /// </summary>
    IFormatter Formatter { get; }

    /// <summary>
    /// Gets the file checker.
    /// </summary>
    IScriptChecker Checker { get; }

    /// <summary>
    /// Gets the documentation generator.
    /// </summary>
    IDocsGenerator Docs { get; }

    /// <summary>
    /// Gets the reader of the guide text.
    /// </summary>
    IGuideText Guide { get; }

    /// <summary>
    /// Gets the text file reader.
    /// </summary>
    ITextFiles Files { get; }

    /// <summary>
    /// Gets the builder of in-process runtimes.
    /// </summary>
    IRuntimeHostFactory Hosts { get; }

    /// <summary>
    /// Gets the admin of the machine data store of a runtime, opened directly on its file.
    /// </summary>
    /// <param name="runtime">The runtime name.</param>
    /// <returns>The admin.</returns>
    IStoreAdmin LocalStore(string runtime);
}

/// <inheritdoc />
internal sealed class CliServices(ICommandEnvironment environment, CliServiceOverrides? overrides = null) : ICliServices
{
    private readonly Lazy<IRuntimeFolders> folders = new(() => overrides?.Folders ?? new SystemRuntimeFolders(environment.Variable));
    private readonly Lazy<IRuntimeLocations> locations = new(() => overrides?.Locations ?? new RuntimeLocations(overrides?.Folders ?? new SystemRuntimeFolders(environment.Variable), new PeerCredentials(), environment.Variable));
    private readonly Lazy<IRuntimeConnector> connector = new(() => overrides?.Connector ?? new RuntimeConnector(overrides?.Locations ?? new RuntimeLocations(overrides?.Folders ?? new SystemRuntimeFolders(environment.Variable), new PeerCredentials(), environment.Variable), new IIpcClient.Factory(), new DaemonLauncher(environment, new ProcessStarter()), new IpcLimits()));
    private readonly Lazy<(IHostServices Host, IBuiltinRegistry Registry)> composed = new(() =>
    {
        IHostServices host = new HostServices(overrides?.Folders ?? new SystemRuntimeFolders(environment.Variable), new SystemClock());
        return (host, new RegistryComposer().Analysis(host));
    });
    private readonly Dictionary<string, IHostServices> stores = [];
    private IRuntimeAccess? runtimeAccess;
    private IToolingServices? toolingServices;
    private IFormatter? formatter;
    private IScriptChecker? scriptChecker;
    private IDocsGenerator? docsGenerator;

    /// <inheritdoc />
    public ICommandEnvironment Environment { get; } = environment;

    /// <inheritdoc />
    public IRuntimeLocations Locations => locations.Value;

    /// <inheritdoc />
    public IRuntimeConnector Connector => connector.Value;

    /// <inheritdoc />
    public IJsonPrinter Json { get; } = new JsonPrinter();

    /// <inheritdoc />
    public IRuntimeAccess Runtime => runtimeAccess ??= new RuntimeAccess(this);

    /// <inheritdoc />
    public IToolingServices Tooling => toolingServices ??= overrides?.Tooling ?? new IToolingServices.Factory().Create(composed.Value.Registry, new FileModuleSource(), new ScriptCatalog());

    /// <inheritdoc />
    public IFormatter Formatter => formatter ??= overrides?.Tooling?.Formatter ?? new Formatter(new SourceReader(new ISourceParser.Factory().Create(), new Lexer(new LayoutPass()), new SyntaxWalker()), new SyntaxComparer(), new DocBuilder(), new DocPrinter());

    /// <inheritdoc />
    public IScriptChecker Checker => scriptChecker ??= new ScriptChecker(Tooling, Locations);

    /// <inheritdoc />
    public IDocsGenerator Docs => docsGenerator ??= overrides?.Docs ?? new DocsGenerator(new RegistryComposer().Documentation(composed.Value.Host), new WidgetCatalog());

    /// <inheritdoc />
    public IGuideText Guide { get; } = overrides?.Guide ?? new GuideText();

    /// <inheritdoc />
    public ITextFiles Files { get; } = new TextFiles();

    /// <inheritdoc />
    public IRuntimeHostFactory Hosts { get; } = overrides?.Hosts ?? new RuntimeHostFactory();

    /// <inheritdoc />
    public IStoreAdmin LocalStore(string runtime)
    {
        if (overrides?.Store is { } replaced)
        {
            return replaced;
        }

        if (!stores.TryGetValue(runtime, out IHostServices? host))
        {
            host = new HostServices(folders.Value, new SystemClock(), runtime);
            stores[runtime] = host;
        }

        return new StoreAdmin(host.Store, host.StoreAccess, new StoreKeys());
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        foreach (IHostServices host in stores.Values)
        {
            await host.Store.DisposeAsync();
        }

        if (composed.IsValueCreated)
        {
            await composed.Value.Host.Store.DisposeAsync();
        }
    }
}
