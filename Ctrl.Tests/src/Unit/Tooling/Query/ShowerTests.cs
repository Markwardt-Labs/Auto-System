namespace Markwardt.ControlScript.Tests;

public sealed class ShowerTests
{
    private readonly QueryFixture query = new();

    private async Task<ShowResult> Show(string name, bool withUsages = false)
        => await query.Tools.Shower.Show("/app/Main.ctrl", name, withUsages);

    [Fact]
    public async Task Prints_a_function_with_its_doc_comment_and_nothing_else()
    {
        ShowResult shown = await Show("Add");
        Assert.True(shown.Found);
        Assert.Equal("function", shown.Kind);
        Assert.Equal(16, shown.StartLine);
        Assert.Equal(20, shown.EndLine);
        Assert.Equal("/// Adds the draft.\nfunction Add(description: Text, done = false)\n  if description == \"\" then return\n  todos.Add(TodoItem(Identifier: 1, Description: description, Done: done))\n  draft = \"\"", shown.Text);
    }

    [Fact]
    public async Task Prints_a_record()
    {
        ShowResult shown = await Show("TodoItem");
        Assert.StartsWith("/// A todo item.\nrecord TodoItem\n", shown.Text);
        Assert.EndsWith("  Done: Condition = false", shown.Text);
    }

    [Fact]
    public async Task Prints_a_window()
    {
        ShowResult shown = await Show("MainWindow");
        Assert.StartsWith("window MainWindow\n  Title: \"Todos\"", shown.Text);
        Assert.EndsWith("  Text \"{remaining} left\"", shown.Text);
    }

    [Fact]
    public async Task Prints_a_named_node_subtree_dedented()
    {
        ShowResult shown = await Show("MainWindow.DraftInput");
        Assert.Equal("Input\n  Name: DraftInput\n  Value <=> draft", shown.Text);
        Assert.Equal("Input", shown.Kind);
        Assert.Equal(29, shown.StartLine);
    }

    [Fact]
    public async Task Prints_an_automatically_named_node()
    {
        ShowResult shown = await Show("MainWindow.AddButton");
        Assert.Equal("Button \"Add\" => Add(draft)", shown.Text);
    }

    [Fact]
    public async Task Lists_the_lines_that_use_the_target_when_asked()
    {
        ShowResult shown = await Show("Add", withUsages: true);
        Assert.Equal(["/app/Main.ctrl", "/app/Other.ctrl", "/app/Other.ctrl"], shown.Usages.Select(usage => usage.File));
        Assert.Equal("Button \"Add\" => Add(draft)", shown.Usages[0].Text);
        Assert.DoesNotContain(shown.Usages, usage => usage.Kind == ReferenceKind.Declaration);
    }

    [Fact]
    public async Task Lists_no_usages_unless_asked()
        => Assert.Empty((await Show("Add")).Usages);

    [Fact]
    public async Task A_missing_name_suggests_the_nearest_ones()
    {
        ShowResult shown = await Show("Ad");
        Assert.False(shown.Found);
        Assert.Contains("Add", shown.Candidates);
    }

    [Fact]
    public async Task A_missing_node_suggests_the_nearest_nodes()
    {
        ShowResult shown = await Show("MainWindow.DraftInpt");
        Assert.False(shown.Found);
        Assert.Contains("MainWindow.DraftInput", shown.Candidates);
    }

    [Fact]
    public async Task A_file_with_syntax_errors_shows_nothing()
    {
        query.Fixture.Source.Add("/app/Broken.ctrl", "function F() {\n}\n");
        Assert.False((await query.Tools.Shower.Show("/app/Broken.ctrl", "F")).Found);
    }

    [Fact]
    public async Task Renders_the_text_delimited_in_human_and_compact_formats_and_marked_untrusted_in_json()
    {
        ShowResult shown = await Show("Add");
        string human = query.Tools.Queries.Render(shown, OutputFormat.Human);
        Assert.Contains("<untrusted>\n/// Adds the draft.", human);
        Assert.EndsWith("</untrusted>", human);
        string compact = query.Tools.Queries.Render(shown, OutputFormat.Compact);
        Assert.StartsWith("<untrusted>\n/// Adds the draft.", compact);
        Assert.EndsWith("</untrusted>", compact);
        using JsonDocument document = JsonDocument.Parse(query.Tools.Queries.Render(shown, OutputFormat.Json));
        Assert.True(document.RootElement.GetProperty("untrusted").GetBoolean());
        Assert.Equal(16, document.RootElement.GetProperty("startLine").GetInt32());
    }

    [Fact]
    public async Task Renders_a_missing_target_with_candidates()
    {
        string text = query.Tools.Queries.Render(await Show("Ad"), OutputFormat.Compact);
        Assert.Contains("did you mean 'Add'", text);
    }
}
