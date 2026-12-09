namespace Markwardt.ControlScript;

/// <summary>
/// Applies validated structural edits that change only what is named: the edit is applied to a copy, which is parsed, analyzed and formatted, and it is accepted only when it introduces no errors.
/// </summary>
internal interface IEditor
{
    /// <summary>
    /// Edits a file without writing it.
    /// </summary>
    /// <param name="path">The absolute path of the file.</param>
    /// <param name="operation">The edit.</param>
    /// <param name="force">Accept the edit even when it introduces errors.</param>
    /// <param name="cancellation">Cancels the work.</param>
    /// <returns>The new text, or why the edit was refused.</returns>
    ValueTask<EditResult> Edit(string path, EditOperation operation, bool force = false, CancellationToken cancellation = default);

    /// <summary>
    /// Edits text that is not on disk.
    /// </summary>
    /// <param name="path">The absolute path the text belongs to.</param>
    /// <param name="text">The text to edit.</param>
    /// <param name="operation">The edit.</param>
    /// <param name="force">Accept the edit even when it introduces errors.</param>
    /// <param name="cancellation">Cancels the work.</param>
    /// <returns>The new text, or why the edit was refused.</returns>
    ValueTask<EditResult> Edit(string path, string text, EditOperation operation, bool force = false, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class Editor(IAnalyzer analyzer, ITargetFinder targets, IFormatter formatter, ITextEdits edits, IModuleSource source, ISyntaxWalker walker) : IEditor
{
    /// <inheritdoc />
    public async ValueTask<EditResult> Edit(string path, EditOperation operation, bool force = false, CancellationToken cancellation = default)
    {
        ReadOnlyMemory<byte>? bytes = await source.Read(path, cancellation);
        if (bytes is null)
        {
            return Refuse(string.Empty, $"cannot read {path}");
        }

        ReadOnlySpan<byte> span = bytes.Value.Span;
        string text = new UTF8Encoding(false).GetString(span.StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }) ? span[3..] : span);
        return await Edit(path, text, operation, force, cancellation);
    }

    /// <inheritdoc />
    public async ValueTask<EditResult> Edit(string path, string text, EditOperation operation, bool force = false, CancellationToken cancellation = default)
    {
        AnalysisResult before = await analyzer.Analyze(path, text, null, cancellation);
        ModuleInfo module = before.Entry;
        if (module.Parsed.HasErrors)
        {
            return Refuse(text, "the file has syntax errors, so a structural edit cannot find its targets", [.. module.Parsed.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)]);
        }

        TextEdit change;
        try
        {
            if (operation.Kind != EditKind.Delete && string.IsNullOrWhiteSpace(operation.Text))
            {
                return Refuse(text, "the edit needs new text");
            }

            (TextEdit? built, string? problem, IReadOnlyList<string> candidates) = Build(module, operation);
            if (built is null)
            {
                return Refuse(text, problem ?? "the edit could not be built", candidates: candidates);
            }

            change = built;
        }
        catch (TextEditException exception)
        {
            return Refuse(text, exception.Message);
        }

        string edited = edits.Apply(text, [change]);
        AnalysisResult after = await analyzer.Analyze(path, edited, null, cancellation);
        if (after.Entry.Parsed.HasErrors)
        {
            IReadOnlyList<Diagnostic> syntax = [.. after.Entry.Parsed.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)];
            if (!force)
            {
                return Refuse(text, "the edit does not parse, so the file was left alone", syntax);
            }

