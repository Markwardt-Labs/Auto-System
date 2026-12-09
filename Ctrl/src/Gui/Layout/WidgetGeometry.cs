namespace Markwardt.ControlScript;

/// <summary>
/// Computes the sub-rectangles of widget chrome (tab headers, table headers, scroll bars, menu popups, control parts) in one place so layout, rendering and hit testing agree. Every rectangle is relative to the node's border box.
/// </summary>
internal interface IWidgetGeometry
{
    /// <summary>
    /// Gets the height of the tab header strip.
    /// </summary>
    /// <param name="tabView">The tab view.</param>
    /// <returns>The height.</returns>
    double TabHeaderHeight(SceneNode tabView);

    /// <summary>
    /// Gets the header rectangle of every visible tab, in tab order.
    /// </summary>
    /// <param name="tabView">The tab view.</param>
    /// <returns>The rectangles, keyed by the tab node.</returns>
    IReadOnlyList<KeyValuePair<SceneNode, SceneRect>> TabHeaderRects(SceneNode tabView);

    /// <summary>
    /// Gets the header cell rectangle of every table column, shifted by the horizontal scroll.
    /// </summary>
    /// <param name="table">The table view, already laid out.</param>
    /// <returns>The rectangles, keyed by the column node.</returns>
    IReadOnlyList<KeyValuePair<SceneNode, SceneRect>> TableHeaderRects(SceneNode table);

    /// <summary>
    /// Gets the visible viewport of a scroll container, list or table (without a table header).
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The viewport.</returns>
    SceneRect GetViewport(SceneNode node);

    /// <summary>
    /// Gets the scroll bars of a scroll container, list or table.
    /// </summary>
    /// <param name="node">The node, already laid out.</param>
    /// <returns>The bars.</returns>
    ScrollbarGeometry GetScrollbars(SceneNode node);

    /// <summary>
    /// Measures the popup of a menu or context menu.
    /// </summary>
    /// <param name="menu">The menu.</param>
    /// <returns>The popup size and rows.</returns>
    MenuPopupGeometry MeasurePopup(SceneNode menu);

    /// <summary>
    /// Gets the title size of a menu in a menu bar.
    /// </summary>
    /// <param name="menu">The menu.</param>
    /// <returns>The size.</returns>
    SceneSize MenuTitleSize(SceneNode menu);

    /// <summary>
    /// Gets the height of a menu bar.
    /// </summary>
    /// <param name="menuBar">The menu bar.</param>
    /// <returns>The height.</returns>
    double MenuBarHeight(SceneNode menuBar);

    /// <summary>
    /// Gets the rectangle of the box of a check box or the track of a switch, in the content box.
    /// </summary>
    /// <param name="node">The check box or switch.</param>
    /// <returns>The indicator rectangle.</returns>
    SceneRect GetIndicator(SceneNode node);

    /// <summary>
    /// Gets the track rectangle of a slider.
    /// </summary>
    /// <param name="slider">The slider.</param>
    /// <returns>The track, inset by half a thumb on both ends.</returns>
    SceneRect GetSliderTrack(SceneNode slider);

    /// <summary>
    /// Gets the size of the box of a check box or the track of a switch, from the <c>Box</c> or <c>Track</c> part.
    /// </summary>
    /// <param name="node">The check box or switch.</param>
    /// <returns>The size.</returns>
    SceneSize IndicatorSize(SceneNode node);

    /// <summary>
    /// Gets the size of the thumb of a slider, from the <c>Thumb</c> part.
    /// </summary>
    /// <param name="slider">The slider.</param>
    /// <returns>The size.</returns>
    SceneSize SliderThumbSize(SceneNode slider);

    /// <summary>
    /// Gets the height of the track of a slider, from the <c>Track</c> part.
    /// </summary>
    /// <param name="slider">The slider.</param>
    /// <returns>The height.</returns>
    double SliderTrackHeight(SceneNode slider);

    /// <summary>
    /// Gets the rectangle of the thumb of a slider at its current value.
    /// </summary>
    /// <param name="slider">The slider, already laid out.</param>
    /// <returns>The thumb rectangle relative to the slider's border box.</returns>
    SceneRect GetSliderThumb(SceneNode slider);

    /// <summary>
    /// Gets the height of the header of a table, from the <c>Header</c> part.
    /// </summary>
    /// <param name="table">The table view.</param>
    /// <returns>The height.</returns>
    double TableHeaderHeight(SceneNode table);

