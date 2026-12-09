namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class ExampleFormattingTests
{
    public ExampleFormattingTests()
        => formatter = new Formatter(reader, new SyntaxComparer(), new DocBuilder(), new DocPrinter());

    private readonly ToolingExamples examples = new();
    private readonly ISourceReader reader = new SourceReader(new ISourceParser.Factory().Create(), new Lexer(new LayoutPass()), new SyntaxWalker());
    private readonly IFormatter formatter;

    [Fact]
    public async Task Formatting_every_example_succeeds_is_idempotent_and_keeps_the_meaning()
    {
        List<string> failures = [];
        foreach (string file in examples.Files)
        {
            string text = await File.ReadAllTextAsync(file);
            FormatResult first = formatter.Format(file, text);
            FormatResult second = formatter.Format(file, first.Text);
            string relative = examples.Relative(file);
            if (!first.Succeeded)
            {
                failures.Add($"{relative}: formatting failed: {string.Join("; ", first.Diagnostics.Select(diagnostic => diagnostic.Message))}");
                continue;
            }

            if (second.Text != first.Text)
            {
                failures.Add($"{relative}: not idempotent");
            }

            ParsedSource before = reader.Read(file, text);
            ParsedSource after = reader.Read(file, first.Text);
            if (after.HasErrors || !new SyntaxComparer().AreEqual(before.Tree!, after.Tree!))
            {
                failures.Add($"{relative}: the meaning changed");
            }

            if (!before.Comments.Select(comment => comment.Text.Trim()).Order().SequenceEqual(after.Comments.Select(comment => comment.Text.Trim()).Order()))
            {
                failures.Add($"{relative}: comments changed");
            }

            if (before.Source.Text.Split('\n').Count(line => string.IsNullOrWhiteSpace(line)) != after.Source.Text.Split('\n').Count(line => string.IsNullOrWhiteSpace(line)))
            {
                failures.Add($"{relative}: blank lines changed");
            }
        }

        Assert.True(failures.Count == 0, string.Join('\n', failures));
    }

    [Fact]
    public async Task Every_example_is_canonical_and_left_byte_for_byte_unchanged()
    {
        List<string> changed = [];
        foreach (string file in examples.Files)
        {
            FormatResult result = formatter.Format(file, await File.ReadAllTextAsync(file));
            if (result.Changed)
            {
                changed.Add(examples.Relative(file));
            }
        }

        Assert.True(changed.Count == 0, string.Join('\n', changed));
    }

    [Fact]
    public async Task A_noncanonical_example_changes_only_lines_that_exceed_the_limit_or_use_a_variant_form()
    {
        string file = Path.Combine(examples.Directory, "Language", "Modules", "Geometry.ctrl");
        string text = await File.ReadAllTextAsync(file);
        string formatted = formatter.Format(file, text).Text;
        List<string> removed = [.. text.Split('\n').Except(formatted.Split('\n'))];
        Assert.All(removed, line => Assert.True(line.Length > 100 || line.Contains("enumeration") || line.Contains("record")));
    }
}
