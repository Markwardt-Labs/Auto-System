namespace Markwardt.ControlScript.Tests;

public sealed class ContainerLayoutTests
{
    private readonly GuiHarness harness = new();

    private readonly SceneBuilder b = new();

    [Fact]
    public void StackOverlaysChildrenAndAlignsThem()
    {
        SceneNode small = b.Box(40, 20);
        SceneNode large = b.Box(100, 60);
        SceneNode stack = b.Node(SceneWidgetKind.Stack).With("Align", "Center").With("Justify", "Center").With("Width", 200).With("Height", 100).Add(small, large);
        harness.Layout(b.Window(b.Row(stack).With("Align", "Start")), 400, 300);

        small.AssertFrame(80, 40, 40, 20);
        large.AssertFrame(50, 20, 100, 60);
    }

    [Fact]
    public void StackSizesToTheLargestChild()
    {
        SceneNode stack = b.Node(SceneWidgetKind.Stack).Add(b.Box(40, 20), b.Box(100, 60));
        harness.Layout(b.Window(b.Row(stack).With("Align", "Start")), 400, 300);

        stack.AssertFrame(0, 0, 100, 60);
    }

    [Fact]
    public void GridFlowsChildrenIntoEqualColumns()
    {
        SceneNode[] cells = [.. Enumerable.Range(0, 5).Select(_ => b.Row().With("Height", 20))];
        SceneNode grid = b.Node(SceneWidgetKind.Grid).With("Columns", 3).Add(cells);
        harness.Layout(b.Window(grid), 300, 300);

        cells[0].AssertFrame(0, 0, 100, 20);
        cells[1].AssertFrame(100, 0, 100, 20);
        cells[2].AssertFrame(200, 0, 100, 20);
        cells[3].AssertFrame(0, 20, 100, 20);
        cells[4].AssertFrame(100, 20, 100, 20);
        grid.AssertFrame(0, 0, 300, 40);
    }

    [Fact]
    public void GridGapsSeparateRowsAndColumns()
    {
        SceneNode[] cells = [.. Enumerable.Range(0, 4).Select(_ => b.Row().With("Height", 20))];
        SceneNode grid = b.Node(SceneWidgetKind.Grid).With("Columns", 2).With("ColumnGap", 10).With("RowGap", 5).Add(cells);
        harness.Layout(b.Window(grid), 210, 300);

        cells[1].AssertFrame(110, 0, 100, 20);
        cells[2].AssertFrame(0, 25, 100, 20);
        grid.AssertFrame(0, 0, 210, 45);
    }

    [Fact]
    public void GridSpansCoverSeveralTracks()
    {
        SceneNode wide = b.Row().With("Height", 20).With("ColumnSpan", 2);
        SceneNode tall = b.Row().With("Height", 50).With("RowSpan", 2);
        SceneNode next = b.Row().With("Height", 20);
        SceneNode grid = b.Node(SceneWidgetKind.Grid).With("Columns", 3).Add(wide, tall, next);
        harness.Layout(b.Window(grid), 300, 300);

        wide.AssertFrame(0, 0, 200, 20);
        tall.AssertFrame(200, 0, 100, 50);
        next.AssertFrame(0, 20, 100, 20);
    }

    [Fact]
    public void GridAcceptsAListOfColumnLengths()
    {
        SceneNode a = b.Row().With("Height", 10);
        SceneNode c = b.Row().With("Height", 10);
        SceneNode d = b.Row().With("Height", 10);
        SceneNode grid = b.Node(SceneWidgetKind.Grid).With("Columns", new object[] { 100.0, "Automatic" }).Add(a, c, d);
        harness.Layout(b.Window(grid), 300, 300);

        a.AssertFrame(0, 0, 100, 10);
        c.AssertFrame(100, 0, 200, 10);
        d.AssertFrame(0, 10, 100, 10);
    }