    /// <summary>
    /// Gets the thickness of the divider handle of a splitter, from the <c>Handle</c> part.
    /// </summary>
    /// <param name="splitter">The splitter.</param>
    /// <returns>The thickness.</returns>
    double SplitterThickness(SceneNode splitter);

    /// <summary>
    /// Gets the thickness of the scroll bars of a scroll container, list or table, from the <c>Track</c> part.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The thickness.</returns>
    double ScrollbarThickness(SceneNode node);

    /// <summary>
    /// Gets the padding of the <c>Client</c> part of a window, the area inside the frame.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <returns>The insets.</returns>
    SceneInsets ClientInsets(SceneNode window);

    /// <summary>
    /// Gets the text a title bar shows: its <c>Title</c> property, else its text, else the title of the window.
    /// </summary>
    /// <param name="bar">The title bar.</param>
    /// <returns>The title.</returns>
    string TitleBarText(SceneNode bar);

    /// <summary>
    /// Gets the window buttons a title bar shows, in order: the <c>Buttons</c> property, or all three by default.
    /// </summary>
    /// <param name="bar">The title bar.</param>
    /// <returns>The buttons.</returns>
    IReadOnlyList<SceneWindowButton> TitleBarButtons(SceneNode bar);

    /// <summary>
    /// Measures the content of a title bar.
    /// </summary>
    /// <param name="bar">The title bar.</param>
    /// <returns>The natural size of the title and buttons.</returns>
    SceneSize MeasureTitleBar(SceneNode bar);

    /// <summary>
    /// Gets the rectangles of the title and of each window button of a title bar.
    /// </summary>
    /// <param name="bar">The title bar, already laid out.</param>
    /// <returns>The rectangles relative to the bar's border box.</returns>
    TitleBarGeometry GetTitleBar(SceneNode bar);

    /// <summary>
    /// Converts a horizontal position on a slider to its value, snapped to the step and clamped to the range.
    /// </summary>
    /// <param name="slider">The slider.</param>
    /// <param name="x">The position relative to the slider's border box.</param>
    /// <returns>The value.</returns>
    double GetSliderValue(SceneNode slider, double x);
}

/// <inheritdoc />
internal sealed class WidgetGeometry(ITextLayouter text, SceneMetrics metrics) : IWidgetGeometry
{
    /// <inheritdoc />
    public double TabHeaderHeight(SceneNode tabView)
    {
        double? explicitHeight = tabView.Computed.Part("Header").Height.Resolve(null);
        if (explicitHeight is not null)
        {
            return explicitHeight.Value;
        }

        double height = 0;
        foreach (SceneNode tab in tabView.Children.Where(child => child.Kind == SceneWidgetKind.Tab && child.Visible))
        {
            ComputedStyle part = TabPart(tab, tabView);
            height = Math.Max(height, part.TextStyle.LineHeightPixels + part.Padding.Vertical);
        }

        if (height == 0)
        {
            height = tabView.Computed.TextStyle.LineHeightPixels + (2 * metrics.TabHeaderPaddingVertical);
        }

        return height;
    }

    /// <inheritdoc />
    public IReadOnlyList<KeyValuePair<SceneNode, SceneRect>> TabHeaderRects(SceneNode tabView)
    {
        SceneInsets inset = tabView.Computed.ContentInsets;
        double height = TabHeaderHeight(tabView);
        double x = inset.Left;
        List<KeyValuePair<SceneNode, SceneRect>> result = [];
        foreach (SceneNode tab in tabView.Children.Where(child => child.Kind == SceneWidgetKind.Tab && child.Visible))
        {
            ComputedStyle part = TabPart(tab, tabView);
            double width = text.Measurer.MeasureWidth(tab.Text ?? string.Empty, part.TextStyle) + part.Padding.Horizontal;
            result.Add(new KeyValuePair<SceneNode, SceneRect>(tab, new SceneRect(x, inset.Top, width, height)));
            x += width;
        }

        return result;
    }

    /// <inheritdoc />
    public IReadOnlyList<KeyValuePair<SceneNode, SceneRect>> TableHeaderRects(SceneNode table)
    {
        SceneInsets inset = table.Computed.ContentInsets;
        double x = inset.Left - table.ScrollX;
        List<KeyValuePair<SceneNode, SceneRect>> result = [];
        SceneNode[] columns = [.. table.Children.Where(child => child.Kind == SceneWidgetKind.TableColumn && child.Visible)];
        for (int index = 0; index < columns.Length; index++)
        {
            double width = index < table.ColumnWidths.Count ? table.ColumnWidths[index] : 0;
            result.Add(new KeyValuePair<SceneNode, SceneRect>(columns[index], new SceneRect(x, inset.Top, width, TableHeaderHeight(table))));
            x += width;
        }

        return result;
    }

