namespace Markwardt.ControlScript;

/// <summary>
/// The services and shared facts that every module check of one analysis run uses.
/// </summary>
internal sealed class AnalysisServices
{
    /// <summary>
    /// Gets the built-in registry.
    /// </summary>
    public required IBuiltinRegistry Registry { get; init; }

    /// <summary>
    /// Gets the widget catalog.
    /// </summary>
    public required IWidgetCatalog Widgets { get; init; }

    /// <summary>
    /// Gets the library catalog.
    /// </summary>
    public required ILibraryCatalog Library { get; init; }

    /// <summary>
    /// Gets the catalog of style parts.
    /// </summary>
    public required IStylePartCatalog StyleParts { get; init; }

    /// <summary>
    /// Gets the validator for style parts and style use.
    /// </summary>
    public required IStyleValidator StyleValidator { get; init; }

    /// <summary>
    /// Gets the protected built-in names.
    /// </summary>
    public required IProtectedNames Protected { get; init; }

    /// <summary>
    /// Gets the syntax walker.
    /// </summary>
    public required ISyntaxWalker Walker { get; init; }

    /// <summary>
    /// Gets the rule that says whether a component has one fixed root, shared with the runtime.
    /// </summary>
    public required IComponentRootRule ComponentRoots { get; init; }

    /// <summary>
    /// Gets the diagnostic codes.
    /// </summary>
    public AnalysisCodes Codes { get; } = new();

    /// <summary>
    /// Gets the functions whose results carry untrusted text, found by an earlier pass, keyed by the function syntax.
    /// </summary>
    public Dictionary<SyntaxNode, bool> TaintedFunctions { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Gets the functions known to be impure in bindings, found by an earlier pass, keyed by the function syntax.
    /// </summary>
    public Dictionary<SyntaxNode, string> ImpureFunctions { get; } = new(ReferenceEqualityComparer.Instance);
}
