namespace Markwardt.ControlScript;

/// <summary>
/// A desktop notification.
/// </summary>
internal sealed record Notification
{
    /// <summary>
    /// Gets the title.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// Gets the body text.
    /// </summary>
    public string Body { get; init; } = string.Empty;

    /// <summary>
    /// Gets the urgency, <c>Low</c>, <c>Normal</c> or <c>Critical</c>.
    /// </summary>
    public string Urgency { get; init; } = "Normal";

    /// <summary>
    /// Gets the icon name or image path, or <see langword="null" />.
    /// </summary>
    public string? Icon { get; init; }
}
