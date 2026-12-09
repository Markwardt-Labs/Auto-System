namespace Markwardt.ControlScript;

/// <summary>
/// A stretch of cells of one line that share their colors and attributes.
/// </summary>
internal sealed record TerminalRunData
{
    /// <summary>
    /// Gets the zero based column of the first cell.
    /// </summary>
    public required int Column { get; init; }

    /// <summary>
    /// Gets the number of cells the run covers, which exceeds the text length when it holds wide characters.
    /// </summary>
    public required int Width { get; init; }

    /// <summary>
    /// Gets the text, with a space for each empty cell.
    /// </summary>
    public required string Text { get; init; }

    /// <summary>
    /// Gets the text color, after inverse video.
    /// </summary>
    public required TerminalRgb Foreground { get; init; }

    /// <summary>
    /// Gets the background color, after inverse video.
    /// </summary>
    public required TerminalRgb Background { get; init; }

    /// <summary>
    /// Gets a value indicating whether the text is bold.
    /// </summary>
    public bool Bold { get; init; }

    /// <summary>
    /// Gets a value indicating whether the text is italic.
    /// </summary>
    public bool Italic { get; init; }

    /// <summary>
    /// Gets a value indicating whether the text is underlined.
    /// </summary>
    public bool Underline { get; init; }

    /// <summary>
    /// Gets a value indicating whether the text is struck through.
    /// </summary>
    public bool Strike { get; init; }

    /// <summary>
    /// Gets a value indicating whether the text is dim.
    /// </summary>
    public bool Faint { get; init; }
}
