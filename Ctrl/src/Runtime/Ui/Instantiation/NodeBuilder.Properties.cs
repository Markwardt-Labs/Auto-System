namespace Markwardt.ControlScript;

internal sealed partial class NodeBuilder
{
    private void ApplyProperty(SceneNode owner, NodeBehavior behavior, UiWidgetInfo widget, string name, ExpressionSyntax expression, bool twoWay, SourceSpan span, BuildFrame frame, Dictionary<string, ScriptItem> scripted)
    {
        UiWidgetPropertyInfo info = widget.Property(name) ?? throw ScriptException.ReferenceError($"{widget.Name} has no property '{name}'.{widget.Properties.Keys.DidYouMean(name)}");
        if (twoWay && !info.TwoWay)
        {
            throw ScriptException.ValueError($"The property {name} of {widget.Name} cannot be bound with <=> because the user cannot change it");
        }

        if (info.Target == UiWidgetPropertyTarget.Name)
        {
            return;
        }

        if (twoWay)
        {
            behavior.WriteBack[name] = value => Assign(expression, value, frame.Scope, span, name);
        }

        if (info.Target == UiWidgetPropertyTarget.Script && behavior.Info is not null)
        {
            scripted[name] = new ScriptItem(info, expression, twoWay);
            return;
        }

        Bind($"{owner.Name ?? widget.Name}.{name}", expression, frame, info.Expected, behavior, value => ApplyValue(owner, behavior, widget, info, value, frame), null, name);
    }

    private async ValueTask Assign(ExpressionSyntax target, ScriptValue value, IScriptScope scope, SourceSpan span, string property)
    {
        IScriptScope child = scope.CreateChild();
        string holder = "\u0001value";
        child.Declare(holder, value);
        AssignmentSyntax assignment = new()
        {
            Span = span,
            Operator = AssignmentOperator.Assign,
            Target = target,
            Value = new NameExpressionSyntax { Span = span, Name = holder },
        };
        await evaluator.Execute([assignment], child, $"write back {property}");
    }

    private void ApplyValue(SceneNode node, NodeBehavior behavior, UiWidgetInfo widget, UiWidgetPropertyInfo info, ScriptValue value, BuildFrame frame)
    {
        switch (info.Target)
        {
            case UiWidgetPropertyTarget.Text:
                node.Text = value is NullValue ? null : value.ToText();
                break;
            case UiWidgetPropertyTarget.Visible:
                node.Visible = Flag(value, true);
                break;
            case UiWidgetPropertyTarget.Enabled:
                node.Enabled = Flag(value, true);
                node.Invalidate();
                break;
            case UiWidgetPropertyTarget.Selected:
                node.Selected = Flag(value, false);
                node.Invalidate();
                break;
            case UiWidgetPropertyTarget.Tooltip:
                node.Tooltip = value is NullValue ? null : value.ToText();
                break;
            case UiWidgetPropertyTarget.Focusable:
                node.Focusable = value is NullValue ? null : Flag(value, true);
                break;
            case UiWidgetPropertyTarget.TabIndex:
                node.TabIndex = value is IntegerValue index ? (int)index.Value : null;
                break;
            case UiWidgetPropertyTarget.WindowDrag:
                node.WindowDrag = Flag(value, false);
                node.Invalidate();
                break;
            case UiWidgetPropertyTarget.ScrollX:
                node.ScrollX = Number(value);
                node.Invalidate();
                break;
            case UiWidgetPropertyTarget.ScrollY:
                node.ScrollY = Number(value);
                node.Invalidate();
                break;
            case UiWidgetPropertyTarget.Style:
                node.Styles.Clear();
                foreach (ScriptValue entry in value is ListValue list ? list.Items : value is NullValue ? [] : [value])
                {
                    node.Styles.Add(themes.ResolveStyle(entry));
                }

                node.Invalidate();
                break;
            case UiWidgetPropertyTarget.Script:
                ApplyWindowValue(info.Name, value, frame);
                break;
            default:
                SetScene(node.Properties, info.Name, NormalizeForWidget(widget, info.Name, value, frame));
                if (behavior.Info is null)
                {
                    ApplyWindowValue(info.Name, value, frame);
                }

                break;
        }
    }

    private ScriptValue NormalizeForWidget(UiWidgetInfo widget, string name, ScriptValue value, BuildFrame frame)
    {
        if (name is "Value" && widget.Kind is SceneWidgetKind.Input or SceneWidgetKind.TextArea)
        {
            return new TextValue(value is NullValue ? string.Empty : value.ToText());
        }

        if (name == "Source" && value is TextValue source && !Path.IsPathRooted(source.Text) && !source.Text.StartsWith("~/", StringComparison.Ordinal))
        {
            return new TextValue(Path.GetFullPath(Path.Combine(frame.ModuleDirectory, source.Text)));
        }

        return name is "Value" && widget.Kind is SceneWidgetKind.Slider or SceneWidgetKind.Progress && value is IntegerValue whole ? new NumberValue(whole.Value) : value;
    }

