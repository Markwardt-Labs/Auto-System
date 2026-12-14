namespace Markwardt.ControlScript;

internal sealed partial class ModuleChecker
{
    private bool nodeArguments;

    /// <summary>
    /// Visits the items of a node body in the given context.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <param name="context">What the items belong to.</param>
    private void VisitNodeItems(IEnumerable<NodeItemSyntax> items, NodeContext context)
    {
        foreach (NodeItemSyntax item in items)
        {
            VisitNodeItem(item, context);
        }
    }

    /// <summary>
    /// Visits one node body item.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="context">What the item belongs to.</param>
    private void VisitNodeItem(NodeItemSyntax item, NodeContext context)
    {
        if (context.InTray || context.Owner == NodeOwner.Tray)
        {
            CheckTrayItem(item, context);
        }

        switch (item)
        {
            case PropertyItemSyntax property:
                VisitProperty(property, context);
                break;
            case TwoWayBindingSyntax twoWay:
                CheckPropertyName(twoWay.Name, TextSpan(twoWay.Span.Start.Offset, twoWay.Name.Length), context);
                Visit(twoWay.Target, null, true);
                break;
            case NodeStatementSyntax { Statement: HandlerSyntax handler }:
                VisitNodeHandler(handler, context);
                break;
            case NodeStatementSyntax { Statement: StyleSyntax style }:
                CheckStyle(style);
                break;
            case NodeStatementSyntax statement:
                VisitStatement(statement.Statement, context.Owner is NodeOwner.Window or NodeOwner.Component ? StatementContext.EntityBody : StatementContext.Other);
                break;
            case SlotSyntax slot:
                VisitSlot(slot);
                break;
            case ShortcutSyntax shortcut:
                VisitShortcut(shortcut);
                break;
            case StateBlockSyntax block:
                foreach (PropertyItemSyntax property in block.Properties)
                {
                    VisitProperty(property, context with { Owner = NodeOwner.Style });
                }

                break;
            case PartBlockSyntax part:
                VisitPart(part.Name, TextSpan(part.Span.Start.Offset, part.Name.Length), part.Items, context);
                break;
            case TemplateSyntax template:
                CheckTemplatePlacement(template, context);
                VisitTemplate(template);
                break;
            case NodeElementSyntax element:
                VisitElement(element, context);
                break;
            case NodeIfSyntax nodeIf:
                foreach (NodeBranchSyntax branch in nodeIf.Branches)
                {
                    bindingDepth++;
                    Condition(branch.Condition);
                    bindingDepth--;
                    VisitNodeBlock(branch.Block, context);
                }

                if (nodeIf.ElseBlock is { } elseBlock)
                {
                    VisitNodeBlock(elseBlock, context);
                }

                break;
            case NodeForSyntax nodeFor:
                VisitNodeFor(nodeFor, context);
                break;
            case NodeMatchSyntax nodeMatch:
                VisitNodeMatch(nodeMatch, context);
                break;
        }
    }

    /// <summary>
    /// Visits a block of node items in its own scope.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <param name="context">What the block belongs to.</param>
    private void VisitNodeBlock(NodeBlockSyntax block, NodeContext context)
    {
        NodeContext inner = context with { InBlock = true };
        Push();
        HoistBody(block.Items);
        foreach (NodeItemSyntax item in block.Items)
        {
            bool misplaced = ReportMisplaced(item, context, "applies to a node, and an 'if', 'for' or 'match' block holds only nodes, shortcuts and declarations", "write it in the body of a node, and let an inline 'if' choose the value, such as Enabled: if busy then false else true");

            // A stray part block has no widget to be checked against.
            if (!misplaced || item is not NodeElementSyntax)
            {
                VisitNodeItem(item, inner);
            }
        }

        Pop();
    }

