namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class VirtualizationTests
{
    private int Realized(UiHarness harness, string name)
        => harness.Node(name).Children.Count(child => child.Kind is SceneWidgetKind.ListItem or SceneWidgetKind.TableRow);

    [Fact]
    public async Task OnlyTheVisibleRowsOfALongListExistAsNodes()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state numbers = Range(0, 5000)

            window MainWindow
              Column
                ListView
                  Name: Rows
                  Items: numbers
                  ItemHeight: 20
                  Height: 200
                  item(number, index)
                    Text "{number}"
            """);

        await harness.Outline();
        await harness.Settle();
        Assert.InRange(Realized(harness, "Rows"), 5, 60);
        Assert.Equal(5000, harness.Node("Rows").ItemCount);
    }

    [Fact]
    public async Task ScrollingRealizesTheRowsThatComeIntoView()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state numbers = Range(0, 5000)

            window MainWindow
              Column
                ListView
                  Name: Rows
                  Items: numbers
                  ItemHeight: 20
                  Height: 200
                  item(number, index)
                    Text "{number}"
            """);

        await harness.Outline();
        SceneNode rows = harness.Node("Rows");
        rows.ScrollY = 20 * 2500;
        rows.Invalidate();
        await harness.Outline();
        await harness.Settle();
        await harness.Outline();
        List<int> indexes = [.. rows.Children.Where(child => child.Kind == SceneWidgetKind.ListItem).Select(child => child.GetRowIndex(-1))];
        Assert.Contains(2500, indexes);
        Assert.DoesNotContain(0, indexes);
        Assert.InRange(indexes.Count, 5, 60);
    }

    [Fact]
    public async Task ScrolledRowsKeepTheirBoundContent()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state numbers = Range(0, 1000)

            window MainWindow
              Column
                ListView
                  Name: Rows
                  Items: numbers
                  ItemHeight: 20
                  Height: 200
                  item(number, index)
                    Text "row {number} at {index}"
            """);

        await harness.Outline();
        SceneNode rows = harness.Node("Rows");
        rows.ScrollY = 20 * 500;
        rows.Invalidate();
        await harness.Outline();
        await harness.Settle();
        await harness.Outline();
        Assert.Contains(rows.Descendants(), node => node.Text == "row 500 at 500");
    }

    [Fact]
    public async Task ShrinkingTheItemsRemovesRowsAndUpdatesTheCount()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state numbers = Range(0, 100)

            window MainWindow
              Column
                ListView
                  Name: Rows
                  Items: numbers
                  ItemHeight: 20
                  Height: 200
                  item(number, index)
                    Text "{number}"
                Button "Few" => numbers = [1, 2, 3]
            """);

        await harness.Click("FewButton");
        await harness.Outline();
        Assert.Equal(3, harness.Node("Rows").ItemCount);
        Assert.Equal(3, Realized(harness, "Rows"));
    }

    [Fact]
    public async Task SortedTableShowsRowsInDisplayOrder()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state rows = [Map(name: "b", size: 2), Map(name: "c", size: 3), Map(name: "a", size: 1)]

            window MainWindow
              Column
                TableView
                  Name: Table
                  Items: rows

                  TableColumn "Name"
                    Value: row => row.name
                    Name: NameColumn
            """);

        await harness.Outline();
        SceneNode table = harness.Node("Table");
        SceneRect bounds = table.Bounds;
        await harness.Inject(0, window => window.InjectClick(bounds.X + 20, bounds.Y + 8));
        await harness.Settle();
        await harness.Outline();
        List<string?> displayed = [.. table.Children.Where(child => child.Kind == SceneWidgetKind.TableRow).OrderBy(child => child.Bounds.Y).Select(child => child.Children[0].Text)];
        Assert.Equal(["a", "b", "c"], displayed);
    }

    [Fact]
    public async Task SortedTableSelectionIsReportedInItemsOrder()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state rows = [Map(name: "b"), Map(name: "c"), Map(name: "a")]
            state picked = null

            window MainWindow
              Column
                TableView
                  Name: Table
                  Items: rows
                  SelectedIndex <=> picked

                  TableColumn "Name"
                    Value: row => row.name
            """);

        await harness.Outline();
        SceneNode table = harness.Node("Table");
        SceneRect bounds = table.Bounds;
        await harness.Inject(0, window => window.InjectClick(bounds.X + 20, bounds.Y + 8));
        await harness.Settle();
        await harness.Outline();
        SceneNode first = table.Children.Where(child => child.Kind == SceneWidgetKind.TableRow).OrderBy(child => child.Bounds.Y).First();
        Assert.Equal("a", first.Children[0].Text);
        await harness.Inject(0, window => window.InjectClick(first.Bounds.X + 10, first.Bounds.Y + (first.Bounds.Height / 2)));
        await harness.Settle();
        Assert.Equal(2, ((IntegerValue)harness.State("picked")).Value);
    }

    [Fact]
    public async Task SecondHeaderClickSortsDescending()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state rows = [Map(name: "b"), Map(name: "c"), Map(name: "a")]
            state log = []

            window MainWindow
              Column
                TableView
                  Name: Table
                  Items: rows
                  on SortChange(columnIndex, direction) => log.Add("{direction}")

                  TableColumn "Name"
                    Value: row => row.name
            """);

        await harness.Outline();
        SceneRect bounds = harness.Node("Table").Bounds;
        await harness.Inject(0, window => window.InjectClick(bounds.X + 20, bounds.Y + 8));
        await harness.Settle();
        await harness.Inject(0, window => window.InjectClick(bounds.X + 20, bounds.Y + 8));
        await harness.Settle();
        Assert.Equal(["Ascending", "Descending"], ((ListValue)harness.State("log")).Items.Select(item => item.ToText()));
    }

    [Fact]
    public async Task NumbersSortNumericallyAndNullsLast()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state rows = [Map(size: 10), Map(size: 9), Map(size: null), Map(size: 100)]

            window MainWindow
              Column
                TableView
                  Name: Table
                  Items: rows

                  TableColumn "Size"
                    Value: row => row.size
            """);

        await harness.Outline();
        SceneNode table = harness.Node("Table");
        await harness.Inject(0, window => window.InjectClick(table.Bounds.X + 20, table.Bounds.Y + 8));
        await harness.Settle();
        await harness.Outline();
        List<string?> displayed = [.. table.Children.Where(child => child.Kind == SceneWidgetKind.TableRow).OrderBy(child => child.Bounds.Y).Select(child => child.Children[0].Text)];
        Assert.Equal(["9", "10", "100", "null"], displayed);
    }
}
