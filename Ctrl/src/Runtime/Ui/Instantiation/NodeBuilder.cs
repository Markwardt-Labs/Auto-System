namespace Markwardt.ControlScript;

/// <summary>
/// Turns the items of a node body into live scene nodes: declarations, properties as reactive bindings, event handlers, two-way bindings, styles, shortcuts, child nodes, components with slots, and the structural items <c>if</c>, <c>for</c> and <c>match</c>.
/// </summary>
internal interface INodeBuilder
{
    /// <summary>
    /// Builds the body of a node that already exists (a window root): declares what the body declares, applies its properties, handlers and styles, and builds its children.
    /// </summary>
    /// <param name="owner">The node.</param>
    /// <param name="behavior">The behavior of the node.</param>
    /// <param name="items">The body items.</param>
    /// <param name="frame">The frame the body is built in.</param>
    /// <param name="defaultEvent">The statement of a <c>=&gt;</c> default event handler, or <see langword="null" />.</param>
    /// <returns>A task completing when the body is built.</returns>
    ValueTask BuildBody(SceneNode owner, NodeBehavior behavior, IReadOnlyList<NodeItemSyntax> items, BuildFrame frame, StatementSyntax? defaultEvent = null);

    /// <summary>
    /// Creates the behavior of a window root.
    /// </summary>
    /// <param name="root">The root node.</param>
    /// <param name="scope">The scope of the window body.</param>
    /// <returns>The behavior, with the window pseudo widget.</returns>
    NodeBehavior CreateWindowBehavior(SceneNode root, IScriptScope scope);

    /// <summary>
    /// Builds the nodes of a node body's children into an assembly: the node items of the list in order.
    /// </summary>
    /// <param name="assembly">Receives the segments.</param>
    /// <param name="items">The body items.</param>
    /// <param name="frame">The frame.</param>
    /// <param name="prefix">The key prefix of the children.</param>
    /// <param name="owner">The widget whose body the items are, so its part blocks are not taken for children, or <see langword="null" />.</param>
    /// <returns>A task completing when the segments are added.</returns>
    ValueTask AddChildren(SegmentGroup assembly, IReadOnlyList<NodeItemSyntax> items, BuildFrame frame, string prefix, UiWidgetInfo? owner = null);
}

/// <inheritdoc />
internal sealed partial class NodeBuilder(IScriptProgram program, IReactiveGraph graph, IUiWidgetCatalog catalog, ISceneValueConverter converter, IExpressionClassifier classifier, IUiThemeService themes, IStylePartCatalog parts, IValueOperations operations, IUiErrorSink errors, IComponentRootRule componentRoots, ITextMeasurer measurer) : INodeBuilder
{
    private readonly IEvaluator evaluator = program.Evaluator;
    private readonly INodeStructures structures = new NodeStructures(graph, program.Evaluator, operations);

    /// <inheritdoc />
    public NodeBehavior CreateWindowBehavior(SceneNode root, IScriptScope scope)
        => new(root, null, scope);

    /// <inheritdoc />
    public async ValueTask BuildBody(SceneNode owner, NodeBehavior behavior, IReadOnlyList<NodeItemSyntax> items, BuildFrame frame, StatementSyntax? defaultEvent = null)
    {
        UiWidgetInfo widget = behavior.Info ?? catalog.Window;
        foreach (SceneStyle style in await Declare(items, frame))
        {
            owner.LocalStyles.Add(style);
        }

        if (defaultEvent is not null)
        {
            AddDefaultEvent(behavior, widget, defaultEvent, frame.Scope);
        }

        Dictionary<string, ScriptItem> scripted = [];
        foreach (NodeItemSyntax item in items)
        {
            ApplyOwnItem(owner, behavior, widget, item, frame, scripted);
        }

        ChildAssembly assembly = new(frame.Window, owner);
        await AddChildren(assembly, items, frame, string.Empty, widget);
        BuildSpecial(owner, behavior, widget, items, frame, scripted, assembly);
        if (ReferenceEquals(owner, frame.Window.Root))
        {
            assembly.Add(frame.Window.Notices.Segment);
        }

        assembly.Commit();
    }

