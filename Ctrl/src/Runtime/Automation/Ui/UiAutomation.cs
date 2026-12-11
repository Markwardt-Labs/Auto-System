namespace Markwardt.ControlScript;

/// <summary>
/// Drives the windows of the instance under test as a user would, through the same injected input the inspector uses, and reads what they display.
/// </summary>
internal interface IUiAutomation
{
    /// <summary>
    /// Finds the first node, in the given window or in all of them, whose displayed text equals the text.
    /// </summary>
    /// <param name="text">The displayed text.</param>
    /// <param name="window">A <c>Window</c> handle, or <see langword="null" /> for every open window.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The <c>Node</c> handle.</returns>
    /// <exception cref="ScriptException">A <c>NotFoundError</c> listing the texts that exist when there is no such node.</exception>
    ValueTask<ScriptValue> FindText(string text, ScriptValue? window, CancellationToken cancellation = default);

    /// <summary>
    /// Sends a pointer action at the center of a node.
    /// </summary>
    /// <param name="kind">The pointer action: click, double click, right click or hover.</param>
    /// <param name="node">A <c>Node</c> handle or a named node of a window.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the effects of the input have settled.</returns>
    ValueTask Pointer(UiInputKind kind, ScriptValue node, CancellationToken cancellation = default);

    /// <summary>
    /// Focuses a node and types text into it.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="text">The text.</param>
    /// <param name="replace">Whether the text replaces what the node held.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the effects of the input have settled.</returns>
    ValueTask TypeText(ScriptValue node, string text, bool replace, CancellationToken cancellation = default);

    /// <summary>
    /// Chooses a value in a dropdown, list, table or tab view.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="value">The item or tab to choose.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the effects of the input have settled.</returns>
    ValueTask Select(ScriptValue node, ScriptValue value, CancellationToken cancellation = default);

    /// <summary>
    /// Sets the value of a slider, date picker, check box, switch or input as a user would.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="value">The value.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the effects of the input have settled.</returns>
    ValueTask SetValue(ScriptValue node, ScriptValue value, CancellationToken cancellation = default);

    /// <summary>
    /// Reads the text a node currently displays.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The text, empty when the node shows none.</returns>
    ValueTask<string> Text(ScriptValue node, CancellationToken cancellation = default);

    /// <summary>
    /// Sends a key to the focused node.
    /// </summary>
    /// <param name="key">A <c>Key</c> member.</param>
    /// <param name="modifiers">A list of <c>ModifierKey</c> members.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the effects of the input have settled.</returns>
    ValueTask PressKey(ScriptValue key, ScriptValue modifiers, CancellationToken cancellation = default);

    /// <summary>
    /// Sends wheel input over a node.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="deltaX">The horizontal wheel distance.</param>
    /// <param name="deltaY">The vertical wheel distance.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the effects of the input have settled.</returns>
    ValueTask Scroll(ScriptValue node, double deltaX, double deltaY, CancellationToken cancellation = default);

    /// <summary>
    /// Moves keyboard focus to a node.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the focus moved.</returns>
    ValueTask Focus(ScriptValue node, CancellationToken cancellation = default);

    /// <summary>
    /// Renders a window to a PNG file.
    /// </summary>
    /// <param name="window">A <c>Window</c> handle, or <see langword="null" /> for the current window.</param>
    /// <param name="path">Where to write the file, or <see langword="null" /> for a file in the screenshot folder of the test.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The full path of the PNG.</returns>
    ValueTask<string> Screenshot(ScriptValue? window, string? path, CancellationToken cancellation = default);

    /// <summary>
    /// Renders the text outline of the nodes of a window, or of every window.
    /// </summary>
    /// <param name="window">A <c>Window</c> handle, or <see langword="null" /> for every open window.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The outline.</returns>
    ValueTask<string> Tree(ScriptValue? window, CancellationToken cancellation = default);

    /// <summary>
    /// Lists the open windows.
    /// </summary>
    /// <returns>The <c>Window</c> handles.</returns>
    ListValue Windows();