    /// <inheritdoc />
    public SceneRect GetViewport(SceneNode node)
    {
        SceneRect box = new SceneRect(0, 0, node.Frame.Width, node.Frame.Height).Deflate(node.Computed.ContentInsets);
        double header = TableHeaderHeight(node);
        return node.Kind == SceneWidgetKind.TableView ? new SceneRect(box.X, box.Y + header, box.Width, Math.Max(0, box.Height - header)) : box;
    }

    /// <inheritdoc />
    public ScrollbarGeometry GetScrollbars(SceneNode node)
    {
        SceneRect viewport = GetViewport(node);
        SceneSize content = node.ContentSize;
        SceneScrollbarVisibility visibility = node.Properties.Get("ScrollbarVisibility", SceneScrollbarVisibility.Automatic);
        SceneScrollAxis axis = node.Kind == SceneWidgetKind.ScrollView ? node.Properties.Get("Axis", SceneScrollAxis.Vertical) : SceneScrollAxis.Vertical;
        bool vertical = visibility != SceneScrollbarVisibility.Hidden && axis != SceneScrollAxis.Horizontal && (visibility == SceneScrollbarVisibility.Always || content.Height > viewport.Height + 0.5);
        bool horizontal = visibility != SceneScrollbarVisibility.Hidden && axis != SceneScrollAxis.Vertical && (visibility == SceneScrollbarVisibility.Always || content.Width > viewport.Width + 0.5);
        double thickness = ScrollbarThickness(node);
        SceneRect? verticalTrack = null;
        SceneRect? verticalThumb = null;
        SceneRect? horizontalTrack = null;
        SceneRect? horizontalThumb = null;
        if (vertical)
        {
            double length = viewport.Height - (horizontal ? thickness : 0);
            verticalTrack = new SceneRect(viewport.Right - thickness, viewport.Y, thickness, Math.Max(0, length));
            verticalThumb = Thumb(verticalTrack.Value, false, content.Height, viewport.Height, node.ScrollY);
        }

        if (horizontal)
        {
            double length = viewport.Width - (vertical ? thickness : 0);
            horizontalTrack = new SceneRect(viewport.X, viewport.Bottom - thickness, Math.Max(0, length), thickness);
            horizontalThumb = Thumb(horizontalTrack.Value, true, content.Width, viewport.Width, node.ScrollX);
        }

        return new ScrollbarGeometry(verticalTrack, verticalThumb, horizontalTrack, horizontalThumb);
    }

    /// <inheritdoc />
    public MenuPopupGeometry MeasurePopup(SceneNode menu)
    {
        SceneTextStyle style = menu.Computed.TextStyle;
        double rowHeight = style.LineHeightPixels + (2 * metrics.MenuPaddingVertical);
        double width = metrics.MenuPopupMinimumWidth;
        List<KeyValuePair<SceneNode, SceneRect>> rows = [];
        double y = 0;
        SceneNode[] items = [.. menu.Children.Where(child => child.Visible && child.Kind is SceneWidgetKind.MenuItem or SceneWidgetKind.Separator or SceneWidgetKind.Menu)];
        foreach (SceneNode item in items.Where(item => item.Kind != SceneWidgetKind.Separator))
        {
            string shortcut = item.Properties.Get("Shortcut", string.Empty);
            double rowWidth = text.Measurer.MeasureWidth(item.Text ?? string.Empty, style) + (2 * metrics.MenuPaddingHorizontal) + (shortcut.Length > 0 ? text.Measurer.MeasureWidth(shortcut, style) + 24 : 0) + 20;
            width = Math.Max(width, rowWidth);
        }

        foreach (SceneNode item in items)
        {
            double height = item.Kind == SceneWidgetKind.Separator ? metrics.SeparatorHeight : rowHeight;
            rows.Add(new KeyValuePair<SceneNode, SceneRect>(item, new SceneRect(0, y, width, height)));
            y += height;
        }

        return new MenuPopupGeometry(new SceneSize(width, y), rows);
    }

    /// <inheritdoc />
    public SceneSize MenuTitleSize(SceneNode menu)
        => new(text.Measurer.MeasureWidth(menu.Text ?? string.Empty, menu.Computed.TextStyle) + (2 * metrics.MenuPaddingHorizontal), MenuBarHeight(menu));