    /// <summary>
    /// Visits an expression that is a binding: synchronous, pure and re-evaluated when its inputs change.
    /// </summary>
    /// <param name="value">The expression.</param>
    /// <param name="expected">The expected type, if known.</param>
    /// <returns>The result of the expression.</returns>
    private ExprResult VisitBinding(ExpressionSyntax value, StaticType? expected = null)
    {
        int saved = bindingDepth;
        bindingDepth = value is LambdaExpressionSyntax ? 0 : bindingDepth + 1;
        ExprResult result = Visit(value, expected);
        bindingDepth = saved;
        return result;
    }

    /// <summary>
    /// Finds the property types a node context accepts.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <returns>The map from property name to catalog type name.</returns>
    private IReadOnlyDictionary<string, string> PropertiesOf(NodeContext context)
        => context.Owner switch
        {
            NodeOwner.Window => widgets.WindowProperties,
            NodeOwner.Tray => widgets.TrayProperties,
            NodeOwner.Style => widgets.StyleProperties,
            _ => widgets.PropertyNames(context.Widget).ToDictionary(name => name, name => widgets.PropertyType(context.Widget, name) ?? "Any"),
        };

    /// <summary>
    /// Reports a property name that the context does not have.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <param name="span">The span of the name.</param>
    /// <param name="context">The context.</param>
    /// <returns>The catalog type name of the property, or null when it is unknown.</returns>
    private string? CheckPropertyName(string name, SourceSpan span, NodeContext context)
    {
        if (context.Lenient)
        {
            return null;
        }

        IReadOnlyDictionary<string, string> properties = PropertiesOf(context);
        if (properties.TryGetValue(name, out string? type))
        {
            return type;
        }

        IReadOnlyList<string> near = properties.Keys.Nearest(name);
        string owner = context.Owner switch
        {
            NodeOwner.Window => "a window",
            NodeOwner.Tray => "a tray",
            NodeOwner.Style => context.Name is null ? "a style" : $"style for {context.Name}",
            _ => $"'{context.Name}'",
        };
        Error(codes.UnknownMember, $"unknown property '{name}' on {owner}", span, DidYouMean(near), Suggest(near, span, name));
        return null;
    }

    /// <summary>
    /// Checks a property line: the name, the value type and, for Style, where the styles may be used.
    /// </summary>
    /// <param name="property">The property.</param>
    /// <param name="context">What the property belongs to.</param>
    private void VisitProperty(PropertyItemSyntax property, NodeContext context)
    {
        string? type = CheckPropertyName(property.Name, TextSpan(property.Span.Start.Offset, property.Name.Length), context);
        if (property.Name == "Name" && context.Owner is NodeOwner.Element or NodeOwner.Window or NodeOwner.Component)
        {
            return;
        }

        StaticType expected = type is null ? StaticType.Unknown : ExpectedFor(type, property.Name);
        ExprResult result = VisitBinding(property.Value, expected);
        if (type is not null)
        {
            CheckAssignable(expected, result.Type, property.Value, $"the property '{property.Name}'");
        }

        if (property.Name == "Style")
        {
            CheckStyleUse(property.Value, context);
        }
    }

    /// <summary>
    /// Checks an event handler written in a node body.
    /// </summary>
    /// <param name="handler">The handler.</param>
    /// <param name="context">What the handler belongs to.</param>
    private void VisitNodeHandler(HandlerSyntax handler, NodeContext context)
    {
        SourceSpan span = NameSpan(handler.Span.Start.Offset, parsed.LogicalLineEnd(handler.Span.Start.Offset), handler.EventName);
        IReadOnlyList<string> events = context.Owner switch
        {
            NodeOwner.Window => widgets.WindowEvents,
            NodeOwner.Tray => widgets.TrayEvents,
            _ => widgets.EventNames(context.Widget),
        };
        if (!context.Lenient && !events.Contains(handler.EventName))
        {
            IReadOnlyList<string> near = events.Nearest(handler.EventName);
            string owner = context.Owner switch
            {
                NodeOwner.Window => "a window",
                NodeOwner.Tray => "a tray",
                _ => $"'{context.Name}'",
            };
            Error(codes.UnknownMember, $"{owner} has no event '{handler.EventName}'", span, DidYouMean(near) ?? $"its events are {string.Join(", ", events)}", Suggest(near, span, handler.EventName));
        }

        int saved = bindingDepth;
        bindingDepth = context.Widget?.Name == "Canvas" && handler.EventName == "Draw" ? 1 : 0;
        Push();
        DeclareHandlerParameters(handler.Parameters);
        VisitBlock(handler.Body.Statements);
        Pop();
        bindingDepth = saved;
    }

