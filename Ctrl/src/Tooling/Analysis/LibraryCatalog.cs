namespace Markwardt.ControlScript;

/// <summary>
/// Facts about the language and the library that the analyzer needs and the registry does not carry: reserved words, the names of types and handles, and what built-in calls need and do. Names that the library documents but the running registry does not hold are still known here, so the analyzer never reports a documented name as unknown.
/// </summary>
internal interface ILibraryCatalog
{
    /// <summary>
    /// Checks whether a word is reserved and so cannot be a name.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns>True for reserved words.</returns>
    bool IsReserved(string word);

    /// <summary>
    /// Checks whether a name is a documented namespace.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>True for namespaces such as <c>Process</c>.</returns>
    bool IsNamespace(string name);

    /// <summary>
    /// Checks whether a name is a documented type, handle or built-in record.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>True for types such as <c>Integer</c>, <c>Window</c> or <c>DiskInformation</c>.</returns>
    bool IsType(string name);

    /// <summary>
    /// Checks whether a name is a documented global function or value.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>True for names such as <c>Print</c>.</returns>
    bool IsGlobal(string name);

    /// <summary>
    /// Gets the static type for a type name used in annotations.
    /// </summary>
    /// <param name="name">The type name.</param>
    /// <returns>The type, or null when the name is not a primitive type.</returns>
    StaticType? Primitive(string name);

    /// <summary>
    /// Gets the members of a documented enumeration that the registry may not hold.
    /// </summary>
    /// <param name="name">The enumeration name.</param>
    /// <returns>The members, or null when the enumeration is not in the fallback table.</returns>
    IReadOnlyList<string>? EnumerationMembers(string name);

    /// <summary>
    /// Gets the permissions a built-in call needs, from the documented permission table.
    /// </summary>
    /// <param name="qualifiedName">The qualified function name, such as <c>FileSystem.ReadText</c>.</param>
    /// <returns>The permissions, empty when the call needs none.</returns>
    IReadOnlyList<string> PermissionsFor(string qualifiedName);

    /// <summary>
    /// Checks whether a built-in call suspends the calling task.
    /// </summary>
    /// <param name="qualifiedName">The qualified function name.</param>
    /// <returns>True for suspending calls.</returns>
    bool Suspends(string qualifiedName);

    /// <summary>
    /// Gets the kind of untrusted data a built-in call returns.
    /// </summary>
    /// <param name="qualifiedName">The qualified function name.</param>
    /// <returns>True when the result carries text from outside the script.</returns>
    bool ReturnsUntrusted(string qualifiedName);

    /// <summary>
    /// Finds the key field of a built-in record that is used as a list item.
    /// </summary>
    /// <param name="record">The record name.</param>
    /// <returns>The key field name, or null when the record has none.</returns>
    string? BuiltinKey(string record);
}

/// <inheritdoc />
internal sealed class LibraryCatalog : ILibraryCatalog
{
    private readonly HashSet<string> reserved =
    [
        "let", "constant", "state", "derive", "effect", "function", "return", "if", "then", "else", "for", "in", "while", "break", "continue", "match", "try", "catch", "finally", "throw",
        "import", "from", "as", "private", "true", "false", "null", "is", "on",
    ];

    private readonly HashSet<string> namespaces =
    [
        "Math", "Time", "Format", "Json", "Yaml", "Toml", "Csv", "Xml", "Base64", "Hash", "Uuid", "Url", "RegularExpression", "Database", "Http", "Storage", "FileSystem", "Path", "System", "Environment",
        "Process", "Console", "Runtime", "UserInterface", "Desktop", "Accessibility", "Dbus", "Automation", "Task", "Log", "Color", "Theme", "DataStore", "Set", "Map", "Terminal", "Sessions", "Agents", "Providers", "Questions", "Setup", "FirstRun", "Boot", "Tour", "Markdown",
    ];

    private readonly HashSet<string> types =
    [
        "Null", "Boolean", "Integer", "Float", "Number", "String", "Duration", "Percent", "List", "Range", "Bytes", "Function", "Command", "Any", "Color", "Map", "Set", "Error",
        "Window", "Node", "Instance", "Process", "Task", "Timer", "Canvas", "Stream", "Database", "Hotkey", "AccessibleElement", "DbusProxy", "NodeSet", "StoreCollection",
        "ProcessResult", "HttpResponse", "DirectoryEntry", "FileFilter", "Point", "DesktopWindow", "DiskInformation", "DisplayInformation", "ApplicationInformation", "TimeParts", "UrlParts",
        "XmlElement", "RegularExpressionMatch", "SystemInformation", "MemoryInformation", "ProcessInformation", "BatteryInformation", "NetworkInterfaceInformation", "LogEntry", "StoreChange",
        "FileChange", "DbusSignal", "DbusInterface", "DbusMember", "DropdownOption", "Shadow", "Key", "RegularExpressionMatch", "TerminalSession", "TerminalSnapshot", "TerminalLine", "TerminalRun",
    ];

