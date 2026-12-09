namespace Markwardt.ControlScript;

/// <summary>
/// Something the user did to a tray icon.
/// </summary>
internal sealed record TrayEvent
{
    /// <summary>
    /// Gets what happened.
    /// </summary>
    public required TrayEventKind Kind { get; init; }

    /// <summary>
    /// Gets the identifier of the activated menu entry for <see cref="TrayEventKind.MenuItem"/>.
    /// </summary>
    public string? ItemId { get; init; }

    /// <summary>
    /// Gets the scroll amount for <see cref="TrayEventKind.Scroll"/>.
    /// </summary>
    public int Delta { get; init; }
}
