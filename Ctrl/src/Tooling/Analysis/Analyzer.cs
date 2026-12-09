namespace Markwardt.ControlScript;

/// <summary>
/// Analyzes a script file and the modules it imports without running anything.
/// </summary>
internal interface IAnalyzer
{
    /// <summary>
    /// Analyzes a file read from the module source.
    /// </summary>
    /// <param name="path">The absolute path of the entry file.</param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <param name="cancellation">Cancels the analysis.</param>
    /// <returns>The diagnostics, the analyzed modules and the permission report.</returns>
    ValueTask<AnalysisResult> Analyze(string path, AnalysisOptions? options = null, CancellationToken cancellation = default);

    /// <summary>
    /// Analyzes entry text that has not been saved, reading its imports from the module source.
    /// </summary>
    /// <param name="path">The absolute path the text belongs to.</param>
    /// <param name="text">The text of the entry file.</param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <param name="cancellation">Cancels the analysis.</param>
    /// <returns>The diagnostics, the analyzed modules and the permission report.</returns>
    ValueTask<AnalysisResult> Analyze(string path, string text, AnalysisOptions? options = null, CancellationToken cancellation = default);

    /// <summary>
    /// Creates analyzers.
    /// </summary>
    internal interface IFactory
    {
        /// <summary>
        /// Creates an analyzer with the standard catalogs.
        /// </summary>
        /// <param name="registry">The registry of built-ins that names are resolved against.</param>
        /// <param name="source">Where module files are read from.</param>
        /// <returns>The analyzer.</returns>
        IAnalyzer Create(IBuiltinRegistry registry, IModuleSource source);
    }

    /// <inheritdoc />
    internal sealed class Factory : IFactory
    {
        /// <inheritdoc />
        public IAnalyzer Create(IBuiltinRegistry registry, IModuleSource source)
        {
            IStylePartCatalog parts = new StylePartCatalog();
            IWidgetCatalog widgetCatalog = new WidgetCatalog();
            ISyntaxWalker walker = new SyntaxWalker();
            ISourceReader reader = new SourceReader(new ISourceParser.Factory().Create(), new Lexer(new LayoutPass()), walker);
            return new Analyzer(registry, widgetCatalog, new LibraryCatalog(), parts, new StyleValidator(parts), reader, walker, source, new ImportResolver(source, new SystemPathContext()), new ProtectedNameCatalog(registry, widgetCatalog));
        }
    }
}

