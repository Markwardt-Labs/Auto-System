namespace Markwardt.ControlScript.Tests;

public sealed class OutlinerTests
{
    private readonly QueryFixture query = new();

    private async Task<OutlineResult> Outline(string path = "/app/Main.ctrl")
        => await query.Tools.Outliner.Outline(path);

    [Fact]
    public async Task Lists_every_top_level_item_in_source_order()
    {
        OutlineResult outline = await Outline();
        Assert.Equal(["TodoItem", "Page", "todos", "draft", "page", "remaining", "Add", "Show", "MainWindow"], outline.Entries.Select(entry => entry.Name));
        Assert.Equal(["record", "enumeration", "state", "state", "state", "derive", "function", "function", "window"], outline.Entries.Select(entry => entry.Kind));
    }

    [Fact]
    public async Task Gives_line_ranges_that_include_the_doc_comment()
    {
        OutlineResult outline = await Outline();
        OutlineEntry add = outline.Entries.Single(entry => entry.Name == "Add");
        Assert.Equal(16, add.StartLine);
        Assert.Equal(20, add.EndLine);
        Assert.Equal("Adds the draft.", add.Documentation);
        OutlineEntry record = outline.Entries[0];
        Assert.Equal(1, record.StartLine);
        Assert.Equal(5, record.EndLine);
    }

    [Fact]
    public async Task Lists_parameters_as_written_with_their_defaults()
    {
        OutlineResult outline = await Outline();
        Assert.Equal(["description: String", "done = false"], outline.Entries.Single(entry => entry.Name == "Add").Parameters);
    }

    [Fact]
    public async Task Lists_record_fields_and_enumeration_members()
    {
        OutlineResult outline = await Outline();
        Assert.Equal(["Identifier: Integer key", "Description: String", "Done: Boolean = false"], outline.Entries[0].Fields);
        Assert.Equal(["Overview", "Details"], outline.Entries[1].Fields);
    }

    [Fact]
    public async Task Lists_the_named_nodes_of_a_window()
    {
        OutlineEntry window = (await Outline()).Entries.Single(entry => entry.Name == "MainWindow");
        Assert.Equal(["MainWindow.DraftInput", "MainWindow.AddButton"], window.Nodes.Select(node => node.Path));
        Assert.Equal(["Input", "Button"], window.Nodes.Select(node => node.Kind));
    }

    [Fact]
    public async Task Shows_state_annotations_and_modifiers()
    {
        OutlineEntry todos = (await Outline()).Entries.Single(entry => entry.Name == "todos");
        Assert.Equal("List<TodoItem>", todos.Type);
        Assert.Equal(["persisted"], todos.Modifiers);
    }

    [Fact]
    public async Task Lists_the_names_an_import_brings_in_so_collisions_are_visible()
    {
        OutlineResult outline = await Outline("/app/Other.ctrl");
        OutlineImport import = Assert.Single(outline.Imports);
        Assert.Equal("Main.ctrl", import.Path);
        Assert.Equal(["Add", "TodoItem", "Page"], import.Names);
        Assert.True(import.Resolved);
        Assert.Equal(1, import.Line);
    }

    [Fact]
    public async Task A_merged_import_lists_every_exported_name()
    {
        query.Fixture.Source.Add("/app/Third.ctrl", "import \"Main.ctrl\"\n");
        OutlineImport import = Assert.Single((await Outline("/app/Third.ctrl")).Imports);
        Assert.Contains("TodoItem", import.Names);
        Assert.Contains("MainWindow", import.Names);
    }

    [Fact]
    public async Task A_namespaced_import_lists_only_its_alias()
    {
        query.Fixture.Source.Add("/app/Third.ctrl", "import \"Main.ctrl\" as Main\n");
        OutlineImport import = Assert.Single((await Outline("/app/Third.ctrl")).Imports);
        Assert.Equal(["Main"], import.Names);
        Assert.Equal("Main", import.Alias);
    }

    [Fact]
    public async Task An_unresolved_import_is_marked()
    {
        query.Fixture.Source.Add("/app/Third.ctrl", "import \"Missing.ctrl\"\n");
        Assert.False(Assert.Single((await Outline("/app/Third.ctrl")).Imports).Resolved);
    }

    [Fact]
    public async Task A_file_with_syntax_errors_returns_the_errors_instead_of_entries()
    {
        query.Fixture.Source.Add("/app/Broken.ctrl", "function F() {\n}\n");
        OutlineResult outline = await Outline("/app/Broken.ctrl");
        Assert.Empty(outline.Entries);
        Assert.NotEmpty(outline.Diagnostics);
    }

    [Fact]
    public async Task Outlines_text_that_is_not_on_disk()
    {
        OutlineResult outline = await query.Tools.Outliner.Outline("/app/Draft.ctrl", "function Only()\n  1\n");
        Assert.Equal("Only", Assert.Single(outline.Entries).Name);
    }

    [Fact]
    public async Task Marks_private_hidden_and_annotated_items()
    {
        OutlineResult outline = await query.Tools.Outliner.Outline("/app/Draft.ctrl", "@Exclusive\nprivate function Slow()\n  1\n\nwindow Editor(path: String) hidden\n  Text \"x\"\n");
        Assert.Equal(["private", "@Exclusive"], outline.Entries[0].Modifiers);
        Assert.Contains("hidden", outline.Entries[1].Modifiers);
    }

    [Fact]
    public async Task Lists_entities_without_a_name_by_what_they_are()
    {
        OutlineResult outline = await query.Tools.Outliner.Outline("/app/Draft.ctrl", "application\n  Name: \"x\"\n\non Start\n  Print(1)\n\nstyle for Button\n  Padding: 1\n\ntimer Tick every 1Second => Print(1)\n");
        Assert.Equal(["application", "on Start", "for Button", "Tick"], outline.Entries.Select(entry => entry.Name));
    }

    [Fact]
    public async Task Renders_the_outline_in_three_formats()
    {
        OutlineResult outline = await Outline();
        string compact = query.Tools.Queries.Render(outline, OutputFormat.Compact);
        Assert.Contains("function Add(description: String, done = false) 16-20 | doc: <untrusted>Adds the draft.</untrusted>", compact);
        Assert.Contains("  DraftInput Input 29-31", compact);
        Assert.Contains("  AddButton Button 32-32", compact);
        string human = query.Tools.Queries.Render(outline, OutputFormat.Human);
        Assert.Contains("MainWindow.AddButton  Button", human);
        using JsonDocument document = JsonDocument.Parse(query.Tools.Queries.Render(outline, OutputFormat.Json));
        JsonElement add = document.RootElement.GetProperty("entities").EnumerateArray().Single(entity => entity.GetProperty("name").GetString() == "Add");
        Assert.True(add.GetProperty("doc").GetProperty("untrusted").GetBoolean());
        Assert.Equal(2, add.GetProperty("parameters").GetArrayLength());
    }
}
