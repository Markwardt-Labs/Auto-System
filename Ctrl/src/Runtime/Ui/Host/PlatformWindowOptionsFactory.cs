namespace Markwardt.ControlScript;

/// <summary>
/// Derives the settings a platform window is created with from the window properties a window instance evaluated.
/// </summary>
internal interface IPlatformWindowOptionsFactory
{
    /// <summary>
    /// Gets whether an approval is pending, which makes <c>AlwaysOnTop</c> and <c>FullScreen</c> ineffective so a script window cannot cover the approval.
    /// </summary>
    bool IsApprovalPending { get; }

    /// <summary>
    /// Creates the settings of a window.
    /// </summary>
    /// <param name="window">The window instance.</param>
    /// <param name="parent">The platform window of the owning window of a dialog or popup, or <see langword="null" />.</param>
    /// <returns>The settings.</returns>
    PlatformWindowOptions Create(IWindowInstance window, IPlatformWindow? parent);
}

/// <inheritdoc />
/// <param name="approvalPending">Tells whether an approval is pending, or <see langword="null" /> for never.</param>
internal sealed class PlatformWindowOptionsFactory(Func<bool>? approvalPending = null) : IPlatformWindowOptionsFactory
{
    /// <inheritdoc />
    public bool IsApprovalPending => approvalPending?.Invoke() == true;

    /// <inheritdoc />
    public PlatformWindowOptions Create(IWindowInstance window, IPlatformWindow? parent)
    {
        ConcurrentDictionary<string, ScriptValue> values = window.Values;
        WindowKind kind = values.GetValueOrDefault("Kind") is EnumerationMember member && Enum.TryParse(member.Name, out WindowKind parsed) ? parsed : WindowKind.Normal;
        string? icon = values.GetValueOrDefault("Icon") is TextValue path ? Path.GetFullPath(Path.Combine(Path.GetDirectoryName(window.Definition.ModulePath) ?? string.Empty, path.Text)) : null;
        return new PlatformWindowOptions
        {
            Title = window.Title,
            Width = Whole(values, "Width") ?? 640,
            Height = Whole(values, "Height") ?? 480,
            MinimumWidth = Whole(values, "MinimumWidth"),
            MinimumHeight = Whole(values, "MinimumHeight"),
            MaximumWidth = Whole(values, "MaximumWidth"),
            MaximumHeight = Whole(values, "MaximumHeight"),
            Resizable = Flag(values, "Resizable", true),
            Decorated = Flag(values, "Decorated", true) && kind != WindowKind.Popup,
            Transparent = Flag(values, "Transparent", false),
            AlwaysOnTop = Flag(values, "AlwaysOnTop", false) && !IsApprovalPending,
            FullScreen = Flag(values, "FullScreen", false) && !IsApprovalPending,
            Kind = kind,
            IconPath = icon,
            Parent = parent,
        };
    }

    private int? Whole(ConcurrentDictionary<string, ScriptValue> values, string name)
        => values.GetValueOrDefault(name) switch
        {
            IntegerValue integer => (int)integer.Value,
            NumberValue number => (int)number.Value,
            _ => null,
        };

    private bool Flag(ConcurrentDictionary<string, ScriptValue> values, string name, bool fallback)
        => values.GetValueOrDefault(name) is ConditionValue boolean ? boolean.Value : fallback;
}
