namespace Markwardt.ControlScript.Tests;

public sealed class ComponentUsageTests
{
    private readonly string components = """
        component Level(label: String)
          Slider
            Value: 0.5

        component Wrapped(label: String)
          Level(label)

        component Action(label: String)
          Button label

        component Pair(label: String)
          Text label
          Text label

        component Maybe(label: String)
          if label != ""
            Text label

        component Rows(entries: List<String>, pick: Function(String))
          Column
            for entry in entries
              Button "Remove" => pick(entry)
            Button "Keep"
        """ + "\n";

    [Fact]
    public async Task PartAndStateBlocksAndTheDefaultEventOfAUsageApplyToTheRoot()
    {
        await using UiHarness harness = await UiHarness.Script(components + """
            state hits = 0

            window MainWindow
              Column
                Wrapped("Volume")
                  Track
                    Height: 9
                  Thumb
                    Hover
                      Opacity: 0.25
                  Hover
                    Opacity: 0.5

                Action("Go") => hits += 1
            """);
        await harness.Outline();
        SceneNode slider = harness.Node("VolumeWrapped");
        Assert.Equal(SceneWidgetKind.Slider, slider.Kind);
        Assert.True(slider.PartStyle("Track").Properties.TryGet("Height", out object? height));
        Assert.Contains("9", height?.ToString(), StringComparison.Ordinal);
        Assert.True(slider.PartStyle("Thumb").State(SceneState.Hover).TryGet("Opacity", out _));
        Assert.True(slider.StateStyle(SceneState.Hover).TryGet("Opacity", out _));
        Assert.Empty(harness.WindowInstance().Errors);
        await harness.Click("GoAction");
        Assert.Equal("1", harness.State("hits").ToText());
    }

    [Theory]
    [InlineData("Level(\"a\")\n      Arrow\n        Height: 4", "'Arrow' is not a part of Slider")]
    [InlineData("Pair(\"a\")\n      Track\n        Height: 4", "does not have a single root")]
    [InlineData("Pair(\"a\")\n      Width: 4", "does not have a single root")]
    [InlineData("Pair(\"a\") => Print(1)", "does not have a single root")]
    public async Task LinesTheRootCannotTakeFailAtRunTimeToo(string usage, string fragment)
    {
        await using UiHarness harness = await UiHarness.Script(components + $"window MainWindow\n  Column\n    {usage}\n");
        await harness.Outline();
        Assert.Contains(harness.WindowInstance().Errors, error => error.Message.Contains(fragment, StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheAnalyzerAndTheRuntimeGiveComponentUsagesTheSameNames()
    {
        string kit = components;
        string main = """
            import "Kit" as Kit
            import "Kit"

            window MainWindow
              Column
                Level("Disks")
                Level("Disks")
                Kit.Wrapped("Memory use")
                Kit.Action("Disks")
                Action("Disks")
                Kit.Pair("Disks")
                Kit.Maybe("Disks")
                Rows(["a"], pick: Print)
                Button "Add"
                Button "Add"
            """ + "\n";
        InMemoryModuleSource source = new InMemoryModuleSource().Add("/app/Main.ctrl", main).Add("/app/Kit.ctrl", kit);
        AnalysisResult analysis = await new IAnalyzer.Factory().Create(new IBuiltinRegistry.Factory().Create(), source).Analyze("/app/Main.ctrl", new AnalysisOptions { IncludeWarnings = false });
        string[] analyzed = [.. analysis.Modules[0].TopLevel["MainWindow"].Members.Keys.Order(StringComparer.Ordinal)];

        await using UiHarness harness = await UiHarness.Modules(main, ("Kit", kit));
        await harness.Outline();
        string[] running = [.. harness.WindowInstance().Names.Names.Order(StringComparer.Ordinal)];

        Assert.Equal(["AddButton", "AddButton2", "DisksAction", "DisksAction2", "DisksLevel", "DisksLevel2", "MemoryUseWrapped"], analyzed);
        Assert.Equal(analyzed, running);
    }

    [Fact]
    public async Task OneInstanceOfRepeatedContentInsideAComponentIsAddressedByKey()
    {
        await using UiHarness harness = await UiHarness.Script(components + """
            record Job
              Number: Integer key
              Label: String

            state names: List<String> = ["Water", "Send the report", "path/to [x]"]
            state jobs: List<Job> = [Job(7, "seven"), Job(9, "nine")]
            state hits: List<String> = []

            function Hit(text: String)
              hits.Add(text)

            window MainWindow
              Column
                Rows(names, pick: Hit)
                for job in jobs
                  Button "Job" => hits.Add(job.Label)
                for name in names
                  Button "Direct" => hits.Add("direct " + name)
            """);
        await harness.Outline();
        foreach (string target in new[] { "RemoveButton[Send the report]", "RemoveButton[\"Water\"]", "RemoveButton['path/to [x]']", "RemoveButton[1]", "JobButton[9]", "JobButton[0]", "DirectButton[Send the report]" })
        {
            await harness.Click(target);
        }

        Assert.Equal(["Send the report", "Water", "path/to [x]", "Send the report", "nine", "seven", "direct Send the report"], ((ListValue)harness.State("hits")).Items.Select(item => item.ToText()));
        ScriptException missing = await Assert.ThrowsAsync<ScriptException>(() => harness.Click("RemoveButton[Nothing]"));
        Assert.Contains("Keys of RemoveButton: Water, Send the report", missing.Error.Message);
        await Assert.ThrowsAsync<ScriptException>(() => harness.Click("RemoveButton[\"1\"]"));
        ScriptException single = await Assert.ThrowsAsync<ScriptException>(() => harness.Click("KeepButton[a]"));
        Assert.Contains("takes no key", single.Error.Message);
    }

    [Fact]
    public async Task AWindowReachesTheNodesOfItsComponentsAndForgetsRemovedOnes()
    {
        await using UiHarness harness = await UiHarness.Script(components + """
            state names: List<String> = ["a", "b"]

            function Count() -> Integer => MainWindow.RemoveButton.Length

            state count = 0

            function Measure()
              count = Count()

            window MainWindow
              Column
                Rows(names, pick: Print)

            function Drop()
              names.Remove("a")
            """);
        await harness.Call("Measure");
        Assert.Equal("2", harness.State("count").ToText());
        await harness.Call("Drop");
        await harness.Call("Measure");
        Assert.Equal("1", harness.State("count").ToText());
        await Assert.ThrowsAsync<ScriptException>(() => harness.Click("RemoveButton[a]"));
    }
}