    /// <summary>
    /// Checks a shortcut: its key and modifiers and its body.
    /// </summary>
    /// <param name="shortcut">The shortcut.</param>
    private void VisitShortcut(ShortcutSyntax shortcut)
    {
        Visit(shortcut.Key, StaticType.EnumerationOf("Key"));
        if (shortcut.Modifiers is { } modifiers)
        {
            StaticType modifierType = StaticType.EnumerationOf("ModifierKey");
            Visit(modifiers, modifiers is ListExpressionSyntax ? StaticType.ListOf(modifierType) : modifierType);
        }

        int saved = bindingDepth;
        bindingDepth = 0;
        VisitBody(shortcut.Body);
        bindingDepth = saved;
    }

    /// <summary>
    /// Checks an item or cell template.
    /// </summary>
    /// <param name="template">The template.</param>
    private void VisitTemplate(TemplateSyntax template)
    {
        Push();
        DeclareHandlerParameters(template.Parameters);
        HoistBody(template.Block.Items);
        NodeContext inner = new(NodeOwner.Element, null, null) { Lenient = true };
        foreach (NodeItemSyntax item in template.Block.Items)
        {
            bool misplaced = ReportMisplaced(item, inner, "applies to a node, and a template holds only the nodes of a row or cell", "write it on a node inside the template, such as a Row", true);
            if (!misplaced || item is not NodeElementSyntax)
            {
                VisitNodeItem(item, inner);
            }
        }

        Pop();
    }

    /// <summary>
    /// Checks a for loop in a node tree, including whether its items are keyed.
    /// </summary>
    /// <param name="nodeFor">The loop.</param>
    /// <param name="context">What the loop belongs to.</param>
    private void VisitNodeFor(NodeForSyntax nodeFor, NodeContext context)
    {
        bindingDepth++;
        ExprResult iterable = Visit(nodeFor.Iterable);
        bindingDepth--;
        Push();
        StaticType element = ElementOf(iterable.Type);
        foreach (Symbol symbol in BindPattern(nodeFor.Pattern, false, element, SymbolKind.Binding))
        {
            symbol.IsTainted |= iterable.Tainted;
            CheckCasing(symbol, camel: true, "a loop variable");
        }

        VisitPatternParts(nodeFor.Pattern, element);
        if (nodeFor.Key is { } key)
        {
            VisitBinding(key);
        }
        else
        {
            CheckKeyed(nodeFor, element);
        }

        VisitNodeBlock(nodeFor.Block, context);
        Pop();
    }

    /// <summary>
    /// Warns when the items of a node-tree loop have no key of their own and the loop names none.
    /// </summary>
    /// <param name="nodeFor">The loop.</param>
    /// <param name="element">The static type of the items.</param>
    private void CheckKeyed(NodeForSyntax nodeFor, StaticType element)
    {
        if (!element.IsKnown)
        {
            return;
        }

        List<string> fields = [];
        switch (element.Kind)
        {
            case StaticTypeKind.Enumeration or StaticTypeKind.Text or StaticTypeKind.Integer or StaticTypeKind.Number or StaticTypeKind.Condition:
                return;
            case StaticTypeKind.Record:
                if (DeclarationOf(element) is { Kind: SymbolKind.Record, Syntax: RecordSyntax declared })
                {
                    if (declared.Fields.Any(field => field.IsKey))
                    {
                        return;
                    }

                    fields = [.. declared.Fields.Select(field => field.Name)];
                }
                else if (registry.FindRecord(element.Name) is { } registered)
                {
                    if (registered.KeyField is not null || library.BuiltinKey(registered.Name) is not null)
                    {
                        return;
                    }

                    fields = [.. registered.Fields.Select(field => field.Name)];
                }
                else
                {
                    return;
                }

                break;
        }

        string[] preferred = ["Identifier", "Id", "Name", "Path"];
        string[] candidates = [.. preferred.Where(fields.Contains)];
        string? variable = nodeFor.Pattern is BindingPatternSyntax binding ? binding.Name : null;
        List<DiagnosticFix> fixes = [];
        string hint = "name an expression that identifies each item with 'key'";
        if (variable is not null && candidates.Length == 1)
        {
            int end = parsed.End(nodeFor.Iterable);
            fixes.Add(Replace($"add 'key {variable}.{candidates[0]}'", parsed.Span(end, end), $" key {variable}.{candidates[0]}"));
            hint = $"add 'key {variable}.{candidates[0]}'";
        }

        Warning(codes.MissingKey, "the items of this loop have no key, so they are matched by position and keep no state when the list changes", TextSpan(nodeFor.Span.Start.Offset, 3), hint, fixes);
    }

