namespace Markwardt.ControlScript;

/// <summary>
/// Supplies the default style of each widget from the active theme, the weakest layer of the cascade.
/// </summary>
internal interface IWidgetStyleDefaults
{
    /// <summary>
    /// Builds the default style of a node.
    /// </summary>
    /// <param name="node">The node, whose widget kind and variant select the style.</param>
    /// <param name="theme">The active theme.</param>
    /// <returns>The default properties and state blocks.</returns>
    SceneStyle GetStyle(SceneNode node, SceneTheme theme);
}

/// <inheritdoc />
internal sealed class WidgetStyleDefaults(SceneMetrics? sceneMetrics = null) : IWidgetStyleDefaults
{
    private readonly SceneMetrics metrics = sceneMetrics ?? new SceneMetrics();

    /// <inheritdoc />
    public SceneStyle GetStyle(SceneNode node, SceneTheme theme)
    {
        SceneStyle style = new(node.Kind.ToString());
        SceneProperties p = style.Properties;
        double radius = theme.Number("CornerRadius", 6);
        switch (node.Kind)
        {
            case SceneWidgetKind.Window:
                p.Set("Background", theme.Color("Background"));
                break;
            case SceneWidgetKind.Button:
                ButtonStyle(style, node, theme, radius);
                break;
            case SceneWidgetKind.Input or SceneWidgetKind.TextArea or SceneWidgetKind.Dropdown or SceneWidgetKind.DatePicker:
                FieldStyle(style, node, theme, radius);
                break;
            case SceneWidgetKind.CheckBox or SceneWidgetKind.Switch or SceneWidgetKind.Slider:
                p.Set("Cursor", SceneCursorShape.Pointer);
                style.State(SceneState.Disabled).Set("Opacity", 0.5);
                break;
            case SceneWidgetKind.Progress:
                p.Set("Color", theme.Color("Accent"));
                break;
            case SceneWidgetKind.ListView or SceneWidgetKind.TableView:
                p.Set("Background", theme.Color("Surface"));
                p.Set("BorderWidth", 1.0);
                p.Set("BorderColor", theme.Color("Border"));
                p.Set("CornerRadius", radius);
                p.Set("Overflow", SceneOverflowMode.Hidden);
                style.State(SceneState.Focused).Set("BorderColor", theme.Color("Accent"));
                break;
            case SceneWidgetKind.ListItem:
                p.Set("PaddingHorizontal", 8.0);
                p.Set("Align", SceneAlignment.Center);
                p.Set("Cursor", SceneCursorShape.Pointer);
                RowHighlight(style, theme);
                break;
            case SceneWidgetKind.TableRow:
                p.Set("Cursor", SceneCursorShape.Pointer);
                RowHighlight(style, theme);
                break;
            case SceneWidgetKind.TableCell:
                p.Set("PaddingHorizontal", 8.0);
                p.Set("Align", SceneAlignment.Center);
                p.Set("Overflow", SceneOverflowMode.Hidden);
                break;
            case SceneWidgetKind.ScrollView or SceneWidgetKind.Canvas:
                p.Set("Overflow", SceneOverflowMode.Hidden);
                break;
            case SceneWidgetKind.Divider:
                p.Set("Background", theme.Color("Border"));
                break;
            case SceneWidgetKind.Spacer:
                p.Set("Grow", 1.0);
                break;
            case SceneWidgetKind.MenuBar:
                p.Set("Background", theme.Color("Surface"));
                break;
            case SceneWidgetKind.Menu or SceneWidgetKind.MenuItem:
                style.State(SceneState.Hover).Set("Background", theme.Color("SurfaceAlternate"));
                break;
            case SceneWidgetKind.TitleBar:
                p.Set("Background", theme.Color("Surface"));
                p.Set("PaddingHorizontal", 12.0);
                p.Set("PaddingVertical", 6.0);
                break;
        }

        PartDefaults(style, node.Kind, theme, radius);
        return style;
    }

