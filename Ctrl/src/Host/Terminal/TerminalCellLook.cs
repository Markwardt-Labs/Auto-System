namespace Markwardt.ControlScript;

/// <summary>
/// The colors and attributes with which a cell is painted.
/// </summary>
/// <param name="Foreground">The text color, after inverse video.</param>
/// <param name="Background">The background color, after inverse video.</param>
/// <param name="Bold">Whether the text is bold.</param>
/// <param name="Italic">Whether the text is italic.</param>
/// <param name="Underline">Whether the text is underlined.</param>
/// <param name="Strike">Whether the text is struck through.</param>
/// <param name="Faint">Whether the text is dim.</param>
internal readonly record struct TerminalCellLook(TerminalRgb Foreground, TerminalRgb Background, bool Bold, bool Italic, bool Underline, bool Strike, bool Faint)
{
    /// <summary>
    /// Gets a value indicating whether a blank cell with this look still shows something (a line under or through it).
    /// </summary>
    public bool Decorated => Underline || Strike;
}
