namespace Markwardt.ControlScript;

/// <summary>
/// Checks one module: it declares names, resolves every use of a name, infers types where it can prove them, and reports the diagnostics of the catalogue. The same pass records every declaration and reference, which the usage finder and the renamer read.
/// </summary>
/// <param name="services">The analysis services.</param>
/// <param name="module">The module to check.</param>
/// <param name="report">Whether to report diagnostics.</param>
internal sealed partial class ModuleChecker(AnalysisServices services, ModuleInfo module, bool report)
{
    private readonly IBuiltinRegistry registry = services.Registry;
    private readonly IWidgetCatalog widgets = services.Widgets;
    private readonly ILibraryCatalog library = services.Library;
    private readonly AnalysisCodes codes = services.Codes;
    private readonly ParsedSource parsed = module.Parsed;
    private readonly List<Diagnostic> diagnostics = [];
    private readonly HashSet<string> reported = [];
    private readonly Dictionary<string, string> renamedNames = new(StringComparer.Ordinal) { ["String"] = "Text", ["Boolean"] = "Condition", ["Float"] = "Number", ["ToString"] = "ToText", ["ToFloat"] = "ToNumber" };
    private readonly Scope moduleScope = new(null, module.TopLevel);
    private Scope scope = null!;

    /// <summary>
    /// Gets the diagnostics found by <see cref="Run" />.
    /// </summary>
    public IReadOnlyList<Diagnostic> Diagnostics => diagnostics;

    /// <summary>
    /// Runs the check.
    /// </summary>
    public void Run()
    {
        scope = moduleScope;
        if (parsed.Tree is null)
        {
            return;
        }

        module.TopLevel.Clear();
        module.Symbols.Clear();
        module.References.Clear();
        module.Needs.Clear();
        module.RootNeeds.Clear();
        module.RootCalls.Clear();
        module.Calls.Clear();
        module.FunctionNeeds.Clear();
        module.CasingIssues.Clear();
        module.UncertainMembers.Clear();
        module.DeclaredPermissions = null;
        module.PermissionListSpan = null;
        styleScopes.Clear();
        BindImports();
        DeclareTopLevel(parsed.Tree.Statements);
        ResolveSignatures(parsed.Tree.Statements);
        CollectAllNodeNames(parsed.Tree.Statements);
        CheckTopLevel(parsed.Tree.Statements);
        CheckEndlessComponents();
        Finish();
    }

    private void Report(string code, DiagnosticSeverity severity, string message, SourceSpan span, string? hint = null, IReadOnlyList<DiagnosticFix>? fixes = null)
    {
        if (!report || !reported.Add($"{code}:{span.Start.Offset}:{span.End.Offset}:{message}"))
        {
            return;
        }

        diagnostics.Add(new() { Code = code, Severity = severity, Message = message, Span = span, Hint = hint, Fixes = fixes ?? [] });
    }

    private void Error(string code, string message, SourceSpan span, string? hint = null, IReadOnlyList<DiagnosticFix>? fixes = null)
        => Report(code, DiagnosticSeverity.Error, message, span, hint, fixes);

    private void Warning(string code, string message, SourceSpan span, string? hint = null, IReadOnlyList<DiagnosticFix>? fixes = null)
        => Report(code, DiagnosticSeverity.Warning, message, span, hint, fixes);

    private DiagnosticFix Replace(string description, SourceSpan span, string newText)
        => new() { Description = description, Edits = [new() { Span = span, NewText = newText }] };

    private IReadOnlyList<DiagnosticFix> Suggest(IReadOnlyList<string> candidates, SourceSpan span, string subject)
        => candidates.Count == 1 ? [Replace($"rename to '{candidates[0]}'", span, candidates[0])] : [];

    private IReadOnlyList<string> NearestOrRenamed(string name, IEnumerable<string> candidates)
        => renamedNames.TryGetValue(name, out string? current) ? [current] : candidates.Nearest(name);

    private string? DidYouMean(IReadOnlyList<string> candidates)
        => candidates.Count == 0 ? null : $"did you mean {string.Join(" or ", candidates.Select(candidate => $"'{candidate}'"))}?";

    private SourceSpan TextSpan(int start, int length)
        => parsed.Span(start, start + length);

