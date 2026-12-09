namespace Markwardt.ControlScript;

/// <summary>
/// What an instance manager is built from.
/// </summary>
internal sealed record InstanceManagerOptions
{
    /// <summary>
    /// Gets the runtime name; it names the data store, the trust file and the storage of the runtime.
    /// </summary>
    public string RuntimeName { get; init; } = "default";

    /// <summary>
    /// Gets whether windows render only offscreen, nothing is approved without a person and the risky permissions are denied.
    /// </summary>
    public bool Headless { get; init; }

    /// <summary>
    /// Gets the permissions a headless runtime was started with <c>--allow</c> for.
    /// </summary>
    public IReadOnlySet<string> Allow { get; init; } = new HashSet<string>();

    /// <summary>
    /// Gets the folders of the runtime, or <see langword="null" /> for the XDG folders of the running user.
    /// </summary>
    public IRuntimeFolders? Folders { get; init; }

    /// <summary>
    /// Gets whether an instance reloads itself when a file of its import graph changes.
    /// </summary>
    public bool WatchFiles { get; init; } = true;

    /// <summary>
    /// Gets the host services, or <see langword="null" /> to build them from <see cref="Folders"/>.
    /// </summary>
    public IHostServices? Host { get; init; }

    /// <summary>
    /// Gets the router the <see cref="Host"/> was built with, which resolves the instance behind a host call. Needed only when <see cref="Host"/> is supplied: it must be built with <c>new HostServices(..., accessor: router)</c>.
    /// </summary>
    public IInstanceContextRouter? Router { get; init; }

    /// <summary>
    /// Gets the approval prompt, or <see langword="null" /> for the dialog of the runtime's window host.
    /// </summary>
    public IApprovalPrompt? Approval { get; init; }

    /// <summary>
    /// Gets the clock, or <see langword="null" /> for the system clock.
    /// </summary>
    public IClock? Clock { get; init; }

    /// <summary>
    /// Gets the provider of window hosts, or <see langword="null" /> for SDL windows and offscreen surfaces.
    /// </summary>
    public IWindowHostProvider? Hosts { get; init; }

    /// <summary>
    /// Gets the tray host, or <see langword="null" /> for none: trays then log a warning.
    /// </summary>
    public ITrayHost? Trays { get; init; }

    /// <summary>
    /// Gets the shared library folder that <c>lib:</c> imports resolve in, or <see langword="null" /> for the <c>lib</c> folder of the configuration.
    /// </summary>
    public string? LibraryDirectory { get; init; }

    /// <summary>
    /// Gets the extra libraries registered into every instance's registry, such as the desktop libraries of other modules.
    /// </summary>
    public IReadOnlyList<Action<IBuiltinRegistry>> ExtraLibraries { get; init; } = [];
}
