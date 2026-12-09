namespace Markwardt.ControlScript;

/// <summary>
/// Paints the content of leaf widgets: text, buttons, inputs, check boxes, switches, sliders, dropdowns, progress and images.
/// </summary>
internal interface IControlPainter
{
    /// <summary>
    /// Paints the widget content of a node whose box is already painted. The canvas origin is the node's border box origin.
    /// </summary>
    /// <param name="canvas">The canvas.</param>
    /// <param name="node">The laid-out node.</param>
    /// <param name="context">The paint settings.</param>
    void Paint(SKCanvas canvas, SceneNode node, ScenePaintContext context);
}

/// <inheritdoc />
internal sealed class ControlPainter(ITextLayouter layouter, ITextPainter textPainter, IWidgetGeometry geometry, IImageProvider images, IBoxPainter boxes, SceneMetrics metrics) : IControlPainter
{
    /// <inheritdoc />
    public void Paint(SKCanvas canvas, SceneNode node, ScenePaintContext context)
    {
        switch (node.Kind)
        {
            case SceneWidgetKind.Text:
                PaintText(canvas, node);
                break;
            case SceneWidgetKind.Button when node.Children.Count == 0:
                PaintCenteredLabel(canvas, node);
                break;
            case SceneWidgetKind.ListItem or SceneWidgetKind.TableCell when node.Children.Count == 0 && !string.IsNullOrEmpty(node.Text):
                PaintCellText(canvas, node);
                break;
            case SceneWidgetKind.Input:
                PaintInput(canvas, node, context);
                break;
            case SceneWidgetKind.TextArea:
                PaintTextArea(canvas, node, context);
                break;
            case SceneWidgetKind.CheckBox:
                PaintCheckBox(canvas, node, context);
                break;
            case SceneWidgetKind.Switch:
                PaintSwitch(canvas, node, context);
                break;
            case SceneWidgetKind.Slider:
                PaintSlider(canvas, node, context);
                break;
            case SceneWidgetKind.Dropdown or SceneWidgetKind.DatePicker:
                PaintDropdown(canvas, node, context);
                break;
            case SceneWidgetKind.Progress:
                PaintProgress(canvas, node, context);
                break;
            case SceneWidgetKind.Image:
                PaintImage(canvas, node, context);
                break;
            case SceneWidgetKind.TitleBar:
                PaintTitleBar(canvas, node);
                break;
        }
    }

    private SceneRect Content(SceneNode node)
        => new SceneRect(0, 0, node.Frame.Width, node.Frame.Height).Deflate(node.Computed.ContentInsets);

    private void PaintText(SKCanvas canvas, SceneNode node)
    {
        ComputedStyle style = node.Computed;
        SceneRect content = Content(node);
        bool wrap = node.Properties.Get("WrapText", true);
        int? maximumLines = node.Properties.TryGet("MaximumLines", out object? lines) && lines is not null ? Convert.ToInt32(lines, System.Globalization.CultureInfo.InvariantCulture) : null;
        TextLayoutResult layout = layouter.Layout(node.Text ?? string.Empty, style.TextStyle, content.Width, wrap, maximumLines, node.Properties.Get("Ellipsis", false));
        textPainter.Draw(canvas, layout.Lines, style.TextStyle, style.Color, style.TextDecoration, style.TextAlign, content);
    }

    private void PaintCenteredLabel(SKCanvas canvas, SceneNode node)
    {
        ComputedStyle style = node.Computed.Part("Label");
        TextLayoutResult layout = layouter.Layout(node.Text ?? string.Empty, style.TextStyle, null, false);
        textPainter.Draw(canvas, layout.Lines, style.TextStyle, style.Color, style.TextDecoration, SceneTextAlignment.Center, Content(node), true);
    }

    private void PaintCellText(SKCanvas canvas, SceneNode node)
    {
        ComputedStyle style = node.Computed;
        SceneRect content = Content(node);
        TextLayoutResult layout = layouter.Layout(node.Text ?? string.Empty, style.TextStyle, content.Width, false, 1, true);
        textPainter.Draw(canvas, layout.Lines, style.TextStyle, style.Color, style.TextDecoration, style.TextAlign, content, true);
    }

