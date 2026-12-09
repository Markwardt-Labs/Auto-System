namespace Markwardt.ControlScript;

/// <summary>
/// Resolves the cascade of every node of a tree into <see cref="ComputedStyle" /> values. From the weakest layer to the strongest: the widget default of the theme, the type styles of the active theme, the top-level type styles, the type styles local to a window or component, the node's <c>Style</c> list, the node's own properties, and the active state blocks. Part blocks go through the same layers for the part.
/// </summary>
internal interface IStyleResolver
{
    /// <summary>
    /// Resolves the style of a node and all of its descendants and stores it in <see cref="SceneNode.Computed" />.
    /// </summary>
    /// <param name="root">The root of the tree to resolve.</param>
    /// <param name="theme">The active theme.</param>
    /// <param name="styles">The top-level styles of the instance, or null.</param>
    void Resolve(SceneNode root, SceneTheme theme, SceneStyleSheet? styles = null);

    /// <summary>
    /// Computes the style of one node from its layers and the parent's computed style.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="parent">The parent's computed style, or null for a root.</param>
    /// <param name="theme">The active theme.</param>
    /// <param name="styles">The top-level styles of the instance, or null.</param>
    /// <returns>The computed style, including the styles of its parts.</returns>
    ComputedStyle Compute(SceneNode node, ComputedStyle? parent, SceneTheme theme, SceneStyleSheet? styles = null);

    /// <summary>
    /// Lists the type styles that apply to a node in cascade order, weakest first.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="theme">The active theme.</param>
    /// <param name="styles">The top-level styles of the instance, or null.</param>
    /// <returns>The matching type styles with their scopes.</returns>
    IReadOnlyList<SceneScopedStyle> MatchingTypeStyles(SceneNode node, SceneTheme theme, SceneStyleSheet? styles = null);
}

/// <inheritdoc />
internal sealed class StyleResolver(IWidgetStyleDefaults defaults, IStylePropertyCatalog catalog, IStylePartCatalog? partCatalog = null) : IStyleResolver
{
    private readonly SceneState[] stateOrder = [SceneState.Hover, SceneState.Pressed, SceneState.Focused, SceneState.Disabled, SceneState.Selected];

    private readonly IStylePartCatalog parts = partCatalog ?? new StylePartCatalog();

    /// <inheritdoc />
    public void Resolve(SceneNode root, SceneTheme theme, SceneStyleSheet? styles = null)
        => ResolveNode(root, null, theme, styles);

    /// <inheritdoc />
    public ComputedStyle Compute(SceneNode node, ComputedStyle? parent, SceneTheme theme, SceneStyleSheet? styles = null)
    {
        SceneStyle widgetDefaults = defaults.GetStyle(node, theme);
        List<StyleLayer> layers = BuildLayers(node, theme, styles, null, widgetDefaults);
        Dictionary<string, object?> merged = Merge(layers, state => node.IsStateActive(state), out _);
        ComputedStyle self = Build(merged, parent ?? RootTextStyle(theme));
        Dictionary<string, ComputedStyle> partStyles = [];
        Dictionary<string, IReadOnlyList<SceneState>> activeStates = [];
        foreach (string part in parts.PartsOf(node.Kind).Concat(widgetDefaults.Parts.Keys).Distinct())
        {
            List<StyleLayer> partLayers = BuildLayers(node, theme, styles, part, widgetDefaults);
            Dictionary<string, object?> partMerged = Merge(partLayers, state => IsPartStateActive(node, state), out List<SceneState> applied);
            partStyles[part] = Build(partMerged, self);
            if (applied.Count > 0)
            {
                activeStates[part] = applied;
            }

            if (node.Kind == SceneWidgetKind.TitleBar && part == "Button")
            {
                foreach (SceneState forced in new[] { SceneState.Hover, SceneState.Pressed })
                {
                    Dictionary<string, object?> variant = Merge(partLayers, state => state == forced || (state is SceneState.Focused or SceneState.Disabled or SceneState.Selected && node.IsStateActive(state)), out _);
                    partStyles[part + ":" + forced] = Build(variant, self);
                }
            }
        }

        if (node.Kind == SceneWidgetKind.Tab && node.Parent is { Kind: SceneWidgetKind.TabView } tabs)
        {
            SceneStyle tabsDefaults = defaults.GetStyle(tabs, theme);
            List<StyleLayer> tabLayers = BuildLayers(tabs, theme, styles, "Tab", tabsDefaults);
            bool selected = IsSelectedTab(node);
            Dictionary<string, object?> tabMerged = Merge(
                tabLayers,
                state => state switch
                {
                    SceneState.Selected => selected,
                    SceneState.Disabled => !node.Enabled,
                    SceneState.Hover => node.Hovered && node.Enabled,
                    SceneState.Pressed => node.Pressed && node.Enabled,
                    _ => false,
                },
                out _);
            partStyles["Tab"] = Build(tabMerged, self);
        }

        return self with { Parts = partStyles, ActivePartStates = activeStates };
    }

