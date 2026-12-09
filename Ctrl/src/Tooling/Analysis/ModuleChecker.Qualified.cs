namespace Markwardt.ControlScript;

internal sealed partial class ModuleChecker
{
    /// <summary>
    /// Finds what a plain or qualified name refers to without recording a use or reporting anything.
    /// </summary>
    /// <param name="name">The name, such as <c>Card</c> or <c>Kit.Card</c>.</param>
    /// <param name="from">The scope the first part is looked up in.</param>
    /// <returns>The symbol, or null.</returns>
    private Symbol? Peek(string name, Scope from)
    {
        string[] parts = name.Split('.');
        Symbol? current = from.Lookup(parts[0]);
        for (int index = 1; index < parts.Length && current is not null; index++)
        {
            current = current.Resolved.Kind == SymbolKind.Namespace ? current.Resolved.Members.GetValueOrDefault(parts[index]) : null;
        }

        return current;
    }

    /// <summary>
    /// Resolves a name that a declaration writes. The aliases of a qualified name are recorded as used and a missing alias or member is reported. The caller records the use of the symbol itself, and reports a plain name that is not found.
    /// </summary>
    /// <param name="name">The name, such as <c>Card</c> or <c>Kit.Card</c>.</param>
    /// <param name="offset">The offset of the first character of the name.</param>
    /// <param name="wanted">The kind of declaration the position needs, used for suggestions, or null for any.</param>
    /// <returns>The resolution.</returns>
    private QualifiedResolution ResolveDeclared(string name, int offset, SymbolKind? wanted)
    {
        string[] parts = name.Split('.');
        if (parts.Length == 1)
        {
            return new() { Symbol = scope.Lookup(name), Span = TextSpan(offset, name.Length) };
        }

        SourceSpan span = TextSpan(offset, parts[0].Length);
        Symbol? current = scope.Lookup(parts[0]);
        if (current is null)
        {
            IReadOnlyList<string> near = VisibleNames().Where(candidate => scope.Lookup(candidate)?.Resolved.Kind == SymbolKind.Namespace).Nearest(parts[0]);
            Error(codes.UnknownName, $"unknown module alias '{parts[0]}' in '{name}'", span, DidYouMean(near) ?? $"import the module under that name: import \"path\" as {parts[0]}", Suggest(near, span, parts[0]));
            return new() { Span = TextSpan(offset, name.Length), IsSettled = true };
        }

        int position = offset;
        for (int index = 1; index < parts.Length; index++)
        {
            Symbol alias = current.Resolved;
            if (alias.Kind != SymbolKind.Namespace)
            {
                AddReference(current, span, ReferenceKind.Read);
                if (alias.Kind != SymbolKind.Import)
                {
                    Error(codes.UnknownName, $"'{parts[index - 1]}' is not a module alias, so '{name}' names nothing", span, "only the alias of 'import \"path\" as Name' is followed by a dot here");
                }

                return new() { Span = TextSpan(offset, name.Length), IsSettled = true };
            }

            AddReference(current, span, ReferenceKind.Read);
            position += parts[index - 1].Length + 1;
            span = TextSpan(position, parts[index].Length);
            if (!alias.Members.TryGetValue(parts[index], out Symbol? member))
            {
                ReportMissingMember(alias, parts[index], span, wanted);
                return new() { Span = span, IsSettled = true };
            }

            current = member;
        }

        return new() { Symbol = current, Span = span };
    }

    /// <summary>
    /// Reports a name that the module behind an alias does not export.
    /// </summary>
    /// <param name="alias">The namespace symbol.</param>
    /// <param name="name">The missing name.</param>
    /// <param name="span">The span of the name.</param>
    /// <param name="wanted">The kind of declaration to suggest first, or null to suggest any.</param>
    private void ReportMissingMember(Symbol alias, string name, SourceSpan span, SymbolKind? wanted)
    {
        if (alias.Source is { } source && source.TopLevel.TryGetValue(name, out Symbol? hidden) && hidden.Module == source.Path && hidden.IsPrivate)
        {
            Error(codes.UnknownName, $"'{name}' is private to {Path.GetFileName(source.Path)} and cannot be used through '{alias.Name}'", span, "remove 'private' in the module to export it");
            return;
        }

        IReadOnlyList<string> near = alias.Members.Where(member => wanted is null || member.Value.Resolved.Kind == wanted).Select(member => member.Key).Nearest(name);
        Error(codes.UnknownName, $"module '{alias.Name}' exports no '{name}'", span, DidYouMean(near) ?? "only names that are not private are exported", Suggest(near, span, name));
    }

    /// <summary>
    /// Finds the span of the dotted name that follows a keyword on the first line of a declaration.
    /// </summary>
    /// <param name="node">The declaration.</param>
    /// <param name="keyword">The keyword, such as <c>for</c> or <c>extends</c>.</param>
    /// <param name="name">The name written after it.</param>
    /// <returns>The span of the whole name.</returns>
    private SourceSpan NameAfter(SyntaxNode node, string keyword, string name)
    {
        int start = node.Span.Start.Offset;
        int limit = parsed.LogicalLineEnd(start);
        return parsed.FindToken(start, limit, keyword) is { } token ? NameSpan(token.Span.End.Offset, limit, name) : DeclarationNameSpan(node, name);
    }

    /// <summary>
    /// Describes what an imported or declared name is, for the message that rejects it.
    /// </summary>
    /// <param name="symbol">The symbol.</param>
    /// <returns>A phrase such as "a function".</returns>
    private string DescribeKind(Symbol symbol)
        => symbol.Resolved.Kind switch
        {
            SymbolKind.Style => "a style",
            SymbolKind.Theme => "a theme",
            SymbolKind.Value => "a value",
            SymbolKind.Namespace => "a module alias",
            SymbolKind.Timer => "a timer",
            SymbolKind.Service => "a service",
            SymbolKind.Tray => "a tray",
            SymbolKind.Parameter => "a parameter",
            SymbolKind.Binding => "a local binding",
            _ => Describe(symbol.Resolved),
        };
}
