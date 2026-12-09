namespace Markwardt.ControlScript;

/// <summary>
/// One entry of a tray menu: an item, a separator, or a submenu.
/// </summary>
internal sealed record TrayMenuItem
{
    /// <summary>
    /// Gets the identifier that events refer to, a path of indexes such as <c>2</c> or <c>3.1</c>.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Gets the label; empty for a separator.
    /// </summary>
    public string Label { get; init; } = string.Empty;

    /// <summary>
    /// Gets whether the entry is a separator.
    /// </summary>
    public bool IsSeparator { get; init; }

    /// <summary>
    /// Gets whether the entry can be activated.
    /// </summary>
    public bool Enabled { get; init; } = true;

    /// <summary>
    /// Gets whether the entry is shown.
    /// </summary>
    public bool Visible { get; init; } = true;

    /// <summary>
    /// Gets whether the entry shows a check mark, or <see langword="null" /> when it has none.
    /// </summary>
    public bool? Checked { get; init; }

    /// <summary>
    /// Gets the entries of a submenu.
    /// </summary>
    public IReadOnlyList<TrayMenuItem> Children { get; init; } = [];
}
