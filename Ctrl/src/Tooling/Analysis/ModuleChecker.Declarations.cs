namespace Markwardt.ControlScript;

internal sealed partial class ModuleChecker
{
    private void BindImports()
    {
        foreach (ImportInfo import in module.Imports)
        {
            ImportSyntax syntax = import.Syntax;
            if (import.Module is not { } target)
            {
                if (!import.Reported)
                {
                    Error(codes.BadImport, $"cannot find the module \"{syntax.Path}\"", import.PathSpan, "the path is relative to the importing file, and the .ctrl extension is optional");
                }

                foreach (string missing in syntax.Alias is not null ? [syntax.Alias] : syntax.Names.Select(item => item.Alias ?? item.Name))
                {
                    Placeholder(missing, import.PathSpan, syntax);
                }

                continue;
            }

            if (syntax.IsStyleRequest)
            {
                continue;
            }

            if (syntax.Alias is not null)
            {
                SourceSpan aliasSpan = NameSpan(import.PathSpan.End.Offset, parsed.LogicalLineEnd(syntax.Span.Start.Offset), syntax.Alias);
                Symbol alias = Declare(moduleScope, syntax.Alias, SymbolKind.Namespace, aliasSpan, syntax, duplicateCode: codes.BadImport);
                alias.Type = StaticType.Unknown;
                alias.Source = target;
                foreach (Symbol export in target.Exports)
                {
                    alias.Members.TryAdd(export.Name, export);
                }

                continue;
            }

            if (syntax.Names.Count > 0)
            {
                foreach (ImportNameSyntax name in syntax.Names)
                {
                    SourceSpan nameSpan = TextSpan(name.Span.Start.Offset, name.Name.Length);
                    Symbol? export = target.Exports.FirstOrDefault(candidate => candidate.Name == name.Name);
                    if (export is null)
                    {
                        bool isPrivate = target.TopLevel.TryGetValue(name.Name, out Symbol? hidden) && hidden.Module == target.Path;
                        IReadOnlyList<string> near = [.. target.Exports.Select(candidate => candidate.Name)];
                        near = near.Nearest(name.Name);
                        Placeholder(name.Alias ?? name.Name, nameSpan, syntax);
                        Error(
                            codes.BadImport,
                            isPrivate ? $"'{name.Name}' is private to {Path.GetFileName(target.Path)} and cannot be imported" : $"{Path.GetFileName(target.Path)} declares no '{name.Name}'",
                            nameSpan,
                            isPrivate ? "remove 'private' in the module to export it" : DidYouMean(near),
                            Suggest(near, nameSpan, name.Name));
                        continue;
                    }

                    ImportSymbol(name.Alias ?? name.Name, export, name.Alias is null ? nameSpan : NameSpan(nameSpan.End.Offset, parsed.LogicalLineEnd(syntax.Span.Start.Offset), name.Alias), syntax);
                    module.References.Add(new() { Symbol = export, Span = nameSpan, Kind = ReferenceKind.Import });
                }

                continue;
            }

            foreach (Symbol export in target.Exports)
            {
                ImportSymbol(export.Name, export, import.PathSpan, syntax);
            }
        }
    }

    private void ImportSymbol(string name, Symbol export, SourceSpan span, SyntaxNode syntax)
    {
        if (moduleScope.Symbols.TryGetValue(name, out Symbol? existing))
        {
            if (!ReferenceEquals(existing.Resolved, export.Resolved))
            {
                Error(codes.BadImport, $"the imported name '{name}' collides with another name in this module", span, $"import it with an alias: import {name} as {Alias(name)} from \"{Path.GetFileName(export.Module)}\"");
            }

            return;
        }

        Symbol symbol = new() { Name = name, Kind = SymbolKind.Import, Module = module.Path, NameSpan = span, Syntax = syntax, Target = export, Type = export.Type };
        moduleScope.Symbols[name] = symbol;
        module.Symbols.Add(symbol);
    }

    private void Placeholder(string name, SourceSpan span, SyntaxNode syntax)
    {
        if (!moduleScope.Symbols.ContainsKey(name))
        {
            moduleScope.Symbols[name] = new() { Name = name, Kind = SymbolKind.Import, Module = module.Path, NameSpan = span, Syntax = syntax, Type = StaticType.Unknown };
        }
    }

    private string Alias(string name)
        => name + "Item";

