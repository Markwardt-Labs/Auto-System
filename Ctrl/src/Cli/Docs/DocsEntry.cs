namespace Markwardt.ControlScript;

/// <summary>
/// One line of generated documentation.
/// </summary>
internal sealed record DocsEntry
{
    /// <summary>
    /// Gets the entry kind: <c>function</c>, <c>method</c>, <c>property</c>, <c>enumeration</c>, <c>record</c>, <c>widget</c>, <c>widget-property</c>, <c>widget-event</c> or <c>namespace</c>.
    /// </summary>
    public required string Kind { get; init; }

    /// <summary>
    /// Gets the namespace, type or widget the entry belongs to, empty for a global.
    /// </summary>
    public required string Owner { get; init; }

    /// <summary>
    /// Gets the name of the entry.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the signature or declaration text.
    /// </summary>
    public required string Signature { get; init; }

    /// <summary>
    /// Gets the one-line description.
    /// </summary>
    public string Summary { get; init; } = string.Empty;
}
