namespace Markwardt.ControlScript;

/// <summary>
/// The declaration and uses of one symbol collected across a file and the files that import it.
/// </summary>
internal sealed record ReferenceSet
{
    /// <summary>
    /// Gets a value indicating whether the symbol was found.
    /// </summary>
    public required bool Found { get; init; }

    /// <summary>
    /// Gets the qualified name that was searched for.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the analysis of the entry file, from which the symbol was resolved.
    /// </summary>
    public required AnalysisResult Entry { get; init; }

    /// <summary>
    /// Gets the symbol in the analysis of the entry file, or null when it was not found.
    /// </summary>
    public Symbol? Symbol { get; init; }

    /// <summary>
    /// Gets the declaration and uses, de-duplicated and sorted by file and position.
    /// </summary>
    public IReadOnlyList<SymbolReference> References { get; init; } = [];

    /// <summary>
    /// Gets the member accesses and named arguments of the same name whose owner is unknown, which might be uses.
    /// </summary>
    public IReadOnlyList<UncertainUse> Uncertain { get; init; } = [];

    /// <summary>
    /// Gets the analyzed modules by path across all the analyses, so that the text of a file can be found.
    /// </summary>
    public IReadOnlyDictionary<string, ModuleInfo> Modules { get; init; } = new Dictionary<string, ModuleInfo>();

    /// <summary>
    /// Gets the names closest to the one that was not found.
    /// </summary>
    public IReadOnlyList<string> Candidates { get; init; } = [];

    /// <summary>
    /// Gets importer files that have syntax errors and could not be searched.
    /// </summary>
    public IReadOnlyList<string> Skipped { get; init; } = [];
}
