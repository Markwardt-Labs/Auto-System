namespace Markwardt.ControlScript.Tests;

public sealed class StyleRequestTests
{
    private readonly string red = "style for Button\n  Background: #ff0000\n  CornerRadius: 0\n\nfunction Nothing()\n  null\n";

    private readonly string window = "\nwindow MainWindow\n  Column\n    Button \"Go\"\n      Width: 120\n      Height: 40\n";

    private async Task<SceneColor?> ButtonColor(UiHarness harness)
    {
        await harness.Outline();
        return harness.Node("GoButton").Computed.BackgroundColor;
    }

    private async Task<SKColor> ButtonPixel(UiHarness harness)
    {
        await harness.Outline();
        SceneNode button = harness.Node("GoButton");
        using SKBitmap bitmap = SKBitmap.Decode((await harness.Screenshot()).ToArray());
        return bitmap.GetPixel((int)button.Bounds.X + 6, (int)(button.Bounds.Y + (button.Bounds.Height / 2)));
    }

    [Fact]
    public async Task APrivateTypeStyleOfARequestedModuleApplies()
    {
        await using UiHarness harness = await UiHarness.Modules("import styles from \"Red\"\n" + window, ("Red", "private " + red));
        Assert.Equal(SceneColor.Parse("#ff0000"), await ButtonColor(harness));
    }

    [Fact]
    public async Task ImportingNamesDoesNotApplyTheTypeStylesOfTheModule()
    {
        await using UiHarness plain = await UiHarness.Modules("window MainWindow\n  Column\n    Button \"Go\"\n      Width: 120\n      Height: 40\n");
        SceneColor? untouched = await ButtonColor(plain);
        foreach (string import in new[] { "import \"Red\"", "import \"Red\" as Kit", "import Nothing from \"Red\"" })
        {
            await using UiHarness harness = await UiHarness.Modules(import + "\n" + window, ("Red", red));
            Assert.Equal(untouched, await ButtonColor(harness));
            Assert.NotEqual(new SKColor(255, 0, 0), await ButtonPixel(harness));
        }
    }

    [Fact]
    public async Task ARequestedModuleStylesTheWholeInstance()
    {
        await using UiHarness harness = await UiHarness.Modules("import styles from \"Red\"\n" + window, ("Red", red));
        Assert.Equal(SceneColor.Parse("#ff0000"), await ButtonColor(harness));
        Assert.Equal(new SKColor(255, 0, 0), await ButtonPixel(harness));
        Assert.Null(harness.Program.Entry.Scope.FindLocal("Nothing"));
    }

    [Fact]
    public async Task TheEntryBeatsWhatItRequestsAndALaterRequestBeatsAnEarlierOne()
    {
        string green = "style for Button\n  Background: #00ff00\n  Color: #000001\n";
        await using UiHarness later = await UiHarness.Modules("import styles from \"Red\"\nimport styles from \"Green\"\n" + window, ("Red", red), ("Green", green));
        Assert.Equal(SceneColor.Parse("#00ff00"), await ButtonColor(later));
        Assert.Equal(0, later.Node("GoButton").Computed.CornerRadius.TopLeft);

        await using UiHarness entry = await UiHarness.Modules("import styles from \"Green\"\nstyle for Button\n  Background: #0000ff\n" + window, ("Green", green));
        Assert.Equal(SceneColor.Parse("#0000ff"), await ButtonColor(entry));
        Assert.Equal(SceneColor.Parse("#000001"), entry.Node("GoButton").Computed.Color);
        Assert.Equal(new SKColor(0, 0, 255), await ButtonPixel(entry));
    }

