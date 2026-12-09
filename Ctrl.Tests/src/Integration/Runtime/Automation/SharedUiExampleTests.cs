namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class SharedUiExampleTests : IAsyncLifetime
{
    private readonly AutomationHarness automation = new();

    public Task InitializeAsync()
        => Task.CompletedTask;

    public async Task DisposeAsync()
        => await automation.DisposeAsync();

    [Theory]
    [InlineData("SharedUi/Tasks.ctrl", 2)]
    [InlineData("SharedUi/Contacts.ctrl", 1)]
    public async Task TheTestsOfTheExamplePass(string file, int count)
    {
        TestReport report = await automation.Run(Path.Combine(new ToolingExamples().Directory, file));

        Assert.Equal(count, report.Results.Count);
        Assert.All(report.Results, result => Assert.True(result.Passed, $"{result.Name}: {result.Kind} {result.Message} ({result.Location})"));
    }

    [Fact]
    public async Task NodeReferencesByKeyReachRepeatedNodesInsideComponentsAndInWindows()
    {
        TestReport report = await automation.RunSource("""
            component Rows(entries: List<String>)
              Column
                for entry in entries
                  Button "Remove" => hits.Add(entry)

            state names: List<String> = ["Water", "Send the report"]
            state hits: List<String> = []

            window MainWindow
              Column
                Rows(names)
                for name in names
                  Button "Direct" => hits.Add("direct " + name)

            test InsideAComponent
              Automation.Click(MainWindow.RemoveButton["Send the report"])
              Automation.Click(MainWindow.RemoveButton[0])
              AssertEqual(hits, ["Send the report", "Water"])
              AssertEqual(MainWindow.RemoveButton.Length, 2)

            test InTheWindow
              Automation.Click(MainWindow.DirectButton["Send the report"])
              AssertEqual(hits, ["direct Send the report"])
            """);

        Assert.Equal(2, report.Results.Count);
        Assert.All(report.Results, result => Assert.True(result.Passed, $"{result.Name}: {result.Kind} {result.Message} ({result.Location})"));
    }

    [Fact]
    public async Task TheKitTypeStyleAppliesOnlyWhileItsStylesAreRequested()
    {
        string folder = Path.Combine(new ToolingExamples().Directory, "SharedUi");
        string tasks = await File.ReadAllTextAsync(Path.Combine(folder, "Tasks.ctrl"));
        string request = "import styles from \"Kit/Look\"\n";
        Assert.Contains(request, tasks);
        string[] kit = ["Kit/Look.ctrl", "Kit/Widgets.ctrl"];
        foreach (string module in kit)
        {
            automation.Write(module, await File.ReadAllTextAsync(Path.Combine(folder, module)));
        }

        (double Padding, double Radius) requested = await InputStyle(automation.Write("Requested.ctrl", tasks));
        (double Padding, double Radius) plain = await InputStyle(automation.Write("Plain.ctrl", tasks.Replace(request, string.Empty, StringComparison.Ordinal)));

        Assert.Equal((10, 8), requested);
        Assert.NotEqual(requested, plain);
    }

    private async Task<(double Padding, double Radius)> InputStyle(string path)
    {
        await using UiHarness harness = await UiHarness.Example(path);
        await harness.Outline();
        ComputedStyle style = harness.Node("DraftInput").Computed;
        return (style.Padding.Left, style.CornerRadius.TopLeft);
    }
}
