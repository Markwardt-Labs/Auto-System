namespace Markwardt.ControlScript.Tests;

public sealed class RenamerTests
{
    private readonly QueryFixture query = new();

    private async Task<RenameResult> Rename(string oldName, string newName, string path = "/app/Main.ctrl")
        => await query.Tools.Renamer.Rename(path, oldName, newName);

    [Fact]
    public async Task Renames_a_function_in_its_file_and_in_every_importer()
    {
        RenameResult result = await Rename("Add", "Append");
        Assert.True(result.Success);
        Assert.Equal(["/app/Main.ctrl", "/app/Other.ctrl"], result.Files.Keys.Order());
        Assert.Contains("function Append(description: String, done = false)", result.Files["/app/Main.ctrl"]);
        Assert.Contains("Button \"Add\" => Append(draft)", result.Files["/app/Main.ctrl"]);
        Assert.Contains("import Append, TodoItem, Page from \"Main.ctrl\"", result.Files["/app/Other.ctrl"]);
        Assert.Contains("  Append(\"x\", done: true)", result.Files["/app/Other.ctrl"]);
        Assert.Equal(4, result.Occurrences);
    }

    [Fact]
    public async Task Leaves_strings_and_comments_alone()
    {
        RenameResult result = await Rename("Add", "Append");
        Assert.Contains("Button \"Add\"", result.Files["/app/Main.ctrl"]);
        Assert.Contains("/// Adds the draft.", result.Files["/app/Main.ctrl"]);
    }

    [Fact]
    public async Task Renaming_a_state_adds_formerly_so_saved_data_carries_over()
    {
        RenameResult result = await Rename("todos", "items");
        Assert.True(result.Success);
        Assert.Contains("state items: List<TodoItem> = [] persisted formerly todos", result.Files["/app/Main.ctrl"]);
        Assert.Contains("derive remaining = items.Where(!_.Done).Length", result.Files["/app/Main.ctrl"]);
    }

    [Fact]
    public async Task Formerly_goes_before_secret()
    {
        query.Fixture.Source.Add("/app/Secret.ctrl", "state token = \"\" secret\n");
        RenameResult result = await Rename("token", "password", "/app/Secret.ctrl");
        Assert.Equal("state password = \"\" formerly token secret\n", result.Files["/app/Secret.ctrl"]);
    }

    [Fact]
    public async Task An_existing_formerly_is_replaced_by_the_name_that_was_renamed()
    {
        query.Fixture.Source.Add("/app/Moved.ctrl", "state items = 0 persisted formerly list\n");
        RenameResult result = await Rename("items", "tasks", "/app/Moved.ctrl");
        Assert.Equal("state tasks = 0 persisted formerly items\n", result.Files["/app/Moved.ctrl"]);
    }

    [Fact]
    public async Task Renames_a_record_field_in_patterns_arguments_and_member_reads()
    {
        RenameResult result = await Rename("TodoItem.Done", "Finished");
        Assert.True(result.Success);
        string main = result.Files["/app/Main.ctrl"];
        Assert.Contains("  Finished: Boolean = false", main);
        Assert.Contains("todos.Where(!_.Finished)", main);
        Assert.Contains("Description: description, Finished: done)", main);
        Assert.Contains("Print(item.Finished, Page.Details)", result.Files["/app/Other.ctrl"]);
    }

    [Fact]
    public async Task Renames_an_enumeration_member_including_shorthand_and_patterns()
    {
        query.Fixture.Source.Add("/app/Shorthand.ctrl", "import Page from \"Main.ctrl\"\n\nstate current: Page = .Overview\n");
        RenameResult result = await Rename("Page.Overview", "Summary");
        Assert.True(result.Success);
        Assert.Contains("  Summary\n", result.Files["/app/Main.ctrl"]);
        Assert.Contains("state page = Page.Summary", result.Files["/app/Main.ctrl"]);
        Assert.Contains("Page.Summary => Print(1)", result.Files["/app/Main.ctrl"]);
        Assert.Contains("state current: Page = .Summary", result.Files["/app/Shorthand.ctrl"]);
    }

    [Fact]
    public async Task Renames_a_named_node_in_place()
    {
        RenameResult result = await Rename("MainWindow.DraftInput", "EntryBox");
        Assert.Contains("    Name: EntryBox", result.Files["/app/Main.ctrl"]);
    }

