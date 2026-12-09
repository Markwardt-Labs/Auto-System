namespace Markwardt.ControlScript;

/// <summary>
/// Reads the visible rows of an emulator into runs of cells with concrete colors.
/// </summary>
internal interface ITerminalSnapshotBuilder
{
    /// <summary>
    /// Builds a snapshot. The caller holds the lock that serializes access to the emulator.
    /// </summary>
    /// <param name="emulator">The emulator.</param>
    /// <param name="scrollOffset">How many lines the view is scrolled back from the bottom.</param>
    /// <param name="version">The change counter to record.</param>
    /// <returns>The snapshot.</returns>
    TerminalSnapshotData Build(EmulatorTerminal emulator, int scrollOffset, long version);
}

/// <inheritdoc />
internal sealed class TerminalSnapshotBuilder(ITerminalPalette palette) : ITerminalSnapshotBuilder
{
    /// <inheritdoc />
    public TerminalSnapshotData Build(EmulatorTerminal emulator, int scrollOffset, long version)
    {
        int columns = emulator.Columns;
        int rows = emulator.Rows;
        int first = emulator.ScrollbackCount - scrollOffset;
        List<TerminalLineData> lines = new(rows);
        for (int row = 0; row < rows; row++)
        {
            lines.Add(new TerminalLineData { Runs = Runs(emulator.GetRow(first + row), columns, emulator.Modes.ReverseVideo) });
        }

        int cursorRow = emulator.CursorRow + scrollOffset;
        return new TerminalSnapshotData
        {
            Columns = columns,
            Rows = rows,
            CursorColumn = Math.Min(emulator.CursorColumn, columns - 1),
            CursorRow = cursorRow,
            CursorVisible = emulator.Modes.CursorVisible && cursorRow < rows,
            Title = emulator.Title ?? string.Empty,
            ScrollOffset = scrollOffset,
            ScrollbackLines = emulator.ScrollbackCount,
            Lines = lines,
            Version = version,
            DefaultBackground = palette.DefaultBackground,
            DefaultForeground = palette.DefaultForeground,
        };
    }

    private List<TerminalRunData> Runs(EmulatorLine line, int columns, bool reverseScreen)
    {
        List<TerminalRunData> result = [];
        TerminalRunBuilder? current = null;
        int limit = Math.Min(columns, line.Length);
        for (int column = 0; column < limit; column++)
        {
            EmulatorCell cell = line.Cells[column];
            if (cell.Flags.HasFlag(EmulatorCellFlags.WideTrailing))
            {
                continue;
            }

            bool wide = cell.Flags.HasFlag(EmulatorCellFlags.WideLeading);
            TerminalCellLook look = LookOf(cell, reverseScreen);
            string glyph = GlyphOf(cell);
            bool blank = glyph == " " && !look.Decorated;
            if (current is null || !Joins(current, look, blank, wide))
            {
                Flush(current, result);
                current = new TerminalRunBuilder { Column = column, Text = new StringBuilder(), Look = look };
            }

            if (!blank && current.BlankOnly)
            {
                current.Look = look;
                current.BlankOnly = false;
            }

            current.Text.Append(glyph);
            current.Width += wide ? 2 : 1;
            current.Sealed = wide;
        }

        Flush(current, result);
        return result;
    }

    private bool Joins(TerminalRunBuilder run, TerminalCellLook look, bool blank, bool wide)
    {
        if (run.Sealed || wide || look.Background != run.Look.Background)
        {
            return false;
        }

        return blank || (run.BlankOnly && !run.Look.Decorated) || (look with { Background = run.Look.Background }) == run.Look;
    }

    private void Flush(TerminalRunBuilder? run, List<TerminalRunData> result)
    {
        if (run is null)
        {
            return;
        }

        string text = run.Text.ToString();
        int column = run.Column;
        int width = run.Width;
        if (run.Look.Background == palette.DefaultBackground && !run.Look.Decorated)
        {
            string trimmed = text.TrimEnd(' ');
            width -= text.Length - trimmed.Length;
            text = trimmed.TrimStart(' ');
            column += trimmed.Length - text.Length;
            width -= trimmed.Length - text.Length;
            if (text.Length == 0)
            {
                return;
            }
        }

        result.Add(new TerminalRunData
        {
            Column = column,
            Width = width,
            Text = text,
            Foreground = run.Look.Foreground,
            Background = run.Look.Background,
            Bold = run.Look.Bold,
            Italic = run.Look.Italic,
            Underline = run.Look.Underline,
            Strike = run.Look.Strike,
            Faint = run.Look.Faint,
        });
    }

    private TerminalCellLook LookOf(EmulatorCell cell, bool reverseScreen)
    {
        TerminalRgb foreground = palette.Foreground(cell.Foreground);
        TerminalRgb background = palette.Background(cell.Background);
        if (cell.Flags.HasFlag(EmulatorCellFlags.Inverse) != reverseScreen)
        {
            (foreground, background) = (background, foreground);
        }

        EmulatorCellFlags underline = EmulatorCellFlags.Underline | EmulatorCellFlags.DoubleUnderline | EmulatorCellFlags.CurlyUnderline;
        return new TerminalCellLook(
            foreground,
            background,
            cell.Flags.HasFlag(EmulatorCellFlags.Bold),
            cell.Flags.HasFlag(EmulatorCellFlags.Italic),
            (cell.Flags & underline) != 0,
            cell.Flags.HasFlag(EmulatorCellFlags.Strikethrough),
            cell.Flags.HasFlag(EmulatorCellFlags.Faint));
    }

    private string GlyphOf(EmulatorCell cell)
    {
        if (cell.Flags.HasFlag(EmulatorCellFlags.Invisible) || (cell.Char == '\0' && cell.Extended is null))
        {
            return " ";
        }

        StringBuilder glyph = new();
        cell.AppendGlyph(glyph);
        return glyph.Length == 0 ? " " : glyph.ToString();
    }
}
