namespace Markwardt.AutoSystem;

/// <summary>The protocol a window speaks.</summary>
public enum WindowKind
{
    /// <summary>A native Wayland window.</summary>
    Wayland,

    /// <summary>A window of an X11 client running under XWayland.</summary>
    X11,
}
