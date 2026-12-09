namespace Markwardt.ControlScript;

/// <summary>
/// A change of the data store, as delivered by the change feed.
/// </summary>
internal sealed record StoreChangeEvent
{
    /// <summary>
    /// Gets the key.
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// Gets the member name of <c>StoreChangeKind</c>: <c>Set</c> or <c>Removed</c>.
    /// </summary>
    public required string Kind { get; init; }

    /// <summary>
    /// Gets the new value as Json text, or <see langword="null" /> for a removal.
    /// </summary>
    public string? Json { get; init; }

    /// <summary>
    /// Gets the name of the instance that wrote it.
    /// </summary>
    public required string Writer { get; init; }
}
