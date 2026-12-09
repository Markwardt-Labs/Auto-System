namespace Markwardt.ControlScript.Tests;

public sealed class StylingTests
{
    private SceneColor Color(byte red, byte green, byte blue)
        => new(red, green, blue, 255);

    private async Task<SceneColor?> Background(UiHarness harness, string name)
    {
        await harness.Outline();
        return harness.Node(name).Computed.BackgroundColor;
    }

    [Fact]
    public async Task OwnPropertyOverridesTheDefault()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "A"
                  Background: #123456
            """);

        Assert.Equal(Color(0x12, 0x34, 0x56), await Background(harness, "AButton"));
    }

    [Fact]
    public async Task NamedStyleAppliesThroughTheStyleProperty()
    {
        await using UiHarness harness = await UiHarness.Script("""
            style Primary
              Background: #010203

            window MainWindow
              Column
                Button "A"
                  Style: Primary
            """);

        Assert.Equal(Color(1, 2, 3), await Background(harness, "AButton"));
    }

    [Fact]
    public async Task LaterStylesInTheListWin()
    {
        await using UiHarness harness = await UiHarness.Script("""
            style First
              Background: #010101
              Color: #aa0000

            style Second
              Background: #020202

            window MainWindow
              Column
                Button "A"
                  Style: [First, Second]
            """);

        Assert.Equal(Color(2, 2, 2), await Background(harness, "AButton"));
        Assert.Equal(Color(0xaa, 0, 0), harness.Node("AButton").Computed.Color);
    }

    [Fact]
    public async Task OwnPropertiesBeatTheStyleList()
    {
        await using UiHarness harness = await UiHarness.Script("""
            style Primary
              Background: #010203

            window MainWindow
              Column
                Button "A"
                  Style: Primary
                  Background: #0a0b0c
            """);

        Assert.Equal(Color(0x0a, 0x0b, 0x0c), await Background(harness, "AButton"));
    }

    [Fact]
    public async Task StyleListFollowsABinding()
    {
        await using UiHarness harness = await UiHarness.Script("""
            style Red
              Background: #ff0000

            style Blue
              Background: #0000ff

            state hot = true

            window MainWindow
              Column
                Button "A"
                  Style: if hot then Red else Blue
                Button "Swap" => hot = false
            """);

        Assert.Equal(Color(255, 0, 0), await Background(harness, "AButton"));
        await harness.Click("SwapButton");
        Assert.Equal(Color(0, 0, 255), await Background(harness, "AButton"));
    }

    [Fact]
    public async Task TopLevelTypeStyleAppliesToEveryWidgetOfThatKind()
    {
        await using UiHarness harness = await UiHarness.Script("""
            style for Button
              Background: #101010

            window MainWindow
              Column
                Button "A"
                Button "B"
                Text "T"
            """);

        Assert.Equal(Color(16, 16, 16), await Background(harness, "AButton"));
        Assert.Equal(Color(16, 16, 16), await Background(harness, "BButton"));
    }

    [Fact]
    public async Task TypeStyleLosesToTheNodeStyleList()
    {
        await using UiHarness harness = await UiHarness.Script("""
            style for Button
              Background: #101010

            style Other
              Background: #202020

            window MainWindow
              Column
                Button "A"
                  Style: Other
            """);

        Assert.Equal(Color(32, 32, 32), await Background(harness, "AButton"));
    }

    [Fact]
    public async Task WindowScopedTypeStyleBeatsTopLevelTypeStyle()
    {
        await using UiHarness harness = await UiHarness.Script("""
            style for Button
              Background: #101010

