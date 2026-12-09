namespace Markwardt.ControlScript;

/// <summary>
/// Per-corner radii in logical pixels.
/// </summary>
/// <param name="TopLeft">The top left radius.</param>
/// <param name="TopRight">The top right radius.</param>
/// <param name="BottomRight">The bottom right radius.</param>
/// <param name="BottomLeft">The bottom left radius.</param>
internal readonly record struct SceneCornerRadii(double TopLeft, double TopRight, double BottomRight, double BottomLeft)
{
    /// <summary>
    /// Creates radii with the same value on every corner.
    /// </summary>
    /// <param name="radius">The radius.</param>
    /// <returns>The radii.</returns>
    public static SceneCornerRadii Uniform(double radius)
        => new(radius, radius, radius, radius);

    /// <summary>
    /// Gets a value indicating whether every corner is square.
    /// </summary>
    public bool IsSquare => TopLeft <= 0 && TopRight <= 0 && BottomRight <= 0 && BottomLeft <= 0;
}
