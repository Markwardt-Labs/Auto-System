namespace Markwardt.ControlScript;

/// <summary>
/// One event of a widget and the fields of its payload.
/// </summary>
internal sealed record UiWidgetEventInfo
{
    /// <summary>
    /// Gets the event name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the payload fields, which are the parameters of the <c>on</c> form.
    /// </summary>
    public IReadOnlyList<string> Fields { get; init; } = [];

    /// <summary>
    /// Gets whether the event bubbles from the target to its ancestors.
    /// </summary>
    public bool Bubbles { get; init; }
}
