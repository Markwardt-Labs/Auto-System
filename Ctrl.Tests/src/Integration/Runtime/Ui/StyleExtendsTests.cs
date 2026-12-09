namespace Markwardt.ControlScript.Tests;

public sealed class StyleExtendsTests
{
    private async Task<SceneNode> Styled(UiHarness harness, string name = "GoButton")
    {
        await harness.Outline();
        return harness.Node(name);
    }

    [Fact]
    public async Task ANullValueKeepsTheBaseValueAlsoWhenABindingChanges()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state loud = false

            style Base
              Background: #ff0000

            style Silent extends Base
              Background: null

            style Bound extends Base
              Background: if loud then #00ff00 else null

            window MainWindow
              Column
                Button "One"
                  Style: Silent
                Button "Two"
                  Style: Bound
                Button "Shout" => loud = !loud
            """);
        Assert.Equal(SceneColor.Parse("#ff0000"), (await Styled(harness, "OneButton")).Computed.BackgroundColor);
        Assert.Equal(SceneColor.Parse("#ff0000"), (await Styled(harness, "TwoButton")).Computed.BackgroundColor);
        await harness.Click("ShoutButton");
        Assert.Equal(SceneColor.Parse("#00ff00"), (await Styled(harness, "TwoButton")).Computed.BackgroundColor);
        await harness.Click("ShoutButton");
        Assert.Equal(SceneColor.Parse("#ff0000"), (await Styled(harness, "TwoButton")).Computed.BackgroundColor);
    }

    [Fact]
    public async Task ALaterBaseWinsEvenOverASharedAncestor()
    {
        await using UiHarness harness = await UiHarness.Script("""
            style Root
              Background: #010101

            style First extends Root
              Background: #020202

            style Second extends Root
              Color: #030303

            style Both extends First, Second

            window MainWindow
              Column
                Button "Go"
                  Style: Both
            """);
        Assert.Equal(SceneColor.Parse("#010101"), (await Styled(harness)).Computed.BackgroundColor);
    }

    [Fact]
    public async Task BasesApplyInOrderWithTheOwnItemsOnTopAndBlocksMergePropertyByProperty()
    {
        await using UiHarness harness = await UiHarness.Modules("""
            style Rounded
              CornerRadius: 8
              BorderWidth: 1
              Padding: 4
              Hover
                Opacity: 0.9
                BorderWidth: 5

            style Loud
              BorderWidth: 2
              BorderColor: #010101

            style Primary for Button extends Rounded, Loud
              Background: #020202
              PaddingTop: 9
              Hover
                Color: #030303

            style Danger extends Primary
              Background: #040404

            window MainWindow
              Column
                Button "Go"
                  Style: Danger
            """);
        SceneNode button = await Styled(harness);
        Assert.Equal(8, button.Computed.CornerRadius.TopLeft);
        Assert.Equal(2, button.Computed.BorderWidth);
        Assert.Equal(SceneColor.Parse("#010101"), button.Computed.BorderColor);
        Assert.Equal(SceneColor.Parse("#040404"), button.Computed.BackgroundColor);
        Assert.Equal(9, button.Computed.Padding.Top);
        Assert.Equal(4, button.Computed.Padding.Left);
        await harness.Inject(0, window => window.InjectPointerMove(button.Bounds.X + 5, button.Bounds.Y + 5));
        button = await Styled(harness);
        Assert.Equal(0.9, button.Computed.Opacity);
        Assert.Equal(5, button.Computed.BorderWidth);
        Assert.Equal(SceneColor.Parse("#030303"), button.Computed.Color);
        Assert.Equal("Button", harness.Runtime.Themes.ResolveStyle(harness.Program.Entry.Scope.FindLocal("Danger")!.Read()).Target!.ToString());
    }

    [Fact]
    public async Task PartBlocksMergeAndAStyleWithOnlyBasesNeedsNoBody()
    {
        await using UiHarness harness = await UiHarness.Modules("""
            style Base for Slider
              Track
                Height: 4
                Background: #010101
              Thumb
                Width: 16

            style Fancy for Slider extends Base
              Track
                Background: #020202

            style Same extends Fancy

            window MainWindow
              Column
                Slider
                  Name: Level
                  Style: Same
            """);
        SceneNode slider = await Styled(harness, "Level");
        Assert.Equal(SceneColor.Parse("#020202"), slider.Computed.Parts["Track"].BackgroundColor);
        Assert.Equal((SceneLength)4, slider.Computed.Parts["Track"].Height);
        Assert.Equal((SceneLength)16, slider.Computed.Parts["Thumb"].Width);
    }

    [Fact]
    public async Task ABaseIsEvaluatedWhereItWasDeclaredAndStaysReactive()
    {
        string kit = """
            constant edge = 6
            state glow = #101010

