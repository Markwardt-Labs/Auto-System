namespace Markwardt.ControlScript;

/// <summary>
/// The desktop, D-Bus and accessibility services of one runtime and the libraries built on them.
/// </summary>
internal interface IDesktopServices
{
    /// <summary>
    /// Gets the bus transport shared by the <c>Dbus</c> library, the notifier and the desktop probes.
    /// </summary>
    IDbusTransport Transport { get; }

    /// <summary>
    /// Gets the lazily probed profile of the desktop session.
    /// </summary>
    IDesktopProvider Provider { get; }

    /// <summary>
    /// Gets the connection to the Auto System compositor, which exists only in an Auto System session.
    /// </summary>
    ICompositorLink Compositor { get; }

    /// <summary>
    /// Gets the notifier that shows notifications through the session bus.
    /// </summary>
    INotifier Notifier { get; }

    /// <summary>
    /// Gets the <c>Desktop</c> (except notifications and clipboard), <c>Dbus</c> and <c>Accessibility</c> libraries.
    /// </summary>
    IReadOnlyList<IBuiltinLibrary> Libraries { get; }
}

/// <inheritdoc />
internal sealed class DesktopServices : IDesktopServices
{
    /// <summary>
    /// Wires the services.
    /// </summary>
    /// <param name="accessor">Finds the calling instance.</param>
    /// <param name="runner">Starts processes.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="environment">The runtime's own environment variables.</param>
    /// <param name="transport">The bus transport, or <see langword="null" /> for one over Unix sockets.</param>
    /// <param name="prober">The session prober, or <see langword="null" /> for one that probes the real session.</param>
    /// <param name="accessibility">The accessibility backend, or <see langword="null" /> for AT-SPI.</param>
    /// <param name="notifier">The notifier, or <see langword="null" /> for one over the session bus.</param>
    public DesktopServices(IInstanceContextAccessor accessor, IProcessRunner runner, IClock clock, IReadOnlyDictionary<string, string> environment, IDbusTransport? transport = null, IDesktopProber? prober = null, IAccessibilityBackend? accessibility = null, INotifier? notifier = null)
    {
        IDbusCodec codec = new DbusCodec();
        Transport = transport ?? new DbusTransport(new SocketDbusConnector(new DbusBusLocator(name => environment.GetValueOrDefault(name)), codec));
        Compositor = new CompositorLink(environment);
        IDesktopTools tools = new DesktopTools(runner, environment);
        IDesktopSessionDetector detector = new DesktopSessionDetector();
        IDesktopProcesses processes = new DesktopProcesses();
        IAccessibilityBackend accessible = accessibility ?? new AtSpiBackend(Transport, new AtSpiRoles(), processes.OwnProcessId);
        Provider = new DesktopProvider(prober ?? new DesktopProber(detector, environment, tools, Transport, new X11OutputParser(), new DesktopKeys(), accessible, Compositor, new CompositorKeys()));
        Notifier = notifier ?? new DbusNotifier(Transport, Provider);
        IDbusIntrospector introspector = new DbusIntrospector(Transport, clock);
        string home = environment.GetValueOrDefault("HOME") ?? "/";
        string dataHome = environment.GetValueOrDefault("XDG_DATA_HOME") is { Length: > 0 } configured ? configured : Path.Combine(home, ".local", "share");
        string dataDirectories = environment.GetValueOrDefault("XDG_DATA_DIRS") is { Length: > 0 } dirs ? dirs : "/usr/local/share:/usr/share";
        IDesktopEntrySource source = new DesktopEntryFiles([dataHome, .. dataDirectories.Split(':', StringSplitOptions.RemoveEmptyEntries)]);
        IDesktopApplications applications = new DesktopApplications(source, new DesktopEntryParser(), new ExecLine(), runner, Transport, clock, environment);
        IDoNotDisturbControl doNotDisturb = new DoNotDisturbControl(tools, Transport, detector.Detect(name => environment.GetValueOrDefault(name)).Environment);
        Libraries =
        [
            new DesktopLibrary(accessor, Provider, applications, processes, doNotDisturb),
            new DbusLibrary(accessor, Transport, introspector, new DbusConverter(), new DbusPolicy(Transport)),
            new AccessibilityLibrary(accessor, Provider, accessible),
            new CompositorLibrary(accessor, Compositor, new JsonFormat(), new CompositorThumbnails(environment)),
        ];
    }

    /// <inheritdoc />
    public IDbusTransport Transport { get; }

    /// <inheritdoc />
    public IDesktopProvider Provider { get; }

    /// <inheritdoc />
    public ICompositorLink Compositor { get; }

    /// <inheritdoc />
    public INotifier Notifier { get; }

    /// <inheritdoc />
    public IReadOnlyList<IBuiltinLibrary> Libraries { get; }
}
