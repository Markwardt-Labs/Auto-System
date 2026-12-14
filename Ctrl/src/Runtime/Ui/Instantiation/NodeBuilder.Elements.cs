namespace Markwardt.ControlScript;

internal sealed partial class NodeBuilder
{
    private async ValueTask<ChildSegment> BuildElement(NodeElementSyntax element, BuildFrame frame, string key)
    {
        NodeGuard guard = new(key, frame.Lifetime, frame.Window.Updates);
        BuildFrame guarded = frame with { Guard = guard };
        try
        {
            guard.Attach(await BuildSegment(element, guarded, key));
        }
        catch (ScriptException exception) when (exception.Error.Kind.Name != "CancelledError" && !exception.Data.Contains(BuildLimits.Marker))
        {
            string description = $"{element.Name} {exception.Error.Message}";
            errors.Report(description, exception, frame.Window);
            guard.Fail(guard, description, element.Span);
        }

        return guard;
    }

    private async ValueTask<ChildSegment> BuildSegment(NodeElementSyntax element, BuildFrame frame, string key)
    {
        frame.Lifetime.Reserve();
        UiWidgetInfo? widget = catalog.Find(element.Name);
        if (widget is not null)
        {
            return new StaticSegment([await BuildWidget(element, widget, frame, key)]);
        }

        if (frame.Scope.FindQualified(element.Name) is EntityValue { Definition: ComponentDefinition component })
        {
            return await BuildComponent(element, component, frame, key);
        }

        throw ScriptException.ReferenceError($"'{element.Name}' is neither a widget nor a component.{frame.Scope.VisibleNames.Where(name => char.IsUpper(name[0])).Concat(WidgetNames()).DidYouMean(element.Name)}");
    }

    private IEnumerable<string> WidgetNames()
        => Enum.GetNames<SceneWidgetKind>().Where(name => catalog.Find(name) is not null);

    private async ValueTask<SceneNode> BuildWidget(NodeElementSyntax element, UiWidgetInfo widget, BuildFrame frame, string key)
    {
        SceneNode node = new(key, widget.Kind);
        frame.Lifetime.Track(node);
        IScriptScope scope = frame.Scope.CreateChild();
        BuildFrame inner = frame with { Scope = scope, Path = $"{frame.Path}/{key}" };
        NodeBehavior behavior = new(node, widget, scope) { RepeatKey = frame.RepeatKey };
        frame.Window.Register(behavior);
        ApplyArguments(node, behavior, widget, element, inner);
        RegisterName(node, element, widget, frame);
        await BuildBody(node, behavior, element.Items, inner, element.DefaultEvent);
        return node;
    }

    private void ApplyArguments(SceneNode node, NodeBehavior behavior, UiWidgetInfo widget, NodeElementSyntax element, BuildFrame frame)
    {
        Dictionary<string, ScriptItem> ignored = [];
        int position = 0;
        foreach (ArgumentSyntax argument in element.Arguments)
        {
            string name = argument.Name ?? (widget.Primary is not null && position++ == 0 ? widget.Primary : throw ScriptException.ValueError($"{widget.Name} takes {(widget.Primary is null ? "no positional argument" : "one positional argument, the " + widget.Primary)}"));
            ApplyProperty(node, behavior, widget, name, argument.Value, false, argument.Span, frame, ignored);
        }
    }

    private void RegisterName(SceneNode node, NodeElementSyntax element, UiWidgetInfo widget, BuildFrame frame)
    {
        string? name = ClaimName(element, widget.Primary, widget.Name, frame);
        if (name is not null)
        {
            ApplyName(node, name, frame);
        }
    }

    /// <summary>
    /// Decides the name of a node before its body is built, so that names are numbered in tree order, and holds it until <see cref="ApplyName" /> or <see cref="NameScope.Release" />.
    /// </summary>
    private string? ClaimName(NodeElementSyntax element, string? primary, string suffix, BuildFrame frame)
    {
        string? name = ExplicitName(element);
        if (name is not null)
        {
            return name;
        }

        name = AutoName(element, primary, suffix);
        return name is null || frame.Repeated ? name : frame.Names.Reserve(name);
    }

