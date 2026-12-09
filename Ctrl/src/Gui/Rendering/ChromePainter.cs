namespace Markwardt.ControlScript;

/// <summary>
/// Paints the structural chrome of container widgets: tab headers, table headers and stripes, splitter dividers, scroll bars, menu bars, menu popups, separators and canvas drawings.
/// </summary>
internal interface IChromePainter
{
    /// <summary>
    /// Paints the chrome drawn before the children of a node. The canvas origin is the node's border box origin.
    /// </summary>
    /// <param name="canvas">The canvas.</param>
    /// <param name="node">The laid-out node.</param>
    /// <param name="context">The paint settings.</param>
    void PaintBefore(SKCanvas canvas, SceneNode node, ScenePaintContext context);

    /// <summary>
    /// Paints the chrome drawn over the children of a node: table headers and scroll bars.
    /// </summary>
    /// <param name="canvas">The canvas.</param>
    /// <param name="node">The laid-out node.</param>
    /// <param name="context">The paint settings.</param>
    void PaintAfter(SKCanvas canvas, SceneNode node, ScenePaintContext context);
}

/// <inheritdoc />
internal sealed class ChromePainter(ITextLayouter layouter, ITextPainter textPainter, IWidgetGeometry geometry, ICanvasPainter canvasPainter, IBoxPainter boxes, SceneMetrics metrics) : IChromePainter
{
    /// <inheritdoc />
    public void PaintBefore(SKCanvas canvas, SceneNode node, ScenePaintContext context)
    {
        switch (node.Kind)
        {
            case SceneWidgetKind.Window:
                PaintClient(canvas, node);
                break;
            case SceneWidgetKind.Canvas:
                PaintCanvas(canvas, node);
                break;
            case SceneWidgetKind.TabView:
                PaintTabHeaders(canvas, node, context);
                break;
            case SceneWidgetKind.Splitter:
                PaintSplitter(canvas, node, context);
                break;
            case SceneWidgetKind.TableRow:
                PaintStripe(canvas, node, context);
                break;
            case SceneWidgetKind.MenuBar:
                PaintLine(canvas, 0, node.Frame.Height - 0.5, node.Frame.Width, node.Frame.Height - 0.5, context.Theme.Color("Border"));
                break;
            case SceneWidgetKind.Menu:
                PaintMenu(canvas, node, context);
                break;
            case SceneWidgetKind.ContextMenu:
                PaintPopupPanel(canvas, new SceneRect(0, 0, node.Frame.Width, node.Frame.Height), node.Computed.Part("Popup"));
                break;
            case SceneWidgetKind.MenuItem:
                PaintMenuItem(canvas, node, context);
                break;
            case SceneWidgetKind.Separator:
                PaintSeparator(canvas, node, context);
                break;
        }
    }

    /// <inheritdoc />
    public void PaintAfter(SKCanvas canvas, SceneNode node, ScenePaintContext context)
    {
        if (node.Kind == SceneWidgetKind.TableView)
        {
            PaintTableHeader(canvas, node, context);
        }

        if (node.Kind is SceneWidgetKind.ScrollView or SceneWidgetKind.ListView or SceneWidgetKind.TableView)
        {
            PaintScrollbars(canvas, node, context);
        }
    }

    private void PaintLine(SKCanvas canvas, double x1, double y1, double x2, double y2, SceneColor color)
    {
        using SKPaint paint = new() { IsAntialias = true, Color = color.ToSkia(), StrokeWidth = 1, Style = SKPaintStyle.Stroke };
        canvas.DrawLine((float)x1, (float)y1, (float)x2, (float)y2, paint);
    }

    private void PaintCanvas(SKCanvas canvas, SceneNode node)
    {
        SceneRect content = new SceneRect(0, 0, node.Frame.Width, node.Frame.Height).Deflate(node.Computed.ContentInsets);
        canvas.Save();
        canvas.ClipRect(content.ToSkia());
        canvas.Translate((float)content.X, (float)content.Y);
        canvasPainter.Draw(canvas, node.CanvasCommands);
        canvas.Restore();
    }