    [Fact]
    public async Task Renaming_an_automatically_named_node_adds_a_name_property()
    {
        RenameResult result = await Rename("MainWindow.AddButton", "SaveButton");
        Assert.True(result.Success);
        Assert.Contains("  Button \"Add\" => Add(draft)\n    Name: SaveButton\n", result.Files["/app/Main.ctrl"]);
    }

    [Fact]
    public async Task Renames_a_parameter_and_the_named_arguments_that_use_it()
    {
        RenameResult result = await Rename("Add.done", "finished");
        Assert.True(result.Success);
        Assert.Contains("function Add(description: String, finished = false)", result.Files["/app/Main.ctrl"]);
        Assert.Contains("Done: finished)", result.Files["/app/Main.ctrl"]);
        Assert.Contains("Add(\"x\", finished: true)", result.Files["/app/Other.ctrl"]);
    }

    [Fact]
    public async Task Is_scope_aware_and_leaves_other_names_alone()
    {
        query.Fixture.Source.Add("/app/Local.ctrl", "state count = 0\n\nfunction Show()\n  let count = 5\n  Print(count)\n\nfunction Bump()\n  count += 1\n");
        RenameResult result = await Rename("count", "total", "/app/Local.ctrl");
        Assert.Equal("state total = 0 formerly count\n\nfunction Show()\n  let count = 5\n  Print(count)\n\nfunction Bump()\n  total += 1\n", result.Files["/app/Local.ctrl"]);
    }

    [Fact]
    public async Task Renaming_a_value_used_as_a_map_shorthand_keeps_the_key()
    {
        query.Fixture.Source.Add("/app/Keys.ctrl", "constant mount = \"/\"\n\nfunction Main()\n  Print(Map(mount, size: 1))\n");
        RenameResult result = await Rename("mount", "volume", "/app/Keys.ctrl");
        Assert.True(result.Success);
        Assert.Equal("constant volume = \"/\"\n\nfunction Main()\n  Print(Map(mount: volume, size: 1))\n", result.Files["/app/Keys.ctrl"]);
    }

    [Fact]
    public async Task Renaming_a_binding_used_as_a_map_pattern_shorthand_keeps_the_key()
    {
        query.Fixture.Source.Add("/app/Patterns.ctrl", "constant Map(name, size: width) = Map(name: \"a\", size: 1)\n");
        RenameResult result = await Rename("name", "title", "/app/Patterns.ctrl");
        Assert.True(result.Success);
        Assert.Equal("constant Map(name: title, size: width) = Map(name: \"a\", size: 1)\n", result.Files["/app/Patterns.ctrl"]);
    }

    [Fact]
    public async Task Refuses_a_name_that_is_already_declared()
    {
        RenameResult result = await Rename("Add", "Show");
        Assert.False(result.Success);
        Assert.Contains("'Show' is already declared in Main.ctrl", result.Problem);
        Assert.Empty(result.Files);
    }

    [Fact]
    public async Task Refuses_a_name_that_collides_in_an_importing_file()
    {
        query.Fixture.Source.Add("/app/Other.ctrl", QueryFixture.Other + "\nfunction Append()\n  1\n");
        RenameResult result = await Rename("Add", "Append");
        Assert.False(result.Success);
        Assert.Contains("Other.ctrl", result.Problem);
    }

    [Fact]
    public async Task Refuses_a_built_in_name_for_the_new_name()
    {
        RenameResult result = await Rename("Add", "Path");
        Assert.False(result.Success);
        Assert.Contains("built-in", result.Problem);
    }

    [Fact]
    public async Task Refuses_to_rename_a_built_in()
    {
        RenameResult result = await Rename("Path", "Folder");
        Assert.False(result.Success);
        Assert.Contains("'Path' is a built-in and cannot be renamed", result.Problem);
    }

    [Fact]
    public async Task Refuses_a_member_name_that_already_exists_on_the_record()
    {
        RenameResult result = await Rename("TodoItem.Done", "Description");
        Assert.False(result.Success);
        Assert.Contains("already has a member named 'Description'", result.Problem);
    }

    [Fact]
    public async Task Refuses_a_field_name_that_is_a_record_method()
    {
        RenameResult result = await Rename("TodoItem.Done", "With");
        Assert.False(result.Success);
    }

