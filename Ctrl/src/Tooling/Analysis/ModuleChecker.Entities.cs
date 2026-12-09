namespace Markwardt.ControlScript;

internal sealed partial class ModuleChecker
{
    /// <summary>
    /// Finds the top-level symbol declared by a syntax node.
    /// </summary>
    /// <param name="syntax">The declaring syntax.</param>
    /// <param name="name">The declared name.</param>
    /// <returns>The symbol, or null when another declaration owns the name.</returns>
    private Symbol? TopSymbol(SyntaxNode syntax, string name)
        => moduleScope.Symbols.GetValueOrDefault(name) is { } symbol && ReferenceEquals(symbol.Syntax, syntax) ? symbol : null;

    /// <summary>
    /// Declares, ahead of their lines, the states, values, derived values and functions written directly in an entity body, so they can be used before their declaration.
    /// </summary>
    /// <param name="items">The body items.</param>
    private void HoistBody(IEnumerable<NodeItemSyntax> items)
    {
        foreach (StatementSyntax statement in items.OfType<NodeStatementSyntax>().Select(item => item.Statement))
        {
            switch (statement)
            {
                case VariableDeclarationSyntax variable when hoisted.Add(variable):
                    DeclarePattern(scope, variable.Pattern, SymbolKind.Value, false, variable.IsConstant);
                    break;
                case StateDeclarationSyntax state when hoisted.Add(state):
                    Declare(scope, state.Name, SymbolKind.State, DeclarationNameSpan(state, state.Name), state);
                    break;
                case DeriveDeclarationSyntax derive when hoisted.Add(derive):
                    Declare(scope, derive.Name, SymbolKind.Derive, DeclarationNameSpan(derive, derive.Name), derive);
                    break;
                case StyleSyntax { Name: { } styleName } style when hoisted.Add(style):
                    styleScopes[Declare(scope, styleName, SymbolKind.Style, DeclarationNameSpan(style, styleName), style)] = scope;
                    break;
                case FunctionDeclarationSyntax function when hoisted.Add(function):
                    Symbol local = Declare(scope, function.Name, SymbolKind.Function, DeclarationNameSpan(function, function.Name), function);
                    CreateParameterSymbols(function.Parameters, local);
                    local.Type = ReturnTypeOf(function);
                    ResolveParameterTypes(function.Parameters, local);
                    break;
            }
        }
    }

    /// <summary>
    /// Makes the named nodes of a window or component visible by name inside its body, and reports node names that collide with another declaration.
    /// </summary>
    /// <param name="owner">The window or component symbol.</param>
    private void ExposeNodes(Symbol? owner)
    {
        if (owner is null)
        {
            return;
        }

        foreach (Symbol node in owner.Members.Values.Where(member => member.Kind == SymbolKind.Node))
        {
            Symbol? clash = scope.Symbols.GetValueOrDefault(node.Name) ?? moduleScope.Symbols.GetValueOrDefault(node.Name);
            if (clash is not null)
            {
                Error(codes.NodeNameCollision, $"the node name '{node.Name}' is also {Describe(clash)} at line {clash.NameSpan.Line}", node.NameSpan, "node names are unique within their window or component and cannot reuse the name of a function or entity; name the node with a Name property");
                continue;
            }

            scope.Symbols[node.Name] = node;
        }
    }

    /// <summary>
    /// Describes what a symbol is, for messages.
    /// </summary>
    /// <param name="symbol">The symbol.</param>
    /// <returns>A phrase such as "a function".</returns>
    private string Describe(Symbol symbol)
        => symbol.Kind switch
        {
            SymbolKind.Function => "a function",
            SymbolKind.State => "a state",
            SymbolKind.Derive => "a derived value",
            SymbolKind.Window => "a window",
            SymbolKind.Component => "a component",
            SymbolKind.Record => "a record",
            SymbolKind.Enumeration => "an enumeration",
            SymbolKind.Node => "a node name",
            _ => "another declaration",
        };

    /// <summary>
    /// Checks a window declaration.
    /// </summary>
    /// <param name="window">The window.</param>
    private void CheckWindow(WindowSyntax window)
    {
        Symbol? symbol = TopSymbol(window, window.Name);
        CheckCasingOf(window.Name, DeclarationNameSpan(window, window.Name), true, "a window");
        Push();
        DeclareParameters(window.Parameters, symbol);
        if (!window.IsHidden)
        {
            foreach (ParameterSyntax parameter in window.Parameters.Where(parameter => parameter.Default is null && !parameter.IsRest))
            {
                Error(codes.BadArguments, $"the parameter '{parameter.Name}' of a window that is not hidden needs a default", parameter.Span, "only a hidden window gets its arguments from Open; give the parameter a default or mark the window hidden");
            }
        }

        HoistBody(window.Items);
        ExposeNodes(symbol);
        VisitNodeItems(window.Items, new(NodeOwner.Window, null, null));
        Pop();
    }

    /// <summary>
    /// Checks a component declaration.
    /// </summary>
    /// <param name="component">The component.</param>
    private void CheckComponent(ComponentSyntax component)
    {
        Symbol? symbol = TopSymbol(component, component.Name);
        CheckCasingOf(component.Name, DeclarationNameSpan(component, component.Name), true, "a component");
        Push();
        DeclareParameters(component.Parameters, symbol);
        HoistBody(component.Items);
        ExposeNodes(symbol);
        CheckDeclaredSlots(component);
        declaringComponent = true;
        VisitNodeItems(component.Items, new(NodeOwner.Component, null, null));
        declaringComponent = false;
        if (symbol is not null)
        {
            RecordAlwaysContained(component, symbol);
        }

        Pop();
    }

