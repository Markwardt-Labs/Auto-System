namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class TaintAnalysisTests
{
    private readonly ToolingFixture fixture = new();

    [Fact]
    public async Task An_interpolated_string_given_as_a_shell_command_is_an_error()
    {
        Diagnostic diagnostic = Assert.Single(await fixture.Diagnostics("function Main(name)\n  Process.Run(\"ls {name}\")\n"));
        Assert.Equal("E0410", diagnostic.Code);
        Assert.Contains("command literal", diagnostic.Hint);
    }

    [Fact]
    public async Task A_plain_string_without_interpolation_is_a_valid_command()
        => Assert.Empty(await fixture.Codes("function Main()\n  Process.Run(\"ls -l\")\n"));

    [Fact]
    public async Task An_interpolated_sql_string_is_an_error()
    {
        Diagnostic diagnostic = Assert.Single(await fixture.Diagnostics("function Main(database, name)\n  database.Query(\"select * from t where a = {name}\")\n"));
        Assert.Equal("E0411", diagnostic.Code);
    }

    [Fact]
    public async Task Sql_with_parameters_is_fine()
        => Assert.Empty(await fixture.Codes("function Main(database, name)\n  database.Query(\"select * from t where a = ?\", [name])\n"));

    [Fact]
    public async Task Untrusted_text_reaching_a_command_string_is_a_warning()
    {
        IReadOnlyList<Diagnostic> diagnostics = await fixture.Diagnostics("function Main(url)\n  constant body = Http.Get(url)\n  Process.Run(body)\n");
        Diagnostic warning = Assert.Single(diagnostics);
        Assert.Equal(("W0410", DiagnosticSeverity.Warning, 3), (warning.Code, warning.Severity, warning.Span.Line));
    }

    [Fact]
    public async Task Taint_follows_assignments_and_interpolation()
    {
        string text = "function Main(url)\n  let line = Http.Get(url)\n  let copy = line\n  constant command = \"run {copy}\"\n  Process.Run(command)\n";
        Assert.Contains("W0410", await fixture.Codes(text));
    }

    [Fact]
    public async Task Taint_follows_function_returns()
    {
        string text = "function Fetch(url)\n  Http.Get(url)\n\nfunction Main(url)\n  Process.Run(Fetch(url))\n";
        Assert.Contains("W0410", await fixture.Codes(text));
    }

    [Fact]
    public async Task Taint_follows_loops_over_untrusted_collections()
    {
        string text = "function Main(url)\n  for line in Http.Get(url)\n    Process.Run(line)\n";
        Assert.Contains("W0410", await fixture.Codes(text));
    }

    [Theory]
    [InlineData("Process.Run([\"echo\", body])")]
    [InlineData("Process.Run(`echo {body}`)")]
    [InlineData("Json.Parse(body)")]
    public async Task Boundaries_remove_the_warning(string call)
        => Assert.DoesNotContain("W0410", await fixture.Codes($"function Main(url)\n  constant body = Http.Get(url)\n  {call}\n"));

    [Fact]
    public async Task Path_within_is_a_boundary_for_paths_used_for_writing()
    {
        string unsafeText = "function Main(url)\n  constant name = Http.Get(url)\n  FileSystem.WriteText(name, \"x\")\n";
        Assert.Contains("W0410", await fixture.Codes(unsafeText));
        string safeText = "function Main(url)\n  constant name = Http.Get(url)\n  FileSystem.WriteText(Path.Within(\"/tmp\", name), \"x\")\n";
        Assert.DoesNotContain("W0410", await fixture.Codes(safeText));
    }

    [Fact]
    public async Task Untrusted_text_typed_into_the_desktop_is_a_warning()
        => Assert.Contains("W0410", await fixture.Codes("function Main(url)\n  Desktop.TypeText(Http.Get(url))\n"));

    [Fact]
    public async Task Trusted_text_is_not_flagged()
        => Assert.Empty(await fixture.Codes("function Main(name)\n  Process.Run([\"echo\", name])\n  FileSystem.WriteText(\"/tmp/a\", name)\n"));

    [Fact]
    public async Task Numbers_derived_from_untrusted_text_are_trusted()
        => Assert.DoesNotContain("W0410", await fixture.Codes("function Main(url)\n  constant count = Http.Get(url).Length\n  Process.Run(\"head -n {count}\")\n"));
}
