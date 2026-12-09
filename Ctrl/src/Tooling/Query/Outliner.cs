namespace Markwardt.ControlScript;

/// <summary>
/// Lists the structure of a file: its entities with their parameters, fields, doc comments and line ranges, the named nodes of windows and components, and the names its imports add.
/// </summary>
internal interface IOutliner
{
    /// <summary>
    /// Outlines a file.
    /// </summary>
    /// <param name="path">The absolute path.</param>
    /// <param name="text">The text to outline instead of reading the file, or null.</param>
    /// <param name="cancellation">Cancels the outline.</param>
    /// <returns>The outline.</returns>
    ValueTask<OutlineResult> Outline(string path, string? text = null, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class Outliner(IAnalyzer analyzer, ITargetFinder targets, ISyntaxWalker walker) : IOutliner
{
    /// <inheritdoc />
    public async ValueTask<OutlineResult> Outline(string path, string? text = null, CancellationToken cancellation = default)
    {
        AnalysisResult result = text is null ? await analyzer.Analyze(path, null, cancellation) : await analyzer.Analyze(path, text, null, cancellation);
        ModuleInfo module = result.Entry;
        if (module.Parsed.HasErrors)
        {
            return new() { File = path, Imports = [], Entries = [], Diagnostics = [.. module.Parsed.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)] };
        }

        List<OutlineImport> imports = [];
        foreach (ImportInfo import in module.Imports)
        {
            List<string> names = import.Syntax switch
            {
                { Alias: { } alias } => [alias],
                { IsStyleRequest: true } => [],
                { Names.Count: > 0 } named => [.. named.Names.Select(name => name.Alias ?? name.Name)],
                _ => [.. import.Module?.Exports.Select(export => export.Name) ?? []],
            };
            imports.Add(new() { Path = import.Syntax.Path, Alias = import.Syntax.Alias, IsStyleRequest = import.Syntax.IsStyleRequest, Names = names, Line = import.Syntax.Span.Line, Resolved = import.Module is not null });
        }

        List<OutlineEntry> entries = [];
        foreach (TargetInfo target in targets.TopLevel(module))
        {
            entries.Add(Describe(module, target));
        }

        return new() { File = path, Imports = imports, Entries = entries };
    }

    private OutlineEntry Describe(ModuleInfo module, TargetInfo target)
    {
        ParsedSource parsed = module.Parsed;
        string Slice(SyntaxNode node)
            => parsed.Slice(node.Span.Start.Offset, parsed.End(node)).Replace('\n', ' ').Trim();

        IReadOnlyList<string> parameters = [];
        IReadOnlyList<string> fields = [];
        string? type = null;
        string? documentation = null;
        List<string> modifiers = [];
        List<OutlineEntry> nodes = [];
        string? styleTarget = null;
        IReadOnlyList<string> extends = [];
        IReadOnlyList<string> slots = [];
        switch (target.Syntax)
        {
            case FunctionDeclarationSyntax function:
                parameters = [.. function.Parameters.Select(Slice)];
                type = function.ReturnType is null ? null : Slice(function.ReturnType);
                documentation = function.Documentation;
                AddPrivate(modifiers, function.IsPrivate);
                modifiers.AddRange(function.Annotations.Select(annotation => "@" + annotation.Name));
                break;
            case WindowSyntax window:
                parameters = [.. window.Parameters.Select(Slice)];
                documentation = window.Documentation;
                AddPrivate(modifiers, window.IsPrivate);
                if (window.IsHidden)
                {
                    modifiers.Add("hidden");
                }

                nodes = Nodes(module, target);
                break;
            case ComponentSyntax component:
                parameters = [.. component.Parameters.Select(Slice)];
                documentation = component.Documentation;
                AddPrivate(modifiers, component.IsPrivate);
                nodes = Nodes(module, target);
                slots = [.. component.Items.SelectMany(walker.Descendants).OfType<SlotSyntax>().Where(slot => slot.Items.Count == 0).Select(slot => slot.Name is null ? "slot" : "slot " + slot.Name).Distinct()];
                break;
            case TraySyntax tray:
                documentation = tray.Documentation;
                AddPrivate(modifiers, tray.IsPrivate);
                nodes = Nodes(module, target);
                break;
            case RecordSyntax record:
                fields = [.. record.Fields.Select(Slice)];
                documentation = record.Documentation;
                AddPrivate(modifiers, record.IsPrivate);
                break;
            case EnumerationSyntax enumeration:
                fields = [.. enumeration.Members.Select(Slice)];
                documentation = enumeration.Documentation;
                AddPrivate(modifiers, enumeration.IsPrivate);
                break;
            case StateDeclarationSyntax state:
                type = state.Type is null ? null : Slice(state.Type);
                documentation = state.Documentation;
                AddPrivate(modifiers, state.IsPrivate);
                if (state.IsPersisted)
                {
                    modifiers.Add("persisted");
                }

                if (state.SharedKey is not null)
                {
                    modifiers.Add("shared");
                }

                if (state.IsSecret)
                {
                    modifiers.Add("secret");
                }

                break;
            case DeriveDeclarationSyntax derive:
                documentation = derive.Documentation;
                AddPrivate(modifiers, derive.IsPrivate);
                break;
            case VariableDeclarationSyntax variable:
                type = variable.Type is null ? null : Slice(variable.Type);
                documentation = variable.Documentation;
                AddPrivate(modifiers, variable.IsPrivate);
                break;
            case StyleSyntax style:
                styleTarget = style.Name is null ? null : style.ForWidget;
                extends = [.. style.Extends.Select(item => item.Name)];
                documentation = style.Documentation;
                AddPrivate(modifiers, style.IsPrivate);
                break;
            case ThemeSyntax theme:
                extends = theme.Extends is { } parent ? [parent] : [];
                documentation = theme.Documentation;
                AddPrivate(modifiers, theme.IsPrivate);
                break;
            case TimerSyntax timer:
                documentation = timer.Documentation;
                AddPrivate(modifiers, timer.IsPrivate);
                break;
            case ServiceSyntax service:
                documentation = service.Documentation;
                AddPrivate(modifiers, service.IsPrivate);
                break;
            case TestSyntax test:
                documentation = test.Documentation;
                break;
            case ApplicationSyntax application:
                documentation = application.Documentation;
                fields = [.. application.Properties.Select(Slice)];
                break;
            case HandlerSyntax handler:
                parameters = [.. handler.Parameters.Select(Slice)];
                break;
        }

        return new()
        {
            Kind = target.Kind,
            Name = target.Path,
            Path = target.Path,
            Parameters = parameters,
            Target = styleTarget,
            Extends = extends,
            Slots = slots,
            Fields = fields,
            Type = type,
            Documentation = documentation,
            Modifiers = modifiers,
            StartLine = target.StartLine,
            EndLine = target.EndLine,
            Nodes = nodes,
        };
    }

    private void AddPrivate(List<string> modifiers, bool isPrivate)
    {
        if (isPrivate)
        {
            modifiers.Add("private");
        }
    }

    private List<OutlineEntry> Nodes(ModuleInfo module, TargetInfo owner)
    {
        List<OutlineEntry> nodes = [];
        if (owner.Symbol is null)
        {
            return nodes;
        }

        foreach (Symbol node in owner.Symbol.Members.Values.Where(member => member.Kind == SymbolKind.Node && member.Syntax is NodeElementSyntax).OrderBy(member => member.Syntax!.Span.Start.Offset))
        {
            NodeElementSyntax element = (NodeElementSyntax)node.Syntax!;
            nodes.Add(new()
            {
                Kind = element.Name,
                Name = node.Name,
                Path = $"{owner.Path}.{node.Name}",
                StartLine = element.Span.Line,
                EndLine = module.Parsed.Source.GetLocation(module.Parsed.End(element)).Line,
            });
        }

        return nodes;
    }
}
