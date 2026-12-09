namespace Markwardt.ControlScript;

/// <summary>
/// A group of writes applied together, valid only while the reads it depends on are unchanged.
/// </summary>
internal sealed record StoreCommit
{
    /// <summary>
    /// Gets the reads that must still hold.
    /// </summary>
    public IReadOnlyList<StoreRead> Reads { get; init; } = [];

    /// <summary>
    /// Gets the writes in order.
    /// </summary>
    public required IReadOnlyList<StoreWrite> Writes { get; init; }
}