            function Brighten()
              glow = #202020

            style Edged
              BorderWidth: edge
              BorderColor: glow
              Background: Theme.Accent
              PaddingTop: 1
            """;
        await using UiHarness harness = await UiHarness.Modules("""
            import "Kit" as Kit

            constant edge = 99
            state wide = 3

            style Mine extends Kit.Edged
              Padding: wide

            style for Button extends Kit.Edged

            theme Pink
              Accent: #ff00ff

            window MainWindow
              Column
                Button "Go"
                  on Click
                    Kit.Brighten()
                    wide = 7
                    UserInterface.SetTheme(Pink)
                Text "plain"
                  Style: Mine
            """, ("Kit", kit));
        SceneNode text = await Styled(harness, "PlainText");
        Assert.Equal(6, text.Computed.BorderWidth);
        Assert.Equal(SceneColor.Parse("#101010"), text.Computed.BorderColor);
        Assert.Equal(3, text.Computed.Padding.Top);
        Assert.Equal(6, harness.Node("GoButton").Computed.BorderWidth);
        await harness.Click("GoButton");
        text = await Styled(harness, "PlainText");
        Assert.Equal(SceneColor.Parse("#202020"), text.Computed.BorderColor);
        Assert.Equal(SceneColor.Parse("#ff00ff"), text.Computed.BackgroundColor);
        Assert.Equal(7, text.Computed.Padding.Top);
    }

    [Fact]
    public async Task AnEarlierPropertyThatChangesDoesNotOverrideALaterOne()
    {
        await using UiHarness harness = await UiHarness.Modules("""
            state wide = 3

            style Padded
              Padding: wide

            style Top extends Padded
              PaddingTop: 1

            window MainWindow
              Column
                Button "Go" => wide = 12
                  Style: Top
            """);
        await harness.Click("GoButton");
        SceneNode button = await Styled(harness);
        Assert.Equal(12, button.Computed.Padding.Left);
        Assert.Equal(1, button.Computed.Padding.Top);
    }

    [Fact]
    public async Task LocalStylesAndThemeStylesCanExtend()
    {
        await using UiHarness harness = await UiHarness.Modules("""
            style Shared
              BorderWidth: 2

            theme Mine
              style for Text extends Shared
                Color: #050505

            window MainWindow
              style Near extends Shared
                Opacity: 0.5

              style Nearer extends Near
                Width: 90

              Column
                Button "Go" => UserInterface.SetTheme(Mine)
                  Style: Nearer
                Text "plain"
            """);
        SceneNode button = await Styled(harness);
        Assert.Equal(2, button.Computed.BorderWidth);
        Assert.Equal(0.5, button.Computed.Opacity);
        Assert.Equal(90, button.Bounds.Width);
        await harness.Click("GoButton");
        SceneNode text = await Styled(harness, "PlainText");
        Assert.Equal(2, text.Computed.BorderWidth);
        Assert.Equal(SceneColor.Parse("#050505"), text.Computed.Color);
    }

    [Theory]
    [InlineData("style A extends B\nstyle B extends A\n", "A cycle of style bases: A -> B -> A", "CycleError")]
    [InlineData("style A extends A\n", "A cycle of style bases: A -> A", "CycleError")]
    [InlineData("style A extends Nope\n", "extends 'Nope', which does not exist", "ReferenceError")]
    [InlineData("function B()\n  null\nstyle A extends B\n", "not a named style", "TypeError")]
    [InlineData("style B for Text\n  Width: 1\nstyle A for Button extends B\n", "cannot extend 'B', which is for Text", "ValueError")]
    [InlineData("style B for Text\n  Width: 1\nstyle C for Button\n  Width: 1\nstyle A extends B, C\n", "cannot extend 'C', which is for Button", "ValueError")]
    public async Task AWrongBaseIsAClearError(string styles, string message, string kind)
    {
        await using UiHarness harness = await UiHarness.Modules(styles + "\nwindow MainWindow\n  Column\n    Button \"Go\"\n      Style: A\n");
        Assert.Contains(message, await harness.Outline());
        ScriptException error = Assert.Throws<ScriptException>(() => harness.Runtime.Themes.ResolveStyle(harness.Program.Entry.Scope.FindLocal("A")!.Read()));
        Assert.Equal(kind, error.Error.Kind.Name);
    }

    [Fact]
    public async Task AThemeThatExtendsItselfIsAClearError()
    {
        await using UiHarness harness = await UiHarness.Modules("theme A extends B\n  CornerRadius: 1\ntheme B extends A\n  CornerRadius: 2\n\nwindow MainWindow\n  Column\n    Button \"Go\" => UserInterface.SetTheme(A)\n");
        await harness.Click("GoButton");
        Assert.Contains("extends itself", Assert.Single(harness.WindowInstance().Errors).Message);
    }
}
