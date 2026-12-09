namespace Markwardt.AutoSystem;

/// <summary>How applications are started.</summary>
public sealed record AppLaunchOptions
{
    /// <summary>Gets the unprivileged user applications run as, or null to run them as the shell's own user.</summary>
    public string? AppsUser { get; init; }

    /// <summary>Gets the Wayland display (a name or an absolute socket path) applications connect to.</summary>
    public string? WaylandDisplay { get; init; }

    /// <summary>Gets the X11 display of XWayland.</summary>
    public string? XDisplay { get; init; }

    /// <summary>Gets the runtime directory given to applications; when null the user's default is kept.</summary>
    public string? RuntimeDirectory { get; init; }
}
