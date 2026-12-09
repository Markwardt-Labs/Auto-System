namespace Markwardt.ControlScript;

/// <summary>
/// Turns a snapshot into the script records of the <c>Terminal</c> library.
/// </summary>
internal interface ITerminalSnapshotConverter
{
    /// <summary>
    /// Converts a snapshot.
    /// </summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <returns>The <c>TerminalSnapshot</c> record.</returns>
    ScriptValue Convert(TerminalSnapshotData snapshot);
}

/// <inheritdoc />
internal sealed class TerminalSnapshotConverter : ITerminalSnapshotConverter
{
    /// <inheritdoc />
    public ScriptValue Convert(TerminalSnapshotData snapshot)
        => TerminalRecords.Snapshot.Create(
        [
            (long)snapshot.Columns,
            (long)snapshot.Rows,
            (long)snapshot.CursorColumn,
            (long)snapshot.CursorRow,
            snapshot.CursorVisible,
            snapshot.Title,
            (long)snapshot.ScrollOffset,
            (long)snapshot.ScrollbackLines,
            ListValue.Of(snapshot.Lines.Select(Line)),
            snapshot.Version,
            Color(snapshot.DefaultForeground),
            Color(snapshot.DefaultBackground),
        ], []);

    private ScriptValue Line(TerminalLineData line)
        => TerminalRecords.Line.Create([ListValue.Of(line.Runs.Select(Run))], []);

    private ScriptValue Run(TerminalRunData run)
        => TerminalRecords.Run.Create(
        [
            (long)run.Column,
            (long)run.Width,
            run.Text,
            Color(run.Foreground),
            Color(run.Background),
            run.Bold,
            run.Italic,
            run.Underline,
            run.Strike,
            run.Faint,
        ], []);

    private ScriptValue Color(TerminalRgb color)
        => new ColorValue(color.Red, color.Green, color.Blue);
}
