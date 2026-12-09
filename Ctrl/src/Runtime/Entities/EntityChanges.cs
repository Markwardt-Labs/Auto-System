namespace Markwardt.ControlScript;

/// <summary>
/// The entities a reload added and removed.
/// </summary>
internal sealed record EntityChanges
{
    /// <summary>
    /// Gets the entities (<c>Kind Name</c>) that exist only in the new version.
    /// </summary>
    public IReadOnlyList<string> Added { get; init; } = [];

    /// <summary>
    /// Gets the entities (<c>Kind Name</c>) that exist only in the old version.
    /// </summary>
    public IReadOnlyList<string> Removed { get; init; } = [];
}
