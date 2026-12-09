namespace Markwardt.ControlScript;

/// <summary>
/// The outcome of parsing a source text: a tree, possibly partial, and the diagnostics found.
/// </summary>
internal sealed record ParseResult
{
    /// <summary>
    /// The syntax tree. It holds every construct that was parsed before an error, so it is never null.
    /// </summary>
    public required RootSyntax Tree { get; init; }

    /// <summary>
    /// The diagnostics sorted by position, empty for valid input.
    /// </summary>
    public required IReadOnlyList<Diagnostic> Diagnostics { get; init; }

    /// <summary>
    /// Gets a value telling whether any error was found.
    /// </summary>
    public bool HasErrors => Diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
}
