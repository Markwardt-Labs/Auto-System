namespace Markwardt.ControlScript;

/// <summary>
/// What the runtime knows about one built-in widget: its scene kind, primary argument, properties, events and default event.
/// </summary>
internal sealed record UiWidgetInfo
{
    /// <summary>
    /// Gets the widget name as written in scripts.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the scene kind.
    /// </summary>
    public required SceneWidgetKind Kind { get; init; }

    /// <summary>
    /// Gets the name of the property the primary argument sets, or <see langword="null" /> when the widget has none.
    /// </summary>
    public string? Primary { get; init; }

    /// <summary>
    /// Gets the event a <c>=&gt;</c> on the node line handles, or <see langword="null" />.
    /// </summary>
    public string? DefaultEvent { get; init; }

    /// <summary>
    /// Gets the properties by name.
    /// </summary>
    public required IReadOnlyDictionary<string, UiWidgetPropertyInfo> Properties { get; init; }

    /// <summary>
    /// Gets the events by name.
    /// </summary>
    public required IReadOnlyDictionary<string, UiWidgetEventInfo> Events { get; init; }

    /// <summary>
    /// Finds a property.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <returns>The property, or <see langword="null" />.</returns>
    public UiWidgetPropertyInfo? Property(string name)
        => Properties.GetValueOrDefault(name);
}