    /// <summary>
    /// Checks a match in a node tree.
    /// </summary>
    /// <param name="nodeMatch">The match.</param>
    /// <param name="context">What the match belongs to.</param>
    private void VisitNodeMatch(NodeMatchSyntax nodeMatch, NodeContext context)
    {
        bindingDepth++;
        ExprResult subject = Visit(nodeMatch.Subject);
        bindingDepth--;
        foreach (NodeMatchArmSyntax arm in nodeMatch.Arms)
        {
            Push();
            BindArm(arm.Pattern, subject);
            if (arm.Guard is not null)
            {
                bindingDepth++;
                Condition(arm.Guard);
                bindingDepth--;
            }

            VisitNodeBlock(arm.Block, context);
            Pop();
        }

        CheckExhaustive(nodeMatch.Span, subject.Type, nodeMatch.Arms.Select(arm => (arm.Pattern, arm.Guard is not null)));
    }

    /// <summary>
    /// Checks a node line: whether the widget or component exists, its arguments and its body.
    /// </summary>
    /// <param name="element">The node.</param>
    /// <param name="parent">What the node belongs to.</param>
    private void VisitElement(NodeElementSyntax element, NodeContext parent)
    {
        SourceSpan nameSpan = TextSpan(element.Span.Start.Offset, element.Name.Length);
        WidgetInfo? widget = widgets.Find(element.Name);
        QualifiedResolution? found = widget is null ? ResolveDeclared(element.Name, element.Span.Start.Offset, SymbolKind.Component) : null;
        Symbol? component = found?.Symbol is { Resolved.Kind: SymbolKind.Component } declared ? declared : null;
        NodeContext context;
        if (component is not null)
        {
            componentUses[element] = component.Resolved;
            AddReference(component, found!.Span, ReferenceKind.Call);
            WidgetInfo? root = RootOf(component, []).Widget is { } rootName ? widgets.Find(rootName) : null;
            context = new(NodeOwner.Element, root, element.Name, component) { Lenient = root is null };
            VisitComponentArguments(element, component.Resolved);
        }
        else if (widget is not null)
        {
            context = new(NodeOwner.Element, widget, element.Name);
            VisitWidgetArguments(element, widget);
        }
        else if (IsPartUse(element, parent))
        {
            VisitPart(element.Name, nameSpan, element.Items, parent);
            return;
        }
        else
        {
            ReportUnknownElement(element, found!, nameSpan);
            context = new(NodeOwner.Element, null, element.Name) { Lenient = true };
            foreach (ArgumentSyntax argument in element.Arguments)
            {
                VisitBinding(argument.Value);
            }
        }

        if (element.DefaultEvent is { } statement)
        {
            VisitDefaultEvent(element, statement, context, widget);
        }

        context = context with { InTray = parent.InTray || parent.Owner == NodeOwner.Tray };
        if (widget is not null)
        {
            CheckRepeatedTemplates(element, widget);
        }

        Push();
        HoistBody(element.Items);
        if (component is not null)
        {
            VisitUsageItems(element, component.Resolved, context);
        }
        else if (widget is not null)
        {
            VisitNodeItems(element.Items, context);
        }
        else
        {
            VisitUnknownItems(element.Items, context);
        }

        Pop();
    }

