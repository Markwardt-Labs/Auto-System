namespace Markwardt.ControlScript.Tests;

public sealed class DiagnosticRendererTests
{
    private readonly IDiagnosticRenderer renderer = new DiagnosticRenderer();
    private readonly string text = "window Main\n  Text \"x\"\n    Colour: #fff\n";

    private Diagnostic Make(string code = "E0204", DiagnosticSeverity severity = DiagnosticSeverity.Error, string? hint = "did you mean 'Color'?", bool fix = true)
    {
        SourceSpan span = new SourceText("/app/Main.ctrl", text).GetSpan(text.IndexOf("Colour", StringComparison.Ordinal), text.IndexOf("Colour", StringComparison.Ordinal) + 6);
        return new()
        {
            Code = code,
            Severity = severity,
            Message = "unknown property 'Colour' on 'Text'",
            Span = span,
            Hint = hint,
            Fixes = fix ? [new() { Description = "rename to 'Color'", Edits = [new() { Span = span, NewText = "Color" }] }] : [],
        };
    }

    private DiagnosticReport Report(params Diagnostic[] diagnostics)
        => new() { File = "/app/Main.ctrl", Diagnostics = diagnostics, Sources = new Dictionary<string, string> { ["/app/Main.ctrl"] = text } };

    [Fact]
    public void Compact_prints_one_exact_line_with_the_fix()
        => Assert.Equal("/app/Main.ctrl:3:5 E0204 unknown property 'Colour' on 'Text' | fix: Color", renderer.Render(Report(Make()), OutputFormat.Compact));

    [Fact]
    public void Compact_prints_ok_for_a_clean_check()
        => Assert.Equal("ok", renderer.Render(Report(), OutputFormat.Compact));

    [Fact]
    public void Compact_falls_back_to_the_hint_without_a_fix()
        => Assert.EndsWith("| hint: did you mean 'Color'?", renderer.Render(Report(Make(fix: false)), OutputFormat.Compact));

    [Fact]
    public void Compact_ends_the_line_after_the_message_without_fix_or_hint()
        => Assert.EndsWith("on 'Text'", renderer.Render(Report(Make(hint: null, fix: false)), OutputFormat.Compact));

    [Fact]
    public void Compact_paths_can_be_relative()
    {
        DiagnosticReport report = Report(Make()) with { RelativeTo = "/app" };
        Assert.StartsWith("Main.ctrl:3:5 E0204", renderer.Render(report, OutputFormat.Compact));
    }

    [Fact]
    public void Compact_escapes_newlines_in_fix_text()
    {
        Diagnostic diagnostic = Make() with { Fixes = [new() { Description = "d", Edits = [new() { Span = Make().Span, NewText = "a\nb" }] }] };
        Assert.EndsWith("| fix: a\\nb", renderer.Render(Report(diagnostic), OutputFormat.Compact));
    }

    [Fact]
    public void Compact_uses_the_description_for_a_fix_with_several_edits()
    {
        Diagnostic diagnostic = Make() with { Fixes = [new() { Description = "rename everywhere", Edits = [new() { Span = Make().Span, NewText = "a" }, new() { Span = Make().Span, NewText = "b" }] }] };
        Assert.EndsWith("| fix: rename everywhere", renderer.Render(Report(diagnostic), OutputFormat.Compact));
    }

    [Fact]
    public void Human_prints_the_location_the_source_line_and_a_caret()
    {
        string output = renderer.Render(Report(Make()), OutputFormat.Human);
        Assert.StartsWith("/app/Main.ctrl:3:5: error E0204: unknown property 'Colour' on 'Text'\n", output);
        Assert.Contains(" 3 |     Colour: #fff\n", output);
        Assert.Contains("   |     ^^^^^^\n", output);
        Assert.Contains("  hint: did you mean 'Color'?\n", output);
        Assert.Contains("  fix: rename to 'Color'\n", output);
        Assert.EndsWith("1 error, 0 warnings", output);
    }

