namespace Markwardt.AutoSystem;

/// <summary>What the compositor currently shows: the focused application, the overview, or the control screen.</summary>
public enum DesktopMode
{
    /// <summary>An application window has the screen.</summary>
    App,

    /// <summary>The overview of all windows is shown on every monitor.</summary>
    Overview,

    /// <summary>The control screen is shown on the primary monitor.</summary>
    Control,

    /// <summary>Every window is minimized so that only the wallpapers show.</summary>
    Desktop,
}