    [Fact]
    public async Task RequestsAreFollowedDepthFirstAndAModuleCountsOnceAtTheFirstPlaceReached()
    {
        string shared = "style for Button\n  Background: #111111\n";
        string first = "import styles from \"Shared\"\nstyle for Button\n  Background: #222222\n";
        string second = "import styles from \"Third\"\nimport styles from \"Shared\"\n";
        string third = "style for Button\n  Background: #333333\n";
        string unrequested = "import styles from \"Third\"\nstyle for Button\n  Background: #444444\nfunction Hidden()\n  null\n";
        await using UiHarness harness = await UiHarness.Modules(
            "import \"Unrequested\" as Other\nimport styles from \"First\"\nimport styles from \"Second\"\n" + window,
            ("Shared", shared), ("First", first), ("Second", second), ("Third", third), ("Unrequested", unrequested));
        Assert.Equal(["Shared", "First", "Third", "Second", "Main"], harness.Program.StyleModules.Select(module => Path.GetFileNameWithoutExtension(module.Snapshot.Path)));
        Assert.Contains(harness.Program.Modules, module => module.Snapshot.Path == "/app/Unrequested.ctrl");
        Assert.Equal(SceneColor.Parse("#333333"), await ButtonColor(harness));
    }

    [Fact]
    public async Task StylesRequestedByAModuleThatIsOnlyImportedDoNotApply()
    {
        string middle = "import styles from \"Red\"\nfunction Nothing()\n  null\n";
        await using UiHarness harness = await UiHarness.Modules("import \"Middle\"\n" + window, ("Middle", middle), ("Red", "style for Button\n  Background: #ff0000\n"));
        Assert.NotEqual(SceneColor.Parse("#ff0000"), await ButtonColor(harness));
    }

    [Fact]
    public async Task AStyleRequestIsPartOfTheImportGraphIncludingItsCycles()
    {
        ProgramLoadException cycle = await Assert.ThrowsAsync<ProgramLoadException>(() => UiHarness.Modules("import styles from \"A\"\n", ("A", "import styles from \"Main\"\n")));
        Assert.Contains("Import cycle", cycle.Message);
        ProgramLoadException missing = await Assert.ThrowsAsync<ProgramLoadException>(() => UiHarness.Modules("import styles from \"Missing\"\n"));
        Assert.Contains("Missing", missing.Message);
    }

    [Fact]
    public async Task LocalAndThemeStylesOfImportedModulesStillApply()
    {
        string kit = """
            style for Button
              Background: #ff0000

            component Card
              style for Text
                Color: #010203
              Column
                Text "Inside"
                  Name: Inside

            theme Ocean
              style for Button
                Background: #040506
            """;
        await using UiHarness harness = await UiHarness.Modules("""
            import "Kit" as Kit

            window MainWindow
              Column
                Kit.Card
                  Name: TheCard
                Text "Outside"
                Button "Go" => UserInterface.SetTheme(Kit.Ocean)
            """, ("Kit", kit));
        await harness.Outline();
        SceneNode inside = harness.Node("TheCard").Descendants().First(node => node.Text == "Inside");
        Assert.Equal(SceneColor.Parse("#010203"), inside.Computed.Color);
        Assert.NotEqual(SceneColor.Parse("#010203"), harness.Node("OutsideText").Computed.Color);
        Assert.NotEqual(SceneColor.Parse("#ff0000"), harness.Node("GoButton").Computed.BackgroundColor);
        await harness.Click("GoButton");
        await harness.Outline();
        Assert.Equal(SceneColor.Parse("#040506"), harness.Node("GoButton").Computed.BackgroundColor);
    }

    [Fact]
    public async Task ARequestedStyleBeatsTheThemeAndAWindowStyleBeatsTheRequest()
    {
        await using UiHarness harness = await UiHarness.Modules("""
            import styles from "Red"

            theme Mine
              style for Button
                Background: #00ff00

            window MainWindow
              Column
                Button "Go" => UserInterface.SetTheme(Mine)
                Local

            component Local
              style for Button
                Background: #0000ff
              Column
                Button "Inner"
            """, ("Red", "style for Button\n  Background: #ff0000\n"));
        await harness.Click("GoButton");
        await harness.Outline();
        Assert.Equal(SceneColor.Parse("#ff0000"), harness.Node("GoButton").Computed.BackgroundColor);
        SceneNode inner = harness.WindowInstance().Root.Descendants().First(node => node.Text == "Inner");
        Assert.Equal(SceneColor.Parse("#0000ff"), inner.Computed.BackgroundColor);
    }
}
