namespace Markwardt.ControlScript.Tests;

public sealed class FixerExtraTests
{
    private readonly ToolingFixture fixture = new();

    private async Task<FixResult> Fix(string text)
        => await fixture.Tools.Fixer.Fix("/app/Main.ctrl", text);

    [Fact]
    public async Task Replaces_tabs_in_indentation_with_spaces()
    {
        FixResult result = await Fix("function Greet()\n\tPrint(1)\n");
        Assert.Equal("function Greet()\n  Print(1)\n", result.Text);
        Assert.Empty(result.Remaining);
    }

    [Fact]
    public async Task Removes_a_stray_semicolon()
    {
        FixResult result = await Fix("let a = 1;\n");
        Assert.Equal("let a = 1\n", result.Text);
    }

    [Fact]
    public async Task Turns_an_interpolated_shell_string_into_a_command_literal()
    {
        FixResult result = await Fix("function Main(name)\n  Process.Run(\"ls {name}\")\n");
        Assert.Equal("function Main(name)\n  Process.Run(`ls {name}`)\n", result.Text);
        Assert.Empty(result.Remaining);
    }

    [Fact]
    public async Task Does_not_rewrite_a_shell_string_that_has_escapes()
    {
        FixResult result = await Fix("function Main(name)\n  Process.Run(\"echo \\\"{name}\\\"\")\n");
        Assert.False(result.Changed);
        Assert.Contains(result.Remaining, diagnostic => diagnostic.Code == "E0410");
    }

    [Fact]
    public async Task Removes_persisted_from_a_state_that_is_not_top_level()
    {
        FixResult result = await Fix("window Main\n  state count = 0 persisted\n  Text \"x\"\n");
        Assert.Equal("window Main\n  state count = 0\n  Text \"x\"\n", result.Text);
        Assert.Empty(result.Remaining);
    }

    [Fact]
    public async Task Does_not_guess_between_secret_and_persisted()
    {
        FixResult result = await Fix("state token = \"\" persisted secret\n");
        Assert.False(result.Changed);
        Assert.Equal("E0412", Assert.Single(result.Remaining).Code);
    }

    [Fact]
    public async Task Resolves_an_enumeration_shorthand_with_a_single_owner()
    {
        FixResult result = await Fix("enumeration Mode\n  Rapid\nfunction Main()\n  constant x = .Rapid\n  Print(x)\n");
        Assert.Contains("constant x = Mode.Rapid", result.Text);
    }

    [Fact]
    public async Task Fixes_a_misspelled_import_name()
    {
        fixture.Source.Add("/app/Helper.ctrl", "function Twice(value) => value * 2\n");
        FixResult result = await Fix("import Twic from \"Helper.ctrl\"\nfunction Main()\n  Print(Twic(2))\n");
        Assert.StartsWith("import Twice from", result.Text);
    }

    [Fact]
    public async Task Fixes_a_misspelled_event_name()
    {
        FixResult result = await Fix("window Main\n  Button \"x\"\n    on Clck => Print(1)\n");
        Assert.Contains("on Click =>", result.Text);
    }

    [Fact]
    public async Task Fixes_a_misspelled_style_part()
    {
        FixResult result = await Fix("style for Slider\n  Thum\n    Width: 4\n");
        Assert.Contains("  Thumb\n", result.Text);
    }

    [Fact]
    public async Task Fixes_a_misspelled_application_property()
    {
        FixResult result = await Fix("application\n  Nme: \"x\"\n");
        Assert.Equal("application\n  Name: \"x\"\n", result.Text);
    }

    [Fact]
    public async Task Fixes_a_misspelled_enumeration_member()
    {
        FixResult result = await Fix("enumeration Page\n  Overview\nfunction Main()\n  Print(Page.Overvew)\n");
        Assert.Contains("Page.Overview", result.Text);
    }

    [Fact]
    public async Task Does_not_apply_fixes_that_break_the_syntax()
    {
        FixResult result = await Fix("function Main()\n  Print(1)\n");
        Assert.False(result.Changed);
    }
}
