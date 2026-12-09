namespace Markwardt.ControlScript.Tests;

public sealed class QualifiedNameTests
{
    private readonly string kit = """
        constant heading = "from the kit"

        component Card(title: String)
          Column
            Text title
            Text heading
            slot

        style for Card
          Background: #aa0000

        theme Ocean
          Accent: #06b6d4
        """;

    private SceneNode[] Cards(UiHarness harness)
        => [.. harness.WindowInstance().Root.Descendants().Where(node => node.ComponentName == "Card")];

    [Fact]
    public async Task AQualifiedNodeLineInstantiatesTheImportedComponentInItsOwnModule()
    {
        await using UiHarness harness = await UiHarness.Modules("""
            import "Kit" as Kit

            constant heading = "from main"

            window MainWindow
              Column
                Kit.Card("Disks")
                  Text heading
            """, ("Kit", kit));
        string outline = await harness.Outline();
        Assert.Contains("from the kit", outline);
        Assert.Contains("from main", outline);
        Assert.Equal("DisksCard", Assert.Single(Cards(harness)).Name);
        Assert.Same(Cards(harness)[0], harness.Node("DisksCard"));
        Assert.Equal("/app/Kit.ctrl", Assert.Single(Cards(harness)[0].Components).Module);
    }

    [Fact]
    public async Task ComponentsAreNamedFromTheirLabelInTreeOrderAndAnExplicitNameWins()
    {
        await using UiHarness harness = await UiHarness.Modules("""
            import "Kit" as Kit
            import Card as Panel from "Kit"

            window MainWindow
              Column
                Kit.Card("A")
                  Kit.Card("A")
                Panel(title: "B")
                Kit.Card("C")
                  Name: Chosen
                Button "Read" => Chosen.Focus()
            """, ("Kit", kit));
        await harness.Outline();
        Assert.Equal(["ACard", "ACard2", "BPanel", "Chosen"], Cards(harness).Select(node => node.Name));
        Assert.Same(Cards(harness)[0], harness.Node("ACard"));
        Assert.Same(Cards(harness)[3], harness.Node("Chosen"));
    }

    [Fact]
    public async Task ATypeStyleForAQualifiedComponentTargetsThatComponentOnly()
    {
        await using UiHarness harness = await UiHarness.Modules("""
            import "Kit" as Kit
            import "Other" as Other

            style for Kit.Card
              BorderWidth: 3

            style Wide for Kit.Card
              Width: 250

            component Card(title: String)
              Column
                Text title

            style for Card
              BorderWidth: 7

            window MainWindow
              Column
                Kit.Card("kit")
                  Style: Wide
                Card("local")
                Other.Card("other")
            """, ("Kit", kit), ("Other", "component Card(title: String)\n  Column\n    Text title\n"));
        await harness.Outline();
        Assert.Equal(3, harness.Node("KitCard").Computed.BorderWidth);
        Assert.Equal(250, harness.Node("KitCard").Bounds.Width);
        Assert.Equal(7, harness.Node("LocalCard").Computed.BorderWidth);
        Assert.Equal(0, harness.Node("OtherCard").Computed.BorderWidth);
        Assert.NotEqual(SceneColor.Parse("#aa0000"), harness.Node("KitCard").Computed.BackgroundColor);
    }

    [Fact]
    public async Task AComponentWhoseRootIsAnotherComponentIsATargetOfBothTypeStyles()
    {
        await using UiHarness harness = await UiHarness.Modules("""
            import "Kit" as Kit

            component Special
              Kit.Card("special")

            style for Kit.Card
              BorderWidth: 3

            style for Special
              Opacity: 0.5

            window MainWindow
              Column
                Special
                  Name: Mine
            """, ("Kit", kit));
        await harness.Outline();
        Assert.Equal(3, harness.Node("Mine").Computed.BorderWidth);
        Assert.Equal(0.5, harness.Node("Mine").Computed.Opacity);
    }

    [Fact]
    public async Task AThemeExtendsAQualifiedTheme()
    {
        await using UiHarness harness = await UiHarness.Modules("""
            import "Kit" as Kit

            theme Deep extends Kit.Ocean
              CornerRadius: 11

            state accent = ""

            window MainWindow
              Column
                Button "Go"
                  Background: Theme.Accent
                  on Click => UserInterface.SetTheme(Deep)
            """, ("Kit", kit));
        await harness.Click("GoButton");
        await harness.Outline();
        Assert.Equal("Deep", harness.Runtime.Themes.Active.Name);
        Assert.Equal(SceneColor.Parse("#06b6d4"), harness.Node("GoButton").Computed.BackgroundColor);
    }

    [Fact]
    public async Task AMissingQualifiedMemberShowsAnErrorInPlaceOfTheNode()
    {
        await using UiHarness harness = await UiHarness.Modules("import \"Kit\" as Kit\n\nwindow MainWindow\n  Column\n    Kit.Crad(\"x\")\n", ("Kit", kit));
        Assert.Contains("'Kit.Crad' is neither a widget nor a component", await harness.Outline());
    }
}
