namespace Markwardt.ControlScript;

/// <summary>
/// Options for rendering a scene to a bitmap.
/// </summary>
internal sealed record OffscreenOptions
{
    /// <summary>
    /// Gets the device pixel ratio, which multiplies the pixel size but not the layout.
    /// </summary>
    public double Scale { get; init; } = 1;

    /// <summary>
    /// Gets the theme, or null for the dark theme.
    /// </summary>
    public SceneTheme? Theme { get; init; }

    /// <summary>
    /// Gets the animation clock in milliseconds.
    /// </summary>
    public double TimeMilliseconds { get; init; }

    /// <summary>
    /// Gets the top-level styles of the instance, or null.
    /// </summary>
    public SceneStyleSheet? Styles { get; init; }

    /// <summary>
    /// Gets whether the root window is drawn the way a desktop shows it. True simulates a compositor: an undecorated transparent window gets rounded corners, its shadow and its opacity, in a bitmap larger than the window by the shadow extent, while any other window is square and opaque. False simulates no compositor: every window is square and opaque, and nothing fails. Null draws the root exactly as styled.
    /// </summary>
    public bool? WindowEffects { get; init; }
}