    private void ApplyName(SceneNode node, string name, BuildFrame frame)
    {
        node.Name = name;
        frame.Names.Register(name, node, frame.Repeated);
        frame.Names.Release(name);
        if (frame.NameOwner.FindLocal(name) is null)
        {
            frame.NameOwner.Declare(name, new NodeRefValue(frame.Window, frame.Names, name), VariableKind.Definition);
        }
    }

    private string? ExplicitName(NodeElementSyntax element)
    {
        PropertyItemSyntax? property = element.Items.OfType<PropertyItemSyntax>().FirstOrDefault(item => item.Name == "Name");
        return property?.Value switch
        {
            NameExpressionSyntax name => name.Name,
            StringLiteralSyntax { Parts: [TextPartSyntax text] } => text.Text,
            _ => null,
        };
    }

    private string? AutoName(NodeElementSyntax element, string? primary, string suffix)
    {
        if (primary is null || element.Arguments.Count == 0)
        {
            return null;
        }

        ArgumentSyntax first = element.Arguments[0];
        if (first.Name is not null && first.Name != primary)
        {
            return null;
        }

        if (first.Value is not StringLiteralSyntax literal || literal.Parts.Any(part => part is not TextPartSyntax))
        {
            return null;
        }

        string label = string.Concat(literal.Parts.OfType<TextPartSyntax>().Select(part => part.Text));
        StringBuilder builder = new();
        bool upper = true;
        foreach (char character in label)
        {
            if (!char.IsLetterOrDigit(character))
            {
                upper = true;
                continue;
            }

            builder.Append(upper ? char.ToUpperInvariant(character) : character);
            upper = false;
        }

        return builder.Length > 0 && char.IsLetter(builder[0]) ? builder + suffix : null;
    }

    private async ValueTask<ChildSegment> BuildComponent(NodeElementSyntax element, ComponentDefinition component, BuildFrame frame, string key)
    {
        if (frame.Depth >= frame.Window.Limits.MaximumComponentDepth)
        {
            throw frame.Window.Limits.Exceeded($"Components are nested more than {frame.Window.Limits.MaximumComponentDepth} deep at '{component.Name}'. A component that uses itself needs an 'if', 'for' or 'match' that ends the recursion");
        }

        ComponentSyntax syntax = component.Syntax;
        IScriptScope scope = component.Scope.CreateChild();
        string path = $"{frame.Path}/{key}:{component.ModulePath}#{component.Name}";
        scope.Identity = path;
        frame.Lifetime.Add(frame.Window.TrackComponent(scope));
        BindParameters(syntax.Parameters, element, component, frame, scope);
        HashSet<string> declared = [.. Placeholders(syntax.Items)];
        ComponentRoot shape = RootOf(component, new(ReferenceEqualityComparer.Instance));
        UiWidgetInfo? rootWidget = shape.Widget is null ? null : catalog.Find(shape.Widget);
        List<NodeItemSyntax> rootItems = [];
        List<NodeItemSyntax> unnamed = [];
        List<NodeItemSyntax> declarations = [];
        List<SlotSyntax> fillings = [];
        foreach (NodeItemSyntax item in element.Items)
        {
            switch (item)
            {
                case NodeElementSyntax part when IsUsagePart(part, rootWidget, frame.Scope):
                    rootItems.Add(part);
                    break;
                case NodeElementSyntax or NodeIfSyntax or NodeForSyntax or NodeMatchSyntax or SlotSyntax { Items.Count: 0 }:
                    unnamed.Add(item);
                    break;
                case SlotSyntax filling:
                    fillings.Add(filling);
                    break;
                case NodeStatementSyntax { Statement: not HandlerSyntax }:
                    declarations.Add(item);
                    break;
                default:
                    rootItems.Add(item);
                    break;
            }
        }

        BuildFrame callerFrame = frame with { Scope = frame.Scope.CreateChild() };
        List<SceneStyle> usageStyles = await Declare(declarations, callerFrame);
        BuildFrame body = new()
        {
            Window = frame.Window,
            Scope = scope,
            NameOwner = scope,
            Names = new NameScope(frame.Window.Names),
            Lifetime = frame.Lifetime,
            ModuleDirectory = Path.GetDirectoryName(component.ModulePath) ?? frame.ModuleDirectory,
            Repeated = frame.Repeated,
            RepeatKey = frame.RepeatKey,
            Guard = frame.Guard,
            Path = path,
            Depth = frame.Depth + 1,
            Slots = FillSlots(component, declared, unnamed, fillings, callerFrame with { Path = $"{path}/slot" }),
        };
        int split = element.Name.LastIndexOf('.');
        string? primary = syntax.Parameters is [{ IsRest: false } first, ..] ? first.Name : null;
        string? name = shape.Shape == ComponentRootShape.Fixed || ExplicitName(element) is not null ? ClaimName(element, primary, element.Name[(split + 1)..], frame) : null;
        try
        {
            ComponentSegment group = new([.. await Declare(syntax.Items, body), .. usageStyles]);
            await AddChildren(group, syntax.Items, body, key + ".");
            foreach (ShortcutSyntax shortcut in syntax.Items.OfType<ShortcutSyntax>())
            {
                AddLooseShortcut(shortcut, body, () => group.Nodes);
            }

            IReadOnlyList<SceneNode> roots = group.Nodes;
            SceneNode? root = roots.Count == 1 ? roots[0] : null;
            if (root is not null)
            {
                root.Components = [.. root.Components, new SceneComponent { Name = component.Name, Module = component.ModulePath }];
                if (name is not null)
                {
                    ApplyName(root, name, frame);
                }
            }

            if (rootItems.Count > 0 || element.DefaultEvent is not null)
            {
                ApplyToRoot(component, shape, root, element.DefaultEvent, rootItems, callerFrame);
            }

            return group;
        }
        finally
        {
            if (name is not null)
            {
                frame.Names.Release(name);
            }
        }
    }

