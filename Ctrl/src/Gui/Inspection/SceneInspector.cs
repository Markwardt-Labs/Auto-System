namespace Markwardt.ControlScript;

/// <summary>
/// Describes a laid-out scene as a compact text outline (the <c>ctrl inspect</c> node tree) or as a plain description tree.
/// </summary>
internal interface ISceneInspector
{
    /// <summary>
    /// Describes a node and its subtree. Values of <c>Secret</c> inputs are masked.
    /// </summary>
    /// <param name="root">The node to describe.</param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <returns>The description tree.</returns>
    InspectNode Describe(SceneNode root, InspectOptions? options = null);

    /// <summary>
    /// Prints the outline: one line per node, indented two spaces per level, as
    /// <c>Kind Name "text" x,y WxH key=value flag</c>, for example <c>Button AddButton "Add" 12,40 60x32 focused</c>.
    /// </summary>
    /// <param name="root">The node to print.</param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <returns>The outline text, with a line break after each line.</returns>
    string Outline(SceneNode root, InspectOptions? options = null);
}

/// <inheritdoc />
internal sealed class SceneInspector : ISceneInspector
{
    private readonly string[] shownProperties =
    [
        "Value", "Checked", "Placeholder", "SelectedIndex", "Minimum", "Maximum", "Step", "Variant", "Source", "Fit", "Axis",
        "Ratio", "Orientation", "Columns", "Items", "ItemCount", "SortColumn", "SortDirection", "Open", "Index", "Rows", "Kind",
    ];

    /// <inheritdoc />
    public InspectNode Describe(SceneNode root, InspectOptions? options = null)
        => DescribeNode(root, options ?? new InspectOptions(), 0)!;

    /// <inheritdoc />
    public string Outline(SceneNode root, InspectOptions? options = null)
    {
        StringBuilder builder = new();
        Print(builder, Describe(root, options), 0, options ?? new InspectOptions());
        return builder.ToString();
    }

    private InspectNode? DescribeNode(SceneNode node, InspectOptions options, int depth)
    {
        bool hidden = !node.Visible;
        bool unplaced = !hidden && !node.IsLaidOut && node.Parent is not null;
        if (unplaced && !options.IncludeUnplaced && node.Kind is not (SceneWidgetKind.Tab or SceneWidgetKind.TableColumn))
        {
            return null;
        }

        bool describeChildren = !hidden && !unplaced && (options.MaximumDepth is null || depth < options.MaximumDepth);
        if (unplaced && options.IncludeUnplaced)
        {
            describeChildren = options.MaximumDepth is null || depth < options.MaximumDepth;
        }

        List<InspectNode> children = [];
        if (describeChildren)
        {
            foreach (SceneNode child in node.Children)
            {
                InspectNode? described = DescribeNode(child, options, depth + 1);
                if (described is not null)
                {
                    children.Add(described);
                }
            }
        }

        return new InspectNode
        {
            Kind = node.Kind.ToString(),
            Name = node.Name,
            Text = DisplayText(node, options),
            Bounds = hidden || unplaced ? null : node.Bounds,
            Properties = DescribeProperties(node),
            Flags = DescribeFlags(node),
            PartStates = [.. node.Computed.ActivePartStates.SelectMany(entry => entry.Value.Select(state => entry.Key + ":" + state))],
            Children = children,
        };
    }

    private string? DisplayText(SceneNode node, InspectOptions options)
    {
        if (node.Text is null)
        {
            return null;
        }

        string text = node.Properties.Get("Secret", false) ? new string('*', node.Text.Length) : node.Text;
        return text.Length > options.MaximumTextLength ? text[..options.MaximumTextLength] + "…" : text;
    }

