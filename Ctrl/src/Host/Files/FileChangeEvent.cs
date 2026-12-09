namespace Markwardt.ControlScript;

/// <summary>
/// A change reported by a file watcher after coalescing.
/// </summary>
internal sealed record FileChangeEvent
{
    /// <summary>
    /// Gets the member name of <c>FileChangeKind</c>.
    /// </summary>
    public required string Kind { get; init; }

    /// <summary>
    /// Gets the absolute path that changed (the new path of a rename).
    /// </summary>
    public required string Path { get; init; }
}
