namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class NodeBodyTests
{
    private const string Destructuring = """
        record Todo
          Id: Integer key
          Title: Text

        window Main
          state items = [Todo(Id: 1, Title: "old")]

          Column
            for Todo(Id: number, Title: title) in items key number
              Text "{number} {title}"
                Name: Row
          Button "Replace" => items[0] = Todo(Id: 1, Title: "new")
          Button "Edit" => items[0].Title = "edited"
        """;

    private SceneNode Named(UiHarness harness, string name)
        => harness.WindowInstance().Root.Descendants().Single(node => node.Name == name);

    [Fact]
    public async Task DestructuredLoopVariablesFollowAnItemThatKeepsItsKey()
    {
        await using UiHarness harness = await UiHarness.Script(Destructuring);
        SceneNode row = harness.Node("Row");
        Assert.Equal("1 old", row.Text);

        await harness.Click("ReplaceButton");
        Assert.Equal("1 new", row.Text);
        Assert.Same(row, harness.Node("Row"));

        await harness.Click("EditButton");
        Assert.Equal("1 edited", row.Text);
        Assert.Empty(harness.Failures);
    }

    [Fact]
    public async Task TheTypeStylesOfAComponentApplyToEveryRootAlsoOnesShownLater()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Pair(extra: Function() -> Condition)
              style for Text
                FontSize: 31

              Text "a"
                Name: First
              Text "b"
                Name: Second
              if extra()
                Text "c"
                  Name: Third

            window Main
              state shown = false

              Pair(() => shown)
              Button "Show" => shown = true
            """);
        Assert.Single(Named(harness, "First").LocalStyles);
        Assert.Single(Named(harness, "Second").LocalStyles);

        await harness.Click("ShowButton");

        Assert.Single(Named(harness, "Third").LocalStyles);
        Assert.Single(Named(harness, "First").LocalStyles);
    }

    [Fact]
    public async Task TheTypeStylesOfATemplateApplyToItsRow()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window Main
              ListView
                Name: Rows
                Items: ["a"]
                ItemHeight: 20
                Height: 100
                item(value)
                  style for Text
                    FontSize: 31
                  Text value
            """);
        await harness.Outline();

        Assert.Single(harness.Node("Rows").Children.Single().LocalStyles);
    }
}
