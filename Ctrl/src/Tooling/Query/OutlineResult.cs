namespace Markwardt.ControlScript;

/// <summary>
/// The structure of a file without its bodies.
/// </summary>
internal sealed record OutlineResult
{
    /// <summary>
    /// Gets the file.
    /// </summary>
    public required string File { get; init; }

    /// <summary>
    /// Gets the imports with the names they add.
    /// </summary>
    public required IReadOnlyList<OutlineImport> Imports { get; init; }

    /// <summary>
    /// Gets the entities and declarations in source order.
    /// </summary>
    public required IReadOnlyList<OutlineEntry> Entries { get; init; }

    /// <summary>
    /// Gets the syntax errors that prevented a complete outline, or an empty list.
    /// </summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; init; } = [];
}
