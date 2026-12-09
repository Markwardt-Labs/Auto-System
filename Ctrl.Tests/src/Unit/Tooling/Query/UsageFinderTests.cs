namespace Markwardt.ControlScript.Tests;

public sealed class UsageFinderTests
{
    private readonly QueryFixture query = new();

    private async Task<UsageResult> Find(string name, string path = "/app/Main.ctrl")
        => await query.Tools.Usages.Find(path, name);

    [Fact]
    public async Task Lists_the_declaration_calls_and_imports_across_files()
    {
        UsageResult usages = await Find("Add");
        Assert.True(usages.Found);
        Assert.Equal([ReferenceKind.Declaration, ReferenceKind.Call, ReferenceKind.Import, ReferenceKind.Call], usages.Usages.Select(usage => usage.Kind));
        Assert.Equal(["/app/Main.ctrl", "/app/Main.ctrl", "/app/Other.ctrl", "/app/Other.ctrl"], usages.Usages.Select(usage => usage.File));
        Assert.Equal([17, 32, 1, 4], usages.Usages.Select(usage => usage.Line));
    }

    [Fact]
    public async Task Distinguishes_reads_from_writes_of_a_state()
    {
        UsageResult usages = await Find("draft");
        Assert.Contains(usages.Usages, usage => usage.Kind == ReferenceKind.Write && usage.Line == 20);
        Assert.Contains(usages.Usages, usage => usage.Kind == ReferenceKind.Read && usage.Line == 32);
        Assert.Equal(ReferenceKind.Declaration, usages.Usages[0].Kind);
    }

    [Fact]
    public async Task Finds_a_record_field_through_typed_values()
    {
        UsageResult usages = await Find("TodoItem.Done");
        Assert.Contains(usages.Usages, usage => usage.File == "/app/Main.ctrl" && usage.Line == 14);
        Assert.Contains(usages.Usages, usage => usage.File == "/app/Main.ctrl" && usage.Line == 19);
        Assert.Contains(usages.Usages, usage => usage.File == "/app/Other.ctrl" && usage.Line == 6);
    }

    [Fact]
    public async Task Finds_enumeration_members_including_patterns()
    {
        UsageResult usages = await Find("Page.Overview");
        Assert.Contains(usages.Usages, usage => usage.Line == 13);
        Assert.Contains(usages.Usages, usage => usage.Line == 24);
    }

    [Fact]
    public async Task Finds_a_named_node()
    {
        UsageResult usages = await Find("MainWindow.DraftInput");
        Assert.Equal(30, Assert.Single(usages.Usages).Line);
    }

    [Fact]
    public async Task Finds_a_parameter_including_named_arguments_in_other_files()
    {
        UsageResult usages = await Find("Add.done");
        Assert.Contains(usages.Usages, usage => usage.File == "/app/Main.ctrl" && usage.Line == 17 && usage.Kind == ReferenceKind.Declaration);
        Assert.Contains(usages.Usages, usage => usage.File == "/app/Main.ctrl" && usage.Line == 19);
        Assert.Contains(usages.Usages, usage => usage.File == "/app/Other.ctrl" && usage.Line == 4);
    }

    [Fact]
    public async Task Is_scope_aware_a_local_with_the_same_name_is_not_a_use()
    {
        query.Fixture.Source.Add("/app/Local.ctrl", "state count = 0\n\nfunction Show()\n  let count = 5\n  Print(count)\n\nfunction Bump()\n  count += 1\n");
        UsageResult usages = await Find("count", "/app/Local.ctrl");
        Assert.Equal([1, 8], usages.Usages.Select(usage => usage.Line));
    }

    [Fact]
    public async Task Strings_and_comments_are_not_usages()
    {
        query.Fixture.Source.Add("/app/Words.ctrl", "function Add()\n  1\n\n// Add here\nfunction Main()\n  Print(\"Add\")\n  Add()\n");
        UsageResult usages = await Find("Add", "/app/Words.ctrl");
        Assert.Equal([1, 7], usages.Usages.Select(usage => usage.Line));
    }

    [Fact]
    public async Task Carries_the_trimmed_line_text()
        => Assert.Equal("Button \"Add\" => Add(draft)", (await Find("Add")).Usages[1].Text);

    [Fact]
    public async Task A_missing_name_suggests_candidates()
    {
        UsageResult usages = await Find("Ad");
        Assert.False(usages.Found);
        Assert.Contains("Add", usages.Candidates);
    }