    private void DeclareTopLevel(IReadOnlyList<StatementSyntax> statements)
    {
        foreach (StatementSyntax statement in statements)
        {
            switch (statement)
            {
                case FunctionDeclarationSyntax function:
                    CreateParameterSymbols(function.Parameters, DeclareEntity(function, function.Name, SymbolKind.Function, function.IsPrivate));
                    break;
                case WindowSyntax window:
                    Symbol windowSymbol = DeclareEntity(window, window.Name, SymbolKind.Window, window.IsPrivate);
                    windowSymbol.Type = StaticType.HandleOf("Window");
                    CreateParameterSymbols(window.Parameters, windowSymbol);
                    break;
                case ComponentSyntax component:
                    Symbol componentSymbol = DeclareEntity(component, component.Name, SymbolKind.Component, component.IsPrivate);
                    CreateParameterSymbols(component.Parameters, componentSymbol);
                    break;
                case RecordSyntax record:
                    Symbol recordSymbol = DeclareEntity(record, record.Name, SymbolKind.Record, record.IsPrivate);
                    recordSymbol.Type = StaticType.RecordOf(record.Name, recordSymbol);
                    Scope fieldScope = new(null);
                    foreach (RecordFieldSyntax field in record.Fields)
                    {
                        Declare(fieldScope, field.Name, SymbolKind.Field, TextSpan(field.Span.Start.Offset, field.Name.Length), field, parent: recordSymbol);
                    }

                    break;
                case EnumerationSyntax enumeration:
                    Symbol enumerationSymbol = DeclareEntity(enumeration, enumeration.Name, SymbolKind.Enumeration, enumeration.IsPrivate);
                    enumerationSymbol.Type = StaticType.EnumerationOf(enumeration.Name, enumerationSymbol);
                    Scope memberScope = new(null);
                    foreach (EnumerationMemberSyntax member in enumeration.Members)
                    {
                        Declare(memberScope, member.Name, SymbolKind.Member, TextSpan(member.Span.Start.Offset, member.Name.Length), member, parent: enumerationSymbol);
                    }

                    break;
                case StyleSyntax { Name: { } styleName } style:
                    DeclareEntity(style, styleName, SymbolKind.Style, style.IsPrivate);
                    break;
                case ThemeSyntax theme:
                    DeclareEntity(theme, theme.Name, SymbolKind.Theme, theme.IsPrivate);
                    break;
                case TimerSyntax timer:
                    DeclareEntity(timer, timer.Name, SymbolKind.Timer, timer.IsPrivate).Type = StaticType.HandleOf("Timer");
                    break;
                case ServiceSyntax service:
                    DeclareEntity(service, service.Name, SymbolKind.Service, service.IsPrivate);
                    break;
                case TraySyntax tray:
                    DeclareEntity(tray, tray.Name, SymbolKind.Tray, tray.IsPrivate);
                    break;
                case TestSyntax test:
                    DeclareEntity(test, test.Name, SymbolKind.Test, false);
                    break;
                case VariableDeclarationSyntax variable:
                    DeclarePattern(moduleScope, variable.Pattern, SymbolKind.Value, variable.IsPrivate, variable.IsConstant);
                    break;
                case StateDeclarationSyntax state:
                    Declare(moduleScope, state.Name, SymbolKind.State, DeclarationNameSpan(state, state.Name), state, state.IsPrivate);
                    break;
                case DeriveDeclarationSyntax derive:
                    Declare(moduleScope, derive.Name, SymbolKind.Derive, DeclarationNameSpan(derive, derive.Name), derive, derive.IsPrivate);
                    break;
            }
        }
    }

    private void ResolveSignatures(IReadOnlyList<StatementSyntax> statements)
    {
        foreach (StatementSyntax statement in statements)
        {
            switch (statement)
            {
                case FunctionDeclarationSyntax function when moduleScope.Symbols.GetValueOrDefault(function.Name) is { } symbol && ReferenceEquals(symbol.Syntax, function):
                    symbol.Type = ReturnTypeOf(function);
                    ResolveParameterTypes(function.Parameters, symbol);
                    break;
                case WindowSyntax window when moduleScope.Symbols.GetValueOrDefault(window.Name) is { } symbol:
                    ResolveParameterTypes(window.Parameters, symbol);
                    break;
                case ComponentSyntax component when moduleScope.Symbols.GetValueOrDefault(component.Name) is { } symbol:
                    ResolveParameterTypes(component.Parameters, symbol);
                    break;
                case RecordSyntax record when moduleScope.Symbols.GetValueOrDefault(record.Name) is { } symbol:
                    foreach (RecordFieldSyntax field in record.Fields)
                    {
                        if (symbol.Members.GetValueOrDefault(field.Name) is { } fieldSymbol)
                        {
                            fieldSymbol.Type = TypeFromSyntax(field.Type);
                        }
                    }

                    break;
                case StyleSyntax { Name: { } styleName } style when moduleScope.Symbols.GetValueOrDefault(styleName) is { } symbol && ReferenceEquals(symbol.Syntax, style):
                    styleScopes[symbol] = moduleScope;
                    break;
                case StateDeclarationSyntax { Type: { } type } state when moduleScope.Symbols.GetValueOrDefault(state.Name) is { } symbol:
                    symbol.Type = TypeFromSyntax(type);
                    break;
                case VariableDeclarationSyntax { Type: { } type, Pattern: BindingPatternSyntax binding } when moduleScope.Symbols.GetValueOrDefault(binding.Name) is { } symbol:
                    symbol.Type = TypeFromSyntax(type);
                    break;
            }
        }
    }