    private void PaintClient(SKCanvas canvas, SceneNode node)
    {
        ComputedStyle client = node.Computed.Part("Client");
        double border = node.Computed.BorderWidth;
        boxes.PaintPart(canvas, client, new SceneRect(border, border, Math.Max(0, node.Frame.Width - (2 * border)), Math.Max(0, node.Frame.Height - (2 * border))));
    }

    private void PaintTabHeaders(SKCanvas canvas, SceneNode node, ScenePaintContext context)
    {
        ComputedStyle style = node.Computed;
        ComputedStyle header = style.Part("Header");
        SceneInsets inset = style.ContentInsets;
        double height = geometry.TabHeaderHeight(node);
        SceneRect strip = new(inset.Left, inset.Top, Math.Max(0, node.Frame.Width - inset.Horizontal), height);
        boxes.PaintPart(canvas, header with { BorderWidth = 0 }, strip);
        if (header.BorderWidth > 0 && !header.BorderColor.IsTransparent)
        {
            using SKPaint line = new() { Color = header.BorderColor.ToSkia() };
            canvas.DrawRect(new SKRect((float)strip.X, (float)(strip.Bottom - header.BorderWidth), (float)strip.Right, (float)strip.Bottom), line);
        }

        foreach (KeyValuePair<SceneNode, SceneRect> entry in geometry.TabHeaderRects(node))
        {
            ComputedStyle tab = entry.Key.Computed.Parts.TryGetValue("Tab", out ComputedStyle? resolved) ? resolved : style.Part("Tab");
            SceneRect rect = entry.Value;
            boxes.PaintPart(canvas, tab with { BorderWidth = 0 }, rect);
            textPainter.Draw(canvas, layouter.Layout(entry.Key.Text ?? string.Empty, tab.TextStyle, null, false).Lines, tab.TextStyle, tab.Color, tab.TextDecoration, SceneTextAlignment.Center, rect, true);
            if (tab.BorderWidth > 0 && !tab.BorderColor.IsTransparent)
            {
                using SKPaint underline = new() { Color = tab.BorderColor.ToSkia() };
                canvas.DrawRect(new SKRect((float)rect.X, (float)(rect.Bottom - tab.BorderWidth), (float)rect.Right, (float)rect.Bottom), underline);
            }
        }
    }

    private void PaintSplitter(SKCanvas canvas, SceneNode node, ScenePaintContext context)
    {
        SceneNode[] panes = [.. node.Children.Where(child => child.IsLaidOut).Take(2)];
        if (panes.Length < 2)
        {
            return;
        }

        bool horizontal = node.Properties.Get("Orientation", SceneOrientation.Horizontal) == SceneOrientation.Horizontal;
        SceneRect strip = horizontal
            ? new SceneRect(panes[0].Frame.Right, panes[0].Frame.Y, panes[1].Frame.X - panes[0].Frame.Right, panes[0].Frame.Height)
            : new SceneRect(panes[0].Frame.X, panes[0].Frame.Bottom, panes[0].Frame.Width, panes[1].Frame.Y - panes[0].Frame.Bottom);
        ComputedStyle handle = node.Computed.Part("Handle");
        boxes.PaintPart(canvas, handle, strip);
        using SKPaint grip = new() { IsAntialias = true, Color = handle.Color.ToSkia() };
        for (int dot = -1; dot <= 1; dot++)
        {
            float cx = (float)(strip.X + (strip.Width / 2) + (horizontal ? 0 : dot * 6));
            float cy = (float)(strip.Y + (strip.Height / 2) + (horizontal ? dot * 6 : 0));
            canvas.DrawCircle(cx, cy, 1.2f, grip);
        }
    }

    private void PaintStripe(SKCanvas canvas, SceneNode node, ScenePaintContext context)
    {
        SceneNode? table = node.Parent;
        if (table is null || !table.Properties.Get("Striped", false) || node.GetRowIndex(0) % 2 == 0 || node.Hovered || node.Selected)
        {
            return;
        }

        using SKPaint paint = new() { Color = context.Theme.Color("SurfaceAlternate").WithAlpha(0.5).ToSkia() };
        canvas.DrawRect(new SKRect(0, 0, (float)node.Frame.Width, (float)node.Frame.Height), paint);
    }