    /// <inheritdoc />
    public async ValueTask AddChildren(SegmentGroup assembly, IReadOnlyList<NodeItemSyntax> items, BuildFrame frame, string prefix, UiWidgetInfo? owner = null)
    {
        for (int index = 0; index < items.Count; index++)
        {
            NodeItemSyntax item = items[index];
            string key = prefix + index.ToString(CultureInfo.InvariantCulture);
            switch (item)
            {
                // A widget's own shortcuts are applied with its properties, and a component's once its roots are known.
                case ShortcutSyntax shortcut when owner is null && assembly is not ComponentSegment:
                    AddLooseShortcut(shortcut, frame, () => assembly.Nodes is { Count: > 0 } shown ? shown : [frame.Window.Root]);
                    break;
                case NodeElementSyntax element when owner is null || !IsPartBlock(owner, element):
                    assembly.Add(await BuildElement(element, frame, key));
                    break;
                case NodeIfSyntax conditional:
                    assembly.Add(BuildIf(conditional, frame, key));
                    break;
                case NodeForSyntax loop:
                    assembly.Add(BuildFor(loop, frame, key));
                    break;
                case NodeMatchSyntax match:
                    assembly.Add(BuildMatch(match, frame, key));
                    break;
                case SlotSyntax { Items.Count: 0 } placeholder:
                    if (frame.Slots?.GetValueOrDefault(placeholder.Name ?? string.Empty) is { } content)
                    {
                        assembly.Add(await PlaceSlot(content, frame, key + ".s"));
                    }

                    break;
                case SlotSyntax filling:
                    throw ScriptException.ValueError(filling.Name is null
                        ? "'slot' takes no block; content of the unnamed slot is written directly in the component usage"
                        : $"'slot {filling.Name}' with a block fills a slot only directly inside a component usage");
            }
        }
    }

    /// <summary>
    /// Builds the content of a slot where its placeholder is: in the caller's scope and names, but owned by the place it is shown, so it goes away with it.
    /// </summary>
    private async ValueTask<ChildSegment> PlaceSlot(SlotContent content, BuildFrame placeholder, string prefix)
    {
        BuildFrame inner = content.Frame with
        {
            Scope = content.Frame.Scope.CreateChild(),
            Lifetime = placeholder.Lifetime,
            Depth = placeholder.Depth,
            Repeated = content.Frame.Repeated || placeholder.Repeated,
            RepeatKey = content.Frame.RepeatKey ?? placeholder.RepeatKey,
        };
        await Declare(content.Items, inner);
        SegmentGroup group = new();
        await AddChildren(group, content.Items, inner, prefix);
        return group;
    }

    private bool IsPartBlock(UiWidgetInfo widget, NodeElementSyntax element)
        => parts.IsPart(widget.Kind, element.Name)
            && (catalog.Find(element.Name) is null || (element.Arguments.Count == 0 && element.Items.Count > 0 && element.Items.All(item => item is PropertyItemSyntax or StateBlockSyntax)));

    private async ValueTask<List<SceneStyle>> Declare(IReadOnlyList<NodeItemSyntax> items, BuildFrame frame)
    {
        IScriptScope scope = frame.Scope;
        List<SceneStyle> typeStyles = [];
        List<EffectSyntax> effects = [];
        foreach (NodeStatementSyntax item in items.OfType<NodeStatementSyntax>())
        {
            if (item.Statement is FunctionDeclarationSyntax function)
            {
                scope.Declare(function.Name, new FunctionValue(evaluator.CreateFunction(function, scope)), VariableKind.Definition);
            }
        }

        foreach (NodeStatementSyntax item in items.OfType<NodeStatementSyntax>())
        {
            switch (item.Statement)
            {
                case StateDeclarationSyntax state:
                    await evaluator.DeclareState(state, scope);
                    break;
                case DeriveDeclarationSyntax derive:
                    evaluator.DeclareDerive(derive, scope);
                    break;
                case VariableDeclarationSyntax variable:
                    await evaluator.Execute([variable], scope, "node body");
                    break;
                case EffectSyntax effect:
                    effects.Add(effect);
                    break;
                case StyleSyntax style:
                    LocalStyleValue built = themes.BuildLocalStyle(style, scope, frame.Lifetime.Add);
                    if (style.Name is null)
                    {
                        typeStyles.Add(built.Style);
                    }
                    else
                    {
                        scope.Declare(style.Name, built, VariableKind.Definition);
                    }

                    break;
                case FunctionDeclarationSyntax or HandlerSyntax:
                    break;
                default:
                    throw ScriptException.ValueError($"A {item.Statement.GetType().Name.Replace("Syntax", string.Empty)} cannot be written in a node body");
            }
        }

        foreach (EffectSyntax effect in effects)
        {
            frame.Lifetime.Add(evaluator.CreateEffect(effect, scope, "effect"));
        }

        return typeStyles;
    }