    private void PartDefaults(SceneStyle style, SceneWidgetKind kind, SceneTheme theme, double radius)
    {
        switch (kind)
        {
            case SceneWidgetKind.CheckBox:
                ScenePartBlock box = style.Part("Box");
                box.Properties.Set("Background", theme.Color("Surface"));
                box.Properties.Set("BorderWidth", 1.5);
                box.Properties.Set("BorderColor", theme.Color("Border").Mix(theme.Color("Text"), 0.35));
                box.Properties.Set("CornerRadius", 4.0);
                box.State(SceneState.Selected).Set("Background", theme.Color("Accent"));
                box.State(SceneState.Selected).Set("BorderWidth", 0.0);
                style.Part("Mark").Properties.Set("Color", theme.Color("AccentText"));
                break;
            case SceneWidgetKind.Switch:
                ScenePartBlock switchTrack = style.Part("Track");
                switchTrack.Properties.Set("Background", theme.Color("Border").Mix(theme.Color("Text"), 0.2));
                switchTrack.Properties.Set("CornerRadius", 999.0);
                switchTrack.State(SceneState.Selected).Set("Background", theme.Color("Accent"));
                ScenePartBlock switchThumb = style.Part("Thumb");
                switchThumb.Properties.Set("Background", SceneColor.White);
                switchThumb.Properties.Set("CornerRadius", 999.0);
                break;
            case SceneWidgetKind.Slider:
                ScenePartBlock sliderTrack = style.Part("Track");
                sliderTrack.Properties.Set("Background", theme.Color("Border"));
                sliderTrack.Properties.Set("CornerRadius", 999.0);
                ScenePartBlock sliderFill = style.Part("Fill");
                sliderFill.Properties.Set("Background", theme.Color("Accent"));
                sliderFill.Properties.Set("CornerRadius", 999.0);
                ScenePartBlock sliderThumb = style.Part("Thumb");
                sliderThumb.Properties.Set("Background", SceneColor.White);
                sliderThumb.Properties.Set("CornerRadius", 999.0);
                sliderThumb.Properties.Set("BorderWidth", 2.0);
                sliderThumb.Properties.Set("BorderColor", theme.Color("Accent"));
                break;
            case SceneWidgetKind.Progress:
                ScenePartBlock progressTrack = style.Part("Track");
                progressTrack.Properties.Set("Background", theme.Color("SurfaceAlternate"));
                progressTrack.Properties.Set("CornerRadius", 999.0);
                break;
            case SceneWidgetKind.Input or SceneWidgetKind.TextArea:
                style.Part("Placeholder").Properties.Set("Color", theme.Color("TextMuted"));
                style.Part("Selection").Properties.Set("Background", theme.Color("Accent").WithAlpha(0.35));
                break;
            case SceneWidgetKind.Dropdown or SceneWidgetKind.DatePicker:
                style.Part("Arrow").Properties.Set("Color", theme.Color("TextMuted"));
                ScenePartBlock popup = style.Part("Popup");
                popup.Properties.Set("Background", theme.Color("Surface"));
                popup.Properties.Set("BorderWidth", 1.0);
                popup.Properties.Set("BorderColor", theme.Color("Border"));
                popup.Properties.Set("CornerRadius", radius);
                style.Part(kind == SceneWidgetKind.Dropdown ? "Item" : "Day").State(SceneState.Hover).Set("Background", theme.Color("SurfaceAlternate"));
                break;
            case SceneWidgetKind.TabView:
                style.Part("Header").Properties.Set("BorderColor", theme.Color("Border"));
                style.Part("Header").Properties.Set("BorderWidth", 1.0);
                ScenePartBlock tab = style.Part("Tab");
                tab.Properties.Set("Color", theme.Color("TextMuted"));
                tab.Properties.Set("PaddingHorizontal", metrics.TabHeaderPaddingHorizontal);
                tab.Properties.Set("PaddingVertical", metrics.TabHeaderPaddingVertical);
                tab.State(SceneState.Selected).Set("Color", theme.Color("Text"));
                tab.State(SceneState.Selected).Set("FontWeight", 600);
                tab.State(SceneState.Selected).Set("BorderColor", theme.Color("Accent"));
                tab.State(SceneState.Selected).Set("BorderWidth", 2.0);
                tab.State(SceneState.Disabled).Set("Color", theme.Color("TextMuted").Fade(0.5));
                break;
            case SceneWidgetKind.TableView:
                ScenePartBlock header = style.Part("Header");
                header.Properties.Set("Background", theme.Color("SurfaceAlternate"));
                header.Properties.Set("BorderColor", theme.Color("Border"));
                header.Properties.Set("PaddingHorizontal", metrics.TableHeaderPaddingHorizontal);
                header.Properties.Set("FontWeight", 600);
                ScrollbarDefaults(style, theme);
                break;
            case SceneWidgetKind.ScrollView or SceneWidgetKind.ListView:
                ScrollbarDefaults(style, theme);
                break;
            case SceneWidgetKind.Splitter:
                ScenePartBlock handle = style.Part("Handle");
                handle.Properties.Set("Background", theme.Color("Border"));
                handle.Properties.Set("Color", theme.Color("TextMuted"));
                handle.State(SceneState.Hover).Set("Background", theme.Color("Accent"));
                handle.State(SceneState.Pressed).Set("Background", theme.Color("Accent"));
                break;
            case SceneWidgetKind.MenuBar or SceneWidgetKind.Menu or SceneWidgetKind.ContextMenu:
                ScenePartBlock menuPopup = style.Part("Popup");
                menuPopup.Properties.Set("Background", theme.Color("Surface"));
                menuPopup.Properties.Set("BorderWidth", 1.0);
                menuPopup.Properties.Set("BorderColor", theme.Color("Border"));
                menuPopup.Properties.Set("CornerRadius", 6.0);
                menuPopup.Properties.Set("Shadow", new SceneShadow { X = 0, Y = 4, Blur = 12, Spread = 0, Color = new SceneColor(0, 0, 0, 90) });
                style.Part("Separator").Properties.Set("Background", theme.Color("Border"));
                break;
            case SceneWidgetKind.TitleBar:
                style.Part("Title").Properties.Set("FontWeight", 600);
                ScenePartBlock button = style.Part("Button");
                button.Properties.Set("CornerRadius", 4.0);
                button.State(SceneState.Hover).Set("Background", theme.Color("SurfaceAlternate"));
                button.State(SceneState.Pressed).Set("Background", theme.Color("SurfaceAlternate").Darken(0.06));
                break;
        }
    }

