namespace Markwardt.ControlScript;

/// <summary>
/// A drop shadow (`Shadow(x, y, blur, spread, color)`).
/// </summary>
internal sealed record SceneShadow
{
    /// <summary>
    /// Gets the horizontal offset.
    /// </summary>
    public double X { get; init; }

    /// <summary>
    /// Gets the vertical offset.
    /// </summary>
    public double Y { get; init; }

    /// <summary>
    /// Gets the blur radius.
    /// </summary>
    public double Blur { get; init; }

    /// <summary>
    /// Gets the spread that grows the shadow shape.
    /// </summary>
    public double Spread { get; init; }

    /// <summary>
    /// Gets the shadow color.
    /// </summary>
    public required SceneColor Color { get; init; }
}
