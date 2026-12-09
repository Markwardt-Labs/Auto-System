namespace Markwardt.ControlScript;

/// <summary>
/// An import of a module with the module it resolved to.
/// </summary>
internal sealed record ImportInfo
{
    /// <summary>
    /// Gets the import statement.
    /// </summary>
    public required ImportSyntax Syntax { get; init; }

    /// <summary>
    /// Gets the span of the path string.
    /// </summary>
    public required SourceSpan PathSpan { get; init; }

    /// <summary>
    /// Gets the module the import resolved to, or null when it did not resolve.
    /// </summary>
    public ModuleInfo? Module { get; init; }

    /// <summary>
    /// Gets a value indicating whether the problem with this import, if any, was already reported while loading the module graph.
    /// </summary>
    public bool Reported { get; init; }
}
