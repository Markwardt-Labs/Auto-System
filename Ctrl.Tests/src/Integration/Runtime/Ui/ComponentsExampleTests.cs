namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class ComponentsExampleTests
{
    private SceneNode PageButton(UiHarness harness, string text)
        => harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.Button && node.Text == text);

    [Fact]
    public async Task StartsOnTheOverviewPageWithTheOceanTheme()
    {
        await using UiHarness harness = await UiHarness.Example("Components.ctrl");

        string outline = await harness.Outline();
        Assert.Contains("Welcome to the component example.", outline, StringComparison.Ordinal);
        Assert.Equal("Ocean", harness.Runtime.Themes.Active.Name);
        Assert.Empty(harness.Failures);
    }

    [Fact]
    public async Task PageButtonsSwitchTheMatchedPage()
    {
        await using UiHarness harness = await UiHarness.Example("Components.ctrl");

        await harness.Click("Details");
        string details = await harness.Outline();
        Assert.Contains("A card wraps whatever it is given in its slot.", details, StringComparison.Ordinal);
        Assert.DoesNotContain("Welcome to the component example.", details, StringComparison.Ordinal);
        await harness.Click("Settings");
        Assert.Contains("Ocean theme", await harness.Outline(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheSelectedPageButtonUsesTheSelectedStyleState()
    {
        await using UiHarness harness = await UiHarness.Example("Components.ctrl");

        await harness.Outline();
        SceneColor selected = PageButton(harness, "Overview").Computed.BackgroundColor!.Value;
        SceneColor plain = PageButton(harness, "Details").Computed.BackgroundColor!.Value;
        Assert.NotEqual(selected, plain);
        Assert.Equal(harness.Runtime.Themes.Active.Color("Accent"), selected);
        await harness.Click("Details");
        await harness.Outline();
        Assert.Equal(harness.Runtime.Themes.Active.Color("Accent"), PageButton(harness, "Details").Computed.BackgroundColor!.Value);
    }

    [Fact]
    public async Task SwitchingTheOceanThemeOffRestylesTheWholeWindow()
    {
        await using UiHarness harness = await UiHarness.Example("Components.ctrl");

        await harness.Click("Settings");
        await harness.Outline();
        SceneColor ocean = PageButton(harness, "Settings").Computed.BackgroundColor!.Value;
        await harness.Click("OceanThemeSwitch");
        await harness.Outline();

        Assert.Equal("Dark", harness.Runtime.Themes.Active.Name);
        Assert.NotEqual(ocean, PageButton(harness, "Settings").Computed.BackgroundColor!.Value);
    }

    [Fact]
    public async Task CardComponentWrapsItsSlotInAStyledColumn()
    {
        await using UiHarness harness = await UiHarness.Example("Components.ctrl");

        await harness.Outline();
        SceneNode card = harness.WindowInstance().Root.Descendants().First(node => node.ComponentName == "Card");
        Assert.Equal(SceneWidgetKind.Column, card.Kind);
        Assert.Equal(12, card.Computed.Padding.Top, 3);
        Assert.Equal(["Overview", "Welcome to the component example."], card.Children.Select(child => child.Text));
    }

    [Fact]
    public async Task SettingsPageSwitchKeepsItsStateAcrossPageChanges()
    {
        await using UiHarness harness = await UiHarness.Example("Components.ctrl");

        await harness.Click("Settings");
        await harness.Click("OceanThemeSwitch");
        await harness.Click("Overview");
        await harness.Click("Settings");

        Assert.False(harness.Node("OceanThemeSwitch").Properties.Get("Checked", true));
    }

    [Fact]
    public async Task PageButtonsHaveComputedLabelsSoTheyAreNotNamedAutomatically()
    {
        await using UiHarness harness = await UiHarness.Example("Components.ctrl");

        Assert.Equal(3, harness.WindowInstance().Root.Descendants().Count(node => node.Kind == SceneWidgetKind.Button));
        Assert.DoesNotContain("OverviewButton", harness.WindowInstance().Names.Names);
    }
}
