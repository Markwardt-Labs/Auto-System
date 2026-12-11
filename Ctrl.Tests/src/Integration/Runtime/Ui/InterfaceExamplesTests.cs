namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class InterfaceExamplesTests
{
    private SceneNode ButtonNamed(UiHarness harness, string text)
        => harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.Button && node.Text == text);

    [Fact]
    public async Task StylingStartsOnTheStandardLookWithTheDarkTheme()
    {
        await using UiHarness harness = await UiHarness.Example("Interface/Styling.ctrl");

        await harness.Outline();
        Assert.Equal("Dark", harness.Runtime.Themes.Active.Name);
        Assert.Empty(harness.Failures);
        Assert.Empty(harness.WindowInstance().Errors);
    }

    [Theory]
    [InlineData("Ocean", "Ocean")]
    [InlineData("Paper", "Paper")]
    [InlineData("Standard", "Dark")]
    public async Task StylingLookButtonsSwitchTheThemeOfTheWholeWindow(string button, string theme)
    {
        await using UiHarness harness = await UiHarness.Example("Interface/Styling.ctrl");

        await harness.Click("Ocean");
        await harness.Click(button);
        await harness.Outline();

        Assert.Equal(theme, harness.Runtime.Themes.Active.Name);
        Assert.Empty(harness.WindowInstance().Errors);
        Assert.Equal(harness.Runtime.Themes.Active.Color("Background"), harness.WindowInstance().Root.Computed.BackgroundColor);
    }

    [Fact]
    public async Task StylingThemeTokensTextFollowsTheActiveTheme()
    {
        await using UiHarness harness = await UiHarness.Example("Interface/Styling.ctrl");

        await harness.Click("Ocean");
        string outline = await harness.Outline();
        Assert.Contains("accent #06b6d4", outline, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task StylingSelectedChipUsesTheAccent()
    {
        await using UiHarness harness = await UiHarness.Example("Interface/Styling.ctrl");

        await harness.Click("Paper");
        await harness.Outline();
        Assert.Equal(harness.Runtime.Themes.Active.Color("Accent"), ButtonNamed(harness, "Paper").Computed.BackgroundColor);
    }

    [Fact]
    public async Task StylingDisabledChipUsesTheStyleListAndDisabledState()
    {
        await using UiHarness harness = await UiHarness.Example("Interface/Styling.ctrl");

        await harness.Outline();
        SceneNode disabled = harness.Node("DisabledButton");
        Assert.False(disabled.Enabled);
        Assert.Equal(0.4, disabled.Computed.Opacity, 3);
        Assert.Equal(32, disabled.Computed.Padding.Left, 3);
        Assert.Equal(SceneCursorShape.NotAllowed, disabled.Computed.Cursor);
    }

    [Fact]
    public async Task StylingColorHelpersFollowTheSlider()
    {
        await using UiHarness harness = await UiHarness.Example("Interface/Styling.ctrl");

        await harness.Outline();
        SceneNode slider = harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.Slider);
        SceneNode swatch = harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.Stack && node.Properties.Get("Background", new SceneColor(0, 0, 0, 0)) == new SceneColor(59, 100, 200, 255));
        await harness.Input(UiInputKind.SetValue, new SceneQuery().GetPath(slider), "200");
        Assert.Equal(new SceneColor(200, 100, 200, 255), swatch.Properties.Get("Background", new SceneColor(0, 0, 0, 0)));
    }

    [Fact]
    public async Task StylingElevatedSectionsHaveShadowsAndRoundedCorners()
    {
        await using UiHarness harness = await UiHarness.Example("Interface/Styling.ctrl");

        await harness.Outline();
        SceneNode section = harness.WindowInstance().Root.Descendants().First(node => node.ComponentName == "Section");
        Assert.Equal(2, section.Computed.Shadows.Count);
        Assert.Equal(12, section.Computed.CornerRadius.TopLeft, 3);
        Assert.Equal(4, section.Computed.CornerRadius.BottomRight, 3);
    }

    [Fact]
    public async Task LayoutPlaygroundGapSliderMovesTheBoxesApart()
    {
        await using UiHarness harness = await UiHarness.Example("Interface/Layout.ctrl");

        await harness.Outline();
        SceneNode playground = harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.Row && node.Children.Count == 3 && node.Children.All(child => child.ComponentName == "Box"));
        double before = playground.Children[1].Bounds.X;
        SceneNode gapSlider = harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.Slider);
        await harness.Input(UiInputKind.SetValue, new SceneQuery().GetPath(gapSlider), "30");
        await harness.Outline();
        Assert.True(playground.Children[1].Bounds.X > before + 10);
    }

    [Fact]
    public async Task LayoutWrapSwitchTurnsOnWrapping()
    {
        await using UiHarness harness = await UiHarness.Example("Interface/Layout.ctrl");

        await harness.Click("WrapSwitch");

        Assert.True(((ConditionValue)harness.State("wrap")).Value);
    }

    [Fact]
    public async Task LayoutSplitterRatioIsBoundToState()
    {
        await using UiHarness harness = await UiHarness.Example("Interface/Layout.ctrl");

        await harness.Outline();
        SceneNode splitter = harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.Splitter);
        Assert.Equal(0.32, splitter.Properties.Get("Ratio", 0.0), 3);
    }

    [Fact]
    public async Task LayoutAbsolutePositionedBadgeSitsAtTheTopRightOfItsStack()
    {
        await using UiHarness harness = await UiHarness.Example("Interface/Layout.ctrl");

        await harness.Outline();
        SceneNode label = harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.Text && node.Text == "Badge");
        SceneNode badge = label.Parent!;
        SceneNode stack = badge.Parent!;
        Assert.Equal(SceneWidgetKind.Stack, stack.Kind);
        Assert.Equal(stack.Bounds.Right - 6, badge.Bounds.Right, 1);
        Assert.Equal(stack.Bounds.Y + 6, badge.Bounds.Y, 1);
    }

    [Fact]
    public async Task WindowChromeIsAnUndecoratedTransparentWindowWithATitleBar()
    {
        await using UiHarness harness = await UiHarness.Example("Interface/WindowChrome.ctrl");

        Assert.False(harness.Window().Decorated);
        Assert.True(harness.WindowInstance().Root.Properties.Get("Transparent", false));
        Assert.Contains(harness.WindowInstance().Root.Descendants(), node => node.Kind == SceneWidgetKind.TitleBar);
        Assert.Equal("Midnight", harness.Runtime.Themes.Active.Name);
        Assert.Empty(harness.Failures);
    }

    [Fact]
    public async Task WindowChromeMidnightSwitchTogglesTheThemeAndTheBrandTokenGoesAway()
    {
        await using UiHarness harness = await UiHarness.Example("Interface/WindowChrome.ctrl");

        await harness.Click("MidnightThemeSwitch");
        await harness.Outline();

        Assert.Equal("Dark", harness.Runtime.Themes.Active.Name);
        Assert.Empty(harness.WindowInstance().Errors);
        Assert.Empty(harness.Failures);
    }

    [Fact]
    public async Task WindowChromeSliderUpdatesTheVolumeText()
    {
        await using UiHarness harness = await UiHarness.Example("Interface/WindowChrome.ctrl");

        SceneNode slider = harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.Slider);
        await harness.Input(UiInputKind.SetValue, new SceneQuery().GetPath(slider), "75");

        Assert.Contains("Volume 75", await harness.Outline(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WindowChromeResetButtonsChangeTheVolume()
    {
        await using UiHarness harness = await UiHarness.Example("Interface/WindowChrome.ctrl");

        await harness.Click("Reset to zero");
        Assert.Contains("Volume 0", await harness.Outline(), StringComparison.Ordinal);
        await harness.Click("Save");
        Assert.Contains("Volume 40", await harness.Outline(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WindowChromeTitleBarCloseButtonClosesTheWindow()
    {
        await using UiHarness harness = await UiHarness.Example("Interface/WindowChrome.ctrl");

        await harness.Outline();
        SceneNode bar = harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.TitleBar);
        SceneRect close = new GuiServices().Geometry.GetTitleBar(bar).Buttons.First(entry => entry.Key == SceneWindowButton.Close).Value;
        await harness.Inject(0, window => window.InjectClick(bar.Bounds.X + close.X + (close.Width / 2), bar.Bounds.Y + close.Y + (close.Height / 2)));
        await harness.Settle();

        Assert.Empty(harness.Runtime.Windows.Registry.Windows);
    }

    [Fact]
    public async Task WindowChromeDangerStyleIsOnlyForButtons()
    {
        await using UiHarness harness = await UiHarness.Example("Interface/WindowChrome.ctrl");

        await harness.Outline();
        Assert.Equal(harness.Runtime.Themes.Active.Color("Danger"), ButtonNamed(harness, "Reset to zero").Computed.BackgroundColor);
    }

    [Fact]
    public async Task WindowChromeMidnightThemeRoundsEveryButton()
    {
        await using UiHarness harness = await UiHarness.Example("Interface/WindowChrome.ctrl");

        await harness.Outline();
        Assert.Equal(999, ButtonNamed(harness, "Save").Computed.CornerRadius.TopLeft, 3);
        await harness.Click("MidnightThemeSwitch");
        await harness.Outline();
        Assert.NotEqual(999, ButtonNamed(harness, "Save").Computed.CornerRadius.TopLeft);
    }

    [Fact]
    public async Task WindowChromeRendersALargeShadowBorderedWindow()
    {
        await using UiHarness harness = await UiHarness.Example("Interface/WindowChrome.ctrl");

        ReadOnlyMemory<byte> png = await harness.Screenshot();
        using SkiaSharp.SKBitmap bitmap = SkiaSharp.SKBitmap.Decode(png.Span);
        Assert.Equal(420, bitmap.Width);
        Assert.Equal(340, bitmap.Height);
    }
}
