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
        Field("Text", "String"),
        Field("Foreground", "Color"),
        Field("Background", "Color"),
        Field("Bold", "Boolean"),
        Field("Italic", "Boolean"),
        Field("Underline", "Boolean"),
        Field("Strike", "Boolean"),
        Field("Faint", "Boolean"),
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
        Field("CursorVisible", "Boolean"),
        Field("Title", "String"),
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
