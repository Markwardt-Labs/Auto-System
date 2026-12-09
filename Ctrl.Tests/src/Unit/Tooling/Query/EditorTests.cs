namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class EditorTests
{
    private readonly QueryFixture query = new();

    private async Task<EditResult> Edit(EditKind kind, string target, string? text = null, bool force = false)
        => await query.Tools.Editor.Edit("/app/Main.ctrl", new EditOperation { Kind = kind, Target = target, Text = text }, force);

    [Fact]
    public async Task Replaces_a_function_with_the_new_text()
    {
        EditResult result = await Edit(EditKind.Replace, "Add", "/// Adds it.\nfunction Add(description: String, done = false)\n  Print(description)\n");
        Assert.True(result.Success);
        Assert.Contains("/// Adds it.\nfunction Add(description: String, done = false)\n  Print(description)\n\nfunction Show()", result.Text);
        Assert.DoesNotContain("todos.Add(", result.Text);
        Assert.Contains("-  if description == \"\" then return", result.Diff);
    }

    [Fact]
    public async Task Replaces_a_named_node_subtree_at_its_indentation()
    {
        EditResult result = await Edit(EditKind.Replace, "MainWindow.DraftInput", "Input\n  Name: DraftInput\n  Placeholder: \"Type here\"\n  Value <=> draft\n");
        Assert.True(result.Success);
        Assert.Contains("  Input\n    Name: DraftInput\n    Placeholder: \"Type here\"\n    Value <=> draft\n  Button \"Add\"", result.Text);
    }

    [Fact]
    public async Task Inserts_a_function_after_another_with_one_blank_line()
    {
        EditResult result = await Edit(EditKind.InsertAfter, "Add", "function Clear()\n  draft = \"\"\n");
        Assert.True(result.Success);
        Assert.Contains("  draft = \"\"\n\nfunction Clear()\n  draft = \"\"\n\nfunction Show()", result.Text);
    }

    [Fact]
    public async Task Inserts_a_function_before_another()
    {
        EditResult result = await Edit(EditKind.InsertBefore, "Show", "function Clear()\n  draft = \"\"\n");
        Assert.True(result.Success);
        Assert.Contains("function Clear()\n  draft = \"\"\n\nfunction Show()", result.Text);
        Assert.True(result.Text.IndexOf("function Clear", StringComparison.Ordinal) > result.Text.IndexOf("function Add", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Inserts_a_node_after_a_sibling()
    {
        EditResult result = await Edit(EditKind.InsertAfter, "MainWindow.AddButton", "Button \"Clear\" => draft = \"\"");
        Assert.True(result.Success);
        Assert.Contains("  Button \"Add\" => Add(draft)\n  Button \"Clear\" => draft = \"\"\n  Text", result.Text);
    }

    [Fact]
    public async Task Deletes_a_function()
    {
        EditResult result = await Edit(EditKind.Delete, "Show");
        Assert.True(result.Success);
        Assert.DoesNotContain("function Show", result.Text);
        Assert.DoesNotContain("\n\n\n", result.Text);
    }

    [Fact]
    public async Task Deletes_a_named_node()
    {
        EditResult result = await Edit(EditKind.Delete, "MainWindow.AddButton");
        Assert.True(result.Success);
        Assert.DoesNotContain("Button \"Add\"", result.Text);
    }

    [Fact]
    public async Task Deleting_the_only_node_of_a_filled_slot_removes_the_filling_with_it()
    {
        query.Fixture.Source.Add("/app/Main.ctrl", "component Page()\n  Column\n    slot Actions\n    slot\n\nwindow MainWindow\n  Page\n    slot Actions\n      Button \"Add\" => Print(1)\n    Text \"x\"\n");

        EditResult result = await Edit(EditKind.Delete, "MainWindow.AddButton");

        Assert.True(result.Success);
        Assert.EndsWith("window MainWindow\n  Page\n    Text \"x\"\n", result.Text);
    }

    [Fact]
    public async Task Sets_an_existing_window_property()
    {
        EditResult result = await Edit(EditKind.Set, "MainWindow.Title", "\"Tasks\"");
        Assert.True(result.Success);
        Assert.Contains("  Title: \"Tasks\"\n", result.Text);
        Assert.Equal(QueryFixture.Main.Replace("\"Todos\"", "\"Tasks\"", StringComparison.Ordinal), result.Text);
    }

    [Fact]
    public async Task Adds_a_property_that_is_not_there_yet()
    {
        EditResult result = await Edit(EditKind.Set, "MainWindow.DraftInput.Placeholder", "\"Type\"");
        Assert.True(result.Success);
        Assert.Contains("    Placeholder: \"Type\"\n", result.Text);
    }

    [Fact]
    public async Task Adds_the_first_property_to_a_node_without_a_body()
    {
        EditResult result = await Edit(EditKind.Set, "MainWindow.AddButton.Variant", ".Primary");
        Assert.True(result.Success);
        Assert.Contains("  Button \"Add\" => Add(draft)\n    Variant: .Primary\n", result.Text);
    }

    [Fact]
    public async Task Sets_a_property_of_the_application_block()
    {
        query.Fixture.Source.Add("/app/App.ctrl", "application\n  Name: \"One\"\n");
        EditResult result = await query.Tools.Editor.Edit("/app/App.ctrl", new EditOperation { Kind = EditKind.Set, Target = "application.Name", Text = "\"Two\"" });
        Assert.Equal("application\n  Name: \"Two\"\n", result.Text);
    }

    [Fact]
    public async Task Refuses_an_edit_that_introduces_an_error_and_leaves_the_text_alone()
    {
        EditResult result = await Edit(EditKind.Replace, "Add", "function Add(description: String, done = false)\n  Print(missing)\n");
        Assert.False(result.Success);
        Assert.Equal(QueryFixture.Main, result.Text);
        Assert.Equal("E0201", Assert.Single(result.Introduced).Code);
        Assert.Contains("introduce 1 error", result.Problem);
    }

    [Fact]
    public async Task Writes_an_edit_that_introduces_an_error_when_forced()
    {
        EditResult result = await Edit(EditKind.Replace, "Add", "function Add(description: String, done = false)\n  Print(missing)\n", force: true);
        Assert.True(result.Success);
        Assert.True(result.Forced);
        Assert.Contains("Print(missing)", result.Text);
    }

    [Fact]
    public async Task Refuses_an_edit_that_does_not_parse()
    {
        EditResult result = await Edit(EditKind.Replace, "Add", "function Add( {\n");
        Assert.False(result.Success);
        Assert.Contains("does not parse", result.Problem);
        Assert.Equal(QueryFixture.Main, result.Text);
    }

    [Fact]
    public async Task Refuses_a_property_edit_that_names_a_property_the_widget_lacks()
    {
        EditResult result = await Edit(EditKind.Set, "MainWindow.Title", "\"ok\"");
        Assert.True(result.Success);
        EditResult bad = await Edit(EditKind.Set, "MainWindow.DraftInput.Colour", "#fff");
        Assert.False(bad.Success);
        Assert.Equal("E0204", Assert.Single(bad.Introduced).Code);
    }

    [Fact]
    public async Task An_edit_may_leave_existing_errors_in_place()
    {
        query.Fixture.Source.Add("/app/Existing.ctrl", "function A()\n  Print(missing)\n\nfunction B()\n  Print(1)\n");
        EditResult result = await query.Tools.Editor.Edit("/app/Existing.ctrl", new EditOperation { Kind = EditKind.Replace, Target = "B", Text = "function B()\n  Print(2)\n" });
        Assert.True(result.Success);
        Assert.Contains("Print(2)", result.Text);
    }

    [Fact]
    public async Task Refuses_an_unknown_target_with_candidates()
    {
        EditResult result = await Edit(EditKind.Delete, "Ad");
        Assert.False(result.Success);
        Assert.Contains("Add", result.Candidates);
        Assert.Contains("'Ad' is not declared", result.Problem);
    }

    [Fact]
    public async Task Refuses_an_unknown_node_with_candidates()
    {
        EditResult result = await Edit(EditKind.Delete, "MainWindow.AddButon");
        Assert.False(result.Success);
        Assert.Contains("MainWindow.AddButton", result.Candidates);
    }

    [Fact]
    public async Task Refuses_replacement_without_text()
        => Assert.Contains("needs new text", (await Edit(EditKind.Replace, "Add", "  ")).Problem);

    [Fact]
    public async Task Refuses_a_multiline_property_value()
        => Assert.Contains("one line", (await Edit(EditKind.Set, "MainWindow.Title", "\"a\nb\"")).Problem);

    [Fact]
    public async Task Refuses_set_without_a_property()
        => Assert.Contains("set needs a target", (await Edit(EditKind.Set, "MainWindow", "1")).Problem);

    [Fact]
    public async Task Refuses_set_on_a_target_that_has_no_properties()
        => Assert.Contains("no properties", (await Edit(EditKind.Set, "Add.Title", "\"x\"")).Problem);

    [Fact]
    public async Task Refuses_to_edit_a_file_with_syntax_errors()
    {
        query.Fixture.Source.Add("/app/Broken.ctrl", "function F() {\n}\n");
        EditResult result = await query.Tools.Editor.Edit("/app/Broken.ctrl", new EditOperation { Kind = EditKind.Delete, Target = "F" });
        Assert.False(result.Success);
        Assert.Contains("syntax errors", result.Problem);
    }

    [Fact]
    public async Task Refuses_a_file_that_cannot_be_read()
    {
        EditResult result = await query.Tools.Editor.Edit("/app/Nothing.ctrl", new EditOperation { Kind = EditKind.Delete, Target = "F" });
        Assert.False(result.Success);
        Assert.Contains("cannot read", result.Problem);
    }

    [Fact]
    public async Task Formats_the_result()
    {
        EditResult result = await Edit(EditKind.InsertAfter, "Add", "function Clear()\n      draft = \"\"\n");
        Assert.Contains("function Clear()\n  draft = \"\"\n", result.Text);
    }

    [Fact]
    public async Task Edits_text_that_is_not_on_disk()
    {
        EditResult result = await query.Tools.Editor.Edit("/app/Draft.ctrl", "function A()\n  1\n", new EditOperation { Kind = EditKind.Replace, Target = "A", Text = "function A()\n  2" });
        Assert.Equal("function A()\n  2\n", result.Text);
    }

    [Fact]
    public async Task An_unchanged_replacement_has_an_empty_diff()
    {
        EditResult result = await Edit(EditKind.Set, "MainWindow.Title", "\"Todos\"");
        Assert.True(result.Success);
        Assert.Equal(string.Empty, result.Diff);
        Assert.Equal("no change", query.Tools.Queries.Render(result, OutputFormat.Compact));
    }

    [Fact]
    public async Task Renders_success_refusal_and_json()
    {
        EditResult ok = await Edit(EditKind.Set, "MainWindow.Title", "\"Tasks\"");
        Assert.Equal("edited", query.Tools.Queries.Render(ok, OutputFormat.Compact));
        Assert.Contains("+  Title: \"Tasks\"", query.Tools.Queries.Render(ok, OutputFormat.Human));
        EditResult refused = await Edit(EditKind.Replace, "Add", "function Add(description: String, done = false)\n  Print(missing)\n");
        Assert.Contains("E0201", query.Tools.Queries.Render(refused, OutputFormat.Compact));
        using JsonDocument document = JsonDocument.Parse(query.Tools.Queries.Render(refused, OutputFormat.Json));
        Assert.False(document.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal("E0201", document.RootElement.GetProperty("diagnostics")[0].GetProperty("code").GetString());
    }
}