    private void CollectAllNodeNames(IReadOnlyList<StatementSyntax> statements)
    {
        foreach (ComponentSyntax component in statements.OfType<ComponentSyntax>())
        {
            if (moduleScope.Symbols.GetValueOrDefault(component.Name) is { } symbol && ReferenceEquals(symbol.Syntax, component))
            {
                symbol.Root = RootOf(symbol, []);
            }
        }

        foreach (StatementSyntax statement in statements)
        {
            (string? name, IReadOnlyList<NodeItemSyntax> items) = statement switch
            {
                WindowSyntax window => (window.Name, window.Items),
                ComponentSyntax component => (component.Name, component.Items),
                _ => ((string?)null, (IReadOnlyList<NodeItemSyntax>)[]),
            };
            if (name is not null && moduleScope.Symbols.GetValueOrDefault(name) is { } symbol && ReferenceEquals(symbol.Syntax, statement))
            {
                CollectNodeNames(items, symbol);
            }
        }
    }

    private ComponentRoot RootOf(Symbol component, HashSet<Symbol> visiting)
    {
        Symbol resolved = component.Resolved;
        if (resolved.Module != module.Path || resolved.Syntax is not ComponentSyntax syntax)
        {
            return resolved.Root ?? ComponentRoot.Varying;
        }

        if (!visiting.Add(resolved))
        {
            return ComponentRoot.Varying;
        }

        return services.ComponentRoots.Classify(syntax, line => widgets.Find(line.Name) is not null
            ? new ComponentRoot { Shape = ComponentRootShape.Fixed, Widget = line.Name }
            : Peek(line.Name, moduleScope)?.Resolved is { Kind: SymbolKind.Component } nested ? RootOf(nested, visiting) : ComponentRoot.Varying);
    }

    private Symbol DeclareEntity(SyntaxNode syntax, string name, SymbolKind kind, bool isPrivate)
    {
        SourceSpan span = DeclarationNameSpan(syntax, name);
        if (services.Protected.Contains(name))
        {
            Error(
                codes.ProtectedName,
                $"'{name}' is the name of a built-in and cannot be declared",
                span,
                "built-in names are protected so that declaring one cannot change what existing calls mean; pick another name");
        }

        Symbol symbol = Declare(moduleScope, name, kind, span, syntax, isPrivate, duplicateCode: codes.DuplicateTopLevel);
        symbol.Type = kind switch
        {
            SymbolKind.Function => StaticType.Unknown,
            _ => symbol.Type,
        };
        return symbol;
    }

    private void DeclarePattern(Scope target, PatternSyntax pattern, SymbolKind kind, bool isPrivate = false, bool isConstant = false)
    {
        switch (pattern)
        {
            case BindingPatternSyntax binding:
                Declare(target, binding.Name, kind, binding.Span, binding, isPrivate).IsConstant = isConstant;
                break;
            case RestPatternSyntax rest:
                Declare(target, rest.Name, kind, TextSpan(rest.Span.Start.Offset + 3, rest.Name.Length), rest, isPrivate);
                break;
            case ListPatternSyntax list:
                foreach (PatternSyntax item in list.Items)
                {
                    DeclarePattern(target, item, kind, isPrivate);
                }

                break;
            case MapPatternSyntax map:
                DeclareEntries(target, map.Entries, kind, isPrivate);
                break;
            case RecordPatternSyntax record:
                DeclareEntries(target, record.Entries, kind, isPrivate);
                break;
            case AlternativesPatternSyntax alternatives when alternatives.Alternatives.Count > 0:
                DeclarePattern(target, alternatives.Alternatives[0], kind, isPrivate);
                break;
        }
    }

    private void DeclareEntries(Scope target, IReadOnlyList<PatternEntrySyntax> entries, SymbolKind kind, bool isPrivate)
    {
        foreach (PatternEntrySyntax entry in entries)
        {
            if (entry.Pattern is null || entry.IsRest)
            {
                int offset = entry.Span.Start.Offset + (entry.IsRest ? 3 : 0);
                Declare(target, entry.Name, kind, TextSpan(offset, entry.Name.Length), entry, isPrivate);
            }
            else
            {
                DeclarePattern(target, entry.Pattern, kind, isPrivate);
            }
        }
    }

