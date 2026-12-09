namespace Markwardt.ControlScript;

/// <summary>
/// What the command line needs to look at and drive a running instance's windows: the compact scene outline, screenshots, input through the same event path as real input, and waiting for a condition.
/// </summary>
internal interface IUiInspector
{
    /// <summary>
    /// Describes the open windows.
    /// </summary>
    /// <returns>One line per window: its identifier, definition, title and size.</returns>
    IReadOnlyList<string> Windows();

    /// <summary>
    /// Prints the compact outline of the scene of a window, or of every window.
    /// </summary>
    /// <param name="window">The window, or <see langword="null" /> for all.</param>
    /// <param name="options">The options, or <see langword="null" />.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The outline, with the errors the window showed.</returns>
    ValueTask<string> Outline(IWindowInstance? window = null, InspectOptions? options = null, CancellationToken cancellation = default);

    /// <summary>
    /// Takes a picture of a window as it is shown.
    /// </summary>
    /// <param name="window">The window, or <see langword="null" /> for the current one.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The PNG bytes.</returns>
    /// <exception cref="ScriptException">There is no such window.</exception>
    ValueTask<ReadOnlyMemory<byte>> Screenshot(IWindowInstance? window = null, CancellationToken cancellation = default);

    /// <summary>
    /// Performs an input action on a window and waits until the scripts and the UI have settled.
    /// </summary>
    /// <param name="window">The window, or <see langword="null" /> for the current one.</param>
    /// <param name="action">The action.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing after the action took effect.</returns>
    /// <exception cref="ScriptException"><c>NotFoundError</c> when the node does not exist, <c>UnsupportedError</c> when the window cannot take injected input.</exception>
    ValueTask Input(IWindowInstance? window, UiInputAction action, CancellationToken cancellation = default);

