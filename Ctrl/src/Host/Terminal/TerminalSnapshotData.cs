namespace Markwardt.ControlScript;

/// <summary>
/// The visible part of a terminal at one moment.
/// </summary>
internal sealed record TerminalSnapshotData
{
    /// <summary>
    /// Gets the number of columns.
    /// </summary>
    public required int Columns { get; init; }

    /// <summary>
    /// Gets the number of rows.
    /// </summary>
    public required int Rows { get; init; }

    /// <summary>
    /// Gets the zero based cursor column.
    /// </summary>
    public required int CursorColumn { get; init; }

    /// <summary>
    /// Gets the zero based cursor row within the visible rows.
    /// </summary>
    public required int CursorRow { get; init; }

    /// <summary>
    /// Gets a value indicating whether the cursor is shown: the program did not hide it and it is inside the viewport.
    /// </summary>
    public required bool CursorVisible { get; init; }

    /// <summary>
    /// Gets the window title the program set.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// Gets how many lines the view is scrolled back from the bottom.
    /// </summary>
    public required int ScrollOffset { get; init; }

    /// <summary>
    /// Gets how many lines of history exist above the screen.
    /// </summary>
    public required int ScrollbackLines { get; init; }

    /// <summary>
    /// Gets the visible rows, top first.
    /// </summary>
    public required IReadOnlyList<TerminalLineData> Lines { get; init; }

    /// <summary>
    /// Gets the change counter, which grows with every change of what the snapshot shows.
    /// </summary>
    public required long Version { get; init; }

    /// <summary>
    /// Gets the default color of the background, which is the color of every cell without a run.
    /// </summary>
    public required TerminalRgb DefaultBackground { get; init; }

    /// <summary>
    /// Gets the default color of text.
    /// </summary>
    public required TerminalRgb DefaultForeground { get; init; }
}
