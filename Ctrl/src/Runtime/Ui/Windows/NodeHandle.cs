namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Node</c> handle of one scene node: <c>Focus()</c>, <c>ScrollTo(x, y)</c>, the resolved <c>Width</c>, <c>Height</c>, <c>X</c> and <c>Y</c>, the live <c>ScrollX</c> and <c>ScrollY</c> of a <c>ScrollView</c>, and every property of the widget.
/// </summary>
/// <param name="window">The window the node belongs to.</param>
/// <param name="target">The node.</param>
internal sealed class NodeHandle(IWindowInstance window, SceneNode target) : TypeValue
{
    private readonly SceneValueConverter converter = new();

    /// <inheritdoc />
    public override string Name => Node.Name ?? Node.Kind.ToString();

    /// <inheritdoc />
    public override string TypeName => "Node";

    /// <summary>
    /// Gets the scene node.
    /// </summary>
    public SceneNode Node { get; } = target;

    /// <inheritdoc />
    public override ScriptValue GetMember(string name)
    {
        NodeBehavior? behavior = window.FindBehavior(Node);
        switch (name)
        {
            case "Focus":
                return Function(name, _ => window.Surface?.FocusNode(Node));
            case "ScrollTo":
                return Function(name, arguments =>
                {
                    double x = arguments.Positional.Count > 0 ? Number(arguments.Positional[0]) : 0;
                    double y = arguments.Positional.Count > 1 ? Number(arguments.Positional[1]) : 0;
                    window.Updates.Post(() =>
                    {
                        Node.ScrollX = x;
                        Node.ScrollY = y;
                        Node.Invalidate();
                    });
                });
            case "ScrollIntoView":
                return Function(name, arguments =>
                {
                    if (arguments.Positional.Count == 0 || arguments.Positional[0] is not NodeHandle target)
                    {
                        throw ScriptException.TypeError("ScrollIntoView needs a node");
                    }

                    window.Updates.Post(() =>
                    {
                        double below = target.Node.Bounds.Bottom - Node.Bounds.Bottom;
                        double above = Node.Bounds.Y - target.Node.Bounds.Y;
                        Node.ScrollY = Math.Max(0, Node.ScrollY + (below > 0 ? below : above > 0 ? -above : 0));
                        Node.Invalidate();
                    });
                });
            case "SelectedItem":
                return behavior is not null && behavior.Values.GetValueOrDefault("Items") is ListValue items && behavior.Values.GetValueOrDefault("SelectedIndex") is IntegerValue selected && selected.Value >= 0 && selected.Value < items.Count
                    ? items[(int)selected.Value]
                    : NullValue.Instance;
            case "Invalidate":
                return Function(name, _ => behavior?.Redraw?.Invoke());
            case "Width":
                return new FloatValue(Node.Bounds.Width);
            case "Height":
                return new FloatValue(Node.Bounds.Height);
            case "X":
                return new FloatValue(Node.Bounds.X);
            case "Y":
                return new FloatValue(Node.Bounds.Y);
            case "Name":
                return new StringValue(Name);
            case "ScrollX" when Node.Kind == SceneWidgetKind.ScrollView:
                return new FloatValue(Node.ScrollX);
            case "ScrollY" when Node.Kind == SceneWidgetKind.ScrollView:
                return new FloatValue(Node.ScrollY);
        }

        if (behavior is not null && behavior.Values.TryGetValue(name, out ScriptValue? known))
        {
            return known;
        }

        return name switch
        {
            "Visible" => BooleanValue.Of(Node.Visible),
            "Enabled" => BooleanValue.Of(Node.Enabled),
            "Selected" => BooleanValue.Of(Node.Selected),
            "Text" or "Label" or "Title" when Node.Text is not null => new StringValue(Node.Text),
            _ when Node.Properties.TryGet(name, out object? value) => converter.FromScene(value),
            _ => throw ScriptException.TypeError($"The {Node.Kind} '{Name}' has no property '{name}'"),
        };
    }

    private double Number(ScriptValue value)
        => value switch
        {
            IntegerValue integer => integer.Value,
            FloatValue number => number.Value,
            _ => 0,
        };

    private FunctionValue Function(string name, Action<CallArguments> body)
        => new(new NativeCallable(name, (arguments, _) =>
        {
            body(arguments);
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        }));
}