    private IReadOnlyList<KeyValuePair<string, string>> DescribeProperties(SceneNode node)
    {
        List<KeyValuePair<string, string>> result = [];
        bool secret = node.Properties.Get("Secret", false);
        foreach (string name in shownProperties)
        {
            if (!node.Properties.TryGet(name, out object? value) || value is null)
            {
                continue;
            }

            if (name == "Value" && secret)
            {
                result.Add(new KeyValuePair<string, string>(name, "\"" + new string('*', (value.ToString() ?? string.Empty).Length) + "\""));
                continue;
            }

            if (name is "Variant" && value.ToString() is "Default" or "Bar")
            {
                continue;
            }

            result.Add(new KeyValuePair<string, string>(name, Format(value)));
        }

        if (node.Kind == SceneWidgetKind.TitleBar)
        {
            string title = node.Properties.TryGet("Title", out object? titleValue) && titleValue is not null ? titleValue.ToString() ?? string.Empty : node.Text ?? node.Root.Properties.Get("Title", string.Empty);
            if (title.Length > 0)
            {
                result.Add(new KeyValuePair<string, string>("Title", Quote(title)));
            }
        }

        if (node.Kind == SceneWidgetKind.TitleBar && node.Properties.TryGet("Buttons", out object? buttons) && buttons is IEnumerable and not string)
        {
            result.Add(new KeyValuePair<string, string>("Buttons", string.Join(',', ((IEnumerable)buttons).Cast<object?>().Select(button => button?.ToString() ?? string.Empty))));
        }

        if (node.ScrollX != 0 || node.ScrollY != 0)
        {
            result.Add(new KeyValuePair<string, string>("Scroll", Number(node.ScrollX) + "," + Number(node.ScrollY)));
        }

        if (node.Kind is SceneWidgetKind.ScrollView or SceneWidgetKind.ListView or SceneWidgetKind.TableView && node.ContentSize != default)
        {
            result.Add(new KeyValuePair<string, string>("Content", Number(node.ContentSize.Width) + "x" + Number(node.ContentSize.Height)));
        }

        if (node.Kind == SceneWidgetKind.Canvas)
        {
            result.Add(new KeyValuePair<string, string>("Commands", node.CanvasCommands.Count.ToString(CultureInfo.InvariantCulture)));
        }

        return result;
    }

    private IReadOnlyList<string> DescribeFlags(SceneNode node)
    {
        List<string> flags = [];
        if (!node.Visible)
        {
            flags.Add("hidden");
        }

        if (node.WindowDrag)
        {
            flags.Add("drag");
        }

        if (!node.Enabled)
        {
            flags.Add("disabled");
        }

        if (node.Focused)
        {
            flags.Add("focused");
        }

        if (node.Hovered)
        {
            flags.Add("hovered");
        }

        if (node.Pressed)
        {
            flags.Add("pressed");
        }

        if (node.Selected)
        {
            flags.Add("selected");
        }

        return flags;
    }

    private void Print(StringBuilder builder, InspectNode node, int depth, InspectOptions options)
    {
        builder.Append(' ', depth * 2).Append(node.Kind);
        if (node.Name is not null)
        {
            builder.Append(' ').Append(node.Name);
        }

        if (node.Text is not null)
        {
            builder.Append(' ').Append(Quote(node.Text));
        }

        if (node.Bounds is SceneRect bounds)
        {
            builder.Append(' ').Append(Number(bounds.X)).Append(',').Append(Number(bounds.Y)).Append(' ').Append(Number(bounds.Width)).Append('x').Append(Number(bounds.Height));
        }

        foreach (KeyValuePair<string, string> property in node.Properties)
        {
            builder.Append(' ').Append(property.Key).Append('=').Append(property.Value);
        }

        foreach (string flag in node.Flags)
        {
            builder.Append(' ').Append(flag);
        }

        if (node.PartStates.Count > 0)
        {
            builder.Append(" parts=").Append(string.Join(',', node.PartStates));
        }

        builder.Append('\n');
        foreach (InspectNode child in node.Children)
        {
            Print(builder, child, depth + 1, options);
        }
    }

    private string Format(object value)
        => value switch
        {
            string text => Quote(text),
            bool flag => flag ? "true" : "false",
            double number => Number(number),
            float number => Number(number),
            IEnumerable items when value is not string => items is ICollection collection ? collection.Count.ToString(CultureInfo.InvariantCulture) : string.Join(',', items.Cast<object?>()),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty,
        };

    private string Number(double value)
        => Math.Round(value, 2).ToString("0.##", CultureInfo.InvariantCulture);

    private string Quote(string text)
        => "\"" + text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal) + "\"";
}
