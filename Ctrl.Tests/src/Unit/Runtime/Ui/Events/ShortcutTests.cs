namespace Markwardt.ControlScript.Tests;

public sealed class ShortcutTests
{
    private const string Script = """
        component Page(onEnter: Function())
          shortcut Key.Enter => onEnter()

          Column
            Text "page"

        window Main
          state tab = 0
          state pressed = ""
          state branch = false
          state count = 0

          shortcut Key.Escape => pressed = "window"
          shortcut Key.F2 => tab = 1

          function Count1()
            count += 1

          TabView
            SelectedIndex <=> tab
            Tab "One"
              Column
                shortcut Key.Escape => pressed = "one"
                Input "First"
                  Name: FirstInput
                Page(Count1)
            Tab "Two"
              Column
                shortcut Key.Escape => pressed = "two"
                if branch
                  shortcut Key.F5 => pressed = "branch"
          Input "Outside"
            Name: OutsideInput
          Text(pressed)
            Name: Pressed
          Text "{count}"
            Name: Count
          Button "Branch" => branch = !branch
        """;

    [Fact]
    public async Task AShortcutOfAComponentWorksWhileTheComponentIsShown()
    {
        await using UiHarness harness = await UiHarness.Script(Script);

        await harness.Press(Key.Enter);
        Assert.Equal("1", harness.Text("Count"));

        await harness.Press(Key.F2);
        await harness.Press(Key.Enter);
        Assert.Equal("1", harness.Text("Count"));
    }

    [Fact]
    public async Task TheShortcutAroundTheFocusWinsAndThenTheDeepestOneShown()
    {
        await using UiHarness harness = await UiHarness.Script(Script);

        await harness.Press(Key.Escape);
        Assert.Equal("one", harness.Text("Pressed"));

        await harness.Click("OutsideInput");
        await harness.Press(Key.Escape);
        Assert.Equal("window", harness.Text("Pressed"));

    }

    [Fact]
    public async Task AShortcutInABranchComesAndGoesWithIt()
    {
        await using UiHarness harness = await UiHarness.Script(Script);
        await harness.Press(Key.F2);
        await harness.Press(Key.Escape);
        Assert.Equal("two", harness.Text("Pressed"));

        await harness.Press(Key.F5);
        Assert.Equal("two", harness.Text("Pressed"));

        await harness.Click("Branch");
        await harness.Press(Key.F5);
        Assert.Equal("branch", harness.Text("Pressed"));

        await harness.Click("Branch");
        await harness.Press(Key.Escape);
        await harness.Press(Key.F5);
        Assert.Equal("window", harness.Text("Pressed"));
    }
}
