namespace Markwardt.ControlScript;

/// <summary>
/// What the analyzer knows about a built-in widget, taken from the widget tables of the library documentation.
/// </summary>
internal sealed record WidgetInfo
{
    /// <summary>
    /// Gets the widget name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the property that the primary argument sets, or null when the widget takes none.
    /// </summary>
    public string? Primary { get; init; }

    /// <summary>
    /// Gets the properties of the widget itself with their expected types, written as a type name such as <c>Condition</c>, <c>Number</c>, <c>Text</c>, <c>Length</c>, <c>Any</c> or an enumeration name.
    /// </summary>
    public IReadOnlyDictionary<string, string> Properties { get; init; } = new Dictionary<string, string>();

    /// <summary>
    /// Gets the events the widget emits besides the common ones.
    /// </summary>
    public IReadOnlyList<string> Events { get; init; } = [];

    /// <summary>
    /// Gets the default event of a node line ending in a handler, or null.
    /// </summary>
    public string? DefaultEvent { get; init; }
}
