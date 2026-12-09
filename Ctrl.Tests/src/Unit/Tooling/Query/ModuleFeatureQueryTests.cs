namespace Markwardt.ControlScript.Tests;

public sealed class ModuleFeatureQueryTests
{
    private readonly ToolingFixture fixture = new();

    private readonly string kit = """
        component Card(title: String)
          Column
            Text title
            slot Header
            slot

        style Rounded
          CornerRadius: 8

        theme Ocean extends Dark
          Accent: #06b6d4

        window Confirm(message: String) hidden
          Text message
        """ + "\n";

    private readonly string main = """
        import "Kit.ctrl" as Kit
        import styles from "Kit.ctrl"

        style Pill for Button extends Kit.Rounded

        style for Kit.Card
          Padding: 1

        theme Sea extends Kit.Ocean
          Accent: #000000

        component Wrapper(onPick: (Function(String) -> Boolean)? = null)
          Column
            slot
            slot Footer

        window MainWindow
          Kit.Card("Disks")
            slot Header
              Text "h"
          Button "Go" => DisksCard.Focus()
          Button "Ask" => Kit.Confirm.Ask("sure")

        function Look() => MainWindow.DisksCard
        """ + "\n";

    public ModuleFeatureQueryTests()
        => fixture.Source.Add("/app/Kit.ctrl", kit).Add("/app/Main.ctrl", main);

    private async Task<OutlineResult> Outline()
        => await fixture.Tools.Outliner.Outline("/app/Main.ctrl");

    [Fact]
    public async Task The_script_of_these_tests_is_clean()
        => Assert.Empty((await fixture.Tools.Analyzer.Analyze("/app/Main.ctrl")).Diagnostics);

    [Fact]
    public async Task The_outline_shows_bases_style_requests_slots_and_function_types()
    {
        OutlineResult outline = await Outline();
        Assert.Equal([false, true], outline.Imports.Select(import => import.IsStyleRequest));
        OutlineEntry pill = outline.Entries.Single(entry => entry.Name == "Pill");
        Assert.Equal(("Button", "Kit.Rounded"), (pill.Target, Assert.Single(pill.Extends)));
        Assert.Equal(["Kit.Ocean"], outline.Entries.Single(entry => entry.Name == "Sea").Extends);
        OutlineEntry wrapper = outline.Entries.Single(entry => entry.Name == "Wrapper");
        Assert.Equal(["slot", "slot Footer"], wrapper.Slots);
        Assert.Equal(["onPick: (Function(String) -> Boolean)? = null"], wrapper.Parameters);

        string compact = fixture.Tools.Queries.Render(outline, OutputFormat.Compact);
        Assert.Contains("import styles from \"Kit.ctrl\"\n", compact);
        Assert.Contains("style Pill for Button extends Kit.Rounded ", compact);
        Assert.Contains("style for Kit.Card ", compact);
        Assert.Contains("theme Sea extends Kit.Ocean ", compact);
        Assert.Contains("| slot, slot Footer", compact);
        string human = fixture.Tools.Queries.Render(outline, OutputFormat.Human);
        Assert.Contains("\"Kit.ctrl\" requests its styles", human);
        Assert.Contains("\n  slot Footer\n", human);
        using JsonDocument document = JsonDocument.Parse(fixture.Tools.Queries.Render(outline, OutputFormat.Json));
        Assert.True(document.RootElement.GetProperty("imports")[1].GetProperty("styles").GetBoolean());
        JsonElement entity = document.RootElement.GetProperty("entities").EnumerateArray().Single(item => item.GetProperty("name").GetString() == "Pill");
        Assert.Equal("Button", entity.GetProperty("for").GetString());
        Assert.Equal("Kit.Rounded", entity.GetProperty("extends")[0].GetString());
    }

    [Theory]
    [InlineData("Card", "6,18")]
    [InlineData("Rounded", "4")]
    [InlineData("Ocean", "9")]
    [InlineData("Confirm", "22")]
    public async Task Usages_find_qualified_references(string name, string lines)
    {
        UsageResult usages = await fixture.Tools.Usages.Find("/app/Kit.ctrl", name);
        Assert.Equal(lines, string.Join(',', usages.Usages.Where(usage => usage.File == "/app/Main.ctrl").Select(usage => usage.Line)));
    }

