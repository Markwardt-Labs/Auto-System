namespace Markwardt.ControlScript;

/// <summary>
/// A rectangle in logical pixels.
/// </summary>
/// <param name="X">The left edge.</param>
/// <param name="Y">The top edge.</param>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
internal readonly record struct SceneRect(double X, double Y, double Width, double Height)
{
    /// <summary>
    /// Gets the right edge.
    /// </summary>
    public double Right => X + Width;

    /// <summary>
    /// Gets the bottom edge.
    /// </summary>
    public double Bottom => Y + Height;

    /// <summary>
    /// Gets a value indicating whether the rectangle has no area.
    /// </summary>
    public bool IsEmpty => Width <= 0 || Height <= 0;

    /// <summary>
    /// Gets the size of the rectangle.
    /// </summary>
    public SceneSize Size => new(Width, Height);

    /// <summary>
    /// Determines whether the point lies inside the rectangle (right and bottom edges are exclusive).
    /// </summary>
    /// <param name="x">The horizontal coordinate.</param>
    /// <param name="y">The vertical coordinate.</param>
    /// <returns>True when the point is inside.</returns>
    public bool Contains(double x, double y)
        => x >= X && y >= Y && x < Right && y < Bottom;

    /// <summary>
    /// Moves the rectangle.
    /// </summary>
    /// <param name="dx">The horizontal offset.</param>
    /// <param name="dy">The vertical offset.</param>
    /// <returns>The moved rectangle.</returns>
    public SceneRect Offset(double dx, double dy)
        => new(X + dx, Y + dy, Width, Height);

    /// <summary>
    /// Shrinks the rectangle by the insets (a negative inset grows it).
    /// </summary>
    /// <param name="insets">The insets to remove from each side.</param>
    /// <returns>The deflated rectangle, never with a negative size.</returns>
    public SceneRect Deflate(SceneInsets insets)
        => new(X + insets.Left, Y + insets.Top, Math.Max(0, Width - insets.Horizontal), Math.Max(0, Height - insets.Vertical));

    /// <summary>
    /// Computes the intersection with another rectangle.
    /// </summary>
    /// <param name="other">The other rectangle.</param>
    /// <returns>The overlapping rectangle, or an empty one.</returns>
    public SceneRect Intersect(SceneRect other)
    {
        double left = Math.Max(X, other.X);
        double top = Math.Max(Y, other.Y);
        double right = Math.Min(Right, other.Right);
        double bottom = Math.Min(Bottom, other.Bottom);
        return right <= left || bottom <= top ? new SceneRect(left, top, 0, 0) : new SceneRect(left, top, right - left, bottom - top);
    }
}
