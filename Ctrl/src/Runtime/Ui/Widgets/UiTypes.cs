namespace Markwardt.ControlScript;

/// <summary>
/// The enumerations and records of the user interface that the library documents but the interpreter's tables do not define: <c>WindowButton</c>, <c>Shadow</c>, <c>FileFilter</c> and <c>DropdownOption</c>.
/// </summary>
internal static class UiTypes
{
    /// <summary>
    /// Gets the <c>WindowButton</c> enumeration of the <c>TitleBar</c> buttons.
    /// </summary>
    public static readonly EnumerationType WindowButton = BuiltinEnumerations.Find("WindowButton") ?? new EnumerationType("WindowButton", new[] { "Minimize", "Maximize", "Close" }
        .Select(name => new KeyValuePair<string, ScriptValue?>(name, null)));

    /// <summary>
    /// Gets the <c>Shadow(X, Y, Blur, Spread, Color)</c> record.
    /// </summary>
    public static readonly RecordType Shadow = BuiltinRegistryRecord("Shadow") ?? new RecordType("Shadow",
    [
        Number("X"),
        Number("Y"),
        Number("Blur"),
        Number("Spread"),
        new RecordField { Name = "Color", Type = ScriptType.FromName("Color")! },
    ]);

    /// <summary>
    /// Gets the <c>FileFilter(Name, Patterns)</c> record of file dialogs.
    /// </summary>
    public static readonly RecordType FileFilter = new("FileFilter",
    [
        new RecordField { Name = "Name", Type = ScriptType.FromName("String")! },
        new RecordField { Name = "Patterns", Type = ScriptType.FromName("List")! },
    ]);

    /// <summary>
    /// Gets the <c>DropdownOption(Value, Label)</c> record.
    /// </summary>
    public static readonly RecordType DropdownOption = new("DropdownOption",
    [
        new RecordField { Name = "Value", Type = ScriptType.Any },
        new RecordField { Name = "Label", Type = ScriptType.FromName("String")! },
    ]);

    private static RecordType? BuiltinRegistryRecord(string name)
        => BuiltinRecords.All.FirstOrDefault(record => record.Name == name);

    private static RecordField Number(string name)
        => new() { Name = name, Type = ScriptType.FromName("Float") ?? ScriptType.Any, Default = () => new IntegerValue(0) };
}
