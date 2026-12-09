namespace Markwardt.ControlScript;

/// <summary>
/// The widget or component a style is limited to, by its own <c>for</c> or by that of a base.
/// </summary>
internal sealed record StyleRestriction
{
    /// <summary>
    /// Gets the identity compared between restrictions: the widget name, or the declaring module and name of a component.
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// Gets the name of the widget or component, without qualification.
    /// </summary>
    public required string Name { get; init; }
}
