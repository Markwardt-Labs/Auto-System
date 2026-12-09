namespace Markwardt.ControlScript;

/// <summary>
/// Gathers the diagnostics reported while a source text is processed.
/// </summary>
internal interface IDiagnosticCollector
{
    /// <summary>
    /// Gets the diagnostics reported so far, in the order they were added.
    /// </summary>
    IReadOnlyList<Diagnostic> Diagnostics { get; }

    /// <summary>
    /// Gets a value telling whether an error has been reported.
    /// </summary>
    bool HasErrors { get; }

    /// <summary>
    /// Adds a diagnostic.
    /// </summary>
    /// <param name="diagnostic">The diagnostic.</param>
    void Add(Diagnostic diagnostic);
}

/// <inheritdoc />
internal sealed class DiagnosticCollector : IDiagnosticCollector
{
    private readonly List<Diagnostic> diagnostics = [];

    /// <inheritdoc />
    public IReadOnlyList<Diagnostic> Diagnostics => diagnostics;

    /// <inheritdoc />
    public bool HasErrors => diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

    /// <inheritdoc />
    public void Add(Diagnostic diagnostic)
        => diagnostics.Add(diagnostic);
}
