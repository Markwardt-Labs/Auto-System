namespace Markwardt.ControlScript;

/// <summary>
/// What a tray icon shows: the evaluated properties of a tray entity and its menu.
/// </summary>
internal sealed record TrayModel
{
    /// <summary>
    /// Gets the entity name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets a freedesktop icon theme name or an image path, or <see langword="null" />.
    /// </summary>
    public string? Icon { get; init; }

    /// <summary>
    /// Gets the tooltip text, or <see langword="null" />.
    /// </summary>
    public string? Tooltip { get; init; }

    /// <summary>
    /// Gets whether the icon is shown.
    /// </summary>
    public bool Visible { get; init; } = true;

    /// <summary>
    /// Gets the menu items.
    /// </summary>
    public IReadOnlyList<TrayMenuItem> Items { get; init; } = [];
}
