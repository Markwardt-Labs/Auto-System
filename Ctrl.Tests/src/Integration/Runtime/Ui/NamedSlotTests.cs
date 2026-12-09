namespace Markwardt.ControlScript.Tests;

public sealed class NamedSlotTests
{
    private readonly string page = """
        component Page(title: String)
          Column
            Row
              Name: HeaderRow
              Text title
              slot Actions
            Column
              Name: Body
              slot
            slot Footer
        """;

    private string[] Texts(UiHarness harness)
        => [.. harness.WindowInstance().Root.Descendants().Where(node => node.Text is not null && node.Visible).Select(node => node.Text!)];

    private SceneNode Root(UiHarness harness)
        => harness.WindowInstance().Root.Descendants().First(node => node.ComponentName == "Page");

    [Theory]
    [InlineData("slot", "Text \"passed\"", "")]
    [InlineData("slot Extra", "slot Extra", "  Text \"passed\"")]
    public async Task APlaceholderDirectlyInAUsagePassesContentIntoTheUnnamedSlot(string placeholder, string first, string second)
    {
        await using UiHarness harness = await UiHarness.Script($"""
            component Inner()
              Column
                Text "inner"
                slot

            component Outer()
              Inner()
                {placeholder}

            window MainWindow
              Column
                Outer()
                  {first}
                  {second}
            """);
        Assert.Contains("passed", await harness.Outline());
        Assert.Empty(harness.WindowInstance().Errors);
    }

    [Fact]
    public async Task EachSlotShowsWhatTheCallerGaveItAndAnUnfilledSlotShowsNothing()
    {
        await using UiHarness harness = await UiHarness.Script(page + """


            window MainWindow
              Page("Contacts")
                slot Actions
                  Button "Add"
                  Button "Remove"
                Text "Main content"
            """);
        await harness.Outline();
        Assert.Equal(["Contacts", "Add", "Remove", "Main content"], Texts(harness));
        SceneNode root = Root(harness);
        Assert.Equal(["Contacts", "Add", "Remove"], root.Children[0].Children.Select(node => node.Text));
        Assert.Equal(["Main content"], root.Children[1].Children.Select(node => node.Text));
        Assert.Equal(2, root.Children.Count);
    }

    [Fact]
    public async Task SlotContentIsEvaluatedInTheCallerScopeAndFollowsItsStates()
    {
        await using UiHarness harness = await UiHarness.Script(page + """


            window MainWindow
              state title = "caller"
              state extra = false
              state items = ["a"]
              Page("component")
                slot Footer
                  let suffix = "!"
                  derive loud = title + suffix
                  Text loud
                  if extra
                    Text "extra"
                  for item in items key item
                    Button item => title = "clicked {item}"
                Button "Toggle"
                  on Click
                    extra = !extra
                    items.Add("b")
            """);
        await harness.Click("ToggleButton");
        await harness.Outline();
        Assert.Equal(["component", "Toggle", "caller!", "extra", "a", "b"], Texts(harness));
        await harness.Click("b");
        await harness.Outline();
        Assert.Contains("clicked b!", Texts(harness));
        await harness.Click("ToggleButton");
        await harness.Outline();
        Assert.DoesNotContain("extra", Texts(harness));
    }

    [Fact]
    public async Task AComponentPassesItsSlotsOnThroughFillingBlocks()
    {
        await using UiHarness harness = await UiHarness.Script(page + """


            component Titled(name: String)
              Page(name)
                slot Actions
                  slot Header
                  Button "Always"
                slot Footer
                  slot
                slot Trailing

            component Wrapper
              Titled("wrapped")
                slot Header
                  slot Header
                slot Trailing
                  slot

            window MainWindow
              state label = "from the window"
              Wrapper
                slot Header
                  Text label
                Text "body {label}"
            """);
        await harness.Outline();
        Assert.Equal(["wrapped", "from the window", "Always", "body from the window"], Texts(harness));
    }