    /// <inheritdoc />
    public double MenuBarHeight(SceneNode menuBar)
        => menuBar.Computed.TextStyle.LineHeightPixels + (2 * metrics.MenuPaddingVertical);

    /// <inheritdoc />
    public SceneSize IndicatorSize(SceneNode node)
    {
        ComputedStyle part = node.Computed.Part(node.Kind == SceneWidgetKind.Switch ? "Track" : "Box");
        double defaultWidth = node.Kind == SceneWidgetKind.Switch ? metrics.SwitchWidth : metrics.CheckBoxSize;
        double defaultHeight = node.Kind == SceneWidgetKind.Switch ? metrics.SwitchHeight : metrics.CheckBoxSize;
        return new SceneSize(part.Width.Resolve(null) ?? defaultWidth, part.Height.Resolve(null) ?? defaultHeight);
    }

    /// <inheritdoc />
    public SceneRect GetIndicator(SceneNode node)
    {
        SceneRect content = new SceneRect(0, 0, node.Frame.Width, node.Frame.Height).Deflate(node.Computed.ContentInsets);
        SceneSize size = IndicatorSize(node);
        return new SceneRect(content.X, content.Y + ((content.Height - size.Height) / 2), size.Width, size.Height);
    }

    /// <inheritdoc />
    public SceneSize SliderThumbSize(SceneNode slider)
    {
        ComputedStyle part = slider.Computed.Part("Thumb");
        double? width = part.Width.Resolve(null);
        double? height = part.Height.Resolve(null);
        return new SceneSize(width ?? height ?? metrics.SliderThumbSize, height ?? width ?? metrics.SliderThumbSize);
    }

    /// <inheritdoc />
    public double SliderTrackHeight(SceneNode slider)
        => slider.Computed.Part("Track").Height.Resolve(null) ?? metrics.SliderTrackHeight;

    /// <inheritdoc />
    public SceneRect GetSliderTrack(SceneNode slider)
    {
        SceneRect content = new SceneRect(0, 0, slider.Frame.Width, slider.Frame.Height).Deflate(slider.Computed.ContentInsets);
        SceneSize thumb = SliderThumbSize(slider);
        double height = SliderTrackHeight(slider);
        return new SceneRect(content.X + (thumb.Width / 2), content.Y + ((content.Height - height) / 2), Math.Max(0, content.Width - thumb.Width), height);
    }

    /// <inheritdoc />
    public SceneRect GetSliderThumb(SceneNode slider)
    {
        SceneRect track = GetSliderTrack(slider);
        SceneSize size = SliderThumbSize(slider);
        double minimum = slider.Properties.Get("Minimum", 0.0);
        double maximum = slider.Properties.Get("Maximum", 100.0);
        double value = slider.Properties.Get("Value", minimum);
        double fraction = maximum <= minimum ? 0 : Math.Clamp((value - minimum) / (maximum - minimum), 0, 1);
        double centerX = track.X + (track.Width * fraction);
        double centerY = track.Y + (track.Height / 2);
        return new SceneRect(centerX - (size.Width / 2), centerY - (size.Height / 2), size.Width, size.Height);
    }

    /// <inheritdoc />
    public double TableHeaderHeight(SceneNode table)
        => table.Computed.Part("Header").Height.Resolve(null) ?? metrics.TableHeaderHeight;

    /// <inheritdoc />
    public double SplitterThickness(SceneNode splitter)
        => splitter.Computed.Part("Handle").Width.Resolve(null) ?? metrics.SplitterThickness;

    /// <inheritdoc />
    public double ScrollbarThickness(SceneNode node)
        => node.Computed.Part("Track").Width.Resolve(null) ?? metrics.ScrollbarThickness;

    /// <inheritdoc />
    public SceneInsets ClientInsets(SceneNode window)
        => window.Computed.Part("Client").Padding;

    /// <inheritdoc />
    public string TitleBarText(SceneNode bar)
        => bar.Properties.TryGet("Title", out object? title) && title is not null
            ? title.ToString() ?? string.Empty
            : bar.Text ?? bar.Root.Properties.Get("Title", string.Empty);

    /// <inheritdoc />
    public IReadOnlyList<SceneWindowButton> TitleBarButtons(SceneNode bar)
    {
        if (!bar.Properties.TryGet("Buttons", out object? value) || value is not IEnumerable items || value is string)
        {
            return [SceneWindowButton.Minimize, SceneWindowButton.Maximize, SceneWindowButton.Close];
        }

        List<SceneWindowButton> result = [];
        foreach (object? item in items)
        {
            string name = item?.ToString() ?? string.Empty;
            name = name[(name.LastIndexOf('.') + 1)..];
            if (Enum.TryParse(name, true, out SceneWindowButton button) && Enum.IsDefined(button) && !result.Contains(button))
            {
                result.Add(button);
            }
        }

        return result;
    }

