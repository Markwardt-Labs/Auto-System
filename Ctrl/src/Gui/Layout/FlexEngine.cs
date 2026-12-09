namespace Markwardt.ControlScript;

/// <summary>
/// The flexbox algorithm shared by rows, columns, windows and scroll views.
/// </summary>
internal interface IFlexEngine
{
    /// <summary>
    /// Measures the content of a flex container.
    /// </summary>
    /// <param name="node">The container.</param>
    /// <param name="direction">The main axis.</param>
    /// <param name="contentWidth">The definite content width, or null.</param>
    /// <param name="contentHeight">The definite content height, or null.</param>
    /// <param name="unboundedMain">True to give items unlimited main space (no shrinking, no wrapping), as in a scroll view.</param>
    /// <param name="context">The layout services.</param>
    /// <returns>The content size.</returns>
    SceneSize Measure(SceneNode node, SceneFlexDirection direction, double? contentWidth, double? contentHeight, bool unboundedMain, ILayoutContext context);

    /// <summary>
    /// Arranges the children of a flex container.
    /// </summary>
    /// <param name="node">The container.</param>
    /// <param name="direction">The main axis.</param>
    /// <param name="contentBox">The content box relative to the container's border box.</param>
    /// <param name="unboundedMain">True to give items unlimited main space.</param>
    /// <param name="context">The layout services.</param>
    /// <returns>The size of the extent the children occupy, which can exceed the content box.</returns>
    SceneSize Arrange(SceneNode node, SceneFlexDirection direction, SceneRect contentBox, bool unboundedMain, ILayoutContext context);
}

/// <inheritdoc />
internal sealed class FlexEngine : IFlexEngine
{
    /// <inheritdoc />
    public SceneSize Measure(SceneNode node, SceneFlexDirection direction, double? contentWidth, double? contentHeight, bool unboundedMain, ILayoutContext context)
    {
        bool row = direction == SceneFlexDirection.Row;
        FlexSolution solution = Solve(node, direction, contentWidth, contentHeight, unboundedMain, context);
        double main = row ? contentWidth ?? solution.MainSize : contentHeight ?? solution.MainSize;
        if (unboundedMain)
        {
            main = solution.MainSize;
        }

        double cross = solution.CrossSize;
        return row ? new SceneSize(main, cross) : new SceneSize(cross, main);
    }

    /// <inheritdoc />
    public SceneSize Arrange(SceneNode node, SceneFlexDirection direction, SceneRect contentBox, bool unboundedMain, ILayoutContext context)
    {
        bool row = direction == SceneFlexDirection.Row;
        FlexSolution solution = Solve(node, direction, contentBox.Width, contentBox.Height, unboundedMain, context);
        double extentMain = 0;
        double extentCross = 0;
        foreach (FlexLine line in solution.Lines)
        {
            foreach (FlexItem item in line.Items)
            {
                double x = row ? item.MainPosition : item.CrossPosition;
                double y = row ? item.CrossPosition : item.MainPosition;
                double width = row ? item.Main : item.Cross;
                double height = row ? item.Cross : item.Main;
                context.Arrange(item.Node, new SceneRect(contentBox.X + x, contentBox.Y + y, width, height));
                extentMain = Math.Max(extentMain, item.MainPosition + item.Main + item.MarginMainEnd);
                extentCross = Math.Max(extentCross, item.CrossPosition + item.Cross + item.MarginCrossEnd);
            }
        }

        return row ? new SceneSize(extentMain, extentCross) : new SceneSize(extentCross, extentMain);
    }