    private void ApplyWindowValue(string name, ScriptValue value, BuildFrame frame)
    {
        frame.Window.Values[name] = value;
        frame.Window.Surface?.Apply(name, frame.Window.Values);
    }

    private bool Flag(ScriptValue value, bool fallback)
        => value is ConditionValue boolean ? boolean.Value : value is NullValue ? fallback : throw ScriptException.TypeError($"Expected a Condition but got {value.TypeName}");

    private double Number(ScriptValue value)
        => value switch
        {
            IntegerValue integer => integer.Value,
            NumberValue number => number.Value,
            NullValue => 0,
            _ => throw ScriptException.TypeError($"Expected a number but got {value.TypeName}"),
        };

    private void AddHandler(NodeBehavior behavior, UiWidgetInfo widget, HandlerSyntax handler, IScriptScope scope)
    {
        if (!widget.Events.ContainsKey(handler.EventName))
        {
            throw ScriptException.ReferenceError($"{widget.Name} has no event '{handler.EventName}'.{widget.Events.Keys.DidYouMean(handler.EventName)}");
        }

        behavior.AddHandler(handler.EventName, evaluator.CreateHandler($"on {handler.EventName}", handler.Parameters, handler.Body, scope));
    }

    private void AddDefaultEvent(NodeBehavior behavior, UiWidgetInfo widget, StatementSyntax statement, IScriptScope scope)
    {
        string eventName = widget.DefaultEvent ?? throw ScriptException.ReferenceError($"{widget.Name} has no default event, so a '=>' handler cannot follow it");
        BodySyntax body = new() { Span = statement.Span, Statements = [statement], IsInline = true };
        ParameterSyntax parameter = new() { Span = statement.Span, Name = "event" };
        behavior.AddHandler(eventName, evaluator.CreateHandler($"{widget.Name} {eventName}", [parameter], body, scope));
    }

    private void AddShortcut(SceneNode owner, NodeBehavior behavior, ShortcutSyntax shortcut, BuildFrame frame)
    {
        ShortcutBinding binding = BuildShortcut(owner, shortcut, frame);
        frame.Window.AddShortcut(binding);
        if (owner.Kind == SceneWidgetKind.MenuItem)
        {
            behavior.AddHandler("Click", binding.Action);
            owner.Properties.Set("Shortcut", Describe(binding.Key, binding.Modifiers));
        }
    }

    // A shortcut written outside a widget's body, in a component or a branch, goes with the lifetime of that part of the tree.
    private void AddLooseShortcut(ShortcutSyntax shortcut, BuildFrame frame, Func<IReadOnlyList<SceneNode>> anchors)
    {
        ShortcutBinding binding = BuildShortcut(frame.Window.Root, shortcut, frame) with { Anchors = anchors };
        frame.Window.AddShortcut(binding);
        frame.Lifetime.Add(new ActionDisposable(() => frame.Window.RemoveShortcut(binding)));
    }

    private ShortcutBinding BuildShortcut(SceneNode owner, ShortcutSyntax shortcut, BuildFrame frame)
    {
        ScriptValue keyValue = Evaluate(shortcut.Key, frame.Scope, ScriptType.ForEnumeration(BuiltinEnumerations.Key), "shortcut key");
        if (keyValue is not EnumerationMember keyMember || !Enum.TryParse(keyMember.Name, out Key key))
        {
            throw ScriptException.TypeError($"A shortcut needs a Key member but got {keyValue.Describe()}");
        }

        ModifierKey modifiers = ModifierKey.None;
        if (shortcut.Modifiers is not null)
        {
            ScriptType modifierType = ScriptType.ForEnumeration(BuiltinEnumerations.Find("ModifierKey")!);
            ScriptValue modifierValue = Evaluate(shortcut.Modifiers, frame.Scope, shortcut.Modifiers is ListExpressionSyntax ? ScriptType.ListOf(modifierType) : modifierType, "shortcut modifiers");
            foreach (ScriptValue entry in modifierValue is ListValue list ? list.Items : [modifierValue])
            {
                if (entry is EnumerationMember member && Enum.TryParse(member.Name, out ModifierKey flag))
                {
                    modifiers |= flag;
                }
                else
                {
                    throw ScriptException.TypeError($"A shortcut modifier is a ModifierKey member but got {entry.Describe()}");
                }
            }
        }

        IScriptCallable action = evaluator.CreateHandler("shortcut", [], shortcut.Body, frame.Scope);
        return new ShortcutBinding { Key = key, Modifiers = modifiers, Action = action, Owner = owner };
    }

    private string Describe(Key key, ModifierKey modifiers)
    {
        List<string> parts = [];
        if (modifiers.HasFlag(ModifierKey.Control))
        {
            parts.Add("Ctrl");
        }

        if (modifiers.HasFlag(ModifierKey.Shift))
        {
            parts.Add("Shift");
        }

        if (modifiers.HasFlag(ModifierKey.Alternate))
        {
            parts.Add("Alt");
        }

        if (modifiers.HasFlag(ModifierKey.Super))
        {
            parts.Add("Super");
        }

        parts.Add(key.ToString());
        return string.Join('+', parts);
    }
}
