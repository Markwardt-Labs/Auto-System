namespace Markwardt.ControlScript;

internal sealed partial class ModuleChecker
{
    private readonly Dictionary<Symbol, Scope> styleScopes = [];

    /// <summary>
    /// Works out what a style amounts to with its bases, following the bases declared in this module. A base of another module has already been worked out.
    /// </summary>
    /// <param name="style">The style symbol.</param>
    /// <param name="visiting">The styles being worked out, which stops a cycle.</param>
    /// <returns>The facts.</returns>
    private StyleFacts FactsOf(Symbol style, HashSet<Symbol> visiting)
    {
        Symbol resolved = style.Resolved;
        if (!styleScopes.TryGetValue(resolved, out Scope? declared) || resolved.Syntax is not StyleSyntax syntax)
        {
            return resolved.Style ?? new();
        }

        if (!visiting.Add(resolved))
        {
            return new();
        }

        StyleFacts facts = FactsOf(syntax, declared, visiting);
        visiting.Remove(resolved);
        return facts;
    }

    private StyleFacts FactsOf(StyleSyntax syntax, Scope declared, HashSet<Symbol> visiting)
    {
        StyleRestriction? restriction = syntax.ForWidget is null ? null : RestrictionFor(syntax.ForWidget, declared);
        List<string> parts = [.. syntax.Items.OfType<PartBlockSyntax>().Select(part => part.Name)];
        foreach (QualifiedNameSyntax name in syntax.Extends)
        {
            if (Peek(name.Name, declared) is { Resolved.Kind: SymbolKind.Style } found)
            {
                StyleFacts inherited = FactsOf(found, visiting);
                restriction ??= syntax.ForWidget is null ? inherited.Restriction : null;
                parts.AddRange(inherited.Parts);
            }
        }

        return new() { Restriction = restriction, Parts = [.. parts.Distinct()] };
    }

    private StyleRestriction? RestrictionFor(string target, Scope from)
    {
        if (widgets.Find(target) is not null || services.StyleParts.TryGetKind(target, out _))
        {
            return new() { Key = target, Name = target };
        }

        return Peek(target, from)?.Resolved is { Kind: SymbolKind.Component } component ? new() { Key = $"{component.Module}\n{component.Name}", Name = component.Name } : null;
    }

    /// <summary>
    /// Finds whether the bases of a style lead back to it.
    /// </summary>
    /// <param name="goal">The style to reach.</param>
    /// <param name="current">The style to start from.</param>
    /// <param name="visited">The styles already followed.</param>
    /// <returns>The names along the way, ending with the goal, or null when there is no way back.</returns>
    private List<string>? PathBack(Symbol goal, Symbol current, HashSet<Symbol> visited)
    {
        if (ReferenceEquals(goal, current))
        {
            return [current.Name];
        }

        if (!visited.Add(current) || !styleScopes.TryGetValue(current, out Scope? declared) || current.Syntax is not StyleSyntax syntax)
        {
            return null;
        }

        foreach (QualifiedNameSyntax name in syntax.Extends)
        {
            if (Peek(name.Name, declared)?.Resolved is { Kind: SymbolKind.Style } next && PathBack(goal, next, visited) is { } rest)
            {
                rest.Insert(0, current.Name);
                return rest;
            }
        }

        return null;
    }