    private void CollectNodeNames(IReadOnlyList<NodeItemSyntax> items, Symbol owner)
    {
        List<NodeElementSyntax> elements = [];
        HashSet<NodeElementSyntax> repeated = new(ReferenceEqualityComparer.Instance);
        foreach (NodeItemSyntax item in items)
        {
            foreach (SyntaxNode descendant in services.Walker.Descendants(item))
            {
                if (descendant is NodeElementSyntax element)
                {
                    elements.Add(element);
                }
                else if (descendant is NodeForSyntax or TemplateSyntax)
                {
                    repeated.UnionWith(services.Walker.Descendants(descendant).OfType<NodeElementSyntax>());
                }
            }
        }

        foreach (NodeElementSyntax element in elements)
        {
            if (widgets.Find(element.Name) is null && Peek(element.Name, moduleScope)?.Resolved is { Kind: SymbolKind.Component } used && !owner.Uses.Contains(used))
            {
                owner.Uses.Add(used);
            }
        }

        HashSet<string> taken = new(StringComparer.Ordinal);
        Dictionary<NodeElementSyntax, (string Name, SourceSpan Span)> explicitNames = [];
        foreach (NodeElementSyntax element in elements)
        {
            foreach (PropertyItemSyntax property in element.Items.OfType<PropertyItemSyntax>())
            {
                if (property is { Name: "Name", Value: NameExpressionSyntax name })
                {
                    explicitNames[element] = (name.Name, name.Span);
                    taken.Add(name.Name);
                }
            }
        }

        Dictionary<string, int> counts = new(StringComparer.Ordinal);
        foreach (NodeElementSyntax element in elements)
        {
            string? name;
            SourceSpan span;
            bool isExplicit = explicitNames.TryGetValue(element, out (string Name, SourceSpan Span) given);
            if (isExplicit)
            {
                name = given.Name;
                span = given.Span;
            }
            else
            {
                name = AutoName(element);
                span = element.Span;
                if (name is null)
                {
                    continue;
                }

                if (!repeated.Contains(element))
                {
                    int count = counts.GetValueOrDefault(name) + 1;
                    string candidate = Numbered(name, count);
                    while (owner.Members.ContainsKey(candidate) || (count > 1 && taken.Contains(candidate)))
                    {
                        candidate = Numbered(name, ++count);
                    }

                    counts[name] = count;
                    name = candidate;
                }
            }

            if (owner.Members.TryGetValue(name, out Symbol? existing))
            {
                if (isExplicit)
                {
                    Error(codes.NodeNameCollision, $"the node name '{name}' is already used at line {existing.NameSpan.Line}", span, "a node name is unique within its window or component");
                }

                continue;
            }

            Symbol node = new() { Name = name, Kind = SymbolKind.Node, Module = module.Path, NameSpan = span, Syntax = element, Parent = owner };
            node.Type = StaticType.HandleOf("Node");
            owner.Members[name] = node;
            module.Symbols.Add(node);
            module.References.Add(new() { Symbol = node, Span = isExplicit ? span : TextSpan(element.Span.Start.Offset, element.Name.Length), Kind = ReferenceKind.Declaration });
        }
    }

    private string Numbered(string name, int number)
        => number <= 1 ? name : name + number.ToString(CultureInfo.InvariantCulture);

    private string? AutoName(NodeElementSyntax element)
    {
        string? primary = widgets.Find(element.Name) is { } widget
            ? widget.Primary
            : Peek(element.Name, moduleScope)?.Resolved is { Kind: SymbolKind.Component, Syntax: ComponentSyntax { Parameters: [{ IsRest: false } first, ..] } } component && RootOf(component, []).Shape == ComponentRootShape.Fixed ? first.Name : null;
        if (primary is null || element.Arguments.Count == 0 || element.Arguments[0] is not { Value: StringLiteralSyntax literal } argument || (argument.Name is not null && argument.Name != primary) || literal.Parts.Any(part => part is not TextPartSyntax))
        {
            return null;
        }

        string label = string.Concat(literal.Parts.OfType<TextPartSyntax>().Select(part => part.Text));
        StringBuilder builder = new();
        bool upper = true;
        foreach (char character in label)
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(upper ? char.ToUpperInvariant(character) : character);
                upper = false;
            }
            else
            {
                upper = true;
            }
        }

        if (builder.Length == 0 || !char.IsLetter(builder[0]))
        {
            return null;
        }

        return builder + element.Name[(element.Name.LastIndexOf('.') + 1)..];
    }
}