    [Fact]
    public void ScrollViewLaysContentOutBeyondItsViewportAndClampsScroll()
    {
        SceneNode[] boxes = [.. Enumerable.Range(0, 5).Select(_ => b.Row().With("Height", 50).With("Shrink", 0))];
        SceneNode scroll = b.Node(SceneWidgetKind.ScrollView).With("Height", 100).Add(boxes);
        harness.Layout(b.Window(scroll), 200, 300);

        scroll.AssertFrame(0, 0, 200, 100);
        Assert.Equal(new SceneSize(200, 250), scroll.ContentSize);
        boxes[4].AssertFrame(0, 200, 200, 50);

        scroll.ScrollY = 60;
        harness.Layout(scroll.Root, 200, 300);
        boxes[0].AssertFrame(0, -60, 200, 50);
        boxes[2].AssertFrame(0, 40, 200, 50);

        scroll.ScrollY = 1000;
        harness.Layout(scroll.Root, 200, 300);
        Assert.Equal(150, scroll.ScrollY);
    }

    [Fact]
    public void HorizontalScrollViewFlowsChildrenInARow()
    {
        SceneNode a = b.Box(150, 20).With("Shrink", 0);
        SceneNode c = b.Box(150, 20).With("Shrink", 0);
        SceneNode scroll = b.Node(SceneWidgetKind.ScrollView).With("Axis", "Horizontal").With("Height", 50).Add(a, c);
        scroll.ScrollX = 40;
        harness.Layout(b.Window(scroll), 200, 300);

        Assert.Equal(300, scroll.ContentSize.Width);
        a.AssertFrame(-40, 0, 150, 20);
        c.AssertFrame(110, 0, 150, 20);
    }

    [Fact]
    public void SplitterDividesByRatioAroundTheDivider()
    {
        SceneNode left = b.Row();
        SceneNode right = b.Row();
        SceneNode splitter = b.Node(SceneWidgetKind.Splitter).With("Ratio", 0.25).With("Height", 80).Add(left, right);
        harness.Layout(b.Window(splitter), 406, 300);

        left.AssertFrame(0, 0, 100, 80);
        right.AssertFrame(106, 0, 300, 80);
    }

    [Fact]
    public void VerticalSplitterStacksThePanes()
    {
        SceneNode top = b.Row();
        SceneNode bottom = b.Row();
        SceneNode splitter = b.Node(SceneWidgetKind.Splitter).With("Orientation", "Vertical").With("Height", 106).Add(top, bottom);
        harness.Layout(b.Window(splitter), 200, 300);

        top.AssertFrame(0, 0, 200, 50);
        bottom.AssertFrame(0, 56, 200, 50);
    }

    [Fact]
    public void TabViewShowsOnlyTheSelectedTabBelowTheHeader()
    {
        SceneNode first = b.Node(SceneWidgetKind.Tab, "One").Add(b.Row().With("Height", 30));
        SceneNode second = b.Node(SceneWidgetKind.Tab, "Two").Add(b.Row().With("Height", 40));
        SceneNode tabs = b.Node(SceneWidgetKind.TabView).With("SelectedIndex", 1).With("Height", 200).Add(first, second);
        harness.Layout(b.Window(tabs), 300, 300);

        second.AssertFrame(0, 41, 300, 159);
        Assert.True(second.IsLaidOut);
        Assert.False(first.IsLaidOut);
        IReadOnlyList<KeyValuePair<SceneNode, SceneRect>> headers = harness.Geometry.TabHeaderRects(tabs);
        Assert.Equal(new SceneRect(0, 0, 58, 41), headers[0].Value);
        Assert.Equal(new SceneRect(58, 0, 58, 41), headers[1].Value);
    }

    [Fact]
    public void ListViewPlacesRealizedRowsByIndexAndScroll()
    {
        SceneNode row5 = b.Node(SceneWidgetKind.ListItem).With("Index", 5);
        SceneNode row6 = b.Node(SceneWidgetKind.ListItem).With("Index", 6);
        SceneNode list = b.Node(SceneWidgetKind.ListView).With("ItemHeight", 20).With("ItemCount", 100).With("Height", 100).Add(row5, row6);
        list.ScrollY = 90;
        harness.Layout(b.Window(list), 200, 300);

        Assert.Equal(new SceneSize(198, 2000), list.ContentSize);
        row5.AssertFrame(1, 11, 198, 20);
        row6.AssertFrame(1, 31, 198, 20);
        Assert.Equal((3, 8), list.GetVisibleRange(100, 20, 1));
    }

