namespace Markwardt.ControlScript;

/// <summary>
/// An `import` of a whole module, of chosen names, or of the type styles of a module.
/// </summary>
internal sealed record ImportSyntax : StatementSyntax
{
    /// <summary>
    /// The import path string.
    /// </summary>
    public required string Path { get; init; }

    /// <summary>
    /// The namespace name after `as` for a whole-module import.
    /// </summary>
    public string? Alias { get; init; }

    /// <summary>
    /// The imported names of the `from` form.
    /// </summary>
    public IReadOnlyList<ImportNameSyntax> Names { get; init; } = [];

    /// <summary>
    /// True for `import styles from "path"`, which requests the type styles of the module and imports no names, so <see cref="Alias" /> and <see cref="Names" /> are empty.
    /// </summary>
    public bool IsStyleRequest { get; init; }
}