/// <inheritdoc />
internal sealed class Analyzer(
    IBuiltinRegistry registry,
    IWidgetCatalog widgets,
    ILibraryCatalog library,
    IStylePartCatalog styleParts,
    IStyleValidator styleValidator,
    ISourceReader reader,
    ISyntaxWalker walker,
    IModuleSource source,
    IImportResolver resolver,
    IProtectedNames protectedNames) : IAnalyzer
{
    private readonly AnalysisCodes codes = new();

    /// <inheritdoc />
    public async ValueTask<AnalysisResult> Analyze(string path, AnalysisOptions? options = null, CancellationToken cancellation = default)
        => await Run(path, null, options ?? new(), cancellation);

    /// <inheritdoc />
    public async ValueTask<AnalysisResult> Analyze(string path, string text, AnalysisOptions? options = null, CancellationToken cancellation = default)
        => await Run(path, text, options ?? new(), cancellation);

    private async ValueTask<AnalysisResult> Run(string path, string? text, AnalysisOptions options, CancellationToken cancellation = default)
    {
        string full = Path.GetFullPath(path);
        Dictionary<string, ModuleInfo> modules = new(StringComparer.Ordinal);
        List<ModuleInfo> order = [];
        List<Diagnostic> loadDiagnostics = [];
        ModuleInfo? entry = await Load(full, text, modules, order, [], options, loadDiagnostics, cancellation);
        if (entry is null)
        {
            ModuleInfo missing = new(full, reader.Read(full, string.Empty));
            return new()
            {
                Diagnostics = [new() { Code = codes.BadImport, Message = $"cannot read the file {full}", Span = missing.Parsed.Source.GetSpan(0, 0) }],
                Modules = [missing],
                Permissions = new() { Needs = [] },
            };
        }

        AnalysisServices services = new()
        {
            Registry = registry,
            Widgets = widgets,
            Library = library,
            StyleParts = styleParts,
            StyleValidator = styleValidator,
            Protected = protectedNames,
            Walker = walker,
            ComponentRoots = new ComponentRootRule(),
        };
        List<ModuleInfo> checkable = [.. order.Where(module => !module.Parsed.HasErrors && module.Parsed.Tree is not null)];
        for (int round = 0, known = -1; round < 8 && known != services.ImpureFunctions.Count + services.TaintedFunctions.Count; round++)
        {
            known = services.ImpureFunctions.Count + services.TaintedFunctions.Count;
            foreach (ModuleInfo module in checkable)
            {
                new ModuleChecker(services, module, false).Run();
            }
        }

        List<Diagnostic> diagnostics = [.. loadDiagnostics];
        foreach (ModuleInfo module in order)
        {
            diagnostics.AddRange(module.Parsed.Diagnostics);
        }

        foreach (ModuleInfo module in checkable)
        {
            ModuleChecker checker = new(services, module, true);
            checker.Run();
            module.Diagnostics.Clear();
            module.Diagnostics.AddRange(checker.Diagnostics);
            diagnostics.AddRange(checker.Diagnostics);
        }

        PermissionReport report = new() { Needs = [.. order.SelectMany(module => module.Needs)], Declared = entry.DeclaredPermissions };
        diagnostics.AddRange(ReportPermissions(report));
        IEnumerable<Diagnostic> kept = options.IncludeWarnings ? diagnostics : diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        return new()
        {
            Diagnostics = [.. kept
                .DistinctBy(diagnostic => (diagnostic.Code, diagnostic.Span.File, diagnostic.Span.Start.Offset, diagnostic.Span.End.Offset, diagnostic.Message))
                .OrderBy(diagnostic => diagnostic.Span.File, StringComparer.Ordinal)
                .ThenBy(diagnostic => diagnostic.Span.Start.Offset)
                .ThenBy(diagnostic => diagnostic.Code, StringComparer.Ordinal)],
            Modules = [entry, .. order.Where(module => !ReferenceEquals(module, entry))],
            Permissions = report,
        };
    }

    private IEnumerable<Diagnostic> ReportPermissions(PermissionReport report)
    {
        if (report.Declared is null)
        {
            yield break;
        }

        foreach (PermissionNeed need in report.Needs.Where(need => !report.Declared.Contains(need.Permission)))
        {
            yield return new()
            {
                Code = codes.MissingPermission,
                Severity = DiagnosticSeverity.Warning,
                Message = $"{need.Source} needs the permission {need.Permission}, which the application does not declare",
                Span = need.Span,
                Hint = $"add Permission.{need.Permission} to the Permissions of the application, or the call throws PermissionError",
            };
        }
    }

    private async ValueTask<ModuleInfo?> Load(
        string path,
        string? overrideText,
        Dictionary<string, ModuleInfo> modules,
        List<ModuleInfo> order,
        List<string> stack,
        AnalysisOptions options,
        List<Diagnostic> diagnostics,
        CancellationToken cancellation = default)
    {
        string content;
        if (overrideText is not null)
        {
            content = overrideText;
        }
        else if (options.Overlays is { } overlays && overlays.TryGetValue(path, out string? overlay))
        {
            content = overlay;
        }
        else
        {
            ReadOnlyMemory<byte>? bytes = await source.Read(path, cancellation);
            if (bytes is null)
            {
                return null;
            }

            ReadOnlySpan<byte> span = bytes.Value.Span;
            content = new UTF8Encoding(false).GetString(span.StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }) ? span[3..] : span);
        }

        ParsedSource parsed = reader.Read(path, content);
        ModuleInfo module = new(path, parsed);
        modules[path] = module;
        stack.Add(path);
        if (parsed.Tree is { } tree)
        {
            foreach (ImportSyntax syntax in tree.Statements.OfType<ImportSyntax>())
            {
                SourceSpan pathSpan = ImportPathSpan(parsed, syntax);
                int before = diagnostics.Count;
                ModuleInfo? target = await ResolveImport(path, syntax, pathSpan, modules, order, stack, options, diagnostics, cancellation);
                module.Imports.Add(new() { Syntax = syntax, PathSpan = pathSpan, Module = target, Reported = diagnostics.Count > before });
            }
        }

        stack.RemoveAt(stack.Count - 1);
        order.Add(module);
        return module;
    }

    private async ValueTask<ModuleInfo?> ResolveImport(
        string importer,
        ImportSyntax syntax,
        SourceSpan pathSpan,
        Dictionary<string, ModuleInfo> modules,
        List<ModuleInfo> order,
        List<string> stack,
        AnalysisOptions options,
        List<Diagnostic> diagnostics,
        CancellationToken cancellation = default)
    {
        IReadOnlyList<string> candidates;
        try
        {
            candidates = await resolver.Candidates(syntax.Path, importer, options.LibraryDirectory, cancellation);
        }
        catch (ProgramLoadException exception)
        {
            diagnostics.Add(new() { Code = codes.BadImport, Message = exception.Message, Span = pathSpan });
            return null;
        }

        foreach (string candidate in candidates)
        {
            if (stack.Contains(candidate))
            {
                string cycle = string.Join(" -> ", stack.SkipWhile(item => item != candidate).Append(candidate).Select(Path.GetFileName));
                diagnostics.Add(new() { Code = codes.BadImport, Message = $"import cycle: {cycle}", Span = pathSpan, Hint = "a module cannot import itself, directly or through other modules" });
                return null;
            }

            if (modules.TryGetValue(candidate, out ModuleInfo? known))
            {
                return known;
            }

            if (await Load(candidate, null, modules, order, stack, options, diagnostics, cancellation) is { } loaded)
            {
                return loaded;
            }
        }

        return null;
    }

    private SourceSpan ImportPathSpan(ParsedSource parsed, ImportSyntax syntax)
    {
        int start = syntax.Span.Start.Offset;
        int end = parsed.LogicalLineEnd(start);
        for (int index = parsed.TokenIndexAtOrAfter(start); index < parsed.Tokens.Count && parsed.Tokens[index].Span.Start.Offset < end; index++)
        {
            if (parsed.Tokens[index].Kind is SyntaxTokenKind.String or SyntaxTokenKind.RawString)
            {
                return parsed.Tokens[index].Span;
            }
        }

        return syntax.Span;
    }
}