    private SourceSpan NameSpan(int from, int limit, string name)
    {
        int dot = name.IndexOf('.', StringComparison.Ordinal);
        if (parsed.FindToken(from, limit, dot < 0 ? name : name[..dot]) is not { } token)
        {
            return TextSpan(from, name.Length);
        }

        return dot < 0 ? token.Span : TextSpan(token.Span.Start.Offset, name.Length);
    }

    private SourceSpan MemberNameSpan(MemberExpressionSyntax member)
    {
        int index = parsed.TokenIndexAtOrAfter(parsed.End(member.Target));
        if (index + 1 < parsed.Tokens.Count && parsed.Tokens[index + 1].Text == member.Name)
        {
            return parsed.Tokens[index + 1].Span;
        }

        return TextSpan(parsed.End(member) - member.Name.Length, member.Name.Length);
    }

    private SourceSpan ArgumentNameSpan(ArgumentSyntax argument)
        => TextSpan(argument.Span.Start.Offset, argument.Name?.Length ?? 0);

    private SourceSpan DeclarationNameSpan(SyntaxNode node, string name)
        => NameSpan(node.Span.Start.Offset, parsed.LogicalLineEnd(node.Span.Start.Offset), name);

    private Symbol Declare(Scope target, string name, SymbolKind kind, SourceSpan nameSpan, SyntaxNode? syntax, bool isPrivate = false, Symbol? parent = null, string? duplicateCode = null)
    {
        Symbol symbol = new() { Name = name, Kind = kind, Module = module.Path, NameSpan = nameSpan, Syntax = syntax, IsPrivate = isPrivate, Parent = parent };
        if (target.Symbols.TryGetValue(name, out Symbol? existing))
        {
            if (existing.Kind == SymbolKind.Import)
            {
                string origin = existing.Target is { } imported ? Path.GetFileName(imported.Module) : "another module";
                Error(codes.BadImport, $"'{name}' is already imported from {origin}", nameSpan, $"import it with an alias: import {name} as {Alias(name)} from \"{origin}\"");
            }
            else
            {
                Error(
                    duplicateCode ?? codes.DuplicateName,
                    $"'{name}' is already declared in this scope at line {existing.NameSpan.Line}",
                    nameSpan,
                    "names are unique within a scope, so give one of them another name");
            }
        }
        else
        {
            target.Symbols[name] = symbol;
        }

        module.Symbols.Add(symbol);
        module.References.Add(new() { Symbol = symbol, Span = nameSpan, Kind = ReferenceKind.Declaration });
        if (parent is not null)
        {
            parent.Members.TryAdd(name, symbol);
        }

        return symbol;
    }

    private void AddReference(Symbol symbol, SourceSpan span, ReferenceKind kind)
    {
        Symbol target = symbol.Kind == SymbolKind.Import && symbol.Target is { } imported && imported.Name == symbol.Name ? imported : symbol;
        module.References.Add(new() { Symbol = target, Span = span, Kind = kind });
        Symbol resolved = symbol.Resolved;
        if (kind is ReferenceKind.Read or ReferenceKind.Call)
        {
            symbol.IsRead = true;
            resolved.IsRead = true;
        }
        else if (kind == ReferenceKind.Write)
        {
            symbol.IsWritten = true;
            resolved.IsWritten = true;
        }
    }

    private Scope Push()
    {
        Scope inner = new(scope);
        scope = inner;
        return inner;
    }

    private void Pop()
        => scope = scope.Parent ?? moduleScope;

    private IEnumerable<string> VisibleNames()
    {
        for (Scope? current = scope; current is not null; current = current.Parent)
        {
            foreach (string name in current.Symbols.Keys)
            {
                yield return name;
            }
        }
    }

    private sealed class Scope(Scope? parent, Dictionary<string, Symbol>? symbols = null)
    {
        public Scope? Parent { get; } = parent;

        public Dictionary<string, Symbol> Symbols { get; } = symbols ?? new(StringComparer.Ordinal);

        public Symbol? Lookup(string name)
        {
            for (Scope? current = this; current is not null; current = current.Parent)
            {
                if (current.Symbols.TryGetValue(name, out Symbol? found))
                {
                    return found;
                }
            }

            return null;
        }
    }
}
