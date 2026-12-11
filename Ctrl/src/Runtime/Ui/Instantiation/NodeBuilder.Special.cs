namespace Markwardt.ControlScript;

internal sealed partial class NodeBuilder
{
    private void BuildSpecial(SceneNode node, NodeBehavior behavior, UiWidgetInfo widget, IReadOnlyList<NodeItemSyntax> items, BuildFrame frame, Dictionary<string, ScriptItem> scripted, ChildAssembly assembly)
    {
        behavior.Frame = frame;
        switch (widget.Kind)
        {
            case SceneWidgetKind.Dropdown:
                BuildDropdown(node, behavior, scripted, frame);
                break;
            case SceneWidgetKind.DatePicker:
                BuildDatePicker(node, behavior, scripted, frame);
                break;
            case SceneWidgetKind.Canvas:
                BuildCanvas(node, behavior, frame);
                break;
            case SceneWidgetKind.ListView:
                BuildList(node, behavior, items, scripted, frame, assembly);
                break;
            case SceneWidgetKind.TableView:
                BuildTable(node, behavior, items, scripted, frame, assembly);
                break;
            case SceneWidgetKind.TableColumn:
                behavior.Template = items.OfType<TemplateSyntax>().FirstOrDefault(template => template.Kind == TemplateKind.Cell);
                foreach (KeyValuePair<string, ScriptItem> entry in scripted)
                {
                    Bind($"TableColumn.{entry.Key}", entry.Value.Expression, frame, null, behavior, _ => { }, null, entry.Key);
                }

                break;
        }
    }

    private void BindBundle(string name, Func<ScriptValue> compute, BuildFrame frame, Func<ScriptValue, Action> prepare)
    {
        IBinding binding = graph.CreateBinding(
            name,
            compute,
            value =>
            {
                Action change = prepare(value);
                frame.Window.Updates.Post(change);
            },
            error => errors.Report(name, error, frame.Window));
        frame.Lifetime.Add(binding);
        try
        {
            prepare(binding.Value)();
        }
        catch (ScriptException exception)
        {
            errors.Report(name, exception, frame.Window);
        }
    }

    private (ScriptValue Value, string Label) Option(ScriptValue item)
        => item is RecordValue { Type.Name: "DropdownOption" } option ? (option.Get("Value"), option.Get("Label").ToText()) : (item, item.ToText());

    private void BuildDropdown(SceneNode node, NodeBehavior behavior, Dictionary<string, ScriptItem> scripted, BuildFrame frame)
    {
        scripted.TryGetValue("Items", out ScriptItem? items);
        scripted.TryGetValue("Value", out ScriptItem? value);
        List<(ScriptValue Value, string Label)> options = [];
        behavior.Pick = async index =>
        {
            if (index < 0 || index >= options.Count)
            {
                return null;
            }

            ScriptValue picked = options[index].Value;
            if (behavior.WriteBack.TryGetValue("Value", out Func<ScriptValue, ValueTask>? write))
            {
                await write(picked);
            }

            behavior.Values["Value"] = picked;
            return picked;
        };
        BindBundle(
            "Dropdown",
            () => ListValue.Of([items is null ? new ListValue() : Evaluate(items.Expression, frame.Scope, null, "Items"), value is null ? NullValue.Instance : Evaluate(value.Expression, frame.Scope, null, "Value")]),
            frame,
            bundle =>
            {
                ListValue pair = (ListValue)bundle;
                List<(ScriptValue Value, string Label)> fresh = [.. operations.Iterate(pair[0]).Select(Option)];
                lock (options)
                {
                    options.Clear();
                    options.AddRange(fresh);
                }

                behavior.Values["Items"] = pair[0];
                behavior.Values["Value"] = pair[1];
                int selected = fresh.FindIndex(option => option.Value.ValueEquals(pair[1]));
                List<string> labels = [.. fresh.Select(option => option.Label)];
                return () =>
                {
                    node.Properties.Set("Items", labels);
                    node.Properties.Set("SelectedIndex", selected);
                    node.Text = selected >= 0 ? labels[selected] : string.Empty;
                };
            });
    }

    private void BuildDatePicker(SceneNode node, NodeBehavior behavior, Dictionary<string, ScriptItem> scripted, BuildFrame frame)
    {
        if (!scripted.TryGetValue("Value", out ScriptItem? value))
        {
            return;
        }

        behavior.Pick = async index =>
        {
            ScriptValue picked = new IntegerValue(index);
            if (behavior.WriteBack.TryGetValue("Value", out Func<ScriptValue, ValueTask>? write))
            {
                await write(picked);
            }

            return picked;
        };
        BindBundle(
            "DatePicker",
            () => Evaluate(value.Expression, frame.Scope, null, "Value"),
            frame,
            current =>
            {
                behavior.Values["Value"] = current;
                long? millis = current switch
                {
                    IntegerValue integer => integer.Value,
                    NumberValue number => (long)number.Value,
                    _ => null,
                };
                string text = millis is long milliseconds ? DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : string.Empty;
                return () =>
                {
                    if (millis is long stored)
                    {
                        node.Properties.Set("Value", stored);
                    }
                    else
                    {
                        node.Properties.Remove("Value");
                    }

                    node.Text = text;
                };
            });
    }

    private void BuildCanvas(SceneNode node, NodeBehavior behavior, BuildFrame frame)
    {
        IScriptCallable? draw = behavior.HandlersFor("Draw").LastOrDefault();
        if (draw is null)
        {
            return;
        }

        if (behavior.HandlersFor("TextInput").Any())
        {
            node.Properties.Set("AcceptsText", true);
        }

        IStateCell tick = graph.CreateState("redraw", new IntegerValue(0));
        behavior.Redraw = () => tick.Assign(new IntegerValue(((IntegerValue)tick.Value).Value + 1));
        BindBundle(
            "Canvas",
            () =>
            {
                _ = tick.Value;
                CanvasRecorder recorder = new(node.Bounds.Width, node.Bounds.Height);
                behavior.DrawSize = (node.Bounds.Width, node.Bounds.Height);
                draw.Invoke(CallArguments.Of(new CanvasHandle(recorder, converter, measurer))).CompleteSynchronously();
                return new CanvasResult(recorder.Commands);
            },
            frame,
            result => () => node.SetCanvasCommands(((CanvasResult)result).Commands));
    }
}
