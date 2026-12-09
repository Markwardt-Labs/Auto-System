namespace Markwardt.ControlScript;

/// <summary>
/// A run that is still growing while a line is read.
/// </summary>
internal sealed class TerminalRunBuilder
{
    /// <summary>
    /// Gets the column of the first cell.
    /// </summary>
    public required int Column { get; init; }

    /// <summary>
    /// Gets the text so far.
    /// </summary>
    public required StringBuilder Text { get; init; }

    /// <summary>
    /// Gets or sets the look of the run, taken from its first cell that shows something.
    /// </summary>
    public required TerminalCellLook Look { get; set; }

    /// <summary>
    /// Gets or sets the number of cells so far.
    /// </summary>
    public int Width { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether every cell so far was blank, so the run still takes the look of the next cell that shows something.
    /// </summary>
    public bool BlankOnly { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the run ended with a wide character, which gets a run of its own.
    /// </summary>
    public bool Sealed { get; set; }
}