    private readonly HashSet<string> globals =
    [
        "Print", "Dump", "TypeOf", "ToString", "ToInteger", "ToFloat", "Range", "Map", "Set", "Error", "Assert", "AssertEqual", "AssertThrows", "Exit", "Retry", "LinearGradient", "Untrack",
        "OnCleanup", "Dark", "Light", "Theme", "arguments", "thisWindow",
    ];

    private readonly Dictionary<string, IReadOnlyList<string>> enumerations = new()
    {
        ["WindowButton"] = ["Minimize", "Maximize", "Close"],
        ["StoreChangeKind"] = ["Set", "Removed"],
        ["Permission"] = ["Shell", "ReadFiles", "WriteFiles", "RunScripts", "ClipboardRead", "ClipboardWrite", "Environment", "Network", "Dbus", "ReadWindows", "ControlWindows", "ControlInput", "CaptureScreen", "GlobalHotkeys", "ReadProcesses", "ReadStore", "WriteStore", "Power", "Compositor", "Agents"],
    };

    private readonly Dictionary<string, string[]> permissions = new(StringComparer.Ordinal)
    {
        ["System.SendSignal"] = ["Shell"],
        ["System.Open"] = ["Shell"],
        ["Hash.ComputeFile"] = ["ReadFiles"],
        ["Database.Open"] = ["ReadFiles", "WriteFiles"],
        ["Http.Download"] = ["Network", "WriteFiles"],
        ["Runtime.Start"] = ["RunScripts"],
        ["Runtime.Execute"] = ["RunScripts"],
        ["Runtime.Instances"] = ["RunScripts"],
        ["Runtime.FindInstance"] = ["RunScripts"],
        ["Desktop.Clipboard.Read"] = ["ClipboardRead"],
        ["Desktop.Clipboard.Write"] = ["ClipboardWrite"],
        ["Desktop.Clipboard.Clear"] = ["ClipboardWrite"],
        ["Desktop.Windows"] = ["ReadWindows"],
        ["Desktop.FindWindow"] = ["ReadWindows"],
        ["Desktop.FindApplication"] = ["ReadWindows"],
        ["Desktop.PointerPosition"] = ["ReadWindows"],
        ["Accessibility.Applications"] = ["ReadWindows"],
        ["Accessibility.Find"] = ["ReadWindows"],
        ["Accessibility.FindAll"] = ["ReadWindows"],
        ["Desktop.FocusWindow"] = ["ControlWindows"],
        ["Desktop.CloseWindow"] = ["ControlWindows"],
        ["Desktop.MinimizeWindow"] = ["ControlWindows"],
        ["Desktop.MaximizeWindow"] = ["ControlWindows"],
        ["Desktop.RestoreWindow"] = ["ControlWindows"],
        ["Desktop.MoveWindow"] = ["ControlWindows"],
        ["Desktop.Launch"] = ["ControlWindows"],
        ["Desktop.SendKey"] = ["ControlInput"],
        ["Desktop.TypeText"] = ["ControlInput"],
        ["Desktop.MovePointer"] = ["ControlInput"],
        ["Desktop.ClickPointer"] = ["ControlInput"],
        ["Desktop.ScrollPointer"] = ["ControlInput"],
        ["Desktop.Screenshot"] = ["CaptureScreen"],
        ["Desktop.RegisterHotkey"] = ["GlobalHotkeys"],
        ["System.Processes"] = ["ReadProcesses"],
        ["DataStore.Get"] = ["ReadStore"],
        ["DataStore.Exists"] = ["ReadStore"],
        ["DataStore.Keys"] = ["ReadStore"],
        ["DataStore.Watch"] = ["ReadStore"],
        ["DataStore.Set"] = ["WriteStore"],
        ["DataStore.Remove"] = ["WriteStore"],
        ["DataStore.Update"] = ["ReadStore", "WriteStore"],
        ["DataStore.Transaction"] = ["ReadStore", "WriteStore"],
        ["System.Lock"] = ["Power"],
        ["System.Suspend"] = ["Power"],
        ["System.PowerOff"] = ["Power"],
        ["System.Reboot"] = ["Power"],
        ["Compositor.Call"] = ["Compositor"],
        ["Compositor.Events"] = ["Compositor"],
        ["Compositor.Thumbnail"] = ["Compositor"],
        ["Compositor.SocketPath"] = ["Compositor"],
        ["Terminal.Open"] = ["Shell"],
    };

    private readonly Dictionary<string, string> keys = new() { ["DiskInformation"] = "Mount", ["DirectoryEntry"] = "Path", ["DesktopWindow"] = "Identifier", ["ProcessInformation"] = "ProcessId" };