            return new() { Success = true, Text = edited, Introduced = syntax, Forced = true, Diff = edits.Diff(path, text, edited) };
        }

        List<Diagnostic> introduced = Introduced(before, after);
        if (introduced.Count > 0 && !force)
        {
            return Refuse(text, $"the edit would introduce {introduced.Count} error{(introduced.Count == 1 ? string.Empty : "s")}, so the file was left alone", introduced);
        }

        FormatResult formatted = formatter.Format(path, edited);
        string final = formatted.Succeeded ? formatted.Text : edited;
        return new() { Success = true, Text = final, Introduced = introduced, Forced = introduced.Count > 0, Diff = edits.Diff(path, text, final) };
    }

    private EditResult Refuse(string text, string problem, IReadOnlyList<Diagnostic>? diagnostics = null, IReadOnlyList<string>? candidates = null)
        => new() { Success = false, Text = text, Problem = problem, Introduced = diagnostics ?? [], Candidates = candidates ?? [] };

    private List<Diagnostic> Introduced(AnalysisResult before, AnalysisResult after)
    {
        Dictionary<string, int> known = [];
        foreach (Diagnostic diagnostic in before.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
        {
            known[diagnostic.Code] = known.GetValueOrDefault(diagnostic.Code) + 1;
        }

        List<Diagnostic> introduced = [];
        foreach (IGrouping<string, Diagnostic> group in after.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).GroupBy(diagnostic => diagnostic.Code))
        {
            int extra = group.Count() - known.GetValueOrDefault(group.Key);
            if (extra > 0)
            {
                introduced.AddRange(group.TakeLast(extra));
            }
        }

        return introduced;
    }

    private (TextEdit? Edit, string? Problem, IReadOnlyList<string> Candidates) Build(ModuleInfo module, EditOperation operation)
    {
        ParsedSource parsed = module.Parsed;
        string text = parsed.Source.Text;
        if (operation.Kind == EditKind.Set)
        {
            return BuildSet(module, operation);
        }

        TargetInfo? target = targets.Find(module, operation.Target);
        if (target is null)
        {
            return (null, $"'{operation.Target}' is not declared in {Path.GetFileName(module.Path)}", targets.Suggest(module, operation.Target));
        }

        bool nested = target.Symbol is { Kind: SymbolKind.Node };
        string? replacement = operation.Text is null ? null : Reindent(operation.Text, target.Indent);
        switch (operation.Kind)
        {
            case EditKind.Replace:
                return (new TextEdit { Span = parsed.Span(target.Start, target.End), NewText = replacement! }, null, []);
            case EditKind.InsertAfter:
                return (new TextEdit { Span = parsed.Span(target.End, target.End), NewText = (nested ? "\n" : "\n\n") + replacement }, null, []);
            case EditKind.InsertBefore:
                return (new TextEdit { Span = parsed.Span(target.Start, target.Start), NewText = replacement + (nested ? "\n" : "\n\n") }, null, []);
            default:
                int start = target.Start;
                int end = target.End;
                if (nested && EmptiedSlot(module, target.Syntax) is { } slot)
                {
                    int slotStart = slot.Span.Start.Offset;
                    start = parsed.LogicalLineStart(slotStart) - parsed.IndentOf(slot.Span.Line);
                    end = Math.Max(end, parsed.End(slot));
                }

                if (end < text.Length && text[end] == '\n')
                {
                    end++;
                }

                bool previousBlank = start == 0 || (start >= 2 && text[start - 1] == '\n' && text[start - 2] == '\n');
                if (end < text.Length && text[end] == '\n' && previousBlank)
                {
                    end++;
                }

                return (new TextEdit { Span = parsed.Span(start, end), NewText = string.Empty }, null, []);
        }
    }

    private SlotSyntax? EmptiedSlot(ModuleInfo module, SyntaxNode node)
        => module.Parsed.Tree is not { } tree
            ? null
            : walker.Descendants(tree).OfType<SlotSyntax>().FirstOrDefault(slot => slot.Items.Count == 1 && ReferenceEquals(slot.Items[0], node));

    private (TextEdit? Edit, string? Problem, IReadOnlyList<string> Candidates) BuildSet(ModuleInfo module, EditOperation operation)
    {
        ParsedSource parsed = module.Parsed;
        string[] parts = operation.Target.Split('.');
        if (parts.Length < 2)
        {
            return (null, "set needs a target such as MainWindow.Title or MainWindow.SearchBox.Value", []);
        }

        string property = parts[^1];
        string owner = string.Join('.', parts[..^1]);
        TargetInfo? target = targets.Find(module, owner);
        if (target is null)
        {
            return (null, $"'{owner}' is not declared in {Path.GetFileName(module.Path)}", targets.Suggest(module, owner));
        }

        IReadOnlyList<NodeItemSyntax>? items = target.Syntax switch
        {
            WindowSyntax window => window.Items,
            ComponentSyntax component => component.Items,
            TraySyntax tray => tray.Items,
            NodeElementSyntax element => element.Items,
            ApplicationSyntax application => [.. application.Properties],
            _ => null,
        };
        if (items is null)
        {
            return (null, $"'{owner}' has no properties to set", []);
        }

        string expression = operation.Text!.Trim();
        if (expression.Contains('\n'))
        {
            return (null, "the value of a property must fit on one line", []);
        }

        PropertyItemSyntax? existing = items.OfType<PropertyItemSyntax>().FirstOrDefault(candidate => candidate.Name == property);
        if (existing is not null)
        {
            return (new TextEdit { Span = parsed.Span(existing.Value.Span.Start.Offset, parsed.End(existing.Value)), NewText = expression }, null, []);
        }

        string line = $"{property}: {expression}";
        if (items.Count > 0)
        {
            int firstLine = items[0].Span.Line;
            int offset = items[0].Span.Start.Offset - parsed.IndentOf(firstLine);
            return (new TextEdit { Span = parsed.Span(offset, offset), NewText = new string(' ', parsed.IndentOf(firstLine)) + line + "\n" }, null, []);
        }

        int end = parsed.LogicalLineEnd(target.Syntax.Span.Start.Offset);
        return (new TextEdit { Span = parsed.Span(end, end), NewText = "\n" + new string(' ', target.Indent + 2) + line }, null, []);
    }

    private string Reindent(string text, int indent)
    {
        string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n', ' ').Split('\n');
        while (lines.Length > 0 && string.IsNullOrWhiteSpace(lines[0]))
        {
            lines = lines[1..];
        }

        int minimum = lines.Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => line.Length - line.TrimStart(' ').Length).DefaultIfEmpty(0).Min();
        string pad = new(' ', indent);
        return string.Join('\n', lines.Select(line => string.IsNullOrWhiteSpace(line) ? string.Empty : pad + line[minimum..]));
    }
}