    /// <summary>
    /// Saves a screenshot of every open window, as the test runner does for a failed test.
    /// </summary>
    /// <param name="prefix">The start of the file names.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The paths written, which is empty when no window is open.</returns>
    ValueTask<IReadOnlyList<string>> SaveScreenshots(string prefix, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="runtime">Gets the UI runtime of the current run, or <see langword="null" /> when it has none.</param>
/// <param name="screenshotDirectory">The folder that holds screenshots written without an explicit path.</param>
/// <param name="query">Finds nodes of a scene.</param>
internal sealed class UiAutomation(Func<IUiRuntime?> runtime, string screenshotDirectory, ISceneQuery query) : IUiAutomation
{
    private int counter;

    /// <inheritdoc />
    public async ValueTask<ScriptValue> FindText(string text, ScriptValue? window, CancellationToken cancellation = default)
    {
        IUiRuntime ui = Runtime();
        IReadOnlyList<IWindowInstance> windows = Targets(ui, window);
        await Refresh(ui, windows, cancellation);
        List<string> seen = [];
        foreach (IWindowInstance candidate in windows)
        {
            foreach (SceneNode node in candidate.Root.Descendants())
            {
                IReadOnlyList<string> shown = Displayed(node);
                if (shown.Contains(text))
                {
                    return new NodeHandle(candidate, node);
                }

                seen.AddRange(shown);
            }
        }

        string known = seen.Count == 0 ? "no node displays any text" : $"the texts that exist: {string.Join(", ", seen.Where(item => item.Length > 0).Distinct().Take(40).Select(item => $"\"{item}\""))}";
        throw ScriptException.NotFoundError($"No node displays \"{text}\"; {known}");
    }

    /// <inheritdoc />
    public async ValueTask Pointer(UiInputKind kind, ScriptValue node, CancellationToken cancellation = default)
        => await Send(node, kind, null, cancellation);

    /// <inheritdoc />
    public async ValueTask TypeText(ScriptValue node, string text, bool replace, CancellationToken cancellation = default)
        => await Send(node, UiInputKind.Type, new UiInputAction { Kind = UiInputKind.Type, Text = text, Replace = replace }, cancellation);

    /// <inheritdoc />
    public async ValueTask Select(ScriptValue node, ScriptValue value, CancellationToken cancellation = default)
    {
        (IUiRuntime ui, IWindowInstance window, SceneNode target) = await Locate(node, cancellation);
        string chosen = SelectionText(window, target, value);
        await ui.Inspector.Input(window, new UiInputAction { Kind = UiInputKind.Select, Target = query.GetPath(target), Text = chosen }, cancellation);
    }

    /// <inheritdoc />
    public async ValueTask SetValue(ScriptValue node, ScriptValue value, CancellationToken cancellation = default)
    {
        (IUiRuntime ui, IWindowInstance window, SceneNode target) = await Locate(node, cancellation);
        string text = target.Kind switch
        {
            SceneWidgetKind.CheckBox or SceneWidgetKind.Switch => value is ConditionValue flag ? flag.Value ? "true" : "false" : throw ScriptException.TypeError($"A {target.Kind} takes a Condition but got {value.TypeName}"),
            SceneWidgetKind.Slider => value is IntegerValue or NumberValue ? Number(value).ToString(CultureInfo.InvariantCulture) : throw ScriptException.TypeError($"A Slider takes a number but got {value.TypeName}"),
            SceneWidgetKind.DatePicker => value is IntegerValue whole ? whole.Value.ToString(CultureInfo.InvariantCulture) : throw ScriptException.TypeError($"A DatePicker takes the time in milliseconds as an Integer but got {value.TypeName}"),
            SceneWidgetKind.Input or SceneWidgetKind.TextArea => value.ToText(),
            _ => throw ScriptException.UnsupportedError($"Automation.SetValue works on a Slider, DatePicker, CheckBox, Switch or Input, not on a {target.Kind}"),
        };
        await ui.Inspector.Input(window, new UiInputAction { Kind = UiInputKind.SetValue, Target = query.GetPath(target), Text = text }, cancellation);
    }

    /// <inheritdoc />
    public async ValueTask<string> Text(ScriptValue node, CancellationToken cancellation = default)
    {
        (_, _, SceneNode target) = await Locate(node, cancellation);
        return Displayed(target).FirstOrDefault() ?? string.Empty;
    }

    /// <inheritdoc />
    public async ValueTask PressKey(ScriptValue key, ScriptValue modifiers, CancellationToken cancellation = default)
    {
        IUiRuntime ui = Runtime();
        Key parsed = key is EnumerationMember member && member.Type.Name == "Key" && Enum.TryParse(member.Name, out Key found) ? found : throw ScriptException.TypeError($"Automation.PressKey needs a Key member but got {key.Describe()}");
        ModifierKey combined = ModifierKey.None;
        if (modifiers is ListValue list)
        {
            foreach (ScriptValue item in list.Items)
            {
                combined |= item is EnumerationMember modifier && modifier.Type.Name == "ModifierKey" && Enum.TryParse(modifier.Name, out ModifierKey known) ? known : throw ScriptException.TypeError($"Automation.PressKey takes ModifierKey members as modifiers but got {item.Describe()}");
            }
        }
        else if (modifiers is not NullValue)
        {
            throw ScriptException.TypeError($"Automation.PressKey takes a list of modifiers but got {modifiers.TypeName}");
        }

        await ui.Inspector.Input(null, new UiInputAction { Kind = UiInputKind.Key, Key = parsed, Modifiers = combined }, cancellation);
    }

    /// <inheritdoc />
    public async ValueTask Scroll(ScriptValue node, double deltaX, double deltaY, CancellationToken cancellation = default)
        => await Send(node, UiInputKind.Scroll, new UiInputAction { Kind = UiInputKind.Scroll, DeltaX = deltaX, DeltaY = deltaY }, cancellation);

    /// <inheritdoc />
    public async ValueTask Focus(ScriptValue node, CancellationToken cancellation = default)
        => await Send(node, UiInputKind.Focus, null, cancellation);

    /// <inheritdoc />
    public async ValueTask<string> Screenshot(ScriptValue? window, string? path, CancellationToken cancellation = default)
    {
        IUiRuntime ui = Runtime();
        IWindowInstance? target = Targets(ui, window).FirstOrDefault();
        if (target is null)
        {
            throw ScriptException.NotFoundError("There is no open window to take a screenshot of");
        }

        ReadOnlyMemory<byte> png = await ui.Inspector.Screenshot(target, cancellation);
        string output = path is null ? Path.Combine(screenshotDirectory, $"screenshot-{Interlocked.Increment(ref counter)}-{target.Definition.Name}.png") : Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        await File.WriteAllBytesAsync(output, png, cancellation);
        return output;
    }

    /// <inheritdoc />
    public async ValueTask<string> Tree(ScriptValue? window, CancellationToken cancellation = default)
    {
        IUiRuntime ui = Runtime();
        IReadOnlyList<IWindowInstance> targets = Targets(ui, window);
        if (window is not null && targets.Count == 0)
        {
            throw ScriptException.NotFoundError("The window is not open");
        }

        StringBuilder builder = new();
        foreach (IWindowInstance target in targets)
        {
            builder.Append(await ui.Inspector.Outline(target, null, cancellation));
        }

        return builder.ToString();
    }

    /// <inheritdoc />
    public ListValue Windows()
        => ListValue.Of((runtime()?.Windows.Registry.Windows ?? []).Select(window => (ScriptValue)window.Handle));

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<string>> SaveScreenshots(string prefix, CancellationToken cancellation = default)
    {
        IUiRuntime? ui = runtime();
        if (ui is null)
        {
            return [];
        }

        List<string> paths = [];
        Directory.CreateDirectory(screenshotDirectory);
        foreach (IWindowInstance window in ui.Windows.Registry.Windows)
        {
            ReadOnlyMemory<byte> png = await ui.Inspector.Screenshot(window, cancellation);
            string path = Path.Combine(screenshotDirectory, $"{prefix}-{window.Definition.Name}.png");
            await File.WriteAllBytesAsync(path, png, cancellation);
            paths.Add(path);
        }

        return paths;
    }

    private IUiRuntime Runtime()
        => runtime() ?? throw ScriptException.UnsupportedError("The instance has no windows runtime");

    private IReadOnlyList<IWindowInstance> Targets(IUiRuntime ui, ScriptValue? window)
        => window is null or NullValue
            ? ui.Windows.Registry.Windows
            : window is WindowHandle handle
                ? ui.Windows.Registry.Windows.Contains(handle.Window) ? [handle.Window] : []
                : throw ScriptException.TypeError($"A window argument must be a Window handle but is {window.TypeName}");

    private async ValueTask Refresh(IUiRuntime ui, IReadOnlyList<IWindowInstance> windows, CancellationToken cancellation)
    {
        foreach (IWindowInstance window in windows)
        {
            await ui.Inspector.Outline(window, null, cancellation);
        }
    }

    private async ValueTask<(IUiRuntime Ui, IWindowInstance Window, SceneNode Node)> Locate(ScriptValue value, CancellationToken cancellation)
    {
        IUiRuntime ui = Runtime();
        SceneNode node = value switch
        {
            NodeHandle handle => handle.Node,
            NodeRefValue reference => reference.Handles().FirstOrDefault()?.Node ?? throw ScriptException.NotFoundError($"The node '{reference.Name}' does not exist in its window right now"),
            _ => throw ScriptException.TypeError($"A node argument must be a Node, such as MainWindow.SaveButton, but is {value.TypeName}"),
        };
        IWindowInstance window = ui.Windows.Registry.Windows.FirstOrDefault(candidate => ReferenceEquals(candidate.Root, node.Root)) ?? throw ScriptException.NotFoundError($"The node '{node.Name ?? node.Kind.ToString()}' belongs to a window that is no longer open");
        await ui.Inspector.Outline(window, null, cancellation);
        return (ui, window, node);
    }

    private async ValueTask Send(ScriptValue node, UiInputKind kind, UiInputAction? template, CancellationToken cancellation)
    {
        (IUiRuntime ui, IWindowInstance window, SceneNode target) = await Locate(node, cancellation);
        UiInputAction action = (template ?? new UiInputAction { Kind = kind }) with { Kind = kind, Target = query.GetPath(target) };
        await ui.Inspector.Input(window, action, cancellation);
    }

    private double Number(ScriptValue value)
        => value is IntegerValue whole ? whole.Value : ((NumberValue)value).Value;

    private IReadOnlyList<string> Displayed(SceneNode node)
    {
        List<string> shown = [];
        if (node.Properties.Get("Secret", false))
        {
            return shown;
        }

        if (node.Text is not null)
        {
            shown.Add(node.Text);
        }

        if (node.Properties.Get("Value", (string?)null) is string value)
        {
            shown.Add(value);
        }

        if (node.Properties.Get("Placeholder", (string?)null) is string placeholder)
        {
            shown.Add(placeholder);
        }

        return shown;
    }

    private string SelectionText(IWindowInstance window, SceneNode node, ScriptValue value)
    {
        NodeBehavior? behavior = window.FindBehavior(node);
        ListValue? items = behavior?.Values.GetValueOrDefault("Items") as ListValue;
        switch (node.Kind)
        {
            case SceneWidgetKind.Dropdown:
                {
                    if (items is not null)
                    {
                        int index = items.Items.ToList().FindIndex(item => item.ValueEquals(value));
                        if (index >= 0)
                        {
                            List<string> labels = node.Properties.TryGet("Items", out object? shown) && shown is IEnumerable<string> names ? [.. names] : [];
                            return index < labels.Count ? labels[index] : index.ToString(CultureInfo.InvariantCulture);
                        }
                    }

                    return value is TextValue label ? label.Text : value is EnumerationMember member ? member.Name : value.ToText();
                }

            case SceneWidgetKind.ListView or SceneWidgetKind.TableView:
                {
                    int index = items?.Items.ToList().FindIndex(item => item.ValueEquals(value)) ?? -1;
                    if (index < 0 && value is IntegerValue position && items is not null && position.Value >= 0 && position.Value < items.Count)
                    {
                        index = (int)position.Value;
                    }

                    return index >= 0 ? index.ToString(CultureInfo.InvariantCulture) : throw ScriptException.NotFoundError($"The {node.Kind} has no item equal to {value.Describe()}. Items: {string.Join(", ", (items?.Items ?? []).Take(20).Select(item => item.Describe()))}");
                }

            case SceneWidgetKind.TabView:
                return value is TextValue title ? title.Text : value.ToText();
            default:
                throw ScriptException.UnsupportedError($"Automation.Select works on a Dropdown, ListView, TableView or TabView, not on a {node.Kind}");
        }
    }
}
