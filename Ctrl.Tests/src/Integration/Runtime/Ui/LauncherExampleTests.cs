namespace Markwardt.ControlScript.Tests;

public sealed class LauncherExampleTests
{
    private UiHarnessOptions Options()
        => new() { UseHost = true, Extra = registry => new UiFakeRuntimeLibrary(Path.Combine(UiHarness.Examples(), "Launcher.ctrl")).Register(registry) };

    [Fact]
    public async Task OpensWithAnEmptyListUntilTheFolderIsScanned()
    {
        await using UiHarness harness = await UiHarness.Example("Launcher.ctrl", Options());

        Assert.Equal("Launcher", harness.Window().Title);
        Assert.DoesNotContain(harness.WindowInstance().Root.Descendants(), node => node.ComponentName == "LauncherRow");
        Assert.Empty(harness.Failures);
    }

    [Fact]
    public async Task RescanListsTheScriptsOfTheFolderAsRows()
    {
        await using UiHarness harness = await UiHarness.Example("Launcher.ctrl", Options());
        string scripts = Path.Combine(harness.Host.Home, "Scripts");
        Directory.CreateDirectory(scripts);
        File.WriteAllText(Path.Combine(scripts, "backup.ctrl"), "Print(1)");
        File.WriteAllText(Path.Combine(scripts, "sync.ctrl"), "Print(2)");
        File.WriteAllText(Path.Combine(scripts, "notes.txt"), "not a script");

        await harness.Click("RescanButton");

        List<string?> names = [.. harness.WindowInstance().Root.Descendants().Where(node => node.ComponentName == "LauncherRow").Select(node => node.Children[0].Text)];
        Assert.Equal(["backup.ctrl", "sync.ctrl"], names.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task EachRowOffersARunButtonWhileNothingRuns()
    {
        await using UiHarness harness = await UiHarness.Example("Launcher.ctrl", Options());
        string scripts = Path.Combine(harness.Host.Home, "Scripts");
        Directory.CreateDirectory(scripts);
        File.WriteAllText(Path.Combine(scripts, "one.ctrl"), "Print(1)");

        await harness.Click("RescanButton");

        SceneNode row = harness.WindowInstance().Root.Descendants().First(node => node.ComponentName == "LauncherRow");
        SceneNode button = row.Children.First(child => child.Kind == SceneWidgetKind.Button);
        Assert.Equal("Run", button.Text);
        Assert.Equal("Primary", button.Properties.Get("Variant", string.Empty));
    }

    [Fact]
    public async Task RescanFollowsFilesThatAppearLater()
    {
        await using UiHarness harness = await UiHarness.Example("Launcher.ctrl", Options());
        string scripts = Path.Combine(harness.Host.Home, "Scripts");
        Directory.CreateDirectory(scripts);

        await harness.Click("RescanButton");
        Assert.DoesNotContain(harness.WindowInstance().Root.Descendants(), node => node.ComponentName == "LauncherRow");
        File.WriteAllText(Path.Combine(scripts, "late.ctrl"), "Print(1)");
        await harness.Click("RescanButton");

        Assert.Single(harness.WindowInstance().Root.Descendants(), node => node.ComponentName == "LauncherRow");
    }

    [Fact]
    public async Task MissingFolderLeavesAnEmptyListWithoutFailing()
    {
        await using UiHarness harness = await UiHarness.Example("Launcher.ctrl", Options());

        await harness.Click("RescanButton");

        Assert.Single(harness.Runtime.Windows.Registry.Windows);
        Assert.Empty(harness.Failures);
    }
}
