namespace Markwardt.ControlScript;

/// <summary>
/// The records returned by the host libraries, defined as data like script records.
/// </summary>
internal static class HostRecords
{
    /// <summary>
    /// The enumeration of <c>StoreChange.Kind</c>.
    /// </summary>
    public static readonly EnumerationType StoreChangeKind = new("StoreChangeKind", [new("Set", null), new("Removed", null)]);

    /// <summary>
    /// A file system entry returned by <c>FileSystem.ListDirectory</c> and <c>FileSystem.GetInformation</c>.
    /// </summary>
    public static readonly RecordType DirectoryEntry = new("DirectoryEntry",
    [
        Field("Name", "Text"),
        Field("Path", "Text"),
        Field("IsFile", "Condition"),
        Field("IsDirectory", "Condition"),
        Field("IsSymbolicLink", "Condition"),
        Field("Size", "Integer"),
        Field("Modified", "Integer"),
    ]);

    /// <summary>
    /// A change reported by <c>FileSystem.Watch</c>.
    /// </summary>
    public static readonly RecordType FileChange = new("FileChange",
    [
        new RecordField { Name = "Kind", Type = ScriptType.ForEnumeration(BuiltinEnumerations.Find("FileChangeKind")!) },
        Field("Path", "Text"),
    ]);

    /// <summary>
    /// The result of a finished process.
    /// </summary>
    public static readonly RecordType ProcessResult = new("ProcessResult",
    [
        Field("Success", "Condition"),
        Field("ExitCode", "Integer"),
        Field("Output", "Text"),
        Field("ErrorOutput", "Text"),
        new RecordField { Name = "Signal", Type = ScriptType.NullableOf(ScriptType.ForEnumeration(BuiltinEnumerations.Find("Signal")!)) },
        Field("Duration", "Duration"),
    ]);

    /// <summary>
    /// The response of an <c>Http</c> call.
    /// </summary>
    public static readonly RecordType HttpResponse = new("HttpResponse",
    [
        Field("Success", "Condition"),
        Field("Status", "Integer"),
        Field("Headers", "Map"),
        Field("Text", "Text"),
        Field("Bytes", "Bytes"),
    ]);

    /// <summary>
    /// A running process listed by <c>System.Processes</c>.
    /// </summary>
    public static readonly RecordType ProcessInformation = new("ProcessInformation",
    [
        Field("ProcessId", "Integer"),
        Field("ParentProcessId", "Integer"),
        Field("Name", "Text"),
        Field("CommandLine", "Text"),
        Field("User", "Text"),
        Field("MemoryBytes", "Integer"),
        Field("StartedAt", "Integer"),
    ]);

    /// <summary>
    /// A mounted disk listed by <c>System.Disks</c>.
    /// </summary>
    public static readonly RecordType DiskInformation = new("DiskInformation",
    [
        Field("Mount", "Text"),
        Field("Device", "Text"),
        Field("FileSystemType", "Text"),
        Field("Total", "Integer"),
        Field("Used", "Integer"),
        Field("Available", "Integer"),
    ]);

    /// <summary>
    /// The memory figures returned by <c>System.Memory</c>.
    /// </summary>
    public static readonly RecordType MemoryInformation = new("MemoryInformation",
    [
        Field("Total", "Integer"),
        Field("Available", "Integer"),
        Field("Used", "Integer"),
        Field("SwapTotal", "Integer"),
        Field("SwapUsed", "Integer"),
    ]);

    /// <summary>
    /// The battery state returned by <c>System.Battery</c>.
    /// </summary>
    public static readonly RecordType BatteryInformation = new("BatteryInformation",
    [
        Field("Level", "Number"),
        Field("IsCharging", "Condition"),
        new RecordField { Name = "TimeRemaining", Type = ScriptType.NullableOf(ScriptType.FromName("Duration")!) },
    ]);

    /// <summary>
    /// A network interface listed by <c>System.NetworkInterfaces</c>.
    /// </summary>
    public static readonly RecordType NetworkInterfaceInformation = new("NetworkInterfaceInformation",
    [
        Field("Name", "Text"),
        Field("Addresses", "List"),
        Field("IsUp", "Condition"),
        Field("ReceivedBytes", "Integer"),
        Field("SentBytes", "Integer"),
    ]);

    /// <summary>
    /// The facts returned by <c>System.Information</c>.
    /// </summary>
    public static readonly RecordType SystemInformation = new("SystemInformation",
    [
        Field("OperatingSystem", "Text"),
        Field("Kernel", "Text"),
        Field("Uptime", "Duration"),
        Field("Locale", "Text"),
        Field("TimeZone", "Text"),
    ]);

    /// <summary>
    /// A change delivered by <c>DataStore.Watch</c>.
    /// </summary>
    public static readonly RecordType StoreChange = new("StoreChange",
    [
        Field("Key", "Text"),
        new RecordField { Name = "Kind", Type = ScriptType.ForEnumeration(StoreChangeKind) },
        Field("Value", "Any"),
        Field("Writer", "Text"),
    ]);

    /// <summary>
    /// A structured log entry, as returned by <c>Instance.Logs</c>.
    /// </summary>
    public static readonly RecordType LogEntryRecord = new("LogEntry",
    [
        Field("Time", "Integer"),
        Field("Instance", "Text"),
        new RecordField { Name = "Level", Type = ScriptType.ForEnumeration(BuiltinEnumerations.LogLevel) },
        Field("Message", "Text"),
        new RecordField { Name = "Kind", Type = ScriptType.NullableOf(ScriptType.FromName("Text")!), Default = () => NullValue.Instance },
        new RecordField { Name = "File", Type = ScriptType.NullableOf(ScriptType.FromName("Text")!), Default = () => NullValue.Instance },
        new RecordField { Name = "Line", Type = ScriptType.NullableOf(ScriptType.FromName("Integer")!), Default = () => NullValue.Instance },
        new RecordField { Name = "Column", Type = ScriptType.NullableOf(ScriptType.FromName("Integer")!), Default = () => NullValue.Instance },
        new RecordField { Name = "StackTrace", Type = ScriptType.FromName("List")!, Default = () => new ListValue() },
        new RecordField { Name = "Data", Type = ScriptType.Any, Default = () => NullValue.Instance },
    ]);

    /// <summary>
    /// Gets every record defined here.
    /// </summary>
    public static IReadOnlyList<RecordType> All { get; } = [DirectoryEntry, FileChange, ProcessResult, HttpResponse, ProcessInformation, DiskInformation, MemoryInformation, BatteryInformation, NetworkInterfaceInformation, SystemInformation, StoreChange, LogEntryRecord];

    private static RecordField Field(string name, string type)
        => new() { Name = name, Type = ScriptType.FromName(type)! };
}