    private FlexSolution Solve(SceneNode node, SceneFlexDirection direction, double? contentWidth, double? contentHeight, bool unboundedMain, ILayoutContext context)
    {
        bool row = direction == SceneFlexDirection.Row;
        ComputedStyle style = node.Computed;
        double? mainAvailable = unboundedMain ? null : row ? contentWidth : contentHeight;
        double? crossAvailable = row ? contentHeight : contentWidth;
        double mainGap = row ? style.ColumnGap : style.RowGap;
        double crossGap = row ? style.RowGap : style.ColumnGap;
        bool wrap = style.Wrap && mainAvailable is not null;

        List<FlexItem> items = [.. context.InFlowChildren(node).Select(child => BuildItem(child, style, row, contentWidth, contentHeight, mainAvailable, crossAvailable, wrap, context))];
        List<FlexLine> lines = BreakLines(items, mainAvailable, mainGap, wrap);
        double longest = 0;
        foreach (FlexLine line in lines)
        {
            ResolveFlexible(line, mainAvailable, mainGap);
            foreach (FlexItem item in line.Items)
            {
                item.Cross = MeasureCross(item, row, contentWidth, contentHeight, context);
            }

            double used = line.Items.Sum(item => item.Main + item.MainMargins) + (mainGap * Math.Max(0, line.Items.Count - 1));
            longest = Math.Max(longest, used);
        }

        double naturalCross = 0;
        foreach (FlexLine line in lines)
        {
            double natural = line.Items.Select(item => item.Cross + item.CrossMargins).DefaultIfEmpty(0).Max();
            naturalCross += natural;
            line.CrossSize = lines.Count == 1 && crossAvailable is not null ? crossAvailable.Value : natural;
        }

        naturalCross += crossGap * Math.Max(0, lines.Count - 1);

        double crossOffset = 0;
        foreach (FlexLine line in lines)
        {
            line.CrossPosition = crossOffset;
            crossOffset += line.CrossSize + crossGap;
            FinalizeCross(line, row, context, contentWidth, contentHeight);
            PositionMain(line, style.Justify, mainAvailable, mainGap);
        }

        double mainSize = mainAvailable ?? longest;
        return new FlexSolution(lines, mainSize, naturalCross);
    }

    private FlexItem BuildItem(SceneNode child, ComputedStyle parent, bool row, double? contentWidth, double? contentHeight, double? mainAvailable, double? crossAvailable, bool wrap, ILayoutContext context)
    {
        ComputedStyle style = child.Computed;
        SceneInsets margin = style.Margin;
        SceneAlignment align = style.AlignSelf ?? parent.Align;
        double? specifiedMain = (row ? style.Width : style.Height).Resolve(row ? contentWidth : contentHeight);
        double? specifiedCross = (row ? style.Height : style.Width).Resolve(row ? contentHeight : contentWidth);
        double crossMargins = row ? margin.Vertical : margin.Horizontal;
        bool hasAspect = style.AspectRatio > 0;
        bool stretches = align == SceneAlignment.Stretch && specifiedCross is null && !hasAspect;
        double? fixedCross = specifiedCross;
        if (fixedCross is null && stretches && crossAvailable is not null && !wrap)
        {
            fixedCross = Math.Max(0, crossAvailable.Value - crossMargins);
        }
        else if (fixedCross is null && !row && crossAvailable is not null && !hasAspect && CanReflow(child))
        {
            SceneSize natural = context.Measure(child, contentWidth, contentHeight);
            if (natural.Width > crossAvailable.Value - crossMargins)
            {
                fixedCross = Math.Max(0, crossAvailable.Value - crossMargins);
            }
        }

        double basis;
        double? basisLength = style.Basis.Resolve(mainAvailable);
        if (basisLength is not null)
        {
            basis = basisLength.Value;
        }
        else if (specifiedMain is not null)
        {
            basis = specifiedMain.Value;
        }
        else
        {
            SceneSize measured = context.Measure(child, contentWidth, contentHeight, row ? null : fixedCross, row ? fixedCross : null);
            basis = row ? measured.Width : measured.Height;
        }

        double? explicitMinimum = (row ? style.MinimumWidth : style.MinimumHeight).Resolve(mainAvailable);
        double? maximum = (row ? style.MaximumWidth : style.MaximumHeight).Resolve(mainAvailable);
        double minimum = explicitMinimum ?? (mainAvailable is null ? 0 : AutomaticMinimum(child, row, basis, specifiedMain, fixedCross, contentWidth, contentHeight, context));
        return new FlexItem
        {
            Node = child,
            MarginMainStart = row ? margin.Left : margin.Top,
            MarginMainEnd = row ? margin.Right : margin.Bottom,
            MarginCrossStart = row ? margin.Top : margin.Left,
            MarginCrossEnd = row ? margin.Bottom : margin.Right,
            Basis = basis,
            MinimumMain = minimum,
            MaximumMain = maximum ?? double.PositiveInfinity,
            Grow = style.Grow,
            Shrink = style.Shrink,
            Align = align,
            FixedCross = fixedCross,
            Stretches = stretches,
        };
    }

