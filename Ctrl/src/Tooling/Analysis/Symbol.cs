namespace Markwardt.ControlScript;

/// <summary>
/// A declared name with where it is declared and how it is used.
/// </summary>
internal sealed class Symbol
{
    /// <summary>
    /// Gets the name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets what the symbol declares.
    /// </summary>
    public required SymbolKind Kind { get; init; }

    /// <summary>
    /// Gets the path of the module that declares it.
    /// </summary>
    public required string Module { get; init; }

    /// <summary>
    /// Gets the span of the declared name.
    /// </summary>
    public required SourceSpan NameSpan { get; init; }

    /// <summary>
    /// Gets the declaring syntax node, or null for built-in symbols.
    /// </summary>
    public SyntaxNode? Syntax { get; init; }

    /// <summary>
    /// Gets the symbol this one belongs to, such as the record of a field.
    /// </summary>
    public Symbol? Parent { get; init; }

    /// <summary>
    /// Gets a value indicating whether the declaration is private to its module.
    /// </summary>
    public bool IsPrivate { get; init; }

    /// <summary>
    /// Gets or sets the type of the value, or of the result for functions.
    /// </summary>
    public StaticType Type { get; set; } = StaticType.Unknown;

    /// <summary>
    /// Gets or sets a value indicating whether the symbol was declared with <c>constant</c>.
    /// </summary>
    public bool IsConstant { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the symbol is read anywhere.
    /// </summary>
    public bool IsRead { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the symbol is assigned anywhere after its declaration.
    /// </summary>
    public bool IsWritten { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether untrusted text may be stored in the symbol, or returned by it for functions.
    /// </summary>
    public bool IsTainted { get; set; }

    /// <summary>
    /// Gets or sets the symbol an import refers to.
    /// </summary>
    public Symbol? Target { get; set; }

    /// <summary>
    /// Gets or sets the module whose exports a namespace stands for.
    /// </summary>
    public ModuleInfo? Source { get; set; }

    /// <summary>
    /// Gets or sets what a style amounts to with its bases, once the module that declares it has been checked.
    /// </summary>
    public StyleFacts? Style { get; set; }

    /// <summary>
    /// Gets or sets what the source of a component says about its root, once the module that declares it has been checked.
    /// </summary>
    public ComponentRoot? Root { get; set; }

    /// <summary>
    /// Gets the components that a window or component writes as nodes in its body.
    /// </summary>
    public List<Symbol> Uses { get; } = [];

    /// <summary>
    /// Gets the components that every instance of this component creates, with where each is written.
    /// </summary>
    public List<(Symbol Component, SourceSpan Span)> AlwaysContains { get; } = [];

    /// <summary>
    /// Gets or sets the child symbols that are reachable with a dot, such as fields, members and named nodes.
    /// </summary>
    public Dictionary<string, Symbol> Members { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets the symbol with imports followed to their target.
    /// </summary>
    public Symbol Resolved => Target?.Resolved ?? this;

    /// <summary>
    /// Gets the qualified name, such as <c>TodoItem.Done</c>.
    /// </summary>
    public string QualifiedName => Parent is null ? Name : $"{Parent.QualifiedName}.{Name}";
}