    /// <inheritdoc />
    public IReadOnlyList<SceneScopedStyle> MatchingTypeStyles(SceneNode node, SceneTheme theme, SceneStyleSheet? styles = null)
    {
        List<SceneScopedStyle> result = [];
        result.AddRange(theme.EffectiveTypeStyles.Where(style => Matches(style, node)).Select(style => new SceneScopedStyle(SceneStyleScope.Theme, style)));
        result.AddRange((styles?.TypeStyles ?? []).Where(style => Matches(style, node)).Select(style => new SceneScopedStyle(SceneStyleScope.Application, style)));
        Stack<SceneNode> chain = [];
        for (SceneNode? current = node; current is not null; current = current.Parent)
        {
            chain.Push(current);
        }

        foreach (SceneNode scope in chain)
        {
            result.AddRange(scope.LocalStyles.Where(style => Matches(style, node)).Select(style => new SceneScopedStyle(SceneStyleScope.Local, style)));
        }

        return result;
    }

    private bool Matches(SceneStyle style, SceneNode node)
        => style.IsTypeStyle && style.Target!.Matches(node);

    private bool IsSelectedTab(SceneNode tab)
    {
        SceneNode? view = tab.Parent;
        if (view is null)
        {
            return false;
        }

        SceneNode[] tabs = [.. view.Children.Where(child => child.Kind == SceneWidgetKind.Tab && child.Visible)];
        int index = view.Properties.Get("SelectedIndex", 0);
        return index >= 0 && index < tabs.Length && tabs[index] == tab;
    }

    private bool IsPartStateActive(SceneNode node, SceneState state)
        => state == SceneState.Selected && node.Kind is SceneWidgetKind.CheckBox or SceneWidgetKind.Switch
            ? node.Selected || node.Properties.Get("Checked", false)
            : node.Kind == SceneWidgetKind.TitleBar && state is SceneState.Hover or SceneState.Pressed
                ? false
                : node.IsStateActive(state);

    private (SceneNode Host, string Part)? HostOf(SceneNode node)
        => node.Kind switch
        {
            SceneWidgetKind.ListItem when node.Parent is { Kind: SceneWidgetKind.ListView } list => (list, "Row"),
            SceneWidgetKind.TableRow when node.Parent is { Kind: SceneWidgetKind.TableView } table => (table, "Row"),
            SceneWidgetKind.TableCell when node.Parent?.Parent is { Kind: SceneWidgetKind.TableView } table => (table, "Cell"),
            SceneWidgetKind.MenuItem or SceneWidgetKind.Menu when node.Parent is { Kind: SceneWidgetKind.MenuBar or SceneWidgetKind.Menu or SceneWidgetKind.ContextMenu } menu => (menu, "Item"),
            SceneWidgetKind.Tab when node.Parent is { Kind: SceneWidgetKind.TabView } view => (view, "Panel"),
            _ => null,
        };