    private ComponentRoot RootOf(ComponentDefinition component, HashSet<ComponentDefinition> visiting)
    {
        if (!visiting.Add(component))
        {
            return ComponentRoot.Varying;
        }

        return componentRoots.Classify(component.Syntax, line => catalog.Find(line.Name) is not null
            ? new ComponentRoot { Shape = ComponentRootShape.Fixed, Widget = line.Name }
            : component.Scope.FindQualified(line.Name) is EntityValue { Definition: ComponentDefinition nested } ? RootOf(nested, visiting) : ComponentRoot.Varying);
    }

    private bool IsUsagePart(NodeElementSyntax element, UiWidgetInfo? root, IScriptScope scope)
    {
        if (element.Name.Contains('.', StringComparison.Ordinal) || element.Arguments.Count > 0 || element.DefaultEvent is not null || !element.Items.All(item => item is PropertyItemSyntax or StateBlockSyntax or TwoWayBindingSyntax))
        {
            return false;
        }

        if (root is not null && IsPartBlock(root, element))
        {
            return true;
        }

        return catalog.Find(element.Name) is null && scope.FindQualified(element.Name) is not EntityValue { Definition: ComponentDefinition };
    }

    private void ApplyToRoot(ComponentDefinition component, ComponentRoot shape, SceneNode? root, StatementSyntax? defaultEvent, IReadOnlyList<NodeItemSyntax> items, BuildFrame caller)
    {
        NodeBehavior behavior = (shape.Shape == ComponentRootShape.Never || root is null ? null : caller.Window.FindBehavior(root))
            ?? throw ScriptException.ValueError($"{component.Name} does not have a single root node, so lines that apply to the root cannot be used on it");
        UiWidgetInfo widget = behavior.Info ?? catalog.Window;
        if (items.OfType<NodeElementSyntax>().FirstOrDefault(item => !IsPartBlock(widget, item)) is { } unknown)
        {
            throw ScriptException.ValueError($"'{unknown.Name}' is not a part of {widget.Name}, the root of {component.Name}.{parts.PartsOf(widget.Kind).DidYouMean(unknown.Name)}");
        }

        if (defaultEvent is not null)
        {
            AddDefaultEvent(behavior, widget, defaultEvent, caller.Scope);
        }

        Dictionary<string, ScriptItem> scripted = [];
        foreach (NodeItemSyntax item in items)
        {
            ApplyOwnItem(root!, behavior, widget, item, caller, scripted);
        }
    }