    private void VisitUnknownItems(IReadOnlyList<NodeItemSyntax> items, NodeContext context)
    {
        foreach (NodeItemSyntax item in items)
        {
            if (item is SlotSyntax { Items.Count: > 0 } filling)
            {
                VisitSlotContent(filling);
            }
            else
            {
                VisitNodeItem(item, context);
            }
        }
    }

    private void ReportUnknownElement(NodeElementSyntax element, QualifiedResolution found, SourceSpan nameSpan)
    {
        if (found.IsSettled)
        {
            return;
        }

        if (element.Name.Contains('.', StringComparison.Ordinal) && found.Symbol is { } other)
        {
            AddReference(other, found.Span, ReferenceKind.Read);
            if (other.Resolved.Kind != SymbolKind.Import)
            {
                Error(codes.UnknownName, $"'{element.Name}' is {DescribeKind(other)}, not a component", found.Span, "only a widget or a component can be written as a node");
            }

            return;
        }

        IReadOnlyList<string> near = widgets.Names.Concat(VisibleNames().Where(candidate => scope.Lookup(candidate)?.Resolved.Kind == SymbolKind.Component)).Nearest(element.Name);
        Error(codes.UnknownName, $"unknown widget or component '{element.Name}'", nameSpan, DidYouMean(near) ?? "see 'ctrl docs' for the widgets, or declare a component", Suggest(near, nameSpan, element.Name));
    }

    /// <summary>
    /// Tells whether a node line is really a part block: a name alone with only properties below it, inside a widget.
    /// </summary>
    /// <param name="element">The node.</param>
    /// <param name="parent">What the node belongs to.</param>
    /// <returns>True when the line has the shape of a part block.</returns>
    private bool IsPartUse(NodeElementSyntax element, NodeContext parent)
        => !element.Name.Contains('.', StringComparison.Ordinal) && element.Arguments.Count == 0 && element.DefaultEvent is null && element.Items.All(item => item is PropertyItemSyntax or StateBlockSyntax or TwoWayBindingSyntax) && parent.Owner is NodeOwner.Element or NodeOwner.Style or NodeOwner.Window;

    /// <summary>
    /// Checks a part block: the part must exist on the widget, and its properties must be style properties.
    /// </summary>
    /// <param name="name">The part name.</param>
    /// <param name="span">The span of the name.</param>
    /// <param name="items">The items below it.</param>
    /// <param name="context">The widget context.</param>
    private void VisitPart(string name, SourceSpan span, IReadOnlyList<NodeItemSyntax> items, NodeContext context)
    {
        string? widgetName = context.Owner == NodeOwner.Window ? "Window" : context.Widget?.Name ?? context.Name;
        if (!context.Lenient && widgetName is not null)
        {
            if (services.StyleParts.TryGetKind(widgetName, out SceneWidgetKind kind))
            {
                if (services.StyleValidator.ValidatePart(kind, name) is { } problem)
                {
                    IReadOnlyList<string> near = problem.Candidates.Nearest(name);
                    Error(codes.BadStyle, problem.Message, span, DidYouMean(near), Suggest(near, span, name));
                }
            }
            else
            {
                Error(codes.BadStyle, $"'{name}' is not a part of {widgetName}, which has no parts, and no widget or component has that name", span);
            }
        }

        NodeContext inner = context with { Owner = NodeOwner.Style, Lenient = context.Lenient };
        foreach (NodeItemSyntax item in items)
        {
            VisitNodeItem(item, inner);
        }
    }