    /// <summary>
    /// Waits until a condition holds, checking after each settle.
    /// </summary>
    /// <param name="condition">The condition.</param>
    /// <param name="timeout">How long to wait, five seconds by default.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>True when the condition held, false on timeout.</returns>
    ValueTask<bool> WaitFor(Func<bool> condition, TimeSpan? timeout = null, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class UiInspector(IWindowHost host, IWindowRegistry registry, IInstanceScheduler scheduler, ISceneInspector scene, ISceneQuery query, IOffscreenRenderer renderer, IUiEventDispatcher dispatcher, IUiEventFields fields) : IUiInspector
{
    /// <inheritdoc />
    public IReadOnlyList<string> Windows()
        => [.. registry.Windows.Select(window => $"{window.Identifier} {window.Definition.Name} \"{window.Title}\" {window.Surface?.Width}x{window.Surface?.Height}")];

    /// <inheritdoc />
    public async ValueTask<string> Outline(IWindowInstance? window = null, InspectOptions? options = null, CancellationToken cancellation = default)
    {
        await host.Settle(scheduler, cancellation);
        IReadOnlyList<IWindowInstance> targets = window is null ? registry.Windows : [window];
        StringBuilder builder = new();
        foreach (IWindowInstance target in targets)
        {
            WindowView? view = host.Find(target);
            if (view is null)
            {
                continue;
            }

            string outline = await host.Invoke(
                () =>
                {
                    target.Updates.Drain();
                    view.Controller.Render();
                    return scene.Outline(target.Root, options);
                },
                cancellation);
            builder.Append("window ").Append(target.Definition.Name).Append(" \"").Append(target.Title).Append("\" ").Append(view.Platform.Width).Append('x').Append(view.Platform.Height).Append('\n').Append(outline);
            foreach (UiError error in target.Errors)
            {
                builder.Append("error ").Append(error.Source).Append(": ").Append(error.Message).Append('\n');
            }
        }

        return builder.ToString();
    }

    /// <inheritdoc />
    public async ValueTask<ReadOnlyMemory<byte>> Screenshot(IWindowInstance? window = null, CancellationToken cancellation = default)
    {
        await host.Settle(scheduler, cancellation);
        IWindowInstance target = window ?? registry.Current ?? throw ScriptException.NotFoundError("There is no open window");
        WindowView view = host.Find(target) ?? throw ScriptException.NotFoundError($"The window {target.Definition.Name} is not shown");
        return await host.Invoke(
            () =>
            {
                target.Updates.Drain();
                view.Controller.Render();
                using SKBitmap? captured = view.Platform.Capture();
                using SKBitmap bitmap = captured is not null ? captured.Copy() : renderer.Render(target.Root, view.Platform.Width, view.Platform.Height, new OffscreenOptions { Scale = view.Platform.Scale, Theme = view.Themes.Active, Styles = view.Themes.Sheet }).Bitmap;
                using SKImage image = SKImage.FromBitmap(bitmap);
                using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
                return (ReadOnlyMemory<byte>)data.ToArray();
            },
            cancellation);
    }

    /// <inheritdoc />
    public async ValueTask Input(IWindowInstance? window, UiInputAction action, CancellationToken cancellation = default)
    {
        await host.Settle(scheduler, cancellation);
        IWindowInstance target = window ?? registry.Current ?? throw ScriptException.NotFoundError("There is no open window");
        WindowView view = host.Find(target) ?? throw ScriptException.NotFoundError($"The window {target.Definition.Name} is not shown");
        if (view.Platform is not IOffscreenWindow injectable)
        {
            throw ScriptException.UnsupportedError("This window belongs to a real display, which cannot take injected input; use a headless runtime");
        }

        await host.Invoke(() => Perform(target, view, injectable, action), cancellation);
        await host.Settle(scheduler, cancellation);
    }

    /// <inheritdoc />
    public async ValueTask<bool> WaitFor(Func<bool> condition, TimeSpan? timeout = null, CancellationToken cancellation = default)
    {
        DateTime deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(5));
        while (true)
        {
            await host.Settle(scheduler, cancellation);
            if (condition())
            {
                return true;
            }

            if (DateTime.UtcNow >= deadline)
            {
                return false;
            }

            await Task.Delay(10, cancellation);
        }
    }

    private void Perform(IWindowInstance window, WindowView view, IOffscreenWindow injectable, UiInputAction action)
    {
        window.Updates.Drain();
        view.Controller.Render();
        SceneNode? node = action.Target is null ? null : Resolve(window, action.Target);
        (double x, double y) = node is null ? (0, 0) : (node.Bounds.X + (node.Bounds.Width / 2), node.Bounds.Y + (node.Bounds.Height / 2));
        if (node is not null && !node.IsReachable && action.Kind is not UiInputKind.Focus)
        {
            throw ScriptException.ValueError($"The node '{action.Target}' is not visible, so it cannot be reached");
        }

        switch (action.Kind)
        {
            case UiInputKind.Click:
                injectable.InjectClick(x, y, MouseButton.Left, 1, action.Modifiers);
                break;
            case UiInputKind.DoubleClick:
                injectable.InjectClick(x, y, MouseButton.Left, 1, action.Modifiers);
                injectable.InjectClick(x, y, MouseButton.Left, 2, action.Modifiers);
                break;
            case UiInputKind.RightClick:
                injectable.InjectClick(x, y, MouseButton.Right, 1, action.Modifiers);
                break;
            case UiInputKind.Hover:
                injectable.InjectPointerMove(x, y, action.Modifiers);
                break;
            case UiInputKind.Scroll:
                injectable.InjectWheel(x, y, action.DeltaX, action.DeltaY, action.Modifiers);
                break;
            case UiInputKind.Key:
                injectable.InjectKey(action.Key, action.Modifiers);
                break;
            case UiInputKind.Focus:
                view.Controller.Focus(node ?? throw ScriptException.ValueError("Focus needs a node"));
                break;
            case UiInputKind.Type:
                TypeInto(view, injectable, node ?? view.Controller.Focused ?? throw ScriptException.ValueError("Type needs a node or a focused node"), action);
                break;
            case UiInputKind.Select:
                Select(window, view, injectable, node ?? throw ScriptException.ValueError("Select needs a node"), action.Text ?? string.Empty);
                break;
            case UiInputKind.SetValue:
                SetValue(window, view, injectable, node ?? throw ScriptException.ValueError("SetValue needs a node"), action.Text ?? string.Empty);
                break;
        }
    }

    private void TypeInto(WindowView view, IOffscreenWindow injectable, SceneNode node, UiInputAction action)
    {
        view.Controller.Focus(node);
        if (action.Replace)
        {
            injectable.InjectKey(Key.A, ModifierKey.Control);
            if (string.IsNullOrEmpty(action.Text))
            {
                injectable.InjectKey(Key.Backspace);
            }
        }

        if (!string.IsNullOrEmpty(action.Text))
        {
            injectable.InjectText(action.Text);
        }
    }

    private void Select(IWindowInstance window, WindowView view, IOffscreenWindow injectable, SceneNode node, string value)
    {
        NodeBehavior? behavior = window.FindBehavior(node);
        if (node.Kind == SceneWidgetKind.Dropdown && behavior?.Pick is { } pick)
        {
            List<string> labels = node.Properties.TryGet("Items", out object? items) && items is IEnumerable<string> list ? [.. list] : [];
            int index = labels.FindIndex(label => label == value);
            if (index < 0 && !int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out index))
            {
                throw ScriptException.NotFoundError($"The dropdown has no item '{value}'. Items: {string.Join(", ", labels)}");
            }

            window.Updates.Drain();
            dispatcher.Raise(window, node, "Change", fields.Single("Value", NullValue.Instance), async uiEvent => uiEvent.Replace(fields.Single("Value", await pick(index) ?? NullValue.Instance)));
            return;
        }

        if (node.Kind is SceneWidgetKind.ListView or SceneWidgetKind.TableView)
        {
            SceneNode? row = node.Children.FirstOrDefault(child => child.Kind is SceneWidgetKind.ListItem or SceneWidgetKind.TableRow && child.Properties.Get("ItemIndex", child.GetRowIndex(-1)).ToString(CultureInfo.InvariantCulture) == value);
            if (row is not null)
            {
                injectable.InjectClick(row.Bounds.X + (row.Bounds.Width / 2), row.Bounds.Y + (row.Bounds.Height / 2));
                return;
            }
        }

        if (node.Kind == SceneWidgetKind.TabView)
        {
            SceneNode? tab = node.Children.FirstOrDefault(child => child.Kind == SceneWidgetKind.Tab && child.Text == value);
            int index = tab is null ? -1 : node.Children.Where(child => child.Kind == SceneWidgetKind.Tab).ToList().IndexOf(tab);
            if (index >= 0)
            {
                node.Properties.Set("SelectedIndex", index);
                view.Observer.Changed(node, "SelectedIndex", index);
                return;
            }
        }

        throw ScriptException.NotFoundError($"Cannot select '{value}' in the {node.Kind}");
    }

