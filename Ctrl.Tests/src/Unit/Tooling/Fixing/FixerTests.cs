namespace Markwardt.ControlScript.Tests;

public sealed class FixerTests
{
    private readonly ToolingFixture fixture = new();

    private async Task<FixResult> Fix(string text)
        => await fixture.Tools.Fixer.Fix("/app/Main.ctrl", text);

    [Fact]
    public async Task Renames_a_misspelled_property_to_the_nearest_one()
    {
        FixResult result = await Fix("window Main\n  Text \"x\"\n    Colour: #fff\n");
        Assert.True(result.Changed);
        Assert.Equal("window Main\n  Text \"x\"\n    Color: #fff\n", result.Text);
        Assert.Equal("E0204", Assert.Single(result.Applied).Code);
        Assert.Empty(result.Remaining);
    }

    [Fact]
    public async Task Replaces_a_string_with_the_enumeration_member()
    {
        FixResult result = await Fix("enumeration Page\n  Overview\n  Details\nstate current: Page = \"Overview\"\n");
        Assert.Contains("state current: Page = Page.Overview", result.Text);
        Assert.Empty(result.Remaining);
    }

    [Fact]
    public async Task Rewrites_a_string_condition_as_a_presence_test()
    {
        FixResult result = await Fix("function Main(name: String)\n  if name\n    Print(1)\n");
        Assert.Contains("if name != null", result.Text);
    }

    [Fact]
    public async Task Interpolates_a_value_added_to_a_string()
    {
        FixResult result = await Fix("function Main(count: Integer)\n  Print(\"Total: \" + count)\n");
        Assert.Contains("Print(\"Total: {count}\")", result.Text);
        Assert.Empty(result.Remaining);
    }

    [Fact]
    public async Task Renames_a_misspelled_record_field()
    {
        FixResult result = await Fix("record Todo\n  Description: String\nfunction Main(item: Todo)\n  Print(item.Descripton)\n");
        Assert.Contains("item.Description", result.Text);
    }

    [Fact]
    public async Task Renames_a_name_with_its_uses_when_the_casing_is_wrong()
    {
        FixResult result = await Fix("state Count = 0\nfunction Main()\n  Count += 1\n");
        Assert.Equal("state count = 0\nfunction Main()\n  count += 1\n", result.Text);
        Assert.Empty(result.Remaining);
    }

    [Fact]
    public async Task Adds_a_key_to_a_node_loop()
    {
        FixResult result = await Fix("record Todo\n  Identifier: Integer\n  Description: String\nstate todos: List<Todo> = []\nwindow Main\n  for todo in todos\n    Text(todo.Description)\n");
        Assert.Contains("for todo in todos key todo.Identifier", result.Text);
        Assert.Empty(result.Remaining);
    }

    [Fact]
    public async Task Leaves_a_clean_file_alone()
    {
        FixResult result = await Fix("function Main()\n  Print(1)\n");
        Assert.False(result.Changed);
        Assert.Empty(result.Applied);
    }

    [Fact]
    public async Task Leaves_a_diagnostic_without_a_single_fix_alone()
    {
        FixResult result = await Fix("function Main()\n  Print(missingName)\n");
        Assert.False(result.Changed);
        Assert.Equal("E0201", Assert.Single(result.Remaining).Code);
    }

    [Fact]
    public async Task Repeats_until_no_fix_remains()
    {
        FixResult result = await Fix("state Count = 0\nstate Total = 0\nwindow Main\n  Text \"x\"\n    Colour: #fff\n");
        Assert.True(result.Applied.Count >= 3);
        Assert.Empty(result.Remaining);
    }

    [Fact]
    public async Task Edits_only_the_spans_the_diagnostics_point_at()
    {
        string before = "window Main\n  Title:   \"kept   spacing\"\n  Text \"x\"\n    Colour: #fff\n";
        FixResult result = await Fix(before);
        Assert.Equal(before.Replace("Colour", "Color", StringComparison.Ordinal), result.Text);
    }

    [Fact]
    public async Task Does_not_touch_files_with_syntax_errors()
    {
        FixResult result = await Fix("function Main() {\n}\n");
        Assert.False(result.Changed);
        Assert.NotEmpty(result.Remaining);
    }
}
