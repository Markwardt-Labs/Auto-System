namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class ErrorPlaceholderTests
{
    private readonly string script = """
        state broken = false
        state other = false
        state label = "ok"

        function Check(flag, text)
          if flag
            throw "bad {text}"
          text

        function Break()
          broken = true

        function BreakOther()
          other = true

        function Fix()
          broken = false

        function FixOther()
          other = false

        function Relabel()
          label = "new"

        window MainWindow
          Column
            Name: Box
            Column
              Name: Inner
              Text "{Check(broken, label)}"
                Name: Calc
              Text "inner sibling"
                Name: InnerSibling
            Text "sibling"
              Name: Sibling
        """;

    [Fact]
    public async Task BindingThatFailsLaterReplacesOnlyItsNodeWithAPlaceholderShowingMessageAndLocation()
    {
        await using UiHarness harness = await UiHarness.Script(script);
        SceneNode calc = harness.Node("Calc");
        SceneNode sibling = harness.Node("Sibling");
        SceneNode innerSibling = harness.Node("InnerSibling");
        SceneNode inner = harness.Node("Inner");

        await harness.Call("Break");

        SceneNode placeholder = Assert.Single(inner.Children, child => child.Name == "Error");
        Assert.Contains("bad ok", placeholder.Text, StringComparison.Ordinal);
        Assert.Contains("/app/Main.ctrl:", placeholder.Text, StringComparison.Ordinal);
        Assert.DoesNotContain(calc, inner.Children);
        Assert.Same(innerSibling, inner.Children[^1]);
        Assert.Same(inner, harness.Node("Box").Children[0]);
        Assert.Same(sibling, harness.Node("Box").Children[^1]);
        Assert.Equal("sibling", sibling.Text);
        Assert.Contains("bad ok", await harness.Outline(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PlaceholderLocationPointsAtTheBindingLine()
    {
        await using UiHarness harness = await UiHarness.Script(script);

        await harness.Call("Break");

        SceneNode placeholder = Assert.Single(harness.Node("Inner").Children, child => child.Name == "Error");
        Assert.Contains("/app/Main.ctrl:30:", placeholder.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RealNodeComesBackWhenTheBindingRecoversAndSiblingsStayTheSameInstances()
    {
        await using UiHarness harness = await UiHarness.Script(script);
        SceneNode calc = harness.Node("Calc");
        SceneNode sibling = harness.Node("Sibling");
        SceneNode innerSibling = harness.Node("InnerSibling");
        await harness.Call("Break");

        await harness.Call("Fix");

        SceneNode inner = harness.Node("Inner");
        Assert.Same(calc, inner.Children[0]);
        Assert.Equal("ok", calc.Text);
        Assert.Same(innerSibling, inner.Children[1]);
        Assert.Same(sibling, harness.Node("Box").Children[^1]);
        Assert.DoesNotContain(inner.Children, child => child.Name == "Error");
    }

    [Fact]
    public async Task RecoveredNodeShowsTheValueOfTheRecoveryNotTheOldOne()
    {
        await using UiHarness harness = await UiHarness.Script(script);
        await harness.Call("Break");

        await harness.Call("Relabel");
        await harness.Call("Fix");

        Assert.Equal("new", harness.Text("Calc"));
    }

    [Fact]
    public async Task FailureCanRepeatAfterARecovery()
    {
        await using UiHarness harness = await UiHarness.Script(script);

        await harness.Call("Break");
        await harness.Call("Fix");
        await harness.Call("Break");

        Assert.Single(harness.Node("Inner").Children, child => child.Name == "Error");
        Assert.Equal(2, harness.Node("Inner").Children.Count);
        await harness.Call("Fix");
        Assert.Equal("ok", harness.Node("Inner").Children[0].Text);
    }

    [Fact]
    public async Task BindingThatFailsFromTheStartShowsAPlaceholderAndRecoversLater()
    {
        await using UiHarness harness = await UiHarness.Script(script.Replace("state broken = false", "state broken = true", StringComparison.Ordinal));
        SceneNode inner = harness.Node("Inner");

        Assert.Equal("Error", inner.Children[0].Name);
        Assert.Contains("bad ok", inner.Children[0].Text, StringComparison.Ordinal);
        Assert.Equal("inner sibling", inner.Children[1].Text);
        Assert.Equal("sibling", harness.Text("Sibling"));

        await harness.Call("Fix");

        Assert.Equal("Calc", inner.Children[0].Name);
        Assert.Equal("ok", inner.Children[0].Text);
    }

    [Fact]
    public async Task NodeWithTwoFailingBindingsReturnsOnlyWhenBothRecover()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state first = false
            state second = false

            function Check(flag, text)
              if flag
                throw "bad {text}"
              text

            function SetFirst(value)
              first = value

            function SetSecond(value)
              second = value

            window MainWindow
              Column
                Name: Box
                Text "x"
                  Name: Both
                  Tooltip: Check(first, "one")
                  Visible: Check(second, "two") == "two"
                Text "after"
            """);

        await harness.Call("SetFirst", ConditionValue.True);
        await harness.Call("SetSecond", ConditionValue.True);
        Assert.Equal("Error", harness.Node("Box").Children[0].Name);

        await harness.Call("SetFirst", ConditionValue.False);
        Assert.Equal("Error", harness.Node("Box").Children[0].Name);

        await harness.Call("SetSecond", ConditionValue.False);
        Assert.Equal("Both", harness.Node("Box").Children[0].Name);
        Assert.Equal("after", harness.Node("Box").Children[1].Text);
    }

    [Fact]
    public async Task NoPlaceholderWhileEveryBindingWorks()
    {
        await using UiHarness harness = await UiHarness.Script(script);

        Assert.DoesNotContain(harness.WindowInstance().Root.Descendants(), node => node.Name == "Error");
        Assert.Empty(harness.WindowInstance().Errors);
        Assert.Equal("ok", harness.Text("Calc"));
    }

    [Fact]
    public async Task OtherBindingsOfTheWindowKeepWorkingWhileOneNodeIsAPlaceholder()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state broken = false
            state count = 1

            function Check(flag)
              if flag
                throw "bad"
              1

            function Break()
              broken = true

            function Bump()
              count += 1

            window MainWindow
              Column
                Name: Box
                Text "{Check(broken)}"
                Text "count {count}"
                  Name: Counter
            """);

        await harness.Call("Break");
        await harness.Call("Bump");

        Assert.Equal("count 2", harness.Text("Counter"));
        Assert.Equal("Error", harness.Node("Box").Children[0].Name);
    }

    [Fact]
    public async Task FailedElementBuildShowsAPlaceholderWithTheLocation()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Name: Box
                Nonexistent()
                Text "after"
            """);

        SceneNode placeholder = harness.Node("Box").Children[0];
        Assert.Equal("Error", placeholder.Name);
        Assert.Contains("Nonexistent", placeholder.Text, StringComparison.Ordinal);
        Assert.Contains("/app/Main.ctrl:4:", placeholder.Text, StringComparison.Ordinal);
        Assert.Equal("after", harness.Node("Box").Children[1].Text);
    }

    [Fact]
    public async Task BindingErrorInsideARepeatedItemReplacesOnlyThatItem()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state items = [1, 2, 3]

            function Check(value)
              if value == 2
                throw "bad {value}"
              value

            window MainWindow
              Column
                Name: Box
                for item in items
                  Text "{Check(item)}"
            """);

        IReadOnlyList<SceneNode> children = harness.Node("Box").Children;
        Assert.Equal(3, children.Count);
        Assert.Equal("1", children[0].Text);
        Assert.Equal("Error", children[1].Name);
        Assert.Equal("3", children[2].Text);
    }

    [Fact]
    public async Task BindingErrorInAComponentReplacesTheComponentRootOnly()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state broken = true

            function Check(flag)
              if flag
                throw "bad"
              "fine"

            component Card()
              Text "{Check(broken)}"

            window MainWindow
              Column
                Name: Box
                Card()
                Text "after"
            """);

        Assert.Equal("Error", harness.Node("Box").Children[0].Name);
        Assert.Equal("after", harness.Node("Box").Children[1].Text);
    }

    [Fact]
    public async Task BindingFailureIsStillRecordedOnTheWindowAndNotShownAsANotice()
    {
        await using UiHarness harness = await UiHarness.Script(script);

        await harness.Call("Break");

        Assert.Contains(harness.WindowInstance().Errors, error => error.Message.Contains("bad ok", StringComparison.Ordinal));
        Assert.Empty(harness.WindowInstance().Notices.Active);
    }
}
