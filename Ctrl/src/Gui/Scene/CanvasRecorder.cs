namespace Markwardt.ControlScript;

/// <summary>
/// Records the canvas drawing methods of the library (<c>FillRectangle</c>, <c>DrawLine</c>, ...) as a list of commands.
/// </summary>
internal interface ICanvasRecorder
{
    /// <summary>
    /// Gets the width of the canvas being drawn.
    /// </summary>
    double Width { get; }

    /// <summary>
    /// Gets the height of the canvas being drawn.
    /// </summary>
    double Height { get; }

    /// <summary>
    /// Gets the recorded commands.
    /// </summary>
    IReadOnlyList<CanvasCommand> Commands { get; }

    /// <summary>
    /// Fills a rectangle.
    /// </summary>
    /// <param name="x">The left edge.</param>
    /// <param name="y">The top edge.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="color">The color.</param>
    void FillRectangle(double x, double y, double width, double height, SceneColor color);

    /// <summary>
    /// Strokes a rectangle.
    /// </summary>
    /// <param name="x">The left edge.</param>
    /// <param name="y">The top edge.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="color">The color.</param>
    /// <param name="lineWidth">The line width.</param>
    void StrokeRectangle(double x, double y, double width, double height, SceneColor color, double lineWidth = 1);

    /// <summary>
    /// Fills a rounded rectangle.
    /// </summary>
    /// <param name="x">The left edge.</param>
    /// <param name="y">The top edge.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="radius">The corner radius.</param>
    /// <param name="color">The color.</param>
    void FillRoundedRectangle(double x, double y, double width, double height, double radius, SceneColor color);

    /// <summary>
    /// Fills a circle.
    /// </summary>
    /// <param name="centerX">The center x.</param>
    /// <param name="centerY">The center y.</param>
    /// <param name="radius">The radius.</param>
    /// <param name="color">The color.</param>
    void FillCircle(double centerX, double centerY, double radius, SceneColor color);

    /// <summary>
    /// Strokes a circle.
    /// </summary>
    /// <param name="centerX">The center x.</param>
    /// <param name="centerY">The center y.</param>
    /// <param name="radius">The radius.</param>
    /// <param name="color">The color.</param>
    /// <param name="lineWidth">The line width.</param>
    void StrokeCircle(double centerX, double centerY, double radius, SceneColor color, double lineWidth = 1);

    /// <summary>
    /// Draws a line segment.
    /// </summary>
    /// <param name="fromX">The start x.</param>
    /// <param name="fromY">The start y.</param>
    /// <param name="toX">The end x.</param>
    /// <param name="toY">The end y.</param>
    /// <param name="color">The color.</param>
    /// <param name="lineWidth">The line width.</param>
    void DrawLine(double fromX, double fromY, double toX, double toY, SceneColor color, double lineWidth = 1);

    /// <summary>
    /// Draws connected line segments.
    /// </summary>
    /// <param name="points">The points.</param>
    /// <param name="color">The color.</param>
    /// <param name="lineWidth">The line width.</param>
    void DrawPolyline(IEnumerable<ScenePoint> points, SceneColor color, double lineWidth = 1);

    /// <summary>
    /// Fills a polygon.
    /// </summary>
    /// <param name="points">The points.</param>
    /// <param name="color">The color.</param>
    void FillPolygon(IEnumerable<ScenePoint> points, SceneColor color);

    /// <summary>
    /// Draws text with its top left at the point.
    /// </summary>
    /// <param name="x">The left edge.</param>
    /// <param name="y">The top edge.</param>
    /// <param name="text">The text.</param>
    /// <param name="color">The color.</param>
    /// <param name="fontSize">The font size.</param>
    /// <param name="families">The font families tried in order, or null for the default.</param>
    /// <param name="bold">Whether the text is bold.</param>
    /// <param name="italic">Whether the text is italic.</param>
    void DrawText(double x, double y, string text, SceneColor color, double fontSize = 14, IReadOnlyList<string>? families = null, bool bold = false, bool italic = false);

    /// <summary>
    /// Draws an image.
    /// </summary>
    /// <param name="path">The image path.</param>
    /// <param name="x">The left edge.</param>
    /// <param name="y">The top edge.</param>
    /// <param name="width">The width, or null for the natural size.</param>
    /// <param name="height">The height, or null for the natural size.</param>
    void DrawImage(string path, double x, double y, double? width = null, double? height = null);

    /// <summary>
    /// Restricts drawing to a rectangle until the matching restore.
    /// </summary>
    /// <param name="x">The left edge.</param>
    /// <param name="y">The top edge.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    void Clip(double x, double y, double width, double height);

    /// <summary>
    /// Saves the transform and clip.
    /// </summary>
    void Save();

    /// <summary>
    /// Restores the last saved transform and clip.
    /// </summary>
    void Restore();

