namespace Markwardt.ControlScript;

/// <summary>
/// Per-side distances (padding, margin, border) in logical pixels.
/// </summary>
/// <param name="Top">The top distance.</param>
/// <param name="Right">The right distance.</param>
/// <param name="Bottom">The bottom distance.</param>
/// <param name="Left">The left distance.</param>
internal readonly record struct SceneInsets(double Top, double Right, double Bottom, double Left)
{
    /// <summary>
    /// Adds two insets side by side.
    /// </summary>
    /// <param name="a">The first insets.</param>
    /// <param name="b">The second insets.</param>
    /// <returns>The sum.</returns>
    public static SceneInsets operator +(SceneInsets a, SceneInsets b)
        => new(a.Top + b.Top, a.Right + b.Right, a.Bottom + b.Bottom, a.Left + b.Left);

    /// <summary>
    /// Gets the sum of the left and right distances.
    /// </summary>
    public double Horizontal => Left + Right;

    /// <summary>
    /// Gets the sum of the top and bottom distances.
    /// </summary>
    public double Vertical => Top + Bottom;
}