    private List<StyleLayer> BuildLayers(SceneNode node, SceneTheme theme, SceneStyleSheet? sheet, string? part, SceneStyle widgetDefaults)
    {
        List<StyleLayer> layers = [];
        if (part is null)
        {
            layers.Add(new StyleLayer(widgetDefaults.Properties, widgetDefaults.States, false));
        }
        else if (widgetDefaults.Parts.TryGetValue(part, out ScenePartBlock? defaultBlock))
        {
            layers.Add(new StyleLayer(defaultBlock.Properties, defaultBlock.States, false));
        }

        if (part is not null && node.Kind == SceneWidgetKind.Menu && part is "Item" or "Popup" or "Separator" && node.Parent is { Kind: SceneWidgetKind.MenuBar or SceneWidgetKind.Menu } outer)
        {
            layers.AddRange(BuildLayers(outer, theme, sheet, part, defaults.GetStyle(outer, theme)));
        }

        if (part is null && HostOf(node) is { } hosted)
        {
            layers.AddRange(BuildLayers(hosted.Host, theme, sheet, hosted.Part, defaults.GetStyle(hosted.Host, theme)).Select(layer => layer with { Authored = false }));
        }

        foreach (SceneScopedStyle scoped in MatchingTypeStyles(node, theme, sheet))
        {
            AddStyleLayer(layers, scoped.Style, part);
        }

        foreach (SceneStyle style in node.Styles)
        {
            AddStyleLayer(layers, style, part);
        }

        if (part is null)
        {
            layers.Add(new StyleLayer(node.Properties, node.StateStyles, true));
        }
        else if (node.PartStyles.TryGetValue(part, out ScenePartBlock? own))
        {
            layers.Add(new StyleLayer(own.Properties, own.States, true));
        }

        return layers;
    }

    private void AddStyleLayer(List<StyleLayer> layers, SceneStyle style, string? part)
    {
        if (part is null)
        {
            layers.Add(new StyleLayer(style.Properties, style.States, true));
        }
        else if (style.Parts.TryGetValue(part, out ScenePartBlock? block))
        {
            layers.Add(new StyleLayer(block.Properties, block.States, true));
        }
    }

    private Dictionary<string, object?> Merge(List<StyleLayer> layers, Func<SceneState, bool> isActive, out List<SceneState> applied)
    {
        Dictionary<string, object?> merged = [];
        applied = [];
        for (int index = 0; index < layers.Count; index++)
        {
            StyleLayer layer = layers[index];
            Apply(merged, layer.Properties);
            if (!layer.Authored)
            {
                foreach (SceneState state in stateOrder)
                {
                    if (isActive(state) && layer.States.TryGetValue(state, out SceneProperties? block))
                    {
                        Apply(merged, block);
                    }
                }
            }
        }

        foreach (SceneState state in stateOrder)
        {
            if (!isActive(state))
            {
                continue;
            }

            foreach (StyleLayer layer in layers.Where(layer => layer.Authored))
            {
                if (layer.States.TryGetValue(state, out SceneProperties? block) && block.Count > 0)
                {
                    Apply(merged, block);
                    if (!applied.Contains(state))
                    {
                        applied.Add(state);
                    }
                }
            }
        }

        return merged;
    }

    private ComputedStyle RootTextStyle(SceneTheme theme)
        => new()
        {
            Color = theme.Color("Text"),
            Font = [theme.Font("Font")],
            FontSize = theme.Number("FontSize", 14),
        };

    private void Apply(Dictionary<string, object?> merged, SceneProperties layer)
    {
        foreach (KeyValuePair<string, object?> entry in layer)
        {
            if (catalog.IsStyleProperty(entry.Key) && entry.Value is not null)
            {
                merged[entry.Key] = entry.Value;
            }
        }
    }

