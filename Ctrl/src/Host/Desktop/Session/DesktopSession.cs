namespace Markwardt.ControlScript;

/// <summary>
/// What the environment says about the desktop session the runtime runs in.
/// </summary>
internal sealed record DesktopSession
{
    /// <summary>
    /// Gets the <c>SessionKind</c> member name: <c>AutoSystem</c>, <c>X11</c>, <c>Wayland</c> or <c>Headless</c>.
    /// </summary>
    public required string Kind { get; init; }

    /// <summary>
    /// Gets the <c>DesktopEnvironment</c> member name.
    /// </summary>
    public string Environment { get; init; } = "Other";
}
