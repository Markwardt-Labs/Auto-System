namespace Markwardt.ControlScript;

/// <summary>
/// The reads and buffered writes of one running <c>DataStore.Transaction</c> attempt.
/// </summary>
internal sealed class StoreTransaction
{
    /// <summary>
    /// Gets the versions seen by the reads, which must still hold at commit.
    /// </summary>
    public Dictionary<string, long?> Reads { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets the writes buffered until commit, in the order of first write; a <see langword="null" /> value removes the key.
    /// </summary>
    public OrderedDictionary<string, string?> Writes { get; } = new(StringComparer.Ordinal);
}