    private void ApplyOwnItem(SceneNode owner, NodeBehavior behavior, UiWidgetInfo widget, NodeItemSyntax item, BuildFrame frame, Dictionary<string, ScriptItem> scripted)
    {
        switch (item)
        {
            case PropertyItemSyntax property:
                ApplyProperty(owner, behavior, widget, property.Name, property.Value, false, property.Span, frame, scripted);
                break;
            case TwoWayBindingSyntax twoWay:
                ApplyProperty(owner, behavior, widget, twoWay.Name, twoWay.Target, true, twoWay.Span, frame, scripted);
                break;
            case NodeStatementSyntax { Statement: HandlerSyntax handler }:
                AddHandler(behavior, widget, handler, frame.Scope);
                break;
            case ShortcutSyntax shortcut:
                AddShortcut(owner, behavior, shortcut, frame);
                break;
            case StateBlockSyntax block:
                foreach (PropertyItemSyntax property in block.Properties)
                {
                    BindStyle(owner, owner.StateStyle(Enum.Parse<SceneState>(block.State.ToString())), property, frame);
                }

                break;
            case NodeElementSyntax element when IsPartBlock(widget, element):
                ScenePartBlock block2 = owner.PartStyle(element.Name);
                foreach (NodeItemSyntax partItem in element.Items)
                {
                    if (partItem is PropertyItemSyntax partProperty)
                    {
                        BindStyle(owner, block2.Properties, partProperty, frame);
                    }
                    else if (partItem is StateBlockSyntax partState)
                    {
                        foreach (PropertyItemSyntax property in partState.Properties)
                        {
                            BindStyle(owner, block2.State(Enum.Parse<SceneState>(partState.State.ToString())), property, frame);
                        }
                    }
                }

                break;
        }
    }

    private void BindStyle(SceneNode owner, SceneProperties target, PropertyItemSyntax property, BuildFrame frame)
        => Bind($"{owner.Name ?? owner.Kind.ToString()}.{property.Name}", property.Value, frame, catalog.StyleType(property.Name), null, value => SetScene(target, property.Name, value), owner.Invalidate);

    private ScriptValue Evaluate(ExpressionSyntax expression, IScriptScope scope, ScriptType? expected, string name)
        => evaluator.EvaluateSynchronously(expression, scope, expected, name);

    private T Sync<T>(ValueTask<T> task)
        => task.IsCompleted ? task.GetAwaiter().GetResult() : throw ScriptException.ValueError("Building a node cannot suspend");

    /// <summary>
    /// Evaluates an expression as a binding: constants are applied once, everything else becomes a reactive binding that applies each new value through the window's update queue after the batch in which its dependencies changed.
    /// </summary>
    private void Bind(string name, ExpressionSyntax expression, BuildFrame frame, ScriptType? expected, NodeBehavior? behavior, Action<ScriptValue> apply, Action? afterApply = null, string? valueKey = null)
    {
        void Record(ScriptValue value)
        {
            if (behavior is not null && valueKey is not null)
            {
                behavior.Values[valueKey] = value;
            }
        }

        if (classifier.IsConstant(expression))
        {
            ScriptValue constant = Evaluate(expression, frame.Scope, expected, name);
            Record(constant);
            apply(constant);
            afterApply?.Invoke();
            return;
        }

        object source = new();

        void Fail(Exception error)
        {
            errors.Report(name, error, frame.Window);
            string message = error is ScriptException script ? script.Error.Message : error.Message;
            if (frame.Guard is { } guard)
            {
                guard.Fail(source, $"{name}: {message}", expression.Span);
            }
            else
            {
                frame.Window.ShowNotice(name, message);
            }
        }

        IBinding binding = graph.CreateBinding(
            name,
            () => Evaluate(expression, frame.Scope, expected, name),
            value =>
            {
                Record(value);
                frame.Window.Updates.Post(() =>
                {
                    try
                    {
                        apply(value);
                        afterApply?.Invoke();
                        frame.Guard?.Recover(source);
                    }
                    catch (Exception exception) when (exception is ScriptException or ArgumentException)
                    {
                        Fail(exception);
                    }
                });
            },
            Fail);
        frame.Lifetime.Add(binding);
        if (frame.Guard is null)
        {
            ScriptValue initial = binding.Value;
            Record(initial);
            apply(initial);
            afterApply?.Invoke();
            return;
        }

        try
        {
            ScriptValue initial = binding.Value;
            Record(initial);
            apply(initial);
            afterApply?.Invoke();
        }
        catch (ScriptException exception) when (exception.Error.Kind.Name != "CancelledError")
        {
            Fail(exception);
        }
    }

    private void SetScene(SceneProperties target, string name, ScriptValue value)
    {
        object? converted;
        try
        {
            converted = converter.ToScene(value);
            if (target.TryGet(name, out object? existing) && existing is not IEnumerable && Equals(existing, converted))
            {
                return;
            }

            target.Set(name, converted);
        }
        catch (ArgumentException exception)
        {
            throw ScriptException.ValueError($"{name}: {exception.Message}");
        }
    }
}
