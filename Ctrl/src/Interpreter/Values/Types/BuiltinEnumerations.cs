namespace Markwardt.ControlScript;

/// <summary>
/// The built-in enumerations of the library, defined as data. They behave exactly like script enumerations.
/// </summary>
internal static class BuiltinEnumerations
{
    private static readonly List<EnumerationType> all = [];

    /// <summary>
    /// The kinds of <c>Error</c> values.
    /// </summary>
    public static readonly EnumerationType ErrorKind = Define("ErrorKind", "TypeError", "ValueError", "IndexError", "ReferenceError", "ArithmeticError", "MatchError", "StackError", "CycleError", "ParseError", "InputOutputError", "ProcessError", "PermissionError", "TimeoutError", "CancelledError", "NetworkError", "DatabaseError", "UnsupportedError", "NotFoundError", "AssertionError", "UserError");

    /// <summary>
    /// The formats of <c>Time.Format</c> and <c>Time.Parse</c>.
    /// </summary>
    public static readonly EnumerationType TimeFormat = Define("TimeFormat", "Iso8601", "Date", "Time", "DateTime", "FileName", "Rfc1123");

    /// <summary>
    /// The key rewriting styles of serialization.
    /// </summary>
    public static readonly EnumerationType KeyStyle = Define("KeyStyle", "AsWritten", "LowerCamelCase", "SnakeCase", "KebabCase");

    /// <summary>
    /// The digest algorithms of <c>Hash.Compute</c>.
    /// </summary>
    public static readonly EnumerationType HashAlgorithm = Define("HashAlgorithm", "Md5", "Sha1", "Sha256", "Sha512");

    /// <summary>
    /// The days of the week, Sunday first.
    /// </summary>
    public static readonly EnumerationType Weekday = Define("Weekday", "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday");

    /// <summary>
    /// The permissions of an <c>application</c> entity.
    /// </summary>
    public static readonly EnumerationType Permission = Define("Permission", "Shell", "ReadFiles", "WriteFiles", "RunScripts", "ClipboardRead", "ClipboardWrite", "Environment", "Network", "Dbus", "ReadWindows", "ControlWindows", "ControlInput", "CaptureScreen", "GlobalHotkeys", "ReadProcesses", "ReadStore", "WriteStore", "Power", "Compositor", "Agents");

    /// <summary>
    /// The exit codes of <c>Exit</c>.
    /// </summary>
    public static readonly EnumerationType ExitCode = Define("ExitCode", "Success=0", "Failure=1", "UsageError=64", "Unavailable=69", "PermissionDenied=77");

    /// <summary>
    /// The levels of log entries.
    /// </summary>
    public static readonly EnumerationType LogLevel = Define("LogLevel", "Debug", "Information", "Warning", "Error", "Print");

