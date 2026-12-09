namespace Markwardt.AutoSystem;

/// <summary>The compositor switched between app, overview and control.</summary>
/// <param name="Mode">The new mode.</param>
/// <param name="ReturnId">The window Escape returns to from the overview, or 0.</param>
public sealed record ModeChangedEvent(DesktopMode Mode, int ReturnId) : CompositorEvent;
