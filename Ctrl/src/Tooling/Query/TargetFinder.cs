namespace Markwardt.ControlScript;

/// <summary>
/// Finds the entity or named node that a name or node path refers to in an analyzed module.
/// </summary>
internal interface ITargetFinder
{
    /// <summary>
    /// Lists every top-level entity and declaration of a module with its source range.
    /// </summary>
    /// <param name="module">The analyzed module.</param>
    /// <returns>One target per top-level item that has a name, in source order.</returns>
    IReadOnlyList<TargetInfo> TopLevel(ModuleInfo module);

    /// <summary>
    /// Finds a target by top-level name or node path.
    /// </summary>
    /// <param name="module">The analyzed module.</param>
    /// <param name="path">A name such as <c>Add</c> or a node path such as <c>MainWindow.AddButton</c>.</param>
    /// <returns>The target, or null when nothing has that name.</returns>
    TargetInfo? Find(ModuleInfo module, string path);

    /// <summary>
    /// Suggests the names closest to one that was not found.
    /// </summary>
    /// <param name="module">The analyzed module.</param>
    /// <param name="path">The name that was not found.</param>
    /// <returns>Up to three candidate paths.</returns>
    IReadOnlyList<string> Suggest(ModuleInfo module, string path);
}

/// <inheritdoc />
internal sealed class TargetFinder : ITargetFinder
{
    /// <inheritdoc />
    public IReadOnlyList<TargetInfo> TopLevel(ModuleInfo module)
    {
        List<TargetInfo> targets = [];
        if (module.Parsed.Tree is not { } tree)
        {
            return targets;
        }

        foreach (StatementSyntax statement in tree.Statements)
        {
            (string Name, string Kind)? identity = Identify(statement);
            if (identity is null)
            {
                continue;
            }

            Symbol? symbol = module.Symbols.FirstOrDefault(candidate => ReferenceEquals(candidate.Syntax, statement) && candidate.Kind != SymbolKind.Import && candidate.Parent is null)
                ?? (statement is VariableDeclarationSyntax { Pattern: BindingPatternSyntax binding } ? module.Symbols.FirstOrDefault(candidate => ReferenceEquals(candidate.Syntax, binding) && candidate.Parent is null) : null);
            targets.Add(Make(module, identity.Value.Name, identity.Value.Kind, statement, symbol));
        }

        return targets;
    }

    /// <inheritdoc />
    public TargetInfo? Find(ModuleInfo module, string path)
    {
        IReadOnlyList<TargetInfo> all = TopLevel(module);
        if (all.FirstOrDefault(target => target.Path == path) is { } exact)
        {
            return exact;
        }

        string[] parts = path.Split('.');
        TargetInfo? top = all.FirstOrDefault(target => target.Path == parts[0]);
        if (top is null || parts.Length == 1)
        {
            return parts.Length == 1 ? top : null;
        }

        if (top.Symbol is null || parts.Length != 2)
        {
            return null;
        }

        Symbol? node = top.Symbol.Members.GetValueOrDefault(parts[1]);
        if (node is not { Kind: SymbolKind.Node, Syntax: NodeElementSyntax element })
        {
            return null;
        }

        return Make(module, path, element.Name, element, node);
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Suggest(ModuleInfo module, string path)
    {
        string[] parts = path.Split('.');
        if (parts.Length == 2 && TopLevel(module).FirstOrDefault(target => target.Path == parts[0])?.Symbol is { } owner)
        {
            return [.. owner.Members.Values.Where(member => member.Kind == SymbolKind.Node).Select(member => member.Name).Nearest(parts[1]).Select(name => $"{parts[0]}.{name}")];
        }

        return [.. TopLevel(module).Select(target => target.Path).Nearest(parts[0])];
    }

    private (string Name, string Kind)? Identify(StatementSyntax statement)
        => statement switch
        {
            FunctionDeclarationSyntax function => (function.Name, "function"),
            WindowSyntax window => (window.Name, "window"),
            ComponentSyntax component => (component.Name, "component"),
            RecordSyntax record => (record.Name, "record"),
            EnumerationSyntax enumeration => (enumeration.Name, "enumeration"),
            StyleSyntax { Name: { } name } => (name, "style"),
            StyleSyntax { ForWidget: { } widget } => ("for " + widget, "style"),
            ThemeSyntax theme => (theme.Name, "theme"),
            TimerSyntax timer => (timer.Name, "timer"),
            ServiceSyntax service => (service.Name, "service"),
            TraySyntax tray => (tray.Name, "tray"),
            TestSyntax test => (test.Name, "test"),
            StateDeclarationSyntax state => (state.Name, "state"),
            DeriveDeclarationSyntax derive => (derive.Name, "derive"),
            VariableDeclarationSyntax { Pattern: BindingPatternSyntax binding } variable => (binding.Name, variable.IsConstant ? "constant" : "let"),
            ApplicationSyntax => ("application", "application"),
            HandlerSyntax handler => ("on " + handler.EventName, "handler"),
            _ => null,
        };

    private TargetInfo Make(ModuleInfo module, string path, string kind, SyntaxNode syntax, Symbol? symbol)
    {
        ParsedSource parsed = module.Parsed;
        int start = parsed.LogicalLineStart(syntax.Span.Start.Offset);
        int firstLine = parsed.Source.GetLocation(start).Line;
        start -= parsed.IndentOf(firstLine);
        foreach (SourceComment comment in parsed.Comments.Where(comment => comment.Kind is CommentKind.Documentation).Reverse())
        {
            if (comment.EndLine == firstLine - 1 && !comment.IsTrailing)
            {
                firstLine = comment.Line;
                start = comment.Start - parsed.IndentOf(comment.Line);
            }
        }

        int end = parsed.End(syntax);
        int lastLine = parsed.Source.GetLocation(end).Line;
        if (parsed.Comments.FirstOrDefault(comment => comment.IsTrailing && comment.Line == lastLine && comment.Start >= end) is { } trailing)
        {
            end = trailing.End;
        }

        return new()
        {
            Path = path,
            Kind = kind,
            Syntax = syntax,
            Symbol = symbol,
            Module = module,
            Start = start,
            End = end,
            StartLine = firstLine,
            EndLine = parsed.Source.GetLocation(end).Line,
            Indent = parsed.IndentOf(parsed.Source.GetLocation(parsed.LogicalLineStart(syntax.Span.Start.Offset)).Line),
        };
    }
}
