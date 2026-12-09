namespace Markwardt.ControlScript;

/// <summary>
/// A linear gradient (`LinearGradient(angle, ...stops)`).
/// </summary>
internal sealed record SceneGradient
{
    /// <summary>
    /// Gets the angle in degrees; 0 runs from bottom to top and 90 from left to right.
    /// </summary>
    public required double Angle { get; init; }

    /// <summary>
    /// Gets the color stops ordered by position.
    /// </summary>
    public required IReadOnlyList<SceneGradientStop> Stops { get; init; }
}
