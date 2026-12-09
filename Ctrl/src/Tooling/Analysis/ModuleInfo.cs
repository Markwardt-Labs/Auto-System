namespace Markwardt.ControlScript;

/// <summary>
/// One analyzed module: its source, its imports, its declarations and every use of every name.
/// </summary>
/// <param name="path">The module path.</param>
/// <param name="parsed">The parsed source.</param>
internal sealed class ModuleInfo(string path, ParsedSource parsed)
{
    /// <summary>
    /// Gets the path of the module.
    /// </summary>
    public string Path { get; } = path;

    /// <summary>
    /// Gets the parsed source.
    /// </summary>
    public ParsedSource Parsed { get; } = parsed;

    /// <summary>
    /// Gets the imports in source order.
    /// </summary>
    public List<ImportInfo> Imports { get; } = [];

    /// <summary>
    /// Gets the top-level declarations by name, including names that imports bring in.
    /// </summary>
    public Dictionary<string, Symbol> TopLevel { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets every symbol the module declares.
    /// </summary>
    public List<Symbol> Symbols { get; } = [];

    /// <summary>
    /// Gets every reference in the module, declarations included.
    /// </summary>
    public List<SymbolReference> References { get; } = [];

    /// <summary>
    /// Gets the diagnostics of the module, parse diagnostics first.
    /// </summary>
    public List<Diagnostic> Diagnostics { get; } = [];

    /// <summary>
    /// Gets the permissions the module's calls need, whether or not the module is reachable.
    /// </summary>
    public List<PermissionNeed> Needs { get; } = [];

    /// <summary>
    /// Gets the declared permissions of the application entity, or null when the module declares none.
    /// </summary>
    public List<string>? DeclaredPermissions { get; set; }

    /// <summary>
    /// Gets the span of the declared permission list, or null when there is none.
    /// </summary>
    public SourceSpan? PermissionListSpan { get; set; }

    /// <summary>
    /// Gets the functions the module's code calls, by calling function name, for reachability.
    /// </summary>
    public Dictionary<Symbol, List<Symbol>> Calls { get; } = [];

    /// <summary>
    /// Gets the needs of each function body.
    /// </summary>
    public Dictionary<Symbol, List<PermissionNeed>> FunctionNeeds { get; } = [];

    /// <summary>
    /// Gets the needs of the code that runs at top level, in handlers and in entities rather than inside functions.
    /// </summary>
    public List<PermissionNeed> RootNeeds { get; } = [];

    /// <summary>
    /// Gets the functions called from code that is not inside a function.
    /// </summary>
    public List<Symbol> RootCalls { get; } = [];

    /// <summary>
    /// Gets the names that do not fit the casing of what they declare, which the analyzer turns into diagnostics once every module is known.
    /// </summary>
    public List<CasingIssue> CasingIssues { get; } = [];

    /// <summary>
    /// Gets the member accesses and named arguments whose owner could not be determined.
    /// </summary>
    public List<UncertainUse> UncertainMembers { get; } = [];

    /// <summary>
    /// Gets the exported symbols, which are the top-level symbols declared here that are not private.
    /// </summary>
    public IEnumerable<Symbol> Exports => TopLevel.Values.Where(symbol => symbol.Kind != SymbolKind.Import && !symbol.IsPrivate && symbol.Module == Path);
}