    private bool CanReflow(SceneNode node)
        => node.Kind switch
        {
            SceneWidgetKind.Text => node.Properties.Get("WrapText", true),
            SceneWidgetKind.Button => node.Children.Count > 0,
            SceneWidgetKind.Input or SceneWidgetKind.TextArea or SceneWidgetKind.CheckBox or SceneWidgetKind.Switch or SceneWidgetKind.Slider or SceneWidgetKind.Dropdown or SceneWidgetKind.DatePicker or SceneWidgetKind.Progress or SceneWidgetKind.Canvas or SceneWidgetKind.Divider or SceneWidgetKind.Spacer => false,
            _ => true,
        };

    private double AutomaticMinimum(SceneNode child, bool row, double basis, double? specifiedMain, double? fixedCross, double? contentWidth, double? contentHeight, ILayoutContext context)
    {
        if (child.Computed.Overflow == SceneOverflowMode.Hidden || child.Kind is SceneWidgetKind.ScrollView or SceneWidgetKind.ListView or SceneWidgetKind.TableView or SceneWidgetKind.TextArea or SceneWidgetKind.Canvas or SceneWidgetKind.Image or SceneWidgetKind.Spacer or SceneWidgetKind.Divider)
        {
            return 0;
        }

        bool container = child.Kind is SceneWidgetKind.Row or SceneWidgetKind.Column or SceneWidgetKind.Stack or SceneWidgetKind.Grid or SceneWidgetKind.Splitter or SceneWidgetKind.TabView or SceneWidgetKind.Window or SceneWidgetKind.Tab or SceneWidgetKind.ListItem or SceneWidgetKind.TableCell || (child.Kind == SceneWidgetKind.Button && child.Children.Count > 0);
        if (container)
        {
            return 0;
        }

        double content = basis;
        if (specifiedMain is not null)
        {
            SceneSize natural = context.Measure(child, contentWidth, contentHeight, row ? null : fixedCross, row ? fixedCross : null);
            content = row ? natural.Width : natural.Height;
        }

        if (row && child.Kind == SceneWidgetKind.Text && child.Properties.Get("WrapText", true))
        {
            double minContent = context.Text.MeasureMinimumWidth(child.Text ?? string.Empty, child.Computed.TextStyle) + child.Computed.ContentInsets.Horizontal;
            content = Math.Min(content, minContent);
        }

        return specifiedMain is null ? content : Math.Min(specifiedMain.Value, content);
    }

    private List<FlexLine> BreakLines(List<FlexItem> items, double? mainAvailable, double mainGap, bool wrap)
    {
        List<FlexLine> lines = [];
        FlexLine current = new();
        double used = 0;
        foreach (FlexItem item in items)
        {
            double outer = item.Hypothetical + item.MainMargins;
            if (wrap && current.Items.Count > 0 && used + mainGap + outer > mainAvailable!.Value)
            {
                lines.Add(current);
                current = new FlexLine();
                used = 0;
            }

            used += (current.Items.Count > 0 ? mainGap : 0) + outer;
            current.Items.Add(item);
        }

        if (current.Items.Count > 0 || lines.Count == 0)
        {
            lines.Add(current);
        }

        return lines;
    }