    private void ScrollbarDefaults(SceneStyle style, SceneTheme theme)
    {
        style.Part("Track").Properties.Set("Background", theme.Color("Text").WithAlpha(0.06));
        ScenePartBlock thumb = style.Part("Thumb");
        thumb.Properties.Set("Background", theme.Color("TextMuted").WithAlpha(0.45));
        thumb.Properties.Set("CornerRadius", 999.0);
        thumb.Properties.Set("Margin", 1.0);
        thumb.State(SceneState.Hover).Set("Background", theme.Color("TextMuted").WithAlpha(0.7));
    }

    private void ButtonStyle(SceneStyle style, SceneNode node, SceneTheme theme, double radius)
    {
        SceneProperties p = style.Properties;
        p.Set("PaddingHorizontal", 14.0);
        p.Set("PaddingVertical", 7.0);
        p.Set("CornerRadius", radius);
        p.Set("BorderWidth", 1.0);
        p.Set("Cursor", SceneCursorShape.Pointer);
        p.Set("Align", SceneAlignment.Center);
        p.Set("Justify", SceneJustification.Center);
        style.State(SceneState.Disabled).Set("Opacity", 0.5);
        style.State(SceneState.Disabled).Set("Cursor", SceneCursorShape.NotAllowed);
        SceneButtonVariant variant = node.Properties.Get("Variant", SceneButtonVariant.Default);
        SceneColor fill;
        SceneColor text;
        switch (variant)
        {
            case SceneButtonVariant.Primary:
                fill = theme.Color("Accent");
                text = theme.Color("AccentText");
                p.Set("BorderColor", fill);
                break;
            case SceneButtonVariant.Danger:
                fill = theme.Color("Danger");
                text = SceneColor.White;
                p.Set("BorderColor", fill);
                break;
            case SceneButtonVariant.Flat:
                fill = SceneColor.Transparent;
                text = theme.Color("Text");
                p.Set("BorderColor", SceneColor.Transparent);
                style.State(SceneState.Hover).Set("Background", theme.Color("SurfaceAlternate"));
                style.State(SceneState.Pressed).Set("Background", theme.Color("SurfaceAlternate").Darken(0.06));
                style.State(SceneState.Focused).Set("BorderColor", theme.Color("Accent"));
                p.Set("Background", fill);
                p.Set("Color", text);
                return;
            default:
                fill = theme.Color("Surface");
                text = theme.Color("Text");
                p.Set("BorderColor", theme.Color("Border"));
                style.State(SceneState.Hover).Set("Background", theme.Color("SurfaceAlternate"));
                style.State(SceneState.Pressed).Set("Background", fill.Darken(0.06));
                style.State(SceneState.Focused).Set("BorderColor", theme.Color("Accent"));
                p.Set("Background", fill);
                p.Set("Color", text);
                return;
        }

        p.Set("Background", fill);
        p.Set("Color", text);
        style.State(SceneState.Hover).Set("Background", fill.Lighten(0.06));
        style.State(SceneState.Pressed).Set("Background", fill.Darken(0.06));
        style.State(SceneState.Focused).Set("BorderColor", text);
    }

    private void FieldStyle(SceneStyle style, SceneNode node, SceneTheme theme, double radius)
    {
        SceneProperties p = style.Properties;
        p.Set("Background", theme.Color("Surface"));
        p.Set("Color", theme.Color("Text"));
        p.Set("BorderWidth", 1.0);
        p.Set("BorderColor", theme.Color("Border"));
        p.Set("CornerRadius", radius);
        p.Set("PaddingHorizontal", 10.0);
        p.Set("PaddingVertical", 6.0);
        p.Set("Cursor", node.Kind is SceneWidgetKind.Input or SceneWidgetKind.TextArea ? SceneCursorShape.Text : SceneCursorShape.Pointer);
        style.State(SceneState.Focused).Set("BorderColor", theme.Color("Accent"));
        style.State(SceneState.Disabled).Set("Opacity", 0.5);
    }

    private void RowHighlight(SceneStyle style, SceneTheme theme)
    {
        style.State(SceneState.Hover).Set("Background", theme.Color("SurfaceAlternate"));
        style.State(SceneState.Selected).Set("Background", theme.Color("Surface").Mix(theme.Color("Accent"), 0.3));
    }
}