    private void PaintInput(SKCanvas canvas, SceneNode node, ScenePaintContext context)
    {
        ComputedStyle style = node.Computed;
        SceneTextStyle textStyle = style.TextStyle;
        SceneRect content = Content(node);
        string value = node.Properties.Get("Value", string.Empty);
        string display = node.Properties.Get("Secret", false) ? new string('•', value.Length) : value;
        double lineHeight = textStyle.LineHeightPixels;
        double top = content.Y + ((content.Height - lineHeight) / 2);
        int caret = Math.Clamp(node.Properties.Get("CaretIndex", display.Length), 0, display.Length);
        double caretX = layouter.Measurer.MeasureWidth(display[..caret], textStyle);
        double offset = Math.Max(0, caretX - content.Width + 1);
        canvas.Save();
        canvas.ClipRect(content.ToSkia());
        if (display.Length == 0)
        {
            string placeholder = node.Properties.Get("Placeholder", node.Text ?? string.Empty);
            if (placeholder.Length > 0)
            {
                ComputedStyle hint = node.Computed.Part("Placeholder");
                textPainter.Draw(canvas, layouter.Layout(placeholder, hint.TextStyle, null, false).Lines, hint.TextStyle, hint.Color, SceneTextDecoration.None, SceneTextAlignment.Left, new SceneRect(content.X, top, content.Width, lineHeight));
            }
        }
        else
        {
            PaintSelection(canvas, node, display, textStyle, content.X - offset, top, lineHeight, context);
            textPainter.Draw(canvas, layouter.Layout(display, textStyle, null, false).Lines, textStyle, style.Color, style.TextDecoration, SceneTextAlignment.Left, new SceneRect(content.X - offset, top, Math.Max(content.Width, caretX), lineHeight));
        }

        if (node.Focused)
        {
            PaintCaret(canvas, node, content.X - offset + caretX, top, lineHeight);
        }

        canvas.Restore();
    }

    private void PaintCaret(SKCanvas canvas, SceneNode node, double x, double top, double height)
    {
        ComputedStyle caret = node.Computed.Part("Caret");
        using SKPaint paint = new() { Color = (caret.BackgroundColor ?? caret.Color).ToSkia(), StrokeWidth = (float)(caret.Width.Resolve(null) ?? 1.5), IsAntialias = true };
        canvas.DrawLine((float)x, (float)top, (float)x, (float)(top + height), paint);
    }

    private void PaintSelection(SKCanvas canvas, SceneNode node, string display, SceneTextStyle textStyle, double originX, double top, double lineHeight, ScenePaintContext context)
    {
        int start = Math.Clamp(node.Properties.Get("SelectionStart", 0), 0, display.Length);
        int end = Math.Clamp(node.Properties.Get("SelectionEnd", start), 0, display.Length);
        if (start == end)
        {
            return;
        }

        int low = Math.Min(start, end);
        int high = Math.Max(start, end);
        double left = layouter.Measurer.MeasureWidth(display[..low], textStyle);
        double right = layouter.Measurer.MeasureWidth(display[..high], textStyle);
        ComputedStyle selection = node.Computed.Part("Selection");
        SceneRect area = new(originX + left, top, right - left, lineHeight);
        boxes.PaintPart(canvas, selection.BackgroundColor is null && selection.BackgroundGradient is null ? selection with { BackgroundColor = context.Theme.Color("Accent").WithAlpha(0.35) } : selection, area);
    }

    private void PaintTextArea(SKCanvas canvas, SceneNode node, ScenePaintContext context)
    {
        ComputedStyle style = node.Computed;
        SceneTextStyle textStyle = style.TextStyle;
        SceneRect content = Content(node);
        string value = node.Properties.Get("Value", string.Empty);
        canvas.Save();
        canvas.ClipRect(content.ToSkia());
        if (value.Length == 0)
        {
            string placeholder = node.Properties.Get("Placeholder", node.Text ?? string.Empty);
            if (placeholder.Length > 0)
            {
                ComputedStyle hint = node.Computed.Part("Placeholder");
                textPainter.Draw(canvas, layouter.Layout(placeholder, hint.TextStyle, content.Width).Lines, hint.TextStyle, hint.Color, SceneTextDecoration.None, SceneTextAlignment.Left, content);
            }
        }
        else
        {
            textPainter.Draw(canvas, layouter.Layout(value, textStyle, content.Width).Lines, textStyle, style.Color, style.TextDecoration, style.TextAlign, content);
        }

        if (node.Focused)
        {
            IReadOnlyList<SceneTextLine> lines = layouter.Layout(value, textStyle, content.Width).Lines;
            double y = content.Y + (Math.Max(0, lines.Count - 1) * textStyle.LineHeightPixels);
            double x = content.X + (lines.Count == 0 ? 0 : lines[^1].Width);
            PaintCaret(canvas, node, x, y, textStyle.LineHeightPixels);
        }

        canvas.Restore();
    }

