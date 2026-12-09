namespace Markwardt.ControlScript;

/// <summary>
/// Renames a symbol, scope aware, in its file and in every file that imports it, leaving strings and comments alone.
/// </summary>
internal interface IRenamer
{
    /// <summary>
    /// Prepares a rename without writing anything.
    /// </summary>
    /// <param name="path">The absolute path of the file that declares the symbol.</param>
    /// <param name="oldName">A top-level name or a qualified name such as <c>TodoItem.Done</c>, <c>Page.Overview</c>, <c>MainWindow.AddButton</c> or <c>Add.name</c>.</param>
    /// <param name="newName">The new name, without qualification.</param>
    /// <param name="cancellation">Cancels the work.</param>
    /// <returns>The new text of every changed file, or why the rename was refused.</returns>
    ValueTask<RenameResult> Rename(string path, string oldName, string newName, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class Renamer(IReferenceIndex index, IAnalyzer analyzer, IProtectedNames protectedNames, ILibraryCatalog library, ISyntaxWalker walker, ITextEdits edits) : IRenamer
{
    private readonly string[] recordMembers = ["With", "ToMap", "Clone", "Fields", "FromMap", "FromJson"];

    /// <inheritdoc />
    public async ValueTask<RenameResult> Rename(string path, string oldName, string newName, CancellationToken cancellation = default)
    {
        string[] parts = oldName.Split('.');
        string last = parts[^1];
        ReferenceSet set = await index.Collect(path, oldName, null, cancellation);
        if (!set.Found || set.Symbol is not { } symbol)
        {
            bool builtin = parts.Length == 1 && (protectedNames.Contains(oldName) || library.IsGlobal(oldName) || library.IsType(oldName));
            return Refuse(builtin ? $"'{oldName}' is a built-in and cannot be renamed" : $"'{oldName}' is not declared in {Path.GetFileName(path)}", set.Candidates);
        }

        if (symbol.Kind is SymbolKind.Namespace or SymbolKind.Import or SymbolKind.Binding)
        {
            return Refuse($"'{oldName}' cannot be renamed because it is {(symbol.Kind == SymbolKind.Binding ? "a local binding" : "an import")}");
        }

        if (last == newName)
        {
            return Refuse("the new name is the same as the old name");
        }

        if (ValidateName(symbol, newName) is { } invalid)
        {
            return Refuse(invalid);
        }

        if (FindCollision(set, symbol, newName) is { } collision)
        {
            return Refuse(collision);
        }

        Dictionary<string, List<TextEdit>> byFile = new(StringComparer.Ordinal);
        foreach (SymbolReference reference in set.References)
        {
            if (!set.Modules.TryGetValue(reference.Span.File, out ModuleInfo? module))
            {
                continue;
            }

            string current = module.Parsed.Source.Text[reference.Span.Start.Offset..reference.Span.End.Offset];
            if (current != last)
            {
                continue;
            }

            if (!byFile.TryGetValue(reference.Span.File, out List<TextEdit>? list))
            {
                byFile[reference.Span.File] = list = [];
            }

            list.Add(new() { Span = reference.Span, NewText = newName });
        }

        foreach ((string file, List<TextEdit> list) in byFile)
        {
            PreserveKeys(set.Modules[file], list, last, newName);
        }

        AddStateHistory(set, symbol, last, byFile);
        AddNodeName(set, symbol, newName, byFile);
        AddAutomaticNodeNames(set, symbol, last, newName, byFile);
        Dictionary<string, string> files = [];
        Dictionary<string, string> originals = [];
        Dictionary<string, IReadOnlyList<TextEdit>> applied = [];
        int count = 0;
        foreach ((string file, List<TextEdit> list) in byFile)
        {
            string text = set.Modules[file].Parsed.Source.Text;
            IReadOnlyList<TextEdit> distinct = edits.Distinct(list);
            if (edits.Validate(text.Length, distinct) is { } overlap)
            {
                return Refuse($"the rename was refused because {overlap}");
            }

            files[file] = edits.Apply(text, distinct);
            originals[file] = text;
            applied[file] = distinct;
            count += distinct.Count;
        }

        if (files.Count == 0)
        {
            return Refuse($"'{oldName}' has no places to rename");
        }

        List<Diagnostic> introduced = await Introduced(set, files, cancellation);
        if (introduced.Count > 0)
        {
            return new() { Success = false, Problem = $"the rename was refused because it would introduce {introduced.Count} error{(introduced.Count == 1 ? string.Empty : "s")}, so nothing was changed", Diagnostics = introduced };
        }

        return new()
        {
            Success = true,
            Files = files,
            Originals = originals,
            Edits = applied,
            Occurrences = count,
            Uncertain = [.. set.Uncertain.Select(use => new UsageInfo
            {
                File = use.Span.File,
                Line = use.Span.Line,
                Column = use.Span.Column,
                Kind = ReferenceKind.Read,
                Span = use.Span,
                Text = set.Modules.TryGetValue(use.Span.File, out ModuleInfo? module) ? module.Parsed.Source.GetLineText(use.Span.Line).Trim() : string.Empty,
            })],
            Skipped = set.Skipped,
        };
    }

    private RenameResult Refuse(string problem, IReadOnlyList<string>? candidates = null)
        => new() { Success = false, Problem = problem, Candidates = candidates ?? [] };

    private string? ValidateName(Symbol symbol, string newName)
    {
        if (!Regex.IsMatch(newName, "^[A-Za-z_][A-Za-z0-9_]*$") || newName == "_")
        {
            return $"'{newName}' is not a valid name";
        }

        if (library.IsReserved(newName))
        {
            return $"'{newName}' is a reserved word";
        }

        bool camel = symbol.Kind is SymbolKind.Value or SymbolKind.State or SymbolKind.Derive or SymbolKind.Parameter;
        if (camel && !char.IsLower(newName[0]))
        {
            return $"'{newName}' must start with a lowercase letter because it names {Describe(symbol.Kind)}, whose names are camelCase";
        }

        if (!camel && !char.IsUpper(newName[0]))
        {
            return $"'{newName}' must start with an uppercase letter because it names {Describe(symbol.Kind)}, whose names are PascalCase";
        }

        if (symbol.Parent is null && !camel && protectedNames.Contains(newName))
        {
            return $"'{newName}' is the name of a built-in and cannot be declared";
        }

        return null;
    }

    private string Describe(SymbolKind kind)
        => kind switch
        {
            SymbolKind.Value => "a value",
            SymbolKind.State => "a state",
            SymbolKind.Derive => "a derived value",
            SymbolKind.Parameter => "a parameter",
            SymbolKind.Field => "a record field",
            SymbolKind.Member => "an enumeration member",
            SymbolKind.Node => "a node",
            SymbolKind.Function => "a function",
            SymbolKind.Window => "a window",
            SymbolKind.Component => "a component",
            SymbolKind.Record => "a record",
            SymbolKind.Enumeration => "an enumeration",
            SymbolKind.Style => "a style",
            SymbolKind.Theme => "a theme",
            SymbolKind.Timer => "a timer",
            SymbolKind.Service => "a service",
            SymbolKind.Tray => "a tray",
            SymbolKind.Test => "a test",
            _ => kind.ToString().ToLowerInvariant(),
        };

    private string? FindCollision(ReferenceSet set, Symbol symbol, string newName)
    {
        if (symbol.Parent is { } owner)
        {
            if (owner.Members.ContainsKey(newName) || (symbol.Kind == SymbolKind.Field && recordMembers.Contains(newName)))
            {
                return $"'{owner.Name}' already has a member named '{newName}'";
            }

            if (symbol.Kind == SymbolKind.Parameter && owner.Syntax is { } syntax && set.Modules.TryGetValue(owner.Module, out ModuleInfo? module))
            {
                Symbol? local = module.Symbols.FirstOrDefault(candidate => candidate.Name == newName && candidate.Kind is not SymbolKind.Import && candidate.Syntax is { } inner && inner.Span.Start.Offset >= syntax.Span.Start.Offset && inner.Span.Start.Offset <= module.Parsed.End(syntax));
                if (local is not null)
                {
                    return $"'{newName}' is already used inside '{owner.Name}' at line {local.NameSpan.Line}";
                }
            }

            return null;
        }

        foreach (string file in set.References.Select(reference => reference.Span.File).Append(symbol.Module).Distinct())
        {
            if (!set.Modules.TryGetValue(file, out ModuleInfo? module))
            {
                continue;
            }

            if (module.TopLevel.TryGetValue(newName, out Symbol? clash) && !ReferenceEquals(clash.Resolved, symbol))
            {
                return $"'{newName}' is already declared in {Path.GetFileName(module.Path)}{(clash.NameSpan.Line > 0 ? $" at line {clash.NameSpan.Line}" : string.Empty)}";
            }

            Symbol? local = module.Symbols.FirstOrDefault(candidate => candidate.Name == newName && candidate.Parent is null && candidate.Kind is SymbolKind.Value or SymbolKind.Binding or SymbolKind.Parameter or SymbolKind.State or SymbolKind.Derive && !module.TopLevel.ContainsValue(candidate));
            if (local is not null && symbol.Kind is SymbolKind.Value or SymbolKind.State or SymbolKind.Derive)
            {
                return $"'{newName}' is used as a local name in {Path.GetFileName(module.Path)} at line {local.NameSpan.Line}, where it would capture uses of '{symbol.Name}'";
            }
        }

        return null;
    }

    private void PreserveKeys(ModuleInfo module, List<TextEdit> list, string oldName, string newName)
    {
        if (module.Parsed.Tree is not { } tree)
        {
            return;
        }

        HashSet<int> shorthand = [];
        foreach (SyntaxNode node in walker.Descendants(tree))
        {
            switch (node)
            {
                case ArgumentSyntax { IsShorthand: true } argument:
                    shorthand.Add(argument.Span.Start.Offset);
                    break;
                case PatternEntrySyntax { Pattern: null, IsRest: false } entry:
                    shorthand.Add(entry.Span.Start.Offset);
                    break;
            }
        }

        for (int index = 0; index < list.Count; index++)
        {
            if (shorthand.Contains(list[index].Span.Start.Offset))
            {
                list[index] = list[index] with { NewText = $"{oldName}: {newName}" };
            }
        }
    }

    private void AddStateHistory(ReferenceSet set, Symbol symbol, string oldName, Dictionary<string, List<TextEdit>> byFile)
    {
        if (symbol is not { Kind: SymbolKind.State, Syntax: StateDeclarationSyntax { Value: not BlockExpressionSyntax } state } || !set.Modules.TryGetValue(symbol.Module, out ModuleInfo? module))
        {
            return;
        }

        ParsedSource parsed = module.Parsed;
        int start = state.Span.Start.Offset;
        int end = parsed.LogicalLineEnd(start);
        int first = parsed.TokenIndexAtOrAfter(start);
        SyntaxToken? formerly = null;
        SyntaxToken? secret = null;
        int lastIndex = first;
        while (lastIndex + 1 < parsed.Tokens.Count && parsed.Tokens[lastIndex + 1].Span.Start.Offset < end)
        {
            lastIndex++;
        }

        for (int index = first; index <= lastIndex; index++)
        {
            SyntaxToken token = parsed.Tokens[index];
            if (token is { Kind: SyntaxTokenKind.Name, Text: "formerly" } && index + 1 < parsed.Tokens.Count)
            {
                formerly = parsed.Tokens[index + 1];
            }
            else if (token is { Kind: SyntaxTokenKind.Name, Text: "secret" } && index == lastIndex)
            {
                secret = token;
            }
        }

        if (!byFile.TryGetValue(module.Path, out List<TextEdit>? list))
        {
            byFile[module.Path] = list = [];
        }

        if (formerly is not null)
        {
            list.Add(new() { Span = formerly.Span, NewText = oldName });
        }
        else if (secret is not null)
        {
            list.Add(new() { Span = parsed.Span(secret.Span.Start.Offset, secret.Span.Start.Offset), NewText = $"formerly {oldName} " });
        }
        else
        {
            list.Add(new() { Span = parsed.Span(end, end), NewText = $" formerly {oldName}" });
        }
    }

    private void AddNodeName(ReferenceSet set, Symbol symbol, string newName, Dictionary<string, List<TextEdit>> byFile)
    {
        if (symbol is not { Kind: SymbolKind.Node, Syntax: NodeElementSyntax element } || !set.Modules.TryGetValue(symbol.Module, out ModuleInfo? module))
        {
            return;
        }

        if (element.Items.OfType<PropertyItemSyntax>().Any(property => property.Name == "Name"))
        {
            return;
        }

        ParsedSource parsed = module.Parsed;
        int indent = parsed.IndentOf(element.Span.Line);
        if (!byFile.TryGetValue(module.Path, out List<TextEdit>? list))
        {
            byFile[module.Path] = list = [];
        }

        if (element.Items.Count > 0)
        {
            int line = element.Items[0].Span.Line;
            int offset = element.Items[0].Span.Start.Offset - parsed.IndentOf(line);
            list.Add(new() { Span = parsed.Span(offset, offset), NewText = $"{new string(' ', parsed.IndentOf(line))}Name: {newName}\n" });
        }
        else
        {
            int end = parsed.LogicalLineEnd(element.Span.Start.Offset);
            list.Add(new() { Span = parsed.Span(end, end), NewText = $"\n{new string(' ', indent + 2)}Name: {newName}" });
        }
    }

    private void AddAutomaticNodeNames(ReferenceSet set, Symbol symbol, string oldName, string newName, Dictionary<string, List<TextEdit>> byFile)
    {
        if (symbol.Kind != SymbolKind.Component)
        {
            return;
        }

        HashSet<(string File, int Offset)> renamed = [.. set.References.Select(reference => (reference.Span.File, reference.Span.Start.Offset))];
        foreach (SymbolReference reference in set.Modules.Values.SelectMany(module => module.References))
        {
            if (reference.Kind == ReferenceKind.Declaration
                || reference.Symbol is not { Kind: SymbolKind.Node, Syntax: NodeElementSyntax element } node
                || element.Items.OfType<PropertyItemSyntax>().Any(property => property.Name == "Name")
                || !renamed.Contains((node.Module, element.Span.Start.Offset + element.Name.LastIndexOf('.') + 1)))
            {
                continue;
            }

            string stem = node.Name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
            ModuleInfo module = set.Modules[reference.Span.File];
            if (!stem.EndsWith(oldName, StringComparison.Ordinal) || module.Parsed.Source.Text[reference.Span.Start.Offset..reference.Span.End.Offset] != node.Name)
            {
                continue;
            }

            if (!byFile.TryGetValue(reference.Span.File, out List<TextEdit>? list))
            {
                byFile[reference.Span.File] = list = [];
            }

            list.Add(new() { Span = reference.Span, NewText = stem[..^oldName.Length] + newName + node.Name[stem.Length..] });
        }
    }

    private async ValueTask<List<Diagnostic>> Introduced(ReferenceSet set, Dictionary<string, string> files, CancellationToken cancellation = default)
    {
        List<Diagnostic> introduced = [];
        AnalysisOptions options = new() { Overlays = files };
        foreach (string file in files.Keys)
        {
            AnalysisResult before = file == set.Entry.Entry.Path ? set.Entry : await analyzer.Analyze(file, null, cancellation);
            AnalysisResult after = await analyzer.Analyze(file, options, cancellation);
            Dictionary<string, int> known = [];
            foreach (Diagnostic diagnostic in before.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
            {
                known[diagnostic.Code] = known.GetValueOrDefault(diagnostic.Code) + 1;
            }

            foreach (IGrouping<string, Diagnostic> group in after.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).GroupBy(diagnostic => diagnostic.Code))
            {
                int extra = group.Count() - known.GetValueOrDefault(group.Key);
                if (extra > 0)
                {
                    introduced.AddRange(group.TakeLast(extra));
                }
            }
        }

        return introduced;
    }
}