    [Fact]
    public void Human_names_warnings()
        => Assert.Contains(": warning W0101: ", renderer.Render(Report(Make("W0101", DiagnosticSeverity.Warning)), OutputFormat.Human));

    [Fact]
    public void Human_counts_errors_and_warnings()
        => Assert.EndsWith("2 errors, 1 warning", renderer.Render(Report(Make(), Make(), Make("W0101", DiagnosticSeverity.Warning)), OutputFormat.Human));

    [Fact]
    public void Human_without_sources_prints_only_the_header()
    {
        DiagnosticReport report = Report(Make()) with { Sources = new Dictionary<string, string>() };
        Assert.DoesNotContain(" | ", renderer.Render(report, OutputFormat.Human));
    }

    [Fact]
    public void Human_prints_ok_for_a_clean_check()
        => Assert.Equal("ok", renderer.Render(Report(), OutputFormat.Human));

    [Fact]
    public void Json_has_the_documented_shape()
    {
        using JsonDocument document = JsonDocument.Parse(renderer.Render(Report(Make()), OutputFormat.Json));
        JsonElement root = document.RootElement;
        Assert.Equal("/app/Main.ctrl", root.GetProperty("file").GetString());
        Assert.False(root.GetProperty("ok").GetBoolean());
        JsonElement diagnostic = root.GetProperty("diagnostics")[0];
        Assert.Equal("E0204", diagnostic.GetProperty("code").GetString());
        Assert.Equal("error", diagnostic.GetProperty("severity").GetString());
        Assert.Equal(3, diagnostic.GetProperty("line").GetInt32());
        Assert.Equal(5, diagnostic.GetProperty("column").GetInt32());
        Assert.Equal(3, diagnostic.GetProperty("endLine").GetInt32());
        Assert.Equal(11, diagnostic.GetProperty("endColumn").GetInt32());
        Assert.Equal("did you mean 'Color'?", diagnostic.GetProperty("hint").GetString());
        JsonElement edit = diagnostic.GetProperty("fixes")[0].GetProperty("edits")[0];
        Assert.Equal("Color", edit.GetProperty("newText").GetString());
        Assert.Equal(5, edit.GetProperty("column").GetInt32());
    }

    [Fact]
    public void Json_is_ok_when_there_are_only_warnings()
    {
        using JsonDocument document = JsonDocument.Parse(renderer.Render(Report(Make("W0101", DiagnosticSeverity.Warning)), OutputFormat.Json));
        Assert.True(document.RootElement.GetProperty("ok").GetBoolean());
        Assert.Equal("warning", document.RootElement.GetProperty("diagnostics")[0].GetProperty("severity").GetString());
    }

    [Fact]
    public void Json_writes_a_missing_hint_as_null()
    {
        using JsonDocument document = JsonDocument.Parse(renderer.Render(Report(Make(hint: null, fix: false)), OutputFormat.Json));
        JsonElement diagnostic = document.RootElement.GetProperty("diagnostics")[0];
        Assert.Equal(JsonValueKind.Null, diagnostic.GetProperty("hint").ValueKind);
        Assert.Equal(0, diagnostic.GetProperty("fixes").GetArrayLength());
    }

    [Fact]
    public void Json_of_a_clean_check_has_no_diagnostics()
    {
        using JsonDocument document = JsonDocument.Parse(renderer.Render(Report(), OutputFormat.Json));
        Assert.True(document.RootElement.GetProperty("ok").GetBoolean());
        Assert.Equal(0, document.RootElement.GetProperty("diagnostics").GetArrayLength());
    }

    [Fact]
    public void Columns_count_unicode_scalars()
    {
        string emoji = "let a = \"😀\" + 1\n";
        SourceText source = new("/app/Main.ctrl", emoji);
        int offset = emoji.IndexOf('+');
        Diagnostic diagnostic = Make() with { Span = source.GetSpan(offset, offset + 1) };
        using JsonDocument document = JsonDocument.Parse(renderer.Render(Report(diagnostic), OutputFormat.Json));
        Assert.Equal(offset, document.RootElement.GetProperty("diagnostics")[0].GetProperty("column").GetInt32());
    }
}