    private void PaintLabel(SKCanvas canvas, SceneNode node, SceneRect indicator)
    {
        if (string.IsNullOrEmpty(node.Text))
        {
            return;
        }

        ComputedStyle style = node.Computed.Part("Label");
        SceneRect content = Content(node);
        double x = indicator.Right + metrics.ControlSpacing;
        TextLayoutResult layout = layouter.Layout(node.Text, style.TextStyle, null, false);
        textPainter.Draw(canvas, layout.Lines, style.TextStyle, style.Color, style.TextDecoration, SceneTextAlignment.Left, new SceneRect(x, content.Y, Math.Max(0, content.Right - x), content.Height), true);
    }

    private void PaintFocusRing(SKCanvas canvas, SceneNode node, SKRoundRect shape, ScenePaintContext context)
    {
        if (!node.Focused)
        {
            return;
        }

        using SKPaint paint = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2, Color = context.Theme.Color("Accent").WithAlpha(0.6).ToSkia() };
        SKRoundRect ring = new(shape.Rect, shape.Radii[0].X, shape.Radii[0].Y);
        ring.Inflate(2, 2);
        canvas.DrawRoundRect(ring, paint);
    }

    private void PaintCheckBox(SKCanvas canvas, SceneNode node, ScenePaintContext context)
    {
        SceneRect indicator = geometry.GetIndicator(node);
        ComputedStyle box = node.Computed.Part("Box");
        boxes.PaintPart(canvas, box, indicator);
        if (node.Properties.Get("Checked", false))
        {
            SKRect rect = indicator.ToSkia();
            using SKPaint mark = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round, Color = node.Computed.Part("Mark").Color.ToSkia() };
            using SKPath path = new();
            path.MoveTo(rect.Left + (rect.Width * 0.25f), rect.Top + (rect.Height * 0.52f));
            path.LineTo(rect.Left + (rect.Width * 0.43f), rect.Top + (rect.Height * 0.70f));
            path.LineTo(rect.Left + (rect.Width * 0.76f), rect.Top + (rect.Height * 0.32f));
            canvas.DrawPath(path, mark);
        }

        PaintFocusRing(canvas, node, box.CornerRadius.ToRoundRect(indicator.ToSkia()), context);
        PaintLabel(canvas, node, indicator);
    }

    private void PaintSwitch(SKCanvas canvas, SceneNode node, ScenePaintContext context)
    {
        SceneRect indicator = geometry.GetIndicator(node);
        bool isOn = node.Properties.Get("Checked", false);
        ComputedStyle track = node.Computed.Part("Track");
        ComputedStyle thumb = node.Computed.Part("Thumb");
        boxes.PaintPart(canvas, track, indicator);
        double? thumbWidth = thumb.Width.Resolve(null);
        double? thumbHeight = thumb.Height.Resolve(null);
        double height = thumbHeight ?? thumbWidth ?? Math.Max(0, indicator.Height - 6);
        double width = thumbWidth ?? height;
        double inset = (indicator.Height - height) / 2;
        double x = isOn ? indicator.Right - inset - width : indicator.X + inset;
        boxes.PaintPart(canvas, thumb, new SceneRect(x, indicator.Y + inset, width, height));
        PaintFocusRing(canvas, node, track.CornerRadius.ToRoundRect(indicator.ToSkia()), context);
        PaintLabel(canvas, node, indicator);
    }

    private void PaintSlider(SKCanvas canvas, SceneNode node, ScenePaintContext context)
    {
        SceneRect track = geometry.GetSliderTrack(node);
        SceneRect thumb = geometry.GetSliderThumb(node);
        ComputedStyle trackStyle = node.Computed.Part("Track");
        ComputedStyle fillStyle = node.Computed.Part("Fill");
        ComputedStyle thumbStyle = node.Computed.Part("Thumb");
        boxes.PaintPart(canvas, trackStyle, track);
        double fillHeight = fillStyle.Height.Resolve(track.Height) ?? track.Height;
        double fillWidth = Math.Max(0, thumb.X + (thumb.Width / 2) - track.X);
        boxes.PaintPart(canvas, fillStyle, new SceneRect(track.X, track.Y + ((track.Height - fillHeight) / 2), fillWidth, fillHeight));
        boxes.PaintPart(canvas, thumbStyle, thumb);
        if (node.Focused)
        {
            using SKPaint ring = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2, Color = context.Theme.Color("Accent").WithAlpha(0.5).ToSkia() };
            SKRoundRect shape = thumbStyle.CornerRadius.ToRoundRect(SKRect.Inflate(thumb.ToSkia(), 2, 2), -2);
            canvas.DrawRoundRect(shape, ring);
        }
    }

    private void PaintDropdown(SKCanvas canvas, SceneNode node, ScenePaintContext context)
    {
        ComputedStyle style = node.Computed;
        SceneRect content = Content(node);
        ComputedStyle arrowStyle = node.Computed.Part("Arrow");
        double arrowWidth = arrowStyle.Width.Resolve(null) ?? metrics.DropdownArrowWidth;
        SceneRect textBox = new(content.X, content.Y, Math.Max(0, content.Width - arrowWidth), content.Height);
        string text = node.Text ?? string.Empty;
        bool placeholder = text.Length == 0;
        if (placeholder)
        {
            text = node.Properties.Get("Placeholder", string.Empty);
        }

        if (text.Length > 0)
        {
            TextLayoutResult layout = layouter.Layout(text, style.TextStyle, textBox.Width, false, 1, true);
            textPainter.Draw(canvas, layout.Lines, style.TextStyle, placeholder ? context.Theme.Color("TextMuted") : style.Color, SceneTextDecoration.None, SceneTextAlignment.Left, textBox, true);
        }

        double cx = content.Right - (arrowWidth / 2);
        double cy = content.Y + (content.Height / 2);
        using SKPaint arrow = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.6f, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round, Color = arrowStyle.Color.ToSkia() };
        using SKPath path = new();
        path.MoveTo((float)(cx - 4), (float)(cy - 2));
        path.LineTo((float)cx, (float)(cy + 2));
        path.LineTo((float)(cx + 4), (float)(cy - 2));
        canvas.DrawPath(path, arrow);
    }

    private void PaintProgress(SKCanvas canvas, SceneNode node, ScenePaintContext context)
    {
        ComputedStyle style = node.Computed;
        ComputedStyle trackStyle = style.Part("Track");
        ComputedStyle fillStyle = style.Part("Fill");
        SceneColor fillColor = fillStyle.BackgroundColor ?? style.Color;
        SceneRect content = Content(node);
        double width = content.Width;
        double height = content.Height;
        bool determinate = node.Properties.TryGet("Value", out object? raw) && raw is not null;
        double minimum = node.Properties.Get("Minimum", 0.0);
        double maximum = node.Properties.Get("Maximum", 1.0);
        double fraction = determinate && maximum > minimum ? Math.Clamp((Convert.ToDouble(raw, System.Globalization.CultureInfo.InvariantCulture) - minimum) / (maximum - minimum), 0, 1) : 0;
        if (node.Properties.Get("Variant", SceneProgressVariant.Bar) == SceneProgressVariant.Spinner)
        {
            float radius = (float)((Math.Min(width, height) / 2) - 2);
            float cx = (float)(content.X + (width / 2));
            float cy = (float)(content.Y + (height / 2));
            using SKPaint rail = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 3, Color = (trackStyle.BackgroundColor ?? context.Theme.Color("SurfaceAlternate")).ToSkia() };
            canvas.DrawCircle(cx, cy, radius, rail);
            using SKPaint arc = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 3, StrokeCap = SKStrokeCap.Round, Color = fillColor.ToSkia() };
            float start = (float)(((context.TimeMilliseconds / 1000 * 360) % 360) - 90);
            float sweep = determinate ? (float)(fraction * 360) : 100;
            canvas.DrawArc(new SKRect(cx - radius, cy - radius, cx + radius, cy + radius), determinate ? -90 : start, sweep, false, arc);
            return;
        }

        double trackHeight = trackStyle.Height.Resolve(height) ?? height;
        SceneRect track = new(content.X, content.Y + ((height - trackHeight) / 2), width, trackHeight);
        boxes.PaintPart(canvas, trackStyle, track);
        canvas.Save();
        canvas.ClipRoundRect(trackStyle.CornerRadius.ToRoundRect(track.ToSkia()), SKClipOperation.Intersect, true);
        double fillHeight = fillStyle.Height.Resolve(track.Height) ?? track.Height;
        double fillY = track.Y + ((track.Height - fillHeight) / 2);
        ComputedStyle fill = fillStyle with { BackgroundColor = fillColor };
        if (determinate)
        {
            boxes.PaintPart(canvas, fill, new SceneRect(track.X, fillY, track.Width * fraction, fillHeight));
        }
        else
        {
            double segment = track.Width * 0.35;
            double x = (context.TimeMilliseconds / 1200 % 1 * (track.Width + segment)) - segment;
            boxes.PaintPart(canvas, fill, new SceneRect(track.X + x, fillY, segment, fillHeight));
        }

        canvas.Restore();
    }

    private void PaintImage(SKCanvas canvas, SceneNode node, ScenePaintContext context)
    {
        SceneRect content = Content(node);
        string source = node.Properties.Get("Source", string.Empty);
        SKImage? image = source.Length == 0 ? null : images.Load(source);
        if (image is null)
        {
            PaintImagePlaceholder(canvas, content, context);
            return;
        }

        SceneImageFit fit = node.Properties.Get("Fit", SceneImageFit.Contain);
        double scaleX = content.Width / image.Width;
        double scaleY = content.Height / image.Height;
        (double w, double h) = fit switch
        {
            SceneImageFit.Fill => (content.Width, content.Height),
            SceneImageFit.Cover => (image.Width * Math.Max(scaleX, scaleY), image.Height * Math.Max(scaleX, scaleY)),
            SceneImageFit.None => (image.Width, image.Height),
            _ => (image.Width * Math.Min(scaleX, scaleY), image.Height * Math.Min(scaleX, scaleY)),
        };

        SceneRect target = new(content.X + ((content.Width - w) / 2), content.Y + ((content.Height - h) / 2), w, h);
        canvas.Save();
        canvas.ClipRect(content.ToSkia());
        canvas.DrawImage(image, new SKRect(0, 0, image.Width, image.Height), target.ToSkia(), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        canvas.Restore();
    }

    private void PaintImagePlaceholder(SKCanvas canvas, SceneRect content, ScenePaintContext context)
    {
        using SKPaint paint = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1, Color = context.Theme.Color("TextMuted").ToSkia() };
        SKRect rect = content.ToSkia();
        canvas.DrawRect(rect, paint);
        canvas.DrawLine(rect.Left, rect.Top, rect.Right, rect.Bottom, paint);
        canvas.DrawLine(rect.Left, rect.Bottom, rect.Right, rect.Top, paint);
    }

    private void PaintTitleBar(SKCanvas canvas, SceneNode node)
    {
        TitleBarGeometry bar = geometry.GetTitleBar(node);
        ComputedStyle title = node.Computed.Part("Title");
        string text = geometry.TitleBarText(node);
        if (text.Length > 0)
        {
            TextLayoutResult layout = layouter.Layout(text, title.TextStyle, bar.Title.Width, false, 1, true);
            textPainter.Draw(canvas, layout.Lines, title.TextStyle, title.Color, title.TextDecoration, title.TextAlign, bar.Title, true);
        }

        bool maximized = node.Root.Properties.Get("Maximized", false);
        foreach (KeyValuePair<SceneWindowButton, SceneRect> button in bar.Buttons)
        {
            string key = node.PressedButton == button.Key ? "Button:Pressed" : node.HoveredButton == button.Key ? "Button:Hover" : "Button";
            ComputedStyle style = node.Computed.Parts.TryGetValue(key, out ComputedStyle? variant) ? variant : node.Computed.Part("Button");
            boxes.PaintPart(canvas, style, button.Value);
            PaintWindowGlyph(canvas, button.Key, button.Value, style.Color, maximized);
        }
    }

    private void PaintWindowGlyph(SKCanvas canvas, SceneWindowButton button, SceneRect rect, SceneColor color, bool maximized)
    {
        using SKPaint paint = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.3f, StrokeCap = SKStrokeCap.Round, Color = color.ToSkia() };
        float cx = (float)(rect.X + (rect.Width / 2));
        float cy = (float)(rect.Y + (rect.Height / 2));
        float half = 5;
        switch (button)
        {
            case SceneWindowButton.Minimize:
                canvas.DrawLine(cx - half, cy + 1, cx + half, cy + 1, paint);
                break;
            case SceneWindowButton.Maximize when maximized:
                canvas.DrawRect(new SKRect(cx - half, cy - half + 2, cx + half - 2, cy + half), paint);
                canvas.DrawLine(cx - half + 2, cy - half + 2, cx - half + 2, cy - half, paint);
                canvas.DrawLine(cx - half + 2, cy - half, cx + half, cy - half, paint);
                canvas.DrawLine(cx + half, cy - half, cx + half, cy + half - 2, paint);
                canvas.DrawLine(cx + half - 2, cy + half - 2, cx + half, cy + half - 2, paint);
                break;
            case SceneWindowButton.Maximize:
                canvas.DrawRect(new SKRect(cx - half, cy - half, cx + half, cy + half), paint);
                break;
            default:
                canvas.DrawLine(cx - half, cy - half, cx + half, cy + half, paint);
                canvas.DrawLine(cx - half, cy + half, cx + half, cy - half, paint);
                break;
        }
    }
}
