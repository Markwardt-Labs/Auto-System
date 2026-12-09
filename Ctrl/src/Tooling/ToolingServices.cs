namespace Markwardt.ControlScript;

/// <summary>
/// The language tooling behind the <c>check</c>, <c>fix</c>, <c>fmt</c>, <c>outline</c>, <c>show</c>, <c>usages</c>, <c>rename</c> and <c>edit</c> commands, wired together.
/// </summary>
internal interface IToolingServices
{
    /// <summary>
    /// Gets the static analyzer.
    /// </summary>
    IAnalyzer Analyzer { get; }

    /// <summary>
    /// Gets the formatter.
    /// </summary>
    IFormatter Formatter { get; }

    /// <summary>
    /// Gets the fixer.
    /// </summary>
    IFixer Fixer { get; }

    /// <summary>
    /// Gets the outliner.
    /// </summary>
    IOutliner Outliner { get; }

    /// <summary>
    /// Gets the shower.
    /// </summary>
    IShower Shower { get; }

    /// <summary>
    /// Gets the usage finder.
    /// </summary>
    IUsageFinder Usages { get; }

    /// <summary>
    /// Gets the renamer.
    /// </summary>
    IRenamer Renamer { get; }

    /// <summary>
    /// Gets the structural editor.
    /// </summary>
    IEditor Editor { get; }

    /// <summary>
    /// Gets the diagnostic renderer.
    /// </summary>
    IDiagnosticRenderer Diagnostics { get; }

    /// <summary>
    /// Gets the renderer of query results.
    /// </summary>
    IQueryRenderer Queries { get; }

    /// <summary>
    /// Gets the utility that applies text edits atomically.
    /// </summary>
    ITextEdits Edits { get; }

    /// <summary>
    /// Gets the writer that replaces several files all or nothing.
    /// </summary>
    IFileCommitter Committer { get; }

    /// <summary>
    /// Creates the tooling services.
    /// </summary>
    internal interface IFactory
    {
        /// <summary>
        /// Creates the services.
        /// </summary>
        /// <param name="registry">The registry of built-ins that names are resolved against.</param>
        /// <param name="source">Where module files are read from.</param>
        /// <param name="catalog">Finds the files that may import another file.</param>
        /// <returns>The services.</returns>
        IToolingServices Create(IBuiltinRegistry registry, IModuleSource source, IScriptCatalog catalog);
    }

    /// <inheritdoc />
    internal sealed class Factory : IFactory
    {
        /// <inheritdoc />
        public IToolingServices Create(IBuiltinRegistry registry, IModuleSource source, IScriptCatalog catalog)
            => new ToolingServices(registry, source, catalog);
    }
}

/// <inheritdoc />
internal sealed class ToolingServices : IToolingServices
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ToolingServices" /> class.
    /// </summary>
    /// <param name="registry">The registry of built-ins that names are resolved against.</param>
    /// <param name="source">Where module files are read from.</param>
    /// <param name="catalog">Finds the files that may import another file.</param>
    public ToolingServices(IBuiltinRegistry registry, IModuleSource source, IScriptCatalog catalog)
    {
        ISyntaxWalker walker = new SyntaxWalker();
        ISourceReader reader = new SourceReader(new ISourceParser.Factory().Create(), new Lexer(new LayoutPass()), walker);
        IWidgetCatalog widgets = new WidgetCatalog();
        ILibraryCatalog library = new LibraryCatalog();
        IStylePartCatalog parts = new StylePartCatalog();
        IProtectedNames protectedNames = new ProtectedNameCatalog(registry, widgets);
        Edits = new TextEdits();
        Analyzer = new Analyzer(registry, widgets, library, parts, new StyleValidator(parts), reader, walker, source, new ImportResolver(source, new SystemPathContext()), protectedNames);
        Formatter = new Formatter(reader, new SyntaxComparer(), new DocBuilder(), new DocPrinter());
        Fixer = new Fixer(Analyzer, Edits);
        ITargetFinder targets = new TargetFinder();
        ISymbolLocator locator = new SymbolLocator();
        IReferenceIndex index = new ReferenceIndex(Analyzer, locator, catalog, source);
        Outliner = new Outliner(Analyzer, targets, walker);
        Usages = new UsageFinder(index);
        Shower = new Shower(Analyzer, targets, locator, Usages);
        Renamer = new Renamer(index, Analyzer, protectedNames, library, walker, Edits);
        Editor = new Editor(Analyzer, targets, Formatter, Edits, source, walker);
        Diagnostics = new DiagnosticRenderer();
        Queries = new QueryRenderer(Edits);
        Committer = new FileCommitter();
    }

    /// <inheritdoc />
    public IAnalyzer Analyzer { get; }

    /// <inheritdoc />
    public IFormatter Formatter { get; }

    /// <inheritdoc />
    public IFixer Fixer { get; }

    /// <inheritdoc />
    public IOutliner Outliner { get; }

    /// <inheritdoc />
    public IShower Shower { get; }

    /// <inheritdoc />
    public IUsageFinder Usages { get; }

    /// <inheritdoc />
    public IRenamer Renamer { get; }

    /// <inheritdoc />
    public IEditor Editor { get; }

    /// <inheritdoc />
    public IDiagnosticRenderer Diagnostics { get; }

    /// <inheritdoc />
    public IQueryRenderer Queries { get; }

    /// <inheritdoc />
    public ITextEdits Edits { get; }

    /// <inheritdoc />
    public IFileCommitter Committer { get; }
}
