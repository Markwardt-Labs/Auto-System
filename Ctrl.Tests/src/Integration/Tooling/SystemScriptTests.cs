namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class SystemScriptTests
{
    private readonly ToolingExamples scripts = new();

    [Fact]
    public async Task Every_script_of_the_system_is_clean_and_declares_the_permissions_it_needs()
    {
        using HostFixture host = new();
        IToolingServices tools = new IToolingServices.Factory().Create(host.Registry, new FileModuleSource(), new ScriptCatalog());
        List<string> failures = [];
        Assert.NotEmpty(scripts.SystemFiles);
        foreach (string file in scripts.SystemFiles)
        {
            AnalysisResult result = await tools.Analyzer.Analyze(file);
            string relative = Path.GetRelativePath(scripts.SystemDirectory, file);
            failures.AddRange(result.Diagnostics.Select(diagnostic => $"{relative}:{diagnostic.Span.Line}:{diagnostic.Span.Column} {diagnostic.Code} {diagnostic.Message}"));
            if (result.Permissions.Declared is not null && result.Permissions.Missing.Count > 0)
            {
                failures.Add($"{relative} misses {string.Join(", ", result.Permissions.Missing)}");
            }
        }

        Assert.True(failures.Count == 0, string.Join('\n', failures));
    }

    [Fact]
    public async Task Every_script_of_the_system_is_in_canonical_form()
    {
        ISourceReader reader = new SourceReader(new ISourceParser.Factory().Create(), new Lexer(new LayoutPass()), new SyntaxWalker());
        Formatter formatter = new(reader, new SyntaxComparer(), new DocBuilder(), new DocPrinter());
        List<string> failures = [];
        foreach (string file in scripts.SystemFiles)
        {
            string text = await File.ReadAllTextAsync(file);
            FormatResult result = formatter.Format(file, text);
            if (!result.Succeeded || result.Text != text)
            {
                failures.Add(Path.GetRelativePath(scripts.SystemDirectory, file));
            }
        }

        Assert.True(failures.Count == 0, "Not canonical: " + string.Join(", ", failures));
    }
}