    [Fact]
    public async Task AComponentInSlotContentKeepsItsStateWhileTheSurroundingsChange()
    {
        await using UiHarness harness = await UiHarness.Script(page + """


            component Counter(label: String)
              state hits = 0
              Button "{label} {hits}" => hits += 1

            window MainWindow
              state items = ["x", "y"]
              state flag = false
              Column
                Button "Reorder"
                  on Click
                    items.Insert(0, "w")
                    flag = true
                Page("p")
                  slot Actions
                    for item in items key item
                      Counter(item)
                  if flag
                    Text "flagged"
                  Counter("fixed")
            """);
        await harness.Click("y 0");
        await harness.Click("fixed 0");
        await harness.Click("ReorderButton");
        await harness.Outline();
        Assert.Equal(["Reorder", "p", "w 0", "x 0", "y 1", "flagged", "fixed 1"], Texts(harness));
    }

    [Fact]
    public async Task ASlotInsideAConditionOrARepeatReleasesAndRebuildsItsContent()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Maybe(shown: Boolean, times: List)
              Column
                if shown
                  slot Head
                for time in times key time
                  Row
                    slot

            state reads = 0

            function Read(value)
              value

            window MainWindow
              state shown = true
              state times = [1, 2]
              state word = "w"
              Column
                Button "Hide"
                  on Click
                    shown = false
                    times = [2]
                Button "Show" => shown = true
                Button "Change" => word = "z"
                Maybe(shown, times)
                  slot Head
                    Text "head {Read(word)}"
                      Name: Head
                  Text "row {word}"
                    Name: Line
            """);
        await harness.Outline();
        Assert.Equal(["Hide", "Show", "Change", "head w", "row w", "row w"], Texts(harness));
        Assert.Equal(2, harness.WindowInstance().Names.Find("Line").Count);
        int behaviors = harness.WindowInstance().Behaviors.Count;
        await harness.Click("HideButton");
        await harness.Outline();
        Assert.Empty(harness.WindowInstance().Names.Find("Head"));
        Assert.Single(harness.WindowInstance().Names.Find("Line"));
        Assert.True(harness.WindowInstance().Behaviors.Count < behaviors);
        await harness.Click("ShowButton");
        await harness.Click("ChangeButton");
        await harness.Outline();
        Assert.Equal(["Hide", "Show", "Change", "head z", "row z"], Texts(harness));
        Assert.Empty(harness.WindowInstance().Errors);
    }

    [Theory]
    [InlineData("component Box\n  Column\n    slot Head\n", "Box\n      slot Heda\n        Text \"x\"", "has no slot 'Heda'")]
    [InlineData("component Box\n  Column\n    slot Head\n", "Box\n      slot Head\n        Text \"x\"\n      slot Head\n        Text \"y\"", "filled twice")]
    [InlineData("component Box\n  Column\n    slot Head\n", "Box\n      Text \"x\"", "has no unnamed slot")]
    [InlineData("component Box\n  Column\n    slot\n", "Box\n      slot\n        Text \"x\"", "'slot' takes no block")]
    [InlineData("component Box\n  Column\n    slot\n", "Row\n      slot Head\n        Text \"x\"", "only directly inside a component usage")]
    [InlineData("component Box\n  Column\n    slot Head\n    slot\n", "Box\n      if true\n        slot Head\n          Text \"x\"", "only directly inside a component usage")]
    public async Task AWrongSlotUseIsReported(string component, string usage, string message)
    {
        await using UiHarness harness = await UiHarness.Script($"{component}\nwindow MainWindow\n  Column\n    {usage}\n");
        string outline = await harness.Outline();
        Assert.Contains(message, outline + string.Join('\n', harness.WindowInstance().Errors.Select(error => error.Message)));
    }

    [Fact]
    public async Task APlaceholderInAWindowShowsNothing()
    {
        await using UiHarness harness = await UiHarness.Script("window MainWindow\n  Column\n    slot\n    slot Head\n    Text \"only\"\n");
        await harness.Outline();
        Assert.Equal(["only"], Texts(harness));
    }
}