    [Fact]
    public async Task Usages_of_a_qualified_name_are_those_of_the_declaration()
    {
        UsageResult usages = await fixture.Tools.Usages.Find("/app/Main.ctrl", "Kit.Card");
        Assert.True(usages.Found);
        Assert.Contains(usages.Usages, usage => usage.File == "/app/Kit.ctrl" && usage.Kind == ReferenceKind.Declaration);
        Assert.Contains(usages.Usages, usage => usage.File == "/app/Main.ctrl" && usage.Line == 18);
    }

    [Fact]
    public async Task Renaming_a_component_updates_qualified_uses_and_automatic_node_names()
    {
        RenameResult result = await fixture.Tools.Renamer.Rename("/app/Kit.ctrl", "Card", "Panel");
        Assert.True(result.Success, result.Problem + string.Join('\n', result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        Assert.Contains("component Panel(title: String)", result.Files["/app/Kit.ctrl"]);
        string changed = result.Files["/app/Main.ctrl"];
        Assert.Contains("style for Kit.Panel\n", changed);
        Assert.Contains("  Kit.Panel(\"Disks\")\n", changed);
        Assert.Contains("=> DisksPanel.Focus()", changed);
        Assert.Contains("MainWindow.DisksPanel\n", changed);
        Assert.DoesNotContain("Card", changed);
    }

    [Theory]
    [InlineData("Rounded", "Soft", "style Pill for Button extends Kit.Soft")]
    [InlineData("Ocean", "Lake", "theme Sea extends Kit.Lake")]
    [InlineData("Confirm", "Verify", "Kit.Verify.Ask(\"sure\")")]
    public async Task Renaming_updates_bases_and_member_uses(string name, string newName, string expected)
    {
        RenameResult result = await fixture.Tools.Renamer.Rename("/app/Kit.ctrl", name, newName);
        Assert.True(result.Success, result.Problem);
        Assert.Contains(expected, result.Files["/app/Main.ctrl"]);
    }

    [Fact]
    public async Task Renaming_through_a_qualified_name_renames_the_declaration()
    {
        RenameResult result = await fixture.Tools.Renamer.Rename("/app/Main.ctrl", "Kit.Rounded", "Soft");
        Assert.True(result.Success, result.Problem);
        Assert.Contains("style Soft\n", result.Files["/app/Kit.ctrl"]);
        Assert.Contains("extends Kit.Soft", result.Files["/app/Main.ctrl"]);
    }

    [Fact]
    public async Task Show_follows_a_qualified_name_into_its_module()
    {
        ShowResult shown = await fixture.Tools.Shower.Show("/app/Main.ctrl", "Kit.Card", true);
        Assert.True(shown.Found);
        Assert.Equal("/app/Kit.ctrl", shown.File);
        Assert.StartsWith("component Card(title: String)", shown.Text);
        Assert.Contains(shown.Usages, usage => usage.File == "/app/Main.ctrl" && usage.Line == 18);
    }

    [Fact]
    public async Task Show_finds_a_type_style_for_a_qualified_component()
    {
        ShowResult shown = await fixture.Tools.Shower.Show("/app/Main.ctrl", "for Kit.Card");
        Assert.Equal("style for Kit.Card\n  Padding: 1", shown.Text);
    }

    [Fact]
    public async Task Fixes_of_qualified_names_apply()
    {
        string text = "import \"Kit.ctrl\" as Kit\nstyle S extends Kit.Ruonded\n\nwindow W\n  Kit.Crad(\"a\")\n";
        FixResult result = await fixture.Tools.Fixer.Fix("/app/Typo.ctrl", text);
        Assert.Equal("import \"Kit.ctrl\" as Kit\nstyle S extends Kit.Rounded\n\nwindow W\n  Kit.Card(\"a\")\n", result.Text);
    }
}