    [Fact]
    public void TableSizesColumnsAndPlacesCells()
    {
        SceneNode fixedColumn = b.Node(SceneWidgetKind.TableColumn, "A").With("Width", 80);
        SceneNode autoColumn = b.Node(SceneWidgetKind.TableColumn, "B");
        SceneNode percentColumn = b.Node(SceneWidgetKind.TableColumn, "C").With("Width", "25%");
        SceneNode cellA = b.Node(SceneWidgetKind.TableCell, "x");
        SceneNode cellB = b.Node(SceneWidgetKind.TableCell, "y");
        SceneNode cellC = b.Node(SceneWidgetKind.TableCell, "z");
        SceneNode row = b.Node(SceneWidgetKind.TableRow).With("Index", 1).Add(cellA, cellB, cellC);
        SceneNode table = b.Node(SceneWidgetKind.TableView).With("ItemCount", 10).With("Height", 200).With("BorderWidth", 0).Add(fixedColumn, autoColumn, percentColumn, row);
        harness.Layout(b.Window(table), 400, 300);

        Assert.Equal([80, 220, 100], table.ColumnWidths.ToArray());
        row.AssertFrame(0, 30 + 28, 400, 28);
        cellA.AssertFrame(0, 0, 80, 28);
        cellB.AssertFrame(80, 0, 220, 28);
        cellC.AssertFrame(300, 0, 100, 28);
        Assert.False(fixedColumn.IsLaidOut);
        Assert.Equal(new SceneRect(80, 0, 220, 30), harness.Geometry.TableHeaderRects(table)[1].Value);
    }

    [Fact]
    public void WindowDocksTheMenuBarAboveTheContent()
    {
        SceneNode file = b.Node(SceneWidgetKind.Menu, "File");
        SceneNode bar = b.Node(SceneWidgetKind.MenuBar).Add(file);
        SceneNode content = b.Row().With("Height", 20);
        harness.Layout(b.Window(content, bar), 400, 300);

        bar.AssertFrame(0, 0, 400, 37);
        file.AssertFrame(0, 0, 64, 37);
        content.AssertFrame(0, 37, 400, 20);
    }

    [Fact]
    public void OpenMenuPopupIsLaidOutBelowItsTitle()
    {
        SceneNode open = b.Node(SceneWidgetKind.MenuItem, "Open");
        SceneNode separator = b.Node(SceneWidgetKind.Separator);
        SceneNode quit = b.Node(SceneWidgetKind.MenuItem, "Quit");
        SceneNode file = b.Node(SceneWidgetKind.Menu, "File").With("Open", true).Add(open, separator, quit);
        SceneNode bar = b.Node(SceneWidgetKind.MenuBar).Add(file);
        harness.Layout(b.Window(bar), 400, 300);

        open.AssertFrame(0, 37, 160, 37);
        separator.AssertFrame(0, 74, 160, 9);
        quit.AssertFrame(0, 83, 160, 37);
        Assert.Equal(new SceneRect(0, 37, 160, 37), open.Bounds);
    }

    [Fact]
    public void ClosedMenuItemsAreNotLaidOut()
    {
        SceneNode open = b.Node(SceneWidgetKind.MenuItem, "Open");
        SceneNode file = b.Node(SceneWidgetKind.Menu, "File").Add(open);
        harness.Layout(b.Window(b.Node(SceneWidgetKind.MenuBar).Add(file)), 400, 300);

        Assert.False(open.IsLaidOut);
    }

    [Fact]
    public void ContextMenuOpensAtTheRequestedWindowPosition()
    {
        SceneNode item = b.Node(SceneWidgetKind.MenuItem, "Copy");
        SceneNode menu = b.Node(SceneWidgetKind.ContextMenu).With("Open", true).With("OpenX", 120).With("OpenY", 80).Add(item);
        SceneNode target = b.Row().With("Height", 100).Add(menu);
        harness.Layout(b.Window(b.Column(b.Box(10, 40), target)), 400, 300);

        Assert.Equal(new SceneRect(120, 80, 160, 37), item.Bounds);
    }
}