    /// <inheritdoc />
    public SceneSize MeasureTitleBar(SceneNode bar)
    {
        ComputedStyle title = bar.Computed.Part("Title");
        ComputedStyle button = bar.Computed.Part("Button");
        IReadOnlyList<SceneWindowButton> buttons = TitleBarButtons(bar);
        double gap = bar.Computed.ColumnGap;
        double buttonWidth = button.Width.Resolve(null) ?? metrics.TitleBarButtonWidth;
        double buttonsWidth = (buttons.Count * buttonWidth) + (Math.Max(0, buttons.Count - 1) * gap);
        double titleWidth = text.Measurer.MeasureWidth(TitleBarText(bar), title.TextStyle);
        double height = Math.Max(title.TextStyle.LineHeightPixels, button.Height.Resolve(null) ?? 0);
        return new SceneSize(titleWidth + (buttons.Count > 0 ? gap + buttonsWidth : 0), height);
    }

    /// <inheritdoc />
    public TitleBarGeometry GetTitleBar(SceneNode bar)
    {
        SceneRect content = new SceneRect(0, 0, bar.Frame.Width, bar.Frame.Height).Deflate(bar.Computed.ContentInsets);
        ComputedStyle button = bar.Computed.Part("Button");
        IReadOnlyList<SceneWindowButton> buttons = TitleBarButtons(bar);
        double gap = bar.Computed.ColumnGap;
        double width = button.Width.Resolve(content.Width) ?? metrics.TitleBarButtonWidth;
        double height = Math.Min(content.Height, button.Height.Resolve(content.Height) ?? content.Height);
        double total = (buttons.Count * width) + (Math.Max(0, buttons.Count - 1) * gap);
        double x = content.Right - total;
        List<KeyValuePair<SceneWindowButton, SceneRect>> rects = [];
        foreach (SceneWindowButton kind in buttons)
        {
            rects.Add(new KeyValuePair<SceneWindowButton, SceneRect>(kind, new SceneRect(x, content.Y + ((content.Height - height) / 2), width, height)));
            x += width + gap;
        }

        double titleRight = buttons.Count > 0 ? content.Right - total - gap : content.Right;
        return new TitleBarGeometry(new SceneRect(content.X, content.Y, Math.Max(0, titleRight - content.X), content.Height), rects);
    }

    /// <inheritdoc />
    public double GetSliderValue(SceneNode slider, double x)
    {
        SceneRect track = GetSliderTrack(slider);
        double minimum = slider.Properties.Get("Minimum", 0.0);
        double maximum = slider.Properties.Get("Maximum", 100.0);
        double step = slider.Properties.Get("Step", 0.0);
        double fraction = track.Width <= 0 ? 0 : Math.Clamp((x - track.X) / track.Width, 0, 1);
        double value = minimum + (fraction * (maximum - minimum));
        if (step > 0)
        {
            value = minimum + (Math.Round((value - minimum) / step) * step);
        }

        return Math.Clamp(value, Math.Min(minimum, maximum), Math.Max(minimum, maximum));
    }

    private SceneRect Thumb(SceneRect track, bool horizontal, double content, double viewport, double scroll)
    {
        double trackLength = horizontal ? track.Width : track.Height;
        double thumbLength = Math.Min(trackLength, Math.Max(metrics.ScrollbarMinimumThumb, trackLength * viewport / Math.Max(content, 1)));
        double range = Math.Max(content - viewport, 0);
        double position = range <= 0 ? 0 : Math.Clamp(scroll / range, 0, 1) * (trackLength - thumbLength);
        return horizontal ? new SceneRect(track.X + position, track.Y, thumbLength, track.Height) : new SceneRect(track.X, track.Y + position, track.Width, thumbLength);
    }

    private ComputedStyle TabPart(SceneNode tab, SceneNode tabView)
        => tab.Computed.Parts.TryGetValue("Tab", out ComputedStyle? part)
            ? part
            : tabView.Computed.Parts.TryGetValue("Tab", out ComputedStyle? viewPart)
                ? viewPart
                : tabView.Computed.Part("Tab") with { Padding = new SceneInsets(metrics.TabHeaderPaddingVertical, metrics.TabHeaderPaddingHorizontal, metrics.TabHeaderPaddingVertical, metrics.TabHeaderPaddingHorizontal) };
}