    private void PaintTableHeader(SKCanvas canvas, SceneNode node, ScenePaintContext context)
    {
        ComputedStyle style = node.Computed;
        ComputedStyle header = style.Part("Header");
        SceneInsets inset = style.ContentInsets;
        SceneRect strip = new(inset.Left, inset.Top, Math.Max(0, node.Frame.Width - inset.Horizontal), geometry.TableHeaderHeight(node));
        canvas.Save();
        canvas.ClipRect(strip.ToSkia());
        boxes.PaintPart(canvas, header with { BorderWidth = 0 }, strip);
        SceneTextStyle textStyle = header.TextStyle;
        double padding = header.Padding.Left;
        int sortColumn = node.Properties.Get("SortColumn", -1);
        SceneSortDirection direction = node.Properties.Get("SortDirection", SceneSortDirection.Ascending);
        int index = 0;
        foreach (KeyValuePair<SceneNode, SceneRect> entry in geometry.TableHeaderRects(node))
        {
            SceneRect rect = entry.Value;
            SceneRect textBox = new(rect.X + padding, rect.Y, Math.Max(0, rect.Width - (2 * padding) - (index == sortColumn ? 14 : 0)), rect.Height);
            TextLayoutResult layout = layouter.Layout(entry.Key.Text ?? string.Empty, textStyle, textBox.Width, false, 1, true);
            textPainter.Draw(canvas, layout.Lines, textStyle, header.Color, SceneTextDecoration.None, entry.Key.Computed.TextAlign, textBox, true);
            if (index == sortColumn)
            {
                PaintSortArrow(canvas, rect.Right - 12, rect.Y + (rect.Height / 2), direction, context);
            }

            PaintLine(canvas, rect.Right - 0.5, rect.Y + 6, rect.Right - 0.5, rect.Bottom - 6, header.BorderColor);
            index++;
        }

        PaintLine(canvas, strip.X, strip.Bottom - 0.5, strip.Right, strip.Bottom - 0.5, header.BorderColor);
        canvas.Restore();
    }

    private void PaintSortArrow(SKCanvas canvas, double cx, double cy, SceneSortDirection direction, ScenePaintContext context)
    {
        float dy = direction == SceneSortDirection.Ascending ? -1 : 1;
        using SKPath path = new();
        path.MoveTo((float)(cx - 4), (float)(cy - (2 * dy)));
        path.LineTo((float)(cx + 4), (float)(cy - (2 * dy)));
        path.LineTo((float)cx, (float)(cy + (3 * dy)));
        path.Close();
        using SKPaint paint = new() { IsAntialias = true, Color = context.Theme.Color("TextMuted").ToSkia() };
        canvas.DrawPath(path, paint);
    }

    private void PaintScrollbars(SKCanvas canvas, SceneNode node, ScenePaintContext context)
    {
        ScrollbarGeometry bars = geometry.GetScrollbars(node);
        ComputedStyle trackStyle = node.Computed.Part("Track");
        ComputedStyle thumbStyle = node.Computed.Part("Thumb");
        foreach ((SceneRect? track, SceneRect? thumb) in new[] { (bars.VerticalTrack, bars.VerticalThumb), (bars.HorizontalTrack, bars.HorizontalThumb) })
        {
            if (track is null || thumb is null)
            {
                continue;
            }

            boxes.PaintPart(canvas, trackStyle, track.Value);
            boxes.PaintPart(canvas, thumbStyle, thumb.Value.Deflate(thumbStyle.Margin));
        }
    }

    private void PaintPopupPanel(SKCanvas canvas, SceneRect rect, ComputedStyle popup)
        => boxes.PaintPart(canvas, popup, rect);

    private void PaintSeparator(SKCanvas canvas, SceneNode node, ScenePaintContext context)
    {
        ComputedStyle line = node.Parent?.Computed.Part("Separator") ?? new ComputedStyle { BackgroundColor = context.Theme.Color("Border") };
        double thickness = line.Height.Resolve(node.Frame.Height) ?? 1;
        double inset = metrics.MenuPaddingHorizontal / 2;
        boxes.PaintPart(canvas, line, new SceneRect(inset, (node.Frame.Height - thickness) / 2, Math.Max(0, node.Frame.Width - (2 * inset)), thickness));
    }