    /// <summary>
    /// Checks the arguments of a widget node: the primary argument and named properties.
    /// </summary>
    /// <param name="element">The node.</param>
    /// <param name="widget">The widget.</param>
    private void VisitWidgetArguments(NodeElementSyntax element, WidgetInfo widget)
    {
        bool primaryGiven = false;
        foreach (ArgumentSyntax argument in element.Arguments)
        {
            string? property = argument.Name;
            if (property is null)
            {
                if (widget.Primary is null || primaryGiven)
                {
                    Error(codes.BadArguments, widget.Primary is null ? $"{widget.Name} has no primary argument" : $"{widget.Name} takes one positional argument, its {widget.Primary}", argument.Span, widget.Primary is null ? "set its properties on the lines below, or by name" : $"pass the others by name, such as {widget.Name}(Property: value)");
                    VisitBinding(argument.Value);
                    continue;
                }

                primaryGiven = true;
                property = widget.Primary;
            }
            else if (widgets.PropertyType(widget, property) is null)
            {
                SourceSpan span = ArgumentNameSpan(argument);
                IReadOnlyList<string> near = widgets.PropertyNames(widget).Nearest(property);
                Error(codes.UnknownMember, $"unknown property '{property}' on '{widget.Name}'", span, DidYouMean(near), Suggest(near, span, property));
                VisitBinding(argument.Value);
                continue;
            }

            string type = widgets.PropertyType(widget, property)!;
            StaticType expected = ExpectedFor(type, property);
            ExprResult result = VisitBinding(argument.Value, expected);
            CheckAssignable(expected, result.Type, argument.Value, $"the property '{property}'");
        }
    }

    /// <summary>
    /// Checks the arguments of a component node against the component's parameters.
    /// </summary>
    /// <param name="element">The node.</param>
    /// <param name="component">The component symbol.</param>
    private void VisitComponentArguments(NodeElementSyntax element, Symbol component)
    {
        if (component.Syntax is not ComponentSyntax syntax)
        {
            return;
        }

        Signature signature = FromParameters(component, syntax.Parameters);
        List<(ArgumentSyntax Argument, SigParam? Param)> bound = BindArguments(signature, element.Arguments, element);
        bindingDepth++;
        nodeArguments = true;
        VisitArguments(bound, StaticType.Unknown, null, false);
        nodeArguments = false;
        bindingDepth--;
    }

    /// <summary>
    /// Checks the statement after a node line's arrow, which handles the widget's default event.
    /// </summary>
    /// <param name="element">The node.</param>
    /// <param name="statement">The handler statement.</param>
    /// <param name="context">The node's context.</param>
    /// <param name="widget">The built-in widget, if the node is one.</param>
    private void VisitDefaultEvent(NodeElementSyntax element, StatementSyntax statement, NodeContext context, WidgetInfo? widget)
    {
        if (widget is not null && widget.DefaultEvent is null)
        {
            Error(codes.UnknownMember, $"'{element.Name}' has no default event, so '=>' does not apply to it", statement.Span, "write the handler as 'on Event' in the body of the node");
        }
        else if (context.Component is not null && context.Widget?.DefaultEvent is null && !context.Lenient)
        {
            Error(codes.UnknownMember, $"the root of '{element.Name}' has no default event, so '=>' does not apply to it", statement.Span);
        }

        int saved = bindingDepth;
        bindingDepth = 0;
        Push();
        scope.Symbols["event"] = new() { Name = "event", Kind = SymbolKind.Binding, Module = module.Path, NameSpan = element.Span, Type = StaticType.Unknown };
        VisitStatement(statement, StatementContext.Other);
        Pop();
        bindingDepth = saved;
    }

    /// <summary>
    /// The kind of body a node item belongs to.
    /// </summary>
    private enum NodeOwner
    {
        Window,

        Component,

        Tray,

        Element,

        Style,

        SlotContent,
    }

    /// <summary>
    /// What the items being visited belong to: their owner, the built-in widget when there is one, and whether unknown names should be tolerated.
    /// </summary>
    private sealed record NodeContext(NodeOwner Owner, WidgetInfo? Widget, string? Name, Symbol? Component = null)
    {
        public bool Lenient { get; init; }

        public bool InBlock { get; init; }

        public bool InTray { get; init; }
    }
}
