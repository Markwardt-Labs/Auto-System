namespace Markwardt.ControlScript;

/// <summary>
/// The records of the <c>Terminal</c> library, defined as data like script records.
/// </summary>
internal static class TerminalRecords
{
    /// <summary>
    /// A stretch of cells of one line with the same colors and attributes.
    /// </summary>
    public static readonly RecordType Run = new("TerminalRun",
    [
        Field("Column", "Integer"),
        Field("Width", "Integer"),
        Field("Text", "Text"),
        Field("Foreground", "Color"),
        Field("Background", "Color"),
        Field("Bold", "Condition"),
        Field("Italic", "Condition"),
        Field("Underline", "Condition"),
        Field("Strike", "Condition"),
        Field("Faint", "Condition"),
    ]);

    /// <summary>
    /// One row of a snapshot.
    /// </summary>
    public static readonly RecordType Line = new("TerminalLine",
    [
        Field("Runs", "List"),
    ]);

    /// <summary>
    /// What <c>TerminalSession.Snapshot</c> returns.
    /// </summary>
    public static readonly RecordType Snapshot = new("TerminalSnapshot",
    [
        Field("Columns", "Integer"),
        Field("Rows", "Integer"),
        Field("CursorColumn", "Integer"),
        Field("CursorRow", "Integer"),
        Field("CursorVisible", "Condition"),
        Field("Title", "Text"),
        Field("ScrollOffset", "Integer"),
        Field("ScrollbackLines", "Integer"),
        Field("Lines", "List"),
        Field("Version", "Integer"),
        Field("Foreground", "Color"),
        Field("Background", "Color"),
    ]);

    /// <summary>
    /// Gets every record defined here.
    /// </summary>
    public static IReadOnlyList<RecordType> All { get; } = [Run, Line, Snapshot];

    private static RecordField Field(string name, string type)
        => new() { Name = name, Type = ScriptType.FromName(type)! };
}