    private Dictionary<string, SlotContent> FillSlots(ComponentDefinition component, HashSet<string> declared, List<NodeItemSyntax> unnamed, List<SlotSyntax> fillings, BuildFrame caller)
    {
        Dictionary<string, SlotContent> slots = new(StringComparer.Ordinal);
        if (unnamed.Count > 0)
        {
            slots[string.Empty] = declared.Contains(string.Empty)
                ? new SlotContent(unnamed, caller)
                : throw ScriptException.ValueError($"{component.Name} has no unnamed slot, so it takes no child nodes");
        }

        foreach (SlotSyntax filling in fillings)
        {
            string name = filling.Name ?? throw ScriptException.ValueError("'slot' takes no block; content of the unnamed slot is written directly in the component usage");
            if (!declared.Contains(name))
            {
                throw ScriptException.ValueError($"{component.Name} has no slot '{name}'.{declared.Where(slot => slot.Length > 0).DidYouMean(name)}");
            }

            if (!slots.TryAdd(name, new SlotContent(filling.Items, caller with { Path = $"{caller.Path}:{name}" })))
            {
                throw ScriptException.ValueError($"The slot {name} of {component.Name} is filled twice");
            }
        }

        return slots;
    }

    private IEnumerable<string> Placeholders(IEnumerable<NodeItemSyntax> items)
        => items.SelectMany(item => item switch
        {
            SlotSyntax { Items.Count: 0 } placeholder => [placeholder.Name ?? string.Empty],
            SlotSyntax filling => Placeholders(filling.Items),
            NodeElementSyntax element => Placeholders(element.Items),
            NodeIfSyntax conditional => Placeholders(conditional.Branches.SelectMany(branch => branch.Block.Items).Concat(conditional.ElseBlock?.Items ?? [])),
            NodeForSyntax loop => Placeholders(loop.Block.Items),
            NodeMatchSyntax match => Placeholders(match.Arms.SelectMany(arm => arm.Block.Items)),
            TemplateSyntax template => Placeholders(template.Block.Items),
            _ => [],
        });

    private void BindParameters(IReadOnlyList<ParameterSyntax> parameters, NodeElementSyntax element, Definition definition, BuildFrame caller, IScriptScope target)
    {
        List<ArgumentSyntax> positional = [.. element.Arguments.Where(argument => argument.Name is null)];
        int next = 0;
        foreach (ParameterSyntax parameter in parameters)
        {
            ScriptType? type = parameter.Type is null ? null : evaluator.ResolveType(parameter.Type, definition.Scope);
            if (parameter.IsRest)
            {
                ListValue rest = ListValue.Of(positional.Skip(next).Select(argument => Evaluate(argument.Value, caller.Scope, null, parameter.Name)));
                next = positional.Count;
                target.Declare(parameter.Name, rest);
                continue;
            }

            ArgumentSyntax? argument = element.Arguments.FirstOrDefault(candidate => candidate.Name == parameter.Name);
            if (argument is null && next < positional.Count)
            {
                argument = positional[next++];
            }

            if (argument is null)
            {
                ScriptValue fallback = parameter.Default is not null
                    ? Evaluate(parameter.Default, target, type, parameter.Name)
                    : throw ScriptException.ValueError($"{definition.Name} needs the argument '{parameter.Name}'");
                target.Declare(parameter.Name, type is null ? fallback : type.Coerce(fallback), VariableKind.Let, type);
                continue;
            }

            ExpressionSyntax expression = argument.Value;
            if (classifier.IsConstant(expression))
            {
                ScriptValue constant = Evaluate(expression, caller.Scope, type, parameter.Name);
                target.Declare(parameter.Name, type is null ? constant : type.Coerce(constant), VariableKind.Let, type);
                continue;
            }

            IDerivedCell cell = graph.CreateDerived(parameter.Name, () =>
            {
                ScriptValue value = Evaluate(expression, caller.Scope, type, parameter.Name);
                return type is null ? value : type.Coerce(value);
            });
            if (type?.CallbackSignature is not null)
            {
                graph.Untrack(() => cell.Value);
            }

            Variable variable = new(parameter.Name, VariableKind.Derive, type);
            variable.Attach(cell);
            target.Add(variable);
        }
    }
}
