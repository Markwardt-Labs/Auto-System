namespace Markwardt.ControlScript;

/// <summary>
/// Identifies a stored state.
/// </summary>
internal sealed record StateKey
{
    /// <summary>
    /// Gets how the state is stored.
    /// </summary>
    public required StateStorageKind Kind { get; init; }

    /// <summary>
    /// Gets the key: the state name for a persisted state, the string literal for a shared one.
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// Gets the former name given with <c>formerly</c>, or <see langword="null" />.
    /// </summary>
    public string? FormerKey { get; init; }
}