    /// <summary>
    /// The other enumerations listed by the library, kept for lookup by name.
    /// </summary>
    public static readonly IReadOnlyList<EnumerationType> Others =
    [
        Define("Alignment", "Start", "Center", "End", "Stretch"),
        Define("Justification", "Start", "Center", "End", "SpaceBetween", "SpaceAround", "SpaceEvenly"),
        Define("PositionMode", "Relative", "Absolute"),
        Define("OverflowMode", "Visible", "Hidden"),
        Define("SizeMode", "Automatic"),
        Define("Orientation", "Horizontal", "Vertical"),
        Define("TextAlignment", "Left", "Center", "Right"),
        Define("TextDecoration", "None", "Underline", "Strikethrough"),
        Define("FontWeight", "Thin=100", "Light=300", "Normal=400", "Medium=500", "SemiBold=600", "Bold=700", "Black=900"),
        Define("FontStyle", "Normal", "Italic"),
        Define("CursorShape", "Default", "Pointer", "Text", "Move", "NotAllowed", "Grab", "Crosshair", "ResizeHorizontal", "ResizeVertical", "Wait"),
        Define("Easing", "Linear", "EaseIn", "EaseOut", "EaseInOut"),
        Define("WindowKind", "Normal", "Dialog", "Popup", "Tool"),
        Define("ButtonVariant", "Default", "Primary", "Flat", "Danger"),
        Define("ProgressVariant", "Bar", "Spinner"),
        Define("ImageFit", "Contain", "Cover", "Fill", "None"),
        Define("ScrollAxis", "Vertical", "Horizontal", "Both"),
        Define("ScrollbarVisibility", "Automatic", "Always", "Hidden"),
        Define("SortDirection", "Ascending", "Descending"),
        Define("MouseButton", "Left", "Right", "Middle"),
        Define("ModifierKey", "Control", "Shift", "Alternate", "Super"),
        Define("DialogButton", "Okay", "Cancel", "Yes", "No", "Save", "Discard", "Close", "Retry"),
        Define("InstanceStatus", "Starting", "Running", "Stopped", "Failed"),
        Define("FileChangeKind", "Created", "Changed", "Deleted", "Renamed"),
        Define("Signal", "Interrupt", "Hangup", "Terminate", "Kill", "Stop", "Continue"),
        Define("HttpMethod", "Get", "Post", "Put", "Patch", "Delete", "Head"),
        Define("NotificationUrgency", "Low", "Normal", "Critical"),
        Define("DesktopCapability", "ListWindows", "ControlWindows", "SendInput", "CaptureScreen", "GlobalHotkeys", "Accessibility", "TrayIcon", "Notifications", "Clipboard", "DoNotDisturb"),
        Define("SessionKind", "AutoSystem", "X11", "Wayland", "Headless"),
        Define("AccessibleRole", "Window", "Dialog", "Button", "CheckBox", "RadioButton", "TextField", "Label", "Menu", "MenuItem", "List", "ListItem", "Table", "TableCell", "Tab", "TabPanel", "Slider", "ComboBox", "Link", "ToolBar", "StatusBar", "Panel", "Image", "ScrollBar", "Tree", "TreeItem", "Document", "Terminal"),
        Define("MessageBus", "Session", "System"),
        Define("InputKind", "Text", "Integer", "Decimal"),
        Define("DesktopEnvironment", "Gnome", "Kde", "Xfce", "Cinnamon", "Mate", "Sway", "Hyprland", "AutoSystem", "Other"),
        Define("Platform", "Linux"),
        Define("Architecture", "X64", "Arm64"),
    ];

    /// <summary>
    /// The keys of key events and shortcuts.
    /// </summary>
    public static readonly EnumerationType Key = Define("Key", [.. Enumerable.Range('A', 26).Select(letter => ((char)letter).ToString()), .. Enumerable.Range(0, 10).Select(digit => $"Digit{digit}"), .. Enumerable.Range(1, 24).Select(number => $"F{number}"), "Left", "Right", "Up", "Down", "Home", "End", "PageUp", "PageDown", "Insert", "Delete", "Backspace", "Enter", "Tab", "Escape", "Space", "Comma", "Period", "Slash", "Backslash", "Minus", "Equals", "Semicolon", "Quote", "Backquote", "BracketLeft", "BracketRight"]);

    /// <summary>
    /// Gets every built-in enumeration.
    /// </summary>
    public static IReadOnlyList<EnumerationType> All => all;

    /// <summary>
    /// Finds a built-in enumeration by name.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The enumeration, or <see langword="null" />.</returns>
    public static EnumerationType? Find(string name)
        => all.FirstOrDefault(type => type.Name == name);

    private static EnumerationType Define(string name, params string[] members)
    {
        EnumerationType type = new(name, members.Select(text =>
        {
            int split = text.IndexOf('=', StringComparison.Ordinal);
            return split < 0
                ? new KeyValuePair<string, ScriptValue?>(text, null)
                : new KeyValuePair<string, ScriptValue?>(text[..split], new IntegerValue(long.Parse(text[(split + 1)..], CultureInfo.InvariantCulture)));
        }));
        all.Add(type);
        return type;
    }
}