    private void ResolveNode(SceneNode node, ComputedStyle? parent, SceneTheme theme, SceneStyleSheet? styles)
    {
        node.Computed = Compute(node, parent, theme, styles);
        foreach (SceneNode child in node.Children)
        {
            ResolveNode(child, node.Computed, theme, styles);
        }
    }

    private ComputedStyle Build(Dictionary<string, object?> v, ComputedStyle parent)
    {
        T Get<T>(string name, T fallback)
            => v.TryGetValue(name, out object? value) && value is T typed ? typed : fallback;

        T Inherit<T>(string name, T inheritedValue)
            => v.TryGetValue(name, out object? value) && value is T typed ? typed : inheritedValue;

        object? background = v.GetValueOrDefault("Background");
        return new ComputedStyle
        {
            Width = Get<SceneLength>("Width", default),
            Height = Get<SceneLength>("Height", default),
            MinimumWidth = Get<SceneLength>("MinimumWidth", default),
            MaximumWidth = Get<SceneLength>("MaximumWidth", default),
            MinimumHeight = Get<SceneLength>("MinimumHeight", default),
            MaximumHeight = Get<SceneLength>("MaximumHeight", default),
            AspectRatio = Get("AspectRatio", 0.0),
            Grow = Get("Grow", 0.0),
            Shrink = Get("Shrink", 1.0),
            Basis = Get<SceneLength>("Basis", default),
            Align = Get("Align", SceneAlignment.Stretch),
            AlignSelf = v.TryGetValue("AlignSelf", out object? alignSelf) && alignSelf is SceneAlignment self ? self : null,
            Justify = Get("Justify", SceneJustification.Start),
            Wrap = Get("Wrap", false),
            RowGap = Get("RowGap", 0.0),
            ColumnGap = Get("ColumnGap", 0.0),
            Padding = new SceneInsets(Get("PaddingTop", 0.0), Get("PaddingRight", 0.0), Get("PaddingBottom", 0.0), Get("PaddingLeft", 0.0)),
            Margin = new SceneInsets(Get("MarginTop", 0.0), Get("MarginRight", 0.0), Get("MarginBottom", 0.0), Get("MarginLeft", 0.0)),
            Position = Get("Position", ScenePositionMode.Relative),
            Top = Get<SceneLength>("Top", default),
            Right = Get<SceneLength>("Right", default),
            Bottom = Get<SceneLength>("Bottom", default),
            Left = Get<SceneLength>("Left", default),
            StackOrder = Get("StackOrder", 0),
            Overflow = Get("Overflow", SceneOverflowMode.Visible),
            BackgroundColor = background as SceneColor?,
            BackgroundGradient = background as SceneGradient,
            Opacity = Math.Clamp(Get("Opacity", 1.0), 0, 1),
            CornerRadius = Get("CornerRadius", default(SceneCornerRadii)),
            BorderWidth = Math.Max(0, Get("BorderWidth", 0.0)),
            BorderColor = Get("BorderColor", SceneColor.Transparent),
            Shadows = Get<IReadOnlyList<SceneShadow>>("Shadow", []),
            Cursor = Get("Cursor", SceneCursorShape.Default),
            Transition = v.TryGetValue("Transition", out object? transition) && transition is SceneTransition t ? t : null,
            Color = Inherit("Color", parent.Color),
            Font = Inherit<IReadOnlyList<string>>("Font", parent.Font),
            FontSize = Inherit("FontSize", parent.FontSize),
            FontWeight = Inherit("FontWeight", parent.FontWeight),
            FontStyle = Inherit("FontStyle", parent.FontStyle),
            LineHeight = Inherit("LineHeight", parent.LineHeight),
            TextAlign = Inherit("TextAlign", parent.TextAlign),
            LetterSpacing = Inherit("LetterSpacing", parent.LetterSpacing),
            TextDecoration = Inherit("TextDecoration", parent.TextDecoration),
        };
    }
}
