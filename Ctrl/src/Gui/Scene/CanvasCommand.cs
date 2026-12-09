namespace Markwardt.ControlScript;

/// <summary>
/// One recorded draw operation of a canvas. Only the fields that suit the <see cref="Kind" /> are used.
/// </summary>
internal sealed record CanvasCommand
{
    /// <summary>
    /// Gets the operation.
    /// </summary>
    public required CanvasCommandKind Kind { get; init; }

    /// <summary>
    /// Gets the left edge, center x, line start x, text x, or translation x.
    /// </summary>
    public double X { get; init; }

    /// <summary>
    /// Gets the top edge, center y, line start y, text y, or translation y.
    /// </summary>
    public double Y { get; init; }

    /// <summary>
    /// Gets the width, or the line end x for a line, or the horizontal scale.
    /// </summary>
    public double Width { get; init; }

    /// <summary>
    /// Gets the height, or the line end y for a line, or the vertical scale.
    /// </summary>
    public double Height { get; init; }

    /// <summary>
    /// Gets the radius of a rounded rectangle or circle.
    /// </summary>
    public double Radius { get; init; }

    /// <summary>
    /// Gets the line width of strokes.
    /// </summary>
    public double LineWidth { get; init; } = 1;

    /// <summary>
    /// Gets the font size of text.
    /// </summary>
    public double FontSize { get; init; } = 14;

    /// <summary>
    /// Gets the paint color.
    /// </summary>
    public SceneColor Color { get; init; } = SceneColor.Black;

    /// <summary>
    /// Gets the points of a polyline or polygon.
    /// </summary>
    public IReadOnlyList<ScenePoint> Points { get; init; } = [];

    /// <summary>
    /// Gets the font families of text tried in order, or <see langword="null" /> for the default family.
    /// </summary>
    public IReadOnlyList<string>? Families { get; init; }

    /// <summary>
    /// Gets a value indicating whether text is bold.
    /// </summary>
    public bool Bold { get; init; }

    /// <summary>
    /// Gets a value indicating whether text is italic.
    /// </summary>
    public bool Italic { get; init; }

    /// <summary>
    /// Gets the text to draw.
    /// </summary>
    public string? Text { get; init; }

    /// <summary>
    /// Gets the image path.
    /// </summary>
    public string? Path { get; init; }

    /// <summary>
    /// Gets a value indicating whether an image command has an explicit size.
    /// </summary>
    public bool HasSize { get; init; }
}