    [Fact]
    public async Task A_missing_member_suggests_qualified_candidates()
    {
        UsageResult usages = await Find("TodoItem.Dne");
        Assert.False(usages.Found);
        Assert.Contains("TodoItem.Done", usages.Candidates);
    }

    [Fact]
    public async Task Files_that_do_not_import_the_file_are_not_searched()
    {
        query.Fixture.Source.Add("/app/Unrelated.ctrl", "function Add()\n  2\n\nfunction Main()\n  Add()\n");
        UsageResult usages = await Find("Add");
        Assert.DoesNotContain(usages.Usages, usage => usage.File == "/app/Unrelated.ctrl");
    }

    [Fact]
    public async Task Importers_with_syntax_errors_are_reported_as_skipped()
    {
        query.Fixture.Source.Add("/app/Broken.ctrl", "import \"Main.ctrl\"\nfunction F() {\n}\n");
        UsageResult usages = await Find("Add");
        Assert.Contains("/app/Broken.ctrl", usages.Skipped);
    }

    [Fact]
    public async Task An_aliased_import_keeps_the_alias_uses_out_of_the_list()
    {
        query.Fixture.Source.Add("/app/Aliased.ctrl", "import Add as Append from \"Main.ctrl\"\n\nfunction Main()\n  Append(\"x\")\n");
        UsageResult usages = await Find("Add");
        Assert.DoesNotContain(usages.Usages, usage => usage.File == "/app/Aliased.ctrl" && usage.Line == 4);
        Assert.Contains(usages.Usages, usage => usage.File == "/app/Aliased.ctrl" && usage.Line == 1);
    }

    [Fact]
    public async Task A_namespaced_import_finds_qualified_uses()
    {
        query.Fixture.Source.Add("/app/Spaced.ctrl", "import \"Main.ctrl\" as Todos\n\nfunction Main()\n  Todos.Add(\"x\")\n");
        UsageResult usages = await Find("Add");
        Assert.Contains(usages.Usages, usage => usage.File == "/app/Spaced.ctrl" && usage.Line == 4 && usage.Kind == ReferenceKind.Call);
    }

    [Fact]
    public async Task Members_on_untyped_values_are_reported_as_possible_uses()
    {
        query.Fixture.Source.Add("/app/Loose.ctrl", "import TodoItem from \"Main.ctrl\"\n\nfunction Main(value)\n  Print(value.Done)\n");
        UsageResult usages = await Find("TodoItem.Done");
        Assert.Contains(usages.Uncertain, usage => usage.File == "/app/Loose.ctrl" && usage.Line == 4);
        Assert.Contains("/app/Loose.ctrl:4:", query.Tools.Queries.Render(usages, OutputFormat.Compact));
        Assert.Contains("possible | <untrusted>Print(value.Done)</untrusted>", query.Tools.Queries.Render(usages, OutputFormat.Compact));
    }

    [Fact]
    public async Task Renders_the_usages_in_three_formats()
    {
        UsageResult usages = await Find("Add");
        string compact = query.Tools.Queries.Render(usages, OutputFormat.Compact);
        Assert.Contains("/app/Main.ctrl:17:10 declaration | <untrusted>function Add(description: String, done = false)</untrusted>", compact);
        Assert.Contains("/app/Other.ctrl:4:3 call | <untrusted>Add(\"x\", done: true)</untrusted>", compact);
        string human = query.Tools.Queries.Render(usages, OutputFormat.Human);
        Assert.Contains("/app/Other.ctrl:1:8: import: <untrusted>", human);
        using JsonDocument document = JsonDocument.Parse(query.Tools.Queries.Render(usages, OutputFormat.Json));
        Assert.Equal(4, document.RootElement.GetProperty("usages").GetArrayLength());
        Assert.True(document.RootElement.GetProperty("usages")[0].GetProperty("untrusted").GetBoolean());
    }

    [Fact]
    public async Task Renders_a_missing_name()
    {
        UsageResult usages = await Find("Ad");
        Assert.Contains("'Ad' is not declared; did you mean 'Add'", query.Tools.Queries.Render(usages, OutputFormat.Compact));
        using JsonDocument document = JsonDocument.Parse(query.Tools.Queries.Render(usages, OutputFormat.Json));
        Assert.False(document.RootElement.GetProperty("found").GetBoolean());
    }
}
