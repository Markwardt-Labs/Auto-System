namespace Markwardt.ControlScript;

/// <summary>
/// Intrinsic content sizes of the leaf widgets (text, buttons, inputs, indicators, images, canvases).
/// </summary>
internal sealed class LeafLayout : ILayoutAlgorithm
{
    /// <inheritdoc />
    public SceneSize MeasureContent(SceneNode node, double? contentWidth, double? contentHeight, ILayoutContext context)
    {
        ComputedStyle style = node.Computed;
        SceneTextStyle textStyle = style.TextStyle;
        SceneMetrics metrics = context.Metrics;
        double line = textStyle.LineHeightPixels;
        string label = node.Text ?? string.Empty;
        SceneSize result;
        switch (node.Kind)
        {
            case SceneWidgetKind.Text:
                bool wrap = node.Properties.Get("WrapText", true);
                int? maximumLines = node.Properties.TryGet("MaximumLines", out object? lines) && lines is not null ? Convert.ToInt32(lines, System.Globalization.CultureInfo.InvariantCulture) : null;
                bool ellipsis = node.Properties.Get("Ellipsis", false);
                TextLayoutResult layout = context.Text.Layout(label, textStyle, contentWidth, wrap, maximumLines, ellipsis);
                result = layout.Size;
                break;
            case SceneWidgetKind.Button:
                result = context.Text.Layout(label, style.Part("Label").TextStyle, null, false).Size;
                break;
            case SceneWidgetKind.Input:
                result = new SceneSize(metrics.InputWidth, line);
                break;
            case SceneWidgetKind.TextArea:
                result = new SceneSize(metrics.TextAreaWidth, line * node.Properties.Get("Rows", metrics.TextAreaRows));
                break;
            case SceneWidgetKind.CheckBox or SceneWidgetKind.Switch:
                SceneSize indicator = context.Geometry.IndicatorSize(node);
                SceneTextStyle labelStyle = style.Part("Label").TextStyle;
                SceneSize labelSize = label.Length == 0 ? default : context.Text.Layout(label, labelStyle, null, false).Size;
                result = new SceneSize(indicator.Width + (label.Length == 0 ? 0 : metrics.ControlSpacing + labelSize.Width), Math.Max(indicator.Height, label.Length == 0 ? 0 : labelSize.Height));
                break;
            case SceneWidgetKind.Slider:
                result = new SceneSize(metrics.SliderWidth, Math.Max(metrics.SliderHeight, Math.Max(context.Geometry.SliderThumbSize(node).Height, context.Geometry.SliderTrackHeight(node))));
                break;
            case SceneWidgetKind.Dropdown:
                result = new SceneSize(metrics.InputWidth + metrics.DropdownArrowWidth, line);
                break;
            case SceneWidgetKind.DatePicker:
                result = new SceneSize(metrics.DatePickerWidth + metrics.DropdownArrowWidth, line);
                break;
            case SceneWidgetKind.Progress:
                result = node.Properties.Get("Variant", SceneProgressVariant.Bar) == SceneProgressVariant.Spinner
                    ? new SceneSize(metrics.SpinnerSize, metrics.SpinnerSize)
                    : new SceneSize(metrics.ProgressBarWidth, Math.Max(metrics.ProgressBarHeight, Math.Max(style.Part("Track").Height.Resolve(null) ?? 0, style.Part("Fill").Height.Resolve(null) ?? 0)));
                break;
            case SceneWidgetKind.TitleBar:
                result = context.Geometry.MeasureTitleBar(node);
                break;
            case SceneWidgetKind.Image:
                result = MeasureImage(node, contentWidth, context);
                break;
            case SceneWidgetKind.Canvas:
                result = new SceneSize(metrics.CanvasWidth, metrics.CanvasHeight);
                break;
            case SceneWidgetKind.Divider:
                result = node.Properties.Get("Orientation", SceneOrientation.Horizontal) == SceneOrientation.Horizontal
                    ? new SceneSize(0, metrics.DividerThickness)
                    : new SceneSize(metrics.DividerThickness, 0);
                break;
            default:
                result = default;
                break;
        }

        return new SceneSize(contentWidth ?? result.Width, contentHeight ?? result.Height);
    }

    /// <inheritdoc />
    public void Arrange(SceneNode node, SceneRect contentBox, ILayoutContext context)
    {
    }

    private SceneSize MeasureImage(SceneNode node, double? contentWidth, ILayoutContext context)
    {
        string source = node.Properties.Get("Source", string.Empty);
        SceneSize? natural = source.Length == 0 ? null : context.Images.GetSize(source);
        if (natural is null)
        {
            return new SceneSize(context.Metrics.ImagePlaceholderSize, context.Metrics.ImagePlaceholderSize);
        }

        SceneSize size = natural.Value;
        if (contentWidth is not null && size.Width > contentWidth.Value && size.Width > 0)
        {
            return new SceneSize(contentWidth.Value, size.Height * contentWidth.Value / size.Width);
        }

        return size;
    }
}
