namespace Markwardt.ControlScript.Tests;

public sealed class CallbackParameterTests
{
    [Fact]
    public async Task ComponentAndWindowParametersAreBoundToTheirFunctionTypes()
    {
        await using UiHarness harness = await UiHarness.Script("""
            enumeration Mood
              Calm, Wild

            state log: List = []

            component Picker(onPick: Function(Mood), label: (Function(Mood) -> String)? = null)
              Column
                Button "Pick" => onPick(.Wild)
                if label != null
                  Text(label(.Calm))

            window Asker(done: Function(String, Integer)) hidden
              Column
                Button "Done" => done("a", 1)

            window MainWindow
              Column
                Picker(() => log.Add("picked"))
                Picker(mood => log.Add(mood), label: mood => "{mood}")
                Button "Open" => Asker.Open(text => log.Add(text))
            """);
        await harness.Click("PickButton");
        await harness.ClickAt(harness.WindowInstance().Root.Descendants().Where(node => node.Name == "PickButton").ElementAt(1));
        await harness.Click("OpenButton");
        await harness.Click("DoneButton", 1);
        Assert.Equal("[\"picked\", Mood.Wild, \"a\"]", harness.State("log").Describe());
        string outline = await harness.Outline();
        Assert.True(outline.Contains("Calm", StringComparison.Ordinal), outline);
        Assert.Empty(harness.WindowInstance().Errors);
    }

    [Theory]
    [InlineData("component Picker(onPick: Function(Integer))\n  Text \"x\"\n", "Picker((a, b) => a)")]
    [InlineData("component Picker(onPick: Function(Integer))\n  Text \"x\"\n", "Picker(5)")]
    public async Task AWrongCallbackShowsAnErrorInPlaceOfTheComponent(string component, string usage)
    {
        await using UiHarness harness = await UiHarness.Script($"{component}\nwindow MainWindow\n  Column\n    {usage}\n");
        string outline = await harness.Outline();
        Assert.True(outline.Contains("Expected Function(Integer)", StringComparison.Ordinal), outline);
    }
}
