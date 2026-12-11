namespace Markwardt.ControlScript;

/// <summary>
/// The records returned by the <c>Desktop</c>, <c>Dbus</c> and <c>Accessibility</c> libraries, defined as data like script records.
/// </summary>
internal static class DesktopRecords
{
    /// <summary>
    /// A position in desktop space.
    /// </summary>
    public static readonly RecordType Point = new("Point", [Field("X", "Integer"), Field("Y", "Integer")]);

    /// <summary>
    /// A window of another application, returned by <c>Desktop.Windows</c>.
    /// </summary>
    public static readonly RecordType DesktopWindow = new("DesktopWindow",
    [
        new RecordField { Name = "Identifier", Type = ScriptType.FromName("Text")!, IsKey = true },
        Field("Title", "Text"),
        Field("ApplicationName", "Text"),
        Field("ProcessId", "Integer"),
        new RecordField { Name = "CommandLine", Type = ScriptType.NullableOf(ScriptType.FromName("Text")!), Default = () => NullValue.Instance },
        Field("X", "Integer"),
        Field("Y", "Integer"),
        Field("Width", "Integer"),
        Field("Height", "Integer"),
        Field("IsFocused", "Condition"),
        Field("IsMinimized", "Condition"),
        Field("IsMaximized", "Condition"),
        new RecordField { Name = "IsOwn", Type = ScriptType.FromName("Condition")!, Default = () => ConditionValue.False },
    ]);

    /// <summary>
    /// A display, returned by <c>Desktop.Displays</c>.
    /// </summary>
    public static readonly RecordType DisplayInformation = new("DisplayInformation",
    [
        Field("Name", "Text"),
        Field("X", "Integer"),
        Field("Y", "Integer"),
        Field("Width", "Integer"),
        Field("Height", "Integer"),
        Field("Scale", "Number"),
        Field("IsPrimary", "Condition"),
    ]);

    /// <summary>
    /// An installed application, returned by <c>Desktop.Applications</c>.
    /// </summary>
    public static readonly RecordType ApplicationInformation = new("ApplicationInformation",
    [
        Field("Identifier", "Text"),
        Field("Name", "Text"),
        new RecordField { Name = "Description", Type = ScriptType.FromName("Text")!, Default = () => TextValue.Empty },
        new RecordField { Name = "Icon", Type = ScriptType.FromName("Text")!, Default = () => TextValue.Empty },
    ]);

    /// <summary>
    /// A signal delivered by <c>Dbus.Subscribe</c>.
    /// </summary>
    public static readonly RecordType DbusSignal = new("DbusSignal",
    [
        Field("Sender", "Text"),
        Field("ObjectPath", "Text"),
        Field("Interface", "Text"),
        Field("Member", "Text"),
        Field("Arguments", "List"),
    ]);

    /// <summary>
    /// A method, property or signal in a <see cref="DbusInterface"/>.
    /// </summary>
    public static readonly RecordType DbusMember = new("DbusMember", [Field("Name", "Text"), Field("Signature", "Text")]);

    /// <summary>
    /// An interface of an object, returned by <c>Dbus.Describe</c>.
    /// </summary>
    public static readonly RecordType DbusInterface = new("DbusInterface",
    [
        Field("Name", "Text"),
        Field("Methods", "List"),
        Field("Properties", "List"),
        Field("Signals", "List"),
    ]);

    /// <summary>
    /// Gets every record defined here.
    /// </summary>
    public static IReadOnlyList<RecordType> All { get; } = [Point, DesktopWindow, DisplayInformation, ApplicationInformation, DbusSignal, DbusMember, DbusInterface];

    private static RecordField Field(string name, string type)
        => new() { Name = name, Type = ScriptType.FromName(type)! };
}