    /// <summary>
    /// Checks the bases of a style: that each is a named style without a cycle, and that what they are limited to and the parts they style agree with the style.
    /// </summary>
    /// <param name="style">The style.</param>
    /// <param name="symbol">The symbol of a named style, or null.</param>
    /// <param name="restriction">What the style is limited to.</param>
    private void CheckStyleBases(StyleSyntax style, Symbol? symbol, StyleRestriction? restriction)
    {
        StyleRestriction? own = style.ForWidget is null ? null : RestrictionFor(style.ForWidget, scope);
        StyleRestriction? first = own;
        foreach (QualifiedNameSyntax name in style.Extends)
        {
            QualifiedResolution found = ResolveDeclared(name.Name, name.Span.Start.Offset, SymbolKind.Style);
            if (found.IsSettled)
            {
                continue;
            }

            if (found.Symbol is not { } target)
            {
                ReportUnknownBase(name.Name, found.Span);
                continue;
            }

            AddReference(target, found.Span, ReferenceKind.Read);
            if (target.Resolved.Kind != SymbolKind.Style)
            {
                if (target.Resolved.Kind != SymbolKind.Import)
                {
                    Error(codes.BadStyleBase, $"'{name.Name}' is {DescribeKind(target)} and not a named style, so it cannot be extended", found.Span, "list named styles after 'extends'");
                }

                continue;
            }

            if (symbol is not null && PathBack(symbol, target.Resolved, []) is { } back)
            {
                Error(codes.BadStyleBase, $"the bases of the style '{symbol.Name}' form a cycle: {string.Join(" -> ", back.Prepend(symbol.Name))}", found.Span, "remove one of these bases");
                continue;
            }

            if (IsLaterLocal(target.Resolved, style))
            {
                Error(codes.UnknownName, $"the style '{name.Name}' is declared further down, so it cannot be extended here", found.Span, "the styles of a body are built in order: declare the base first");
            }

            StyleFacts facts = FactsOf(target, []);
            if (facts.Restriction is { } inherited)
            {
                if (first is not null && first.Key != inherited.Key)
                {
                    Error(codes.BadStyle, $"the base '{name.Name}' is for {inherited.Name}, but this style is for {first.Name}", found.Span, own is null ? "extend styles that are for the same widget" : $"extend a style for {first.Name}, or one declared without 'for'");
                }

                first ??= inherited;
            }
            else if (restriction is not null)
            {
                CheckInheritedParts(name.Name, facts.Parts, restriction, found.Span);
            }
        }
    }

    private bool IsLaterLocal(Symbol target, StyleSyntax style)
        => styleScopes.TryGetValue(target, out Scope? declared) && !ReferenceEquals(declared, moduleScope) && ReferenceEquals(declared, scope) && target.Syntax!.Span.Start.Offset > style.Span.Start.Offset;

    private void CheckInheritedParts(string baseName, IReadOnlyList<string> parts, StyleRestriction restriction, SourceSpan span)
    {
        bool hasParts = services.StyleParts.TryGetKind(restriction.Key, out SceneWidgetKind kind);
        foreach (string part in parts)
        {
            if (!hasParts)
            {
                Error(codes.BadStyle, $"the base '{baseName}' styles the part '{part}', but {restriction.Name} has no parts", span);
            }
            else if (services.StyleValidator.ValidatePart(kind, part) is not null)
            {
                Error(codes.BadStyle, $"the base '{baseName}' styles the part '{part}', which is not a part of {restriction.Name}", span, "extend a base without that part, or limit the style to a widget that has it");
            }
        }
    }

    private void ReportUnknownBase(string name, SourceSpan span)
    {
        if (widgets.Find(name) is not null || name == "Window" || services.Protected.Contains(name))
        {
            Error(codes.BadStyleBase, $"'{name}' is not a named style, so it cannot be extended", span, "a type style has no name; move what you want to share into a named style and extend that");
            return;
        }

        IReadOnlyList<string> near = VisibleNames().Where(candidate => scope.Lookup(candidate)?.Resolved.Kind == SymbolKind.Style).Nearest(name);
        Error(codes.UnknownName, $"unknown style '{name}'", span, DidYouMean(near) ?? "declare the style, or import it", Suggest(near, span, name));
    }

    /// <summary>
    /// Reports a named style used on a widget it is not for.
    /// </summary>
    /// <param name="value">The value of a Style property.</param>
    /// <param name="context">The context of the node.</param>
    private void CheckStyleUse(ExpressionSyntax value, NodeContext context)
    {
        string? widget = context.Owner switch
        {
            NodeOwner.Window => "Window",
            NodeOwner.Element when context.Component is null => context.Widget?.Name,
            _ => null,
        };
        if (widget is null)
        {
            return;
        }

        IEnumerable<ExpressionSyntax> entries = value is ListExpressionSyntax list ? list.Elements : [value];
        foreach (ExpressionSyntax entry in entries)
        {
            if (StyleName(entry) is { } name && Peek(name, scope) is { Resolved.Kind: SymbolKind.Style } found && FactsOf(found, []).Restriction is { } restriction && restriction.Key != widget)
            {
                Error(codes.BadStyle, $"the style '{name}' is for {restriction.Name} and cannot be used on a {widget}", parsed.Extent(entry), $"use it on a {restriction.Name}, or declare it and its bases without 'for' to use it anywhere", []);
            }
        }
    }

    private string? StyleName(ExpressionSyntax expression)
        => expression switch
        {
            NameExpressionSyntax name => name.Name,
            MemberExpressionSyntax member when StyleName(member.Target) is { } target => $"{target}.{member.Name}",
            _ => null,
        };
}