    private void SetValue(IWindowInstance window, WindowView view, IOffscreenWindow injectable, SceneNode node, string value)
    {
        switch (node.Kind)
        {
            case SceneWidgetKind.CheckBox or SceneWidgetKind.Switch:
                bool wanted = bool.Parse(value);
                if (node.Properties.Get("Checked", false) != wanted)
                {
                    injectable.InjectClick(node.Bounds.X + (node.Bounds.Width / 2), node.Bounds.Y + (node.Bounds.Height / 2));
                }

                break;
            case SceneWidgetKind.Slider:
                double number = double.Parse(value, CultureInfo.InvariantCulture);
                node.Properties.Set("Value", number);
                view.Observer.Changed(node, "Value", number);
                break;
            case SceneWidgetKind.DatePicker:
                long millis = long.Parse(value, CultureInfo.InvariantCulture);
                node.Properties.Set("Value", millis);
                NodeBehavior? behavior = window.FindBehavior(node);
                dispatcher.Raise(window, node, "Change", fields.Single("Value", new IntegerValue(millis)), async _ =>
                {
                    if (behavior?.WriteBack.GetValueOrDefault("Value") is { } write)
                    {
                        await write(new IntegerValue(millis));
                    }
                });
                break;
            default:
                TypeInto(view, injectable, node, new UiInputAction { Kind = UiInputKind.Type, Text = value });
                break;
        }
    }

    private SceneNode Resolve(IWindowInstance window, string target)
    {
        int open = target.IndexOf('[', StringComparison.Ordinal);
        if (open > 0 && target.EndsWith(']') && target[..open].All(character => char.IsLetterOrDigit(character) || character == '_') && query.FindAllByName(window.Root, target[..open]) is { Count: > 0 } instances)
        {
            return ResolveInstance(window, target, instances, target[(open + 1)..^1]);
        }

        return (target.Contains('/') ? query.FindByPath(window.Root, target) : query.FindByName(window.Root, target) ?? query.FindText(window.Root, target))
            ?? throw ScriptException.NotFoundError($"No node '{target}' in {window.Definition.Name}. Named nodes: {string.Join(", ", window.Root.Descendants().Select(node => node.Name).OfType<string>().Distinct())}");
    }

    private SceneNode ResolveInstance(IWindowInstance window, string target, IReadOnlyList<SceneNode> instances, string written)
    {
        bool quoted = written.Length >= 2 && written[0] is '"' or '\'' && written[^1] == written[0];
        string key = quoted ? written[1..^1].Replace("\\" + written[0], written[..1], StringComparison.Ordinal) : written;
        List<(SceneNode Node, ScriptValue Key)> keyed = [.. instances.Select(node => (node, window.FindBehavior(node)?.RepeatKey)).Where(pair => pair.RepeatKey is not null).Select(pair => (pair.node, pair.RepeatKey!))];
        if (keyed.Find(pair => pair.Key.ToText() == key).Node is { } found)
        {
            return found;
        }

        if (!quoted && keyed.Count > 0 && int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out int position) && position < instances.Count)
        {
            return instances[position];
        }

        throw ScriptException.NotFoundError(keyed.Count > 0
            ? $"No node '{target}' in {window.Definition.Name}. Keys of {target[..target.IndexOf('[', StringComparison.Ordinal)]}: {string.Join(", ", keyed.Select(pair => pair.Key.ToText()).Distinct())}"
            : $"No node '{target}' in {window.Definition.Name}: {target[..target.IndexOf('[', StringComparison.Ordinal)]} is not in repeated content, so it takes no key");
    }
}
