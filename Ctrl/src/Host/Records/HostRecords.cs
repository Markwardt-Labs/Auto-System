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
        Field("Name", "String"),
        Field("Path", "String"),
        Field("IsFile", "Boolean"),
        Field("IsDirectory", "Boolean"),
        Field("IsSymbolicLink", "Boolean"),
        Field("Size", "Integer"),
        Field("Modified", "Integer"),
    ]);

    /// <summary>
    /// A change reported by <c>FileSystem.Watch</c>.
    /// </summary>
    public static readonly RecordType FileChange = new("FileChange",
    [
        new RecordField { Name = "Kind", Type = ScriptType.ForEnumeration(BuiltinEnumerations.Find("FileChangeKind")!) },
        Field("Path", "String"),
    ]);

    /// <summary>
    /// The result of a finished process.
    /// </summary>
    public static readonly RecordType ProcessResult = new("ProcessResult",
    [
        Field("Success", "Boolean"),
        Field("ExitCode", "Integer"),
        Field("Output", "String"),
        Field("ErrorOutput", "String"),
        new RecordField { Name = "Signal", Type = ScriptType.NullableOf(ScriptType.ForEnumeration(BuiltinEnumerations.Find("Signal")!)) },
        Field("Duration", "Duration"),
    ]);

    /// <summary>
    /// The response of an <c>Http</c> call.
    /// </summary>
    public static readonly RecordType HttpResponse = new("HttpResponse",
    [
        Field("Success", "Boolean"),
        Field("Status", "Integer"),
        Field("Headers", "Map"),
        Field("Text", "String"),
        Field("Bytes", "Bytes"),
    ]);

    /// <summary>
    /// A running process listed by <c>System.Processes</c>.
    /// </summary>
    public static readonly RecordType ProcessInformation = new("ProcessInformation",
    [
        Field("ProcessId", "Integer"),
        Field("ParentProcessId", "Integer"),
        Field("Name", "String"),
        Field("CommandLine", "String"),
        Field("User", "String"),
        Field("MemoryBytes", "Integer"),
        Field("StartedAt", "Integer"),
    ]);

    /// <summary>
    /// A mounted disk listed by <c>System.Disks</c>.
    /// </summary>
    public static readonly RecordType DiskInformation = new("DiskInformation",
    [
        Field("Mount", "String"),
        Field("Device", "String"),
        Field("FileSystemType", "String"),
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
        Field("Level", "Float"),
        Field("IsCharging", "Boolean"),
        new RecordField { Name = "TimeRemaining", Type = ScriptType.NullableOf(ScriptType.FromName("Duration")!) },
    ]);

    /// <summary>
    /// A network interface listed by <c>System.NetworkInterfaces</c>.
    /// </summary>
    public static readonly RecordType NetworkInterfaceInformation = new("NetworkInterfaceInformation",
    [
        Field("Name", "String"),
        Field("Addresses", "List"),
        Field("IsUp", "Boolean"),
        Field("ReceivedBytes", "Integer"),
        Field("SentBytes", "Integer"),
    ]);

    /// <summary>
    /// The facts returned by <c>System.Information</c>.
    /// </summary>
    public static readonly RecordType SystemInformation = new("SystemInformation",
    [
        Field("OperatingSystem", "String"),
        Field("Kernel", "String"),
        Field("Uptime", "Duration"),
        Field("Locale", "String"),
        Field("TimeZone", "String"),
    ]);

    /// <summary>
    /// A change delivered by <c>DataStore.Watch</c>.
    /// </summary>
    public static readonly RecordType StoreChange = new("StoreChange",
    [
        Field("Key", "String"),
        new RecordField { Name = "Kind", Type = ScriptType.ForEnumeration(StoreChangeKind) },
        Field("Value", "Any"),
        Field("Writer", "String"),
    ]);

    /// <summary>
    /// A structured log entry, as returned by <c>Instance.Logs</c>.
    /// </summary>
    public static readonly RecordType LogEntryRecord = new("LogEntry",
    [
        Field("Time", "Integer"),
        Field("Instance", "String"),
        new RecordField { Name = "Level", Type = ScriptType.ForEnumeration(BuiltinEnumerations.LogLevel) },
        Field("Message", "String"),
        new RecordField { Name = "Kind", Type = ScriptType.NullableOf(ScriptType.FromName("String")!), Default = () => NullValue.Instance },
        new RecordField { Name = "File", Type = ScriptType.NullableOf(ScriptType.FromName("String")!), Default = () => NullValue.Instance },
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
