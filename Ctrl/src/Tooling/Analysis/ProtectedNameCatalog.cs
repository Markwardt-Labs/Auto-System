namespace Markwardt.ControlScript;

/// <summary>
/// The names of built-ins that a script may not declare at the top level, because declaring one would change what existing calls mean.
/// </summary>
internal interface IProtectedNames
{
    /// <summary>
    /// Gets the names of the built-in types, namespaces and handles that annotations and names can refer to.
    /// </summary>
    IReadOnlyList<string> TypeNames { get; }

    /// <summary>
    /// Tells whether a name is protected.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>True when the name belongs to a built-in namespace, function, type, enumeration, record or widget.</returns>
    bool Contains(string name);
}

/// <inheritdoc />
internal sealed class ProtectedNameCatalog(IBuiltinRegistry registry, IWidgetCatalog widgets) : IProtectedNames
{
    private HashSet<string>? names;

    /// <inheritdoc />
    public IReadOnlyList<string> TypeNames { get; } = ["Null", "Boolean", "Integer", "Float", "Number", "String", "Duration", "Percent", "List", "Range", "Bytes", "Function", "Command", "Any", "Window", "Node", "Instance", "Process", "Task", "Timer", "Canvas", "Stream", "Database", "Hotkey", "AccessibleElement", "DbusProxy", "NodeSet", "TerminalSession", "Math", "Time", "Format", "Json", "Yaml", "Toml", "Csv", "Xml", "Base64", "Hash", "Uuid", "Url", "RegularExpression", "Http", "Storage", "FileSystem", "Path", "System", "Environment", "Console", "Runtime", "UserInterface", "Desktop", "Accessibility", "Dbus", "Automation", "Log", "Color", "DataStore"];

    private HashSet<string> Names => names ??= [.. registry.ProtectedNames, .. widgets.Names, .. new[] { "Print", "Dump", "TypeOf", "ToString", "ToInteger", "ToFloat", "Range", "Map", "Set", "Error", "Assert", "AssertEqual", "AssertThrows", "Exit", "Retry", "LinearGradient", "Untrack", "OnCleanup", "Dark", "Light", "Theme", "Key" }, .. TypeNames];

    /// <inheritdoc />
    public bool Contains(string name)
        => Names.Contains(name);
}