    private readonly HashSet<string> fileReads = ["ReadText", "ReadLines", "ReadBytes", "Exists", "IsFile", "IsDirectory", "ListDirectory", "Glob", "GetInformation", "Watch"];
    private readonly HashSet<string> fileWrites = ["WriteText", "AppendText", "WriteBytes", "CreateDirectory", "Remove", "MoveToTrash", "Copy", "Move", "CreateTemporaryDirectory"];
    private readonly HashSet<string> noSuspendDesktop = ["Supports", "Capabilities", "SessionKind", "Environment"];
    private readonly HashSet<string> untrusted =
    [
        "Process.Output", "Process.Run", "Http.Get", "Http.Post", "Http.Send", "Http.GetJson", "FileSystem.ReadText", "FileSystem.ReadLines", "FileSystem.ReadBytes", "Database.Query", "Database.QueryOne",
        "Database.Scalar", "Desktop.Windows", "Desktop.FindWindow", "Desktop.Clipboard.Read", "Accessibility.Find", "Accessibility.FindAll", "Console.ReadLine", "Console.ReadAll", "Json.ReadFile",
        "Yaml.ReadFile", "Toml.ReadFile", "Csv.ReadFile", "Xml.ReadFile", "DataStore.Get", "Storage.Get", "Dbus.Call", "Dbus.GetProperty", "Environment.Get", "Desktop.Applications",
    ];

    private readonly Dictionary<string, StaticType> primitives = new()
    {
        ["Null"] = StaticType.Null,
        ["Boolean"] = StaticType.Boolean,
        ["Integer"] = StaticType.Integer,
        ["Float"] = StaticType.Float,
        ["Number"] = StaticType.Number,
        ["String"] = StaticType.String,
        ["Color"] = StaticType.Color,
        ["Duration"] = StaticType.Duration,
        ["Percent"] = StaticType.Percent,
        ["List"] = StaticType.ListOf(StaticType.Unknown),
        ["Map"] = StaticType.MapOf(StaticType.Unknown),
        ["Set"] = StaticType.Set,
        ["Bytes"] = StaticType.Bytes,
        ["Range"] = StaticType.Range,
        ["Function"] = StaticType.Function,
        ["Command"] = StaticType.Command,
        ["Error"] = StaticType.Error,
        ["Any"] = StaticType.Unknown,
    };

    /// <inheritdoc />
    public bool IsReserved(string word)
        => reserved.Contains(word);

    /// <inheritdoc />
    public bool IsNamespace(string name)
        => namespaces.Contains(name);

    /// <inheritdoc />
    public bool IsType(string name)
        => types.Contains(name);

    /// <inheritdoc />
    public bool IsGlobal(string name)
        => globals.Contains(name);

    /// <inheritdoc />
    public StaticType? Primitive(string name)
        => primitives.GetValueOrDefault(name);

    /// <inheritdoc />
    public IReadOnlyList<string>? EnumerationMembers(string name)
        => enumerations.GetValueOrDefault(name);

    /// <inheritdoc />
    public IReadOnlyList<string> PermissionsFor(string qualifiedName)
    {
        if (permissions.TryGetValue(qualifiedName, out string[]? listed))
        {
            return listed;
        }

        string[] parts = qualifiedName.Split('.');
        if (parts.Length != 2)
        {
            return [];
        }

        return (parts[0], parts[1]) switch
        {
            ("Process", "FindExecutable") => [],
            ("Process", _) => ["Shell"],
            ("Environment", _) => ["Environment"],
            ("Http", _) => ["Network"],
            ("Dbus", _) => ["Dbus"],
            ("Sessions" or "Agents" or "Providers" or "Questions" or "Setup" or "FirstRun" or "Boot" or "Tour", _) => ["Agents"],
            ("FileSystem", string name) when fileReads.Contains(name) => ["ReadFiles"],
            ("FileSystem", string name) when fileWrites.Contains(name) => ["WriteFiles"],
            ("Json" or "Yaml" or "Toml" or "Csv" or "Xml", "ReadFile") => ["ReadFiles"],
            ("Json" or "Yaml" or "Toml" or "Csv" or "Xml", "WriteFile") => ["WriteFiles"],
            _ => [],
        };
    }

    /// <inheritdoc />
    public bool Suspends(string qualifiedName)
    {
        string[] parts = qualifiedName.Split('.');
        if (parts.Length < 2)
        {
            return qualifiedName is "Retry";
        }

        return parts[0] switch
        {
            "Process" => parts[1] is not ("Start" or "FindExecutable"),
            "FileSystem" => true,
            "Http" or "Dbus" or "Accessibility" or "DataStore" => parts[1] is not "Watch",
            "Database" => parts[1] is not "OpenInMemory",
            "Desktop" => !noSuspendDesktop.Contains(parts[1]) && parts[1] is not ("Notify" or "Displays" or "Applications" or "Launch" or "Clipboard"),
            "Runtime" => parts[1] is "Execute",
            "Time" => parts[1] is "Sleep",
            "Console" => parts[1] is "ReadLine" or "ReadAll",
            "UserInterface" => parts[1] is "Dialog",
            "Task" => parts[1] is "All" or "Select" or "First" or "WithTimeout",
            "Automation" => parts[1] is "WaitUntil",
            "Json" or "Yaml" or "Toml" or "Csv" or "Xml" => parts[1] is "ReadFile" or "WriteFile",
            "Hash" => parts[1] is "ComputeFile",
            _ => false,
        };
    }

    /// <inheritdoc />
    public bool ReturnsUntrusted(string qualifiedName)
        => untrusted.Contains(qualifiedName);

    /// <inheritdoc />
    public string? BuiltinKey(string record)
        => keys.GetValueOrDefault(record);
}