    private void PaintMenu(SKCanvas canvas, SceneNode node, ScenePaintContext context)
    {
        ComputedStyle style = node.Computed;
        bool open = node.Properties.Get("Open", false);
        bool inBar = node.Parent?.Kind == SceneWidgetKind.MenuBar;
        SceneRect box = new(0, 0, node.Frame.Width, node.Frame.Height);
        if (open && !node.Hovered)
        {
            using SKPaint highlight = new() { Color = context.Theme.Color("SurfaceAlternate").ToSkia() };
            canvas.DrawRect(box.ToSkia(), highlight);
        }

        if (inBar)
        {
            textPainter.Draw(canvas, layouter.Layout(node.Text ?? string.Empty, style.TextStyle, null, false).Lines, style.TextStyle, style.Color, SceneTextDecoration.None, SceneTextAlignment.Center, box, true);
        }
        else
        {
            PaintRowLabel(canvas, node, box, context);
            using SKPaint arrow = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f, Color = context.Theme.Color("TextMuted").ToSkia() };
            using SKPath path = new();
            float cx = (float)(box.Right - 12);
            float cy = (float)(box.Y + (box.Height / 2));
            path.MoveTo(cx - 2, cy - 4);
            path.LineTo(cx + 2, cy);
            path.LineTo(cx - 2, cy + 4);
            canvas.DrawPath(path, arrow);
        }

        if (open)
        {
            MenuPopupGeometry popup = geometry.MeasurePopup(node);
            double x = inBar ? 0 : box.Right;
            double y = inBar ? box.Bottom : 0;
            PaintPopupPanel(canvas, new SceneRect(x, y, popup.Size.Width, popup.Size.Height), node.Computed.Part("Popup"));
        }
    }

    private void PaintRowLabel(SKCanvas canvas, SceneNode node, SceneRect box, ScenePaintContext context)
    {
        ComputedStyle style = node.Computed;
        SceneColor color = node.Enabled ? style.Color : context.Theme.Color("TextMuted").Fade(0.6);
        SceneRect textBox = new(box.X + metrics.MenuPaddingHorizontal, box.Y, Math.Max(0, box.Width - (2 * metrics.MenuPaddingHorizontal)), box.Height);
        textPainter.Draw(canvas, layouter.Layout(node.Text ?? string.Empty, style.TextStyle, null, false).Lines, style.TextStyle, color, SceneTextDecoration.None, SceneTextAlignment.Left, textBox, true);
    }

    private void PaintMenuItem(SKCanvas canvas, SceneNode node, ScenePaintContext context)
    {
        ComputedStyle style = node.Computed;
        SceneRect box = new(0, 0, node.Frame.Width, node.Frame.Height);
        PaintRowLabel(canvas, node, box, context);
        string shortcut = node.Properties.Get("Shortcut", string.Empty);
        if (shortcut.Length > 0)
        {
            SceneRect textBox = new(box.X + metrics.MenuPaddingHorizontal, box.Y, Math.Max(0, box.Width - (2 * metrics.MenuPaddingHorizontal)), box.Height);
            textPainter.Draw(canvas, layouter.Layout(shortcut, style.TextStyle, null, false).Lines, style.TextStyle, context.Theme.Color("TextMuted"), SceneTextDecoration.None, SceneTextAlignment.Right, textBox, true);
        }

        if (node.Properties.Get("Checked", false))
        {
            using SKPaint mark = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.6f, StrokeCap = SKStrokeCap.Round, Color = style.Color.ToSkia() };
            using SKPath path = new();
            float cx = 6;
            float cy = (float)(box.Height / 2);
            path.MoveTo(cx - 2.5f, cy);
            path.LineTo(cx, cy + 3);
            path.LineTo(cx + 3.5f, cy - 3);
            canvas.DrawPath(path, mark);
        }
    }
}