            window MainWindow
              style for Button
                Background: #303030
              Column
                Button "A"
            """);

        Assert.Equal(Color(48, 48, 48), await Background(harness, "AButton"));
    }

    [Fact]
    public async Task WindowScopedStyleOnlyAppliesInsideItsWindow()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window First
              style for Button
                Background: #303030
              Column
                Button "A"

            window Second
              Column
                Button "A"
            """);

        await harness.Outline(0);
        await harness.Outline(1);
        Assert.Equal(Color(48, 48, 48), harness.Node("AButton", 0).Computed.BackgroundColor);
        Assert.NotEqual(Color(48, 48, 48), harness.Node("AButton", 1).Computed.BackgroundColor);
    }

    [Fact]
    public async Task LocalNamedStyleDeclaredInTheWindowBody()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              style Accent
                Background: #0f0f0f
              Column
                Button "A"
                  Style: Accent
            """);

        Assert.Equal(Color(15, 15, 15), await Background(harness, "AButton"));
    }

    [Fact]
    public async Task NamedStyleForAWidgetKindWorksOnThatKind()
    {
        await using UiHarness harness = await UiHarness.Script("""
            style Danger for Button
              Background: #aa0000

            window MainWindow
              Column
                Button "A"
                  Style: Danger
            """);

        Assert.Equal(Color(0xaa, 0, 0), await Background(harness, "AButton"));
    }

    [Fact]
    public async Task StyleBindingsFollowState()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state danger = false

            style Dynamic
              Background: if danger then #ff0000 else #00ff00

            window MainWindow
              Column
                Button "A"
                  Style: Dynamic
                Button "Flip" => danger = true
            """);

        Assert.Equal(Color(0, 255, 0), await Background(harness, "AButton"));
        await harness.Click("FlipButton");
        Assert.Equal(Color(255, 0, 0), await Background(harness, "AButton"));
    }

    [Fact]
    public async Task HoverStateBlockOnTheNodeAppliesWhileHovered()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "A"
                  Background: #111111
                  Hover
                    Background: #222222
                Button "B"
            """);

        Assert.Equal(Color(0x11, 0x11, 0x11), await Background(harness, "AButton"));
        await harness.Input(UiInputKind.Hover, "AButton");
        Assert.Equal(Color(0x22, 0x22, 0x22), await Background(harness, "AButton"));
        await harness.Input(UiInputKind.Hover, "BButton");
        Assert.Equal(Color(0x11, 0x11, 0x11), await Background(harness, "AButton"));
    }

    [Fact]
    public async Task DisabledStateBlockApplies()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "A"
                  Enabled: false
                  Background: #111111
                  Disabled
                    Background: #333333
            """);

        Assert.Equal(Color(0x33, 0x33, 0x33), await Background(harness, "AButton"));
    }

    [Fact]
    public async Task SelectedStateBlockApplies()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state picked = false

            window MainWindow
              Column
                Button "A"
                  Selected: picked
                  Background: #111111
                  Selected
                    Background: #444444
                Button "Pick" => picked = true
            """);

        Assert.Equal(Color(0x11, 0x11, 0x11), await Background(harness, "AButton"));
        await harness.Click("PickButton");
        Assert.Equal(Color(0x44, 0x44, 0x44), await Background(harness, "AButton"));
    }

    [Fact]
    public async Task StateBlockInAStyleApplies()
    {
        await using UiHarness harness = await UiHarness.Script("""
            style Hot
              Background: #111111
              Hover
                Background: #555555

            window MainWindow
              Column
                Button "A"
                  Style: Hot
            """);

        await harness.Input(UiInputKind.Hover, "AButton");
        Assert.Equal(Color(0x55, 0x55, 0x55), await Background(harness, "AButton"));
    }

    [Fact]
    public async Task PartBlockStylesAPartOfTheControl()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Slider
                  Name: Level
                  Track
                    Height: 6
                  Fill
                    Background: #ff00ff
            """);

        await harness.Outline();
        ComputedStyle fill = harness.Node("Level").Computed.Part("Fill");
        Assert.Equal(Color(255, 0, 255), fill.BackgroundColor);
    }

    [Fact]
    public async Task PartBlocksInAStyleForAWidgetKind()
    {
        await using UiHarness harness = await UiHarness.Script("""
            style for Slider
              Thumb
                Background: #00ffff

            window MainWindow
              Column
                Slider
                  Name: Level
            """);

        await harness.Outline();
        Assert.Equal(Color(0, 255, 255), harness.Node("Level").Computed.Part("Thumb").BackgroundColor);
    }

    [Fact]
    public async Task TextPropertiesInheritFromTheParent()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Color: #00aa00
                FontSize: 20
                Text "inherits"
                  Name: Inner
            """);

        await harness.Outline();
        Assert.Equal(Color(0, 0xaa, 0), harness.Node("Inner").Computed.Color);
        Assert.Equal(20, harness.Node("Inner").Computed.FontSize, 3);
    }

    [Fact]
    public async Task WindowBackgroundAndTextPropertiesApplyToTheWindow()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Background: #102030
              Color: #ffeeee
              Column
                Text "x"
                  Name: Inner
            """);

        await harness.Outline();
        SceneNode root = harness.WindowInstance().Root;
        Assert.Equal(Color(0x10, 0x20, 0x30), root.Computed.BackgroundColor);
        Assert.Equal(Color(0xff, 0xee, 0xee), harness.Node("Inner").Computed.Color);
    }

    [Fact]
    public async Task WindowStyleListAndTypeStyleForWindow()
    {
        await using UiHarness harness = await UiHarness.Script("""
            style Dim
              Background: #050505

            window First
              Style: Dim
              Column
                Text "x"

            style for Window
              Opacity: 0.5

            window Second
              Column
                Text "y"
            """);

        await harness.Outline(0);
        await harness.Outline(1);
        Assert.Equal(Color(5, 5, 5), harness.WindowInstance(0).Root.Computed.BackgroundColor);
        Assert.Equal(0.5, harness.WindowInstance(1).Root.Computed.Opacity, 3);
    }

    [Fact]
    public async Task WindowVisualPropertiesReachTheRootNode()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Opacity: 0.8
              CornerRadius: 12
              BorderWidth: 2
              BorderColor: #ff0000
              Padding: 5
              Shadow: Shadow(X: 0, Y: 4, Blur: 10, Spread: 0, Color: #00000066)
              Column
                Text "x"
            """);

        await harness.Outline();
        ComputedStyle style = harness.WindowInstance().Root.Computed;
        Assert.Equal(0.8, style.Opacity, 3);
        Assert.Equal(2, style.BorderWidth, 3);
        Assert.Equal(Color(255, 0, 0), style.BorderColor);
        Assert.Single(style.Shadows);
        Assert.Equal(12, style.CornerRadius.TopLeft, 3);
    }

    [Fact]
    public async Task GradientBackgroundIsApplied()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Row
                  Name: Bar
                  Height: 20
                  Background: LinearGradient(90, #ff0000, [0.5, #00ff00], #0000ff)
            """);

        await harness.Outline();
        Assert.NotNull(harness.Node("Bar").Computed.BackgroundGradient);
    }

    [Fact]
    public async Task DefaultThemeIsDark()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Text "x"
            """);

        Assert.Equal("Dark", harness.Runtime.Themes.Active.Name);
    }

    [Fact]
    public async Task SetThemeLightSwitchesTheWholeLook()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "Light" => UserInterface.SetTheme(Light)
                Button "Dark" => UserInterface.SetTheme(Dark)
            """);

        await harness.Outline();
        SceneColor dark = harness.WindowInstance().Root.Computed.BackgroundColor!.Value;
        await harness.Click("LightButton");
        await harness.Outline();
        Assert.Equal("Light", harness.Runtime.Themes.Active.Name);
        SceneColor light = harness.WindowInstance().Root.Computed.BackgroundColor!.Value;
        Assert.NotEqual(dark, light);
        await harness.Click("DarkButton");
        await harness.Outline();
        Assert.Equal(dark, harness.WindowInstance().Root.Computed.BackgroundColor!.Value);
    }

    [Fact]
    public async Task ThemeTokensAreReadThroughTheThemeGlobal()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Row
                  Name: Swatch
                  Height: 10
                  Background: Theme.Accent
            """);

        await harness.Outline();
        Assert.Equal(harness.Runtime.Themes.Active.Color("Accent"), harness.Node("Swatch").Computed.BackgroundColor);
    }

    [Fact]
    public async Task ThemeBindingsFollowTheActiveTheme()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Row
                  Name: Swatch
                  Height: 10
                  Background: Theme.Background
                Button "Light" => UserInterface.SetTheme(Light)
            """);

        SceneColor dark = harness.Runtime.Themes.Active.Color("Background");
        await harness.Outline();
        Assert.Equal(dark, harness.Node("Swatch").Computed.BackgroundColor);
        await harness.Click("LightButton");
        await harness.Outline();
        Assert.Equal(harness.Runtime.Themes.Active.Color("Background"), harness.Node("Swatch").Computed.BackgroundColor);
        Assert.NotEqual(dark, harness.Node("Swatch").Computed.BackgroundColor);
    }

    [Fact]
    public async Task CustomThemeOverridesTokensAndExtendsALightOrDarkBase()
    {
        await using UiHarness harness = await UiHarness.Script("""
            theme Ocean extends Dark
              Accent: #06b6d4
              Brand: #7c3aed

            window MainWindow
              Column
                Row
                  Name: Swatch
                  Height: 10
                  Background: Theme.Accent
                Row
                  Name: Brand
                  Height: 10
                  Background: Theme.Brand
                Button "Ocean" => UserInterface.SetTheme(Ocean)
            """);

        await harness.Click("OceanButton");
        await harness.Outline();
        Assert.Equal("Ocean", harness.Runtime.Themes.Active.Name);
        Assert.Equal(Color(0x06, 0xb6, 0xd4), harness.Node("Swatch").Computed.BackgroundColor);
        Assert.Equal(Color(0x7c, 0x3a, 0xed), harness.Node("Brand").Computed.BackgroundColor);
    }

    [Fact]
    public async Task CustomThemeDefaultsToExtendingDark()
    {
        await using UiHarness harness = await UiHarness.Script("""
            theme Plain
              Accent: #010101

            window MainWindow
              Column
                Button "Go" => UserInterface.SetTheme(Plain)
            """);

        await harness.Click("GoButton");
        Assert.Equal("Plain", harness.Runtime.Themes.Active.Name);
        Assert.Equal(harness.Runtime.Themes.Active.Parent?.Color("Background"), harness.Runtime.Themes.Active.Color("Background"));
        Assert.Equal("Dark", harness.Runtime.Themes.Active.Parent?.Name);
    }

    [Fact]
    public async Task CustomThemeExtendingLight()
    {
        await using UiHarness harness = await UiHarness.Script("""
            theme Paper extends Light
              Accent: #123123

            window MainWindow
              Column
                Button "Go" => UserInterface.SetTheme(Paper)
            """);

        await harness.Click("GoButton");
        Assert.Equal("Light", harness.Runtime.Themes.Active.Parent?.Name);
    }

    [Fact]
    public async Task ThemeCarriedTypeStylesApplyWhileTheThemeIsActive()
    {
        await using UiHarness harness = await UiHarness.Script("""
            theme Round extends Dark
              style for Button
                CornerRadius: 99

            window MainWindow
              Column
                Button "A"
                Button "Round" => UserInterface.SetTheme(Round)
            """);

        await harness.Outline();
        Assert.NotEqual(99, harness.Node("AButton").Computed.CornerRadius.TopLeft);
        await harness.Click("RoundButton");
        await harness.Outline();
        Assert.Equal(99, harness.Node("AButton").Computed.CornerRadius.TopLeft, 3);
    }

    [Fact]
    public async Task TopLevelTypeStyleBeatsThemeTypeStyle()
    {
        await using UiHarness harness = await UiHarness.Script("""
            theme Round extends Dark
              style for Button
                CornerRadius: 99

            style for Button
              CornerRadius: 3

            window MainWindow
              Column
                Button "A"
                Button "Round" => UserInterface.SetTheme(Round)
            """);

        await harness.Click("RoundButton");
        await harness.Outline();
        Assert.Equal(3, harness.Node("AButton").Computed.CornerRadius.TopLeft, 3);
    }

    [Fact]
    public async Task SetThemeInAnEffectWorksDuringStartup()
    {
        await using UiHarness harness = await UiHarness.Script("""
            theme Ocean extends Dark
              Accent: #06b6d4

            state useOcean = true

            effect => UserInterface.SetTheme(if useOcean then Ocean else Dark)

            window MainWindow
              Column
                Row
                  Name: Swatch
                  Height: 10
                  Background: Theme.Accent
                Button "Toggle" => useOcean = !useOcean
            """);

        await harness.Outline();
        Assert.Equal("Ocean", harness.Runtime.Themes.Active.Name);
        Assert.Equal(Color(0x06, 0xb6, 0xd4), harness.Node("Swatch").Computed.BackgroundColor);
        await harness.Click("ToggleButton");
        Assert.Equal("Dark", harness.Runtime.Themes.Active.Name);
    }

    [Fact]
    public async Task SetThemeWithAnUnknownValueFailsTheHandler()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "Bad" => UserInterface.SetTheme(42)
            """);

        await harness.Click("BadButton");
        Assert.NotEmpty(harness.Failures);
        Assert.Equal("Dark", harness.Runtime.Themes.Active.Name);
    }

    [Fact]
    public async Task UnknownThemeTokenReportsAnErrorWithSuggestions()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Row
                  Height: 10
                  Background: Theme.Acent
            """);

        Assert.Contains(harness.WindowInstance().Errors, error => error.Message.Contains("Accent", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TokenOfAnotherThemeIsEmptyWhileItIsNotActive()
    {
        await using UiHarness harness = await UiHarness.Script("""
            theme Ocean extends Dark
              Brand: #7c3aed

            window MainWindow
              Column
                Row
                  Name: Swatch
                  Height: 10
                  Background: Theme.Brand
                Button "Ocean" => UserInterface.SetTheme(Ocean)
            """);

        await harness.Outline();
        Assert.Empty(harness.WindowInstance().Errors);
        await harness.Click("OceanButton");
        await harness.Outline();
        Assert.Equal(Color(0x7c, 0x3a, 0xed), harness.Node("Swatch").Computed.BackgroundColor);
    }

    [Fact]
    public async Task TransitionAndCursorStylePropertiesAreAccepted()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "A"
                  Transition: 150Milliseconds
                  Cursor: .Pointer
            """);

        await harness.Outline();
        Assert.Empty(harness.WindowInstance().Errors);
        Assert.NotNull(harness.Node("AButton").Computed.Transition);
    }

    [Fact]
    public async Task PaddingForms()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Row
                  Name: One
                  Padding: 4
                Row
                  Name: Two
                  Padding: [2, 6]
                Row
                  Name: Four
                  Padding: [1, 2, 3, 4]
            """);

        await harness.Outline();
        Assert.Equal(4, harness.Node("One").Computed.Padding.Left, 3);
        Assert.Equal(2, harness.Node("Two").Computed.Padding.Top, 3);
        Assert.Equal(6, harness.Node("Two").Computed.Padding.Left, 3);
        Assert.Equal(4, harness.Node("Four").Computed.Padding.Left, 3);
        Assert.Equal(1, harness.Node("Four").Computed.Padding.Top, 3);
    }
}
