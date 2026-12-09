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
        new RecordField { Name = "Identifier", Type = ScriptType.FromName("String")!, IsKey = true },
        Field("Title", "String"),
        Field("ApplicationName", "String"),
        Field("ProcessId", "Integer"),
        new RecordField { Name = "CommandLine", Type = ScriptType.NullableOf(ScriptType.FromName("String")!), Default = () => NullValue.Instance },
        Field("X", "Integer"),
        Field("Y", "Integer"),
        Field("Width", "Integer"),
        Field("Height", "Integer"),
        Field("IsFocused", "Boolean"),
        Field("IsMinimized", "Boolean"),
        Field("IsMaximized", "Boolean"),
        new RecordField { Name = "IsOwn", Type = ScriptType.FromName("Boolean")!, Default = () => BooleanValue.False },
    ]);

    /// <summary>
    /// A display, returned by <c>Desktop.Displays</c>.
    /// </summary>
    public static readonly RecordType DisplayInformation = new("DisplayInformation",
    [
        Field("Name", "String"),
        Field("X", "Integer"),
        Field("Y", "Integer"),
        Field("Width", "Integer"),
        Field("Height", "Integer"),
        Field("Scale", "Float"),
        Field("IsPrimary", "Boolean"),
    ]);

    /// <summary>
    /// An installed application, returned by <c>Desktop.Applications</c>.
    /// </summary>
    public static readonly RecordType ApplicationInformation = new("ApplicationInformation",
    [
        Field("Identifier", "String"),
        Field("Name", "String"),
        new RecordField { Name = "Description", Type = ScriptType.FromName("String")!, Default = () => StringValue.Empty },
        new RecordField { Name = "Icon", Type = ScriptType.FromName("String")!, Default = () => StringValue.Empty },
    ]);

    /// <summary>
    /// A signal delivered by <c>Dbus.Subscribe</c>.
    /// </summary>
    public static readonly RecordType DbusSignal = new("DbusSignal",
    [
        Field("Sender", "String"),
        Field("ObjectPath", "String"),
        Field("Interface", "String"),
        Field("Member", "String"),
        Field("Arguments", "List"),
    ]);

    /// <summary>
    /// A method, property or signal in a <see cref="DbusInterface"/>.
    /// </summary>
    public static readonly RecordType DbusMember = new("DbusMember", [Field("Name", "String"), Field("Signature", "String")]);

    /// <summary>
    /// An interface of an object, returned by <c>Dbus.Describe</c>.
    /// </summary>
    public static readonly RecordType DbusInterface = new("DbusInterface",
    [
        Field("Name", "String"),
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