    /// <summary>
    /// Translates the origin.
    /// </summary>
    /// <param name="x">The horizontal offset.</param>
    /// <param name="y">The vertical offset.</param>
    void Translate(double x, double y);

    /// <summary>
    /// Scales the drawing.
    /// </summary>
    /// <param name="scaleX">The horizontal factor.</param>
    /// <param name="scaleY">The vertical factor, or null to use the horizontal one.</param>
    void Scale(double scaleX, double? scaleY = null);
}

/// <inheritdoc />
internal sealed class CanvasRecorder(double width, double height) : ICanvasRecorder
{
    private readonly List<CanvasCommand> commands = [];

    /// <inheritdoc />
    public double Width { get; } = width;

    /// <inheritdoc />
    public double Height { get; } = height;

    /// <inheritdoc />
    public IReadOnlyList<CanvasCommand> Commands => commands;

    /// <inheritdoc />
    public void FillRectangle(double x, double y, double width, double height, SceneColor color)
        => commands.Add(new CanvasCommand { Kind = CanvasCommandKind.FillRectangle, X = x, Y = y, Width = width, Height = height, Color = color });

    /// <inheritdoc />
    public void StrokeRectangle(double x, double y, double width, double height, SceneColor color, double lineWidth = 1)
        => commands.Add(new CanvasCommand { Kind = CanvasCommandKind.StrokeRectangle, X = x, Y = y, Width = width, Height = height, Color = color, LineWidth = lineWidth });

    /// <inheritdoc />
    public void FillRoundedRectangle(double x, double y, double width, double height, double radius, SceneColor color)
        => commands.Add(new CanvasCommand { Kind = CanvasCommandKind.FillRoundedRectangle, X = x, Y = y, Width = width, Height = height, Radius = radius, Color = color });

    /// <inheritdoc />
    public void FillCircle(double centerX, double centerY, double radius, SceneColor color)
        => commands.Add(new CanvasCommand { Kind = CanvasCommandKind.FillCircle, X = centerX, Y = centerY, Radius = radius, Color = color });

    /// <inheritdoc />
    public void StrokeCircle(double centerX, double centerY, double radius, SceneColor color, double lineWidth = 1)
        => commands.Add(new CanvasCommand { Kind = CanvasCommandKind.StrokeCircle, X = centerX, Y = centerY, Radius = radius, Color = color, LineWidth = lineWidth });

    /// <inheritdoc />
    public void DrawLine(double fromX, double fromY, double toX, double toY, SceneColor color, double lineWidth = 1)
        => commands.Add(new CanvasCommand { Kind = CanvasCommandKind.DrawLine, X = fromX, Y = fromY, Width = toX, Height = toY, Color = color, LineWidth = lineWidth });

    /// <inheritdoc />
    public void DrawPolyline(IEnumerable<ScenePoint> points, SceneColor color, double lineWidth = 1)
        => commands.Add(new CanvasCommand { Kind = CanvasCommandKind.DrawPolyline, Points = [.. points], Color = color, LineWidth = lineWidth });

    /// <inheritdoc />
    public void FillPolygon(IEnumerable<ScenePoint> points, SceneColor color)
        => commands.Add(new CanvasCommand { Kind = CanvasCommandKind.FillPolygon, Points = [.. points], Color = color });

    /// <inheritdoc />
    public void DrawText(double x, double y, string text, SceneColor color, double fontSize = 14, IReadOnlyList<string>? families = null, bool bold = false, bool italic = false)
        => commands.Add(new CanvasCommand { Kind = CanvasCommandKind.DrawText, X = x, Y = y, Text = text, Color = color, FontSize = fontSize, Families = families, Bold = bold, Italic = italic });

    /// <inheritdoc />
    public void DrawImage(string path, double x, double y, double? width = null, double? height = null)
        => commands.Add(new CanvasCommand { Kind = CanvasCommandKind.DrawImage, Path = path, X = x, Y = y, Width = width ?? 0, Height = height ?? 0, HasSize = width is not null && height is not null });

    /// <inheritdoc />
    public void Clip(double x, double y, double width, double height)
        => commands.Add(new CanvasCommand { Kind = CanvasCommandKind.Clip, X = x, Y = y, Width = width, Height = height });

    /// <inheritdoc />
    public void Save()
        => commands.Add(new CanvasCommand { Kind = CanvasCommandKind.Save });

    /// <inheritdoc />
    public void Restore()
        => commands.Add(new CanvasCommand { Kind = CanvasCommandKind.Restore });

    /// <inheritdoc />
    public void Translate(double x, double y)
        => commands.Add(new CanvasCommand { Kind = CanvasCommandKind.Translate, X = x, Y = y });

    /// <inheritdoc />
    public void Scale(double scaleX, double? scaleY = null)
        => commands.Add(new CanvasCommand { Kind = CanvasCommandKind.Scale, Width = scaleX, Height = scaleY ?? scaleX });
}