    [Fact]
    public async Task Refuses_a_parameter_name_that_is_used_inside_the_function()
    {
        query.Fixture.Source.Add("/app/Shadow.ctrl", "function Add(first, second)\n  constant total = first + second\n  total\n");
        RenameResult result = await Rename("Add.first", "total", "/app/Shadow.ctrl");
        Assert.False(result.Success);
        Assert.Contains("already used inside 'Add'", result.Problem);
    }

    [Fact]
    public async Task Refuses_a_value_name_that_would_capture_uses_as_a_local_elsewhere()
    {
        query.Fixture.Source.Add("/app/Capture.ctrl", "state count = 0\n\nfunction Show()\n  let total = 5\n  Print(total, count)\n");
        RenameResult result = await Rename("count", "total", "/app/Capture.ctrl");
        Assert.False(result.Success);
        Assert.Contains("capture", result.Problem);
    }

    [Fact]
    public async Task Refuses_wrong_casing_for_the_kind_of_name()
    {
        Assert.Contains("must start with an uppercase letter", (await Rename("Add", "append")).Problem);
        Assert.Contains("must start with a lowercase letter", (await Rename("draft", "Draft")).Problem);
        Assert.Contains("must start with an uppercase letter", (await Rename("TodoItem.Done", "finished")).Problem);
    }

    [Fact]
    public async Task Refuses_reserved_words_and_invalid_names()
    {
        Assert.Contains("reserved word", (await Rename("draft", "from")).Problem);
        Assert.Contains("not a valid name", (await Rename("draft", "two words")).Problem);
        Assert.Contains("not a valid name", (await Rename("draft", "_")).Problem);
        Assert.Contains("not a valid name", (await Rename("draft", "1st")).Problem);
    }

    [Fact]
    public async Task Refuses_the_same_name()
        => Assert.Contains("same", (await Rename("Add", "Add")).Problem);

    [Fact]
    public async Task Refuses_an_unknown_name_with_candidates()
    {
        RenameResult result = await Rename("Ad", "Append");
        Assert.False(result.Success);
        Assert.Contains("Add", result.Candidates);
    }

    [Fact]
    public async Task Reports_member_uses_on_untyped_values_that_it_did_not_change()
    {
        query.Fixture.Source.Add("/app/Loose.ctrl", "import TodoItem from \"Main.ctrl\"\n\nfunction Main(value)\n  Print(value.Done)\n");
        RenameResult result = await Rename("TodoItem.Done", "Finished");
        Assert.True(result.Success);
        Assert.Contains(result.Uncertain, usage => usage.File == "/app/Loose.ctrl" && usage.Line == 4);
        Assert.DoesNotContain("/app/Loose.ctrl", result.Files.Keys);
    }

    [Fact]
    public async Task Importers_with_syntax_errors_are_reported_as_skipped()
    {
        query.Fixture.Source.Add("/app/Broken.ctrl", "import \"Main.ctrl\"\nfunction F() {\n}\n");
        RenameResult result = await Rename("Add", "Append");
        Assert.Contains("/app/Broken.ctrl", result.Skipped);
    }

    [Fact]
    public async Task Keeps_the_original_texts_for_diffs()
    {
        RenameResult result = await Rename("Add", "Append");
        Assert.Equal(QueryFixture.Main, result.Originals["/app/Main.ctrl"]);
        string output = query.Tools.Queries.Render(result, OutputFormat.Human);
        Assert.Contains("-function Add(description: String, done = false)", output);
        Assert.Contains("+function Append(description: String, done = false)", output);
        Assert.EndsWith("renamed 4 places in 2 files", output);
    }

    [Fact]
    public async Task Renders_a_refusal_and_json()
    {
        RenameResult refused = await Rename("Add", "Show");
        Assert.StartsWith("'Show' is already declared", query.Tools.Queries.Render(refused, OutputFormat.Compact));
        using JsonDocument document = JsonDocument.Parse(query.Tools.Queries.Render(await Rename("Add", "Append"), OutputFormat.Json));
        Assert.True(document.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal(2, document.RootElement.GetProperty("files").GetArrayLength());
        Assert.Contains("+function Append", document.RootElement.GetProperty("files")[0].GetProperty("diff").GetString());
    }

    [Fact]
    public async Task The_renamed_files_analyze_without_new_errors()
    {
        RenameResult result = await Rename("TodoItem.Done", "Finished");
        AnalysisResult analysis = await query.Tools.Analyzer.Analyze("/app/Other.ctrl", new AnalysisOptions { Overlays = result.Files });
        Assert.Empty(analysis.Diagnostics);
    }
}