    /// <summary>
    /// Checks a tray declaration.
    /// </summary>
    /// <param name="tray">The tray.</param>
    private void CheckTray(TraySyntax tray)
    {
        Push();
        HoistBody(tray.Items);
        VisitNodeItems(tray.Items, new(NodeOwner.Tray, null, null));
        Pop();
    }

    /// <summary>
    /// Checks a style declaration, its properties, state blocks and part blocks.
    /// </summary>
    /// <param name="style">The style.</param>
    private void CheckStyle(StyleSyntax style)
    {
        Symbol? symbol = null;
        if (style.Name is { } name)
        {
            symbol = scope.Symbols.GetValueOrDefault(name) is { } local && ReferenceEquals(local.Syntax, style) ? local : TopSymbol(style, name);
            if (symbol is not null)
            {
                CheckCasing(symbol, camel: false, "a style");
            }
            else
            {
                CheckCasingOf(name, DeclarationNameSpan(style, name), true, "a style");
            }
        }

        StyleFacts facts = FactsOf(style, scope, symbol is null ? [] : [symbol]);
        if (symbol is not null)
        {
            symbol.Style = facts;
        }

        if (style.ForWidget is { } target)
        {
            CheckStyleTarget(style, target);
        }

        CheckStyleBases(style, symbol, facts.Restriction);
        WidgetInfo? widget = facts.Restriction is { } restriction ? widgets.Find(restriction.Key) : null;
        Push();
        VisitNodeItems(style.Items, new(NodeOwner.Style, widget, style.ForWidget ?? facts.Restriction?.Name));
        Pop();
    }

    private void CheckStyleTarget(StyleSyntax style, string target)
    {
        if (widgets.Find(target) is not null || services.StyleParts.TryGetKind(target, out _))
        {
            return;
        }

        SourceSpan targetSpan = NameAfter(style, "for", target);
        QualifiedResolution found = ResolveDeclared(target, targetSpan.Start.Offset, SymbolKind.Component);
        if (found.IsSettled)
        {
            return;
        }

        if (found.Symbol is { Resolved.Kind: SymbolKind.Component or SymbolKind.Import } component)
        {
            AddReference(component, found.Span, ReferenceKind.Read);
            return;
        }

        IReadOnlyList<string> near = widgets.Names.Append("Window").Nearest(target);
        SourceSpan wrong = found.Symbol is null ? targetSpan : found.Span;
        Error(codes.UnknownName, $"unknown widget '{target}' in a style", wrong, DidYouMean(near), Suggest(near, wrong, target));
    }

    /// <summary>
    /// Checks a theme declaration: the base theme, the token properties and the nested type styles.
    /// </summary>
    /// <param name="theme">The theme.</param>
    private void CheckTheme(ThemeSyntax theme)
    {
        Symbol? symbol = TopSymbol(theme, theme.Name);
        if (symbol is not null)
        {
            CheckCasing(symbol, camel: false, "a theme");
        }

        if (theme.Extends is { } baseName and not ("Dark" or "Light"))
        {
            CheckThemeBase(theme, baseName);
        }

        foreach (PropertyItemSyntax property in theme.Properties)
        {
            VisitBinding(property.Value, property.Name == "Fonts" ? StaticType.ListOf(StaticType.String) : ExpectedForToken(property.Name));
        }

        foreach (StyleSyntax style in theme.Styles)
        {
            CheckStyle(style);
        }
    }

    private void CheckThemeBase(ThemeSyntax theme, string baseName)
    {
        SourceSpan span = NameAfter(theme, "extends", baseName);
        QualifiedResolution found = ResolveDeclared(baseName, span.Start.Offset, SymbolKind.Theme);
        if (found.IsSettled)
        {
            return;
        }

        if (found.Symbol is { Resolved.Kind: SymbolKind.Theme or SymbolKind.Import } baseSymbol)
        {
            AddReference(baseSymbol, found.Span, ReferenceKind.Read);
            return;
        }

        IReadOnlyList<string> near = VisibleNames().Where(candidate => scope.Lookup(candidate)?.Resolved.Kind == SymbolKind.Theme).Append("Dark").Append("Light").Nearest(baseName);
        Error(codes.UnknownName, $"unknown theme '{baseName}'", found.Span, DidYouMean(near) ?? "a theme extends Dark, Light or another theme", Suggest(near, found.Span, baseName));
    }

    /// <summary>
    /// Gives the expected type of a theme token when it is one of the built-in tokens.
    /// </summary>
    /// <param name="token">The token name.</param>
    /// <returns>The expected type, or unknown for a token of the theme's own.</returns>
    private StaticType ExpectedForToken(string token)
        => token switch
        {
            "Background" or "Surface" or "SurfaceAlternate" or "Text" or "TextMuted" or "Accent" or "AccentText" or "Border" or "Danger" or "Warning" or "Success" => StaticType.Color,
            "CornerRadius" or "Spacing" or "FontSize" => StaticType.Number,
            "Font" or "MonospaceFont" => StaticType.String,
            _ => StaticType.Unknown,
        };

    /// <summary>
    /// Completes the module: adds the permission that writing a shared state needs and turns the collected casing issues into warnings.
    /// </summary>
    private void Finish()
    {
        foreach (Symbol state in module.Symbols.Where(symbol => symbol is { Kind: SymbolKind.State, IsWritten: true, Syntax: StateDeclarationSyntax { SharedKey: not null } }))
        {
            Need("WriteStore", "a shared state that is assigned", state.NameSpan);
        }

        ReportCasing();
    }
}
