namespace Markwardt.ControlScript;

/// <summary>
/// A stored value as the engine keeps it.
/// </summary>
internal sealed record StoreEntry
{
    /// <summary>
    /// Gets the key.
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// Gets the value as Json text.
    /// </summary>
    public required string Json { get; init; }

    /// <summary>
    /// Gets the version, which increases with every write of any key so that a recreated key never repeats one.
    /// </summary>
    public required long Version { get; init; }
}