    private void ResolveFlexible(FlexLine line, double? mainAvailable, double mainGap)
    {
        List<FlexItem> items = line.Items;
        if (mainAvailable is null || items.Count == 0)
        {
            foreach (FlexItem item in items)
            {
                item.Main = item.Hypothetical;
            }

            return;
        }

        double gaps = mainGap * (items.Count - 1);
        double hypotheticalSum = items.Sum(item => item.Hypothetical + item.MainMargins) + gaps;
        bool growing = hypotheticalSum < mainAvailable.Value;
        HashSet<FlexItem> frozen = [];
        foreach (FlexItem item in items)
        {
            double factor = growing ? item.Grow : item.Shrink;
            if (factor == 0 || (growing && item.Basis > item.Hypothetical) || (!growing && item.Basis < item.Hypothetical))
            {
                item.Main = item.Hypothetical;
                frozen.Add(item);
            }
        }

        double initialFree = mainAvailable.Value - gaps - items.Sum(item => (frozen.Contains(item) ? item.Main : item.Basis) + item.MainMargins);
        while (frozen.Count < items.Count)
        {
            List<FlexItem> unfrozen = [.. items.Where(item => !frozen.Contains(item))];
            double remaining = mainAvailable.Value - gaps - items.Sum(item => (frozen.Contains(item) ? item.Main : item.Basis) + item.MainMargins);
            double factorSum = unfrozen.Sum(item => growing ? item.Grow : item.Shrink);
            if (growing && factorSum < 1 && Math.Abs(initialFree * factorSum) < Math.Abs(remaining))
            {
                remaining = initialFree * factorSum;
            }

            double scaledSum = unfrozen.Sum(item => item.Shrink * item.Basis);
            foreach (FlexItem item in unfrozen)
            {
                if (growing)
                {
                    item.Main = item.Basis + (factorSum > 0 ? remaining * item.Grow / factorSum : 0);
                }
                else
                {
                    item.Main = item.Basis + (scaledSum > 0 ? remaining * item.Shrink * item.Basis / scaledSum : 0);
                }
            }

            double violation = 0;
            Dictionary<FlexItem, double> clamped = [];
            foreach (FlexItem item in unfrozen)
            {
                double value = Math.Max(0, Math.Clamp(item.Main, item.MinimumMain, Math.Max(item.MinimumMain, item.MaximumMain)));
                clamped[item] = value;
                violation += value - item.Main;
            }

            foreach (FlexItem item in unfrozen)
            {
                bool freeze = violation == 0 || (violation > 0 && clamped[item] > item.Main) || (violation < 0 && clamped[item] < item.Main);
                item.Main = clamped[item];
                if (freeze)
                {
                    frozen.Add(item);
                }
            }
        }
    }

    private double MeasureCross(FlexItem item, bool row, double? contentWidth, double? contentHeight, ILayoutContext context)
    {
        if (item.FixedCross is not null)
        {
            double? fixedWidth = row ? item.Main : item.FixedCross;
            double? fixedHeight = row ? item.FixedCross : item.Main;
            SceneSize fixedSize = context.Measure(item.Node, contentWidth, contentHeight, fixedWidth, fixedHeight);
            return row ? fixedSize.Height : fixedSize.Width;
        }

        SceneSize size = context.Measure(item.Node, contentWidth, contentHeight, row ? item.Main : null, row ? null : item.Main);
        return row ? size.Height : size.Width;
    }

    private void FinalizeCross(FlexLine line, bool row, ILayoutContext context, double? contentWidth, double? contentHeight)
    {
        foreach (FlexItem item in line.Items)
        {
            if (item.Stretches && item.FixedCross is null)
            {
                double target = Math.Max(0, line.CrossSize - item.CrossMargins);
                item.Cross = context.Clamp(item.Node, !row, target, row ? contentHeight : contentWidth);
            }

            double outer = item.Cross + item.CrossMargins;
            double offset = item.Align switch
            {
                SceneAlignment.Center => (line.CrossSize - outer) / 2,
                SceneAlignment.End => line.CrossSize - outer,
                _ => 0,
            };

            item.CrossPosition = line.CrossPosition + offset + item.MarginCrossStart;
        }
    }

    private void PositionMain(FlexLine line, SceneJustification justify, double? mainAvailable, double mainGap)
    {
        List<FlexItem> items = line.Items;
        double used = items.Sum(item => item.Main + item.MainMargins) + (mainGap * Math.Max(0, items.Count - 1));
        double free = mainAvailable is null ? 0 : mainAvailable.Value - used;
        double lead = 0;
        double between = 0;
        int count = items.Count;
        switch (justify)
        {
            case SceneJustification.Center:
                lead = free / 2;
                break;
            case SceneJustification.End:
                lead = free;
                break;
            case SceneJustification.SpaceBetween when free > 0 && count > 1:
                between = free / (count - 1);
                break;
            case SceneJustification.SpaceAround when count > 0:
                if (free > 0)
                {
                    between = free / count;
                    lead = between / 2;
                }
                else
                {
                    lead = free / 2;
                }

                break;
            case SceneJustification.SpaceEvenly when count > 0:
                if (free > 0)
                {
                    between = free / (count + 1);
                    lead = between;
                }
                else
                {
                    lead = free / 2;
                }

                break;
        }

        double position = lead;
        foreach (FlexItem item in items)
        {
            item.MainPosition = position + item.MarginMainStart;
            position += item.Main + item.MainMargins + mainGap + between;
        }
    }
}
