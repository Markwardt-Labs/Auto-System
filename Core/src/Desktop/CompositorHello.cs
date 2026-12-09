namespace Markwardt.AutoSystem;

/// <summary>The compositor's answer to the hello request.</summary>
/// <param name="WaylandDisplay">The Wayland display name or path clients connect to.</param>
/// <param name="XDisplay">The X11 display name of XWayland, if running.</param>
/// <param name="ThumbDirectory">The folder thumbnails are written to.</param>
/// <param name="Mode">The current mode.</param>
/// <param name="InputInjection">Whether input injection is enabled (always true now).</param>
public sealed record CompositorHello(string WaylandDisplay, string? XDisplay, string ThumbDirectory, DesktopMode Mode, bool InputInjection);
