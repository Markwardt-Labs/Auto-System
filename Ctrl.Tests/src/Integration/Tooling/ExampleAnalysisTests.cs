namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class ExampleAnalysisTests
{
    private readonly ToolingExamples examples = new();

    [Fact]
    public async Task Every_example_is_clean()
    {
        using HostFixture host = new();
        IToolingServices tools = new IToolingServices.Factory().Create(host.Registry, new FileModuleSource(), new ScriptCatalog());
        List<string> failures = [];
        Assert.True(examples.Files.Count >= 40);
        foreach (string file in examples.Files)
        {
            AnalysisResult result = await tools.Analyzer.Analyze(file);
            string relative = examples.Relative(file);
            string[] actual = [.. result.Diagnostics.Select(diagnostic => diagnostic.Code).Distinct().Order(StringComparer.Ordinal)];
            if (actual.Length > 0)
            {
                failures.Add($"{relative}: [{string.Join(",", actual)}]\n{string.Join('\n', result.Diagnostics.Select(diagnostic => $"  {diagnostic.Span.Line}:{diagnostic.Span.Column} {diagnostic.Code} {diagnostic.Message}"))}");
            }
        }

        Assert.True(failures.Count == 0, string.Join('\n', failures));
    }

    [Fact]
    public async Task The_analyzer_is_deterministic()
    {
        using HostFixture host = new();
        IToolingServices tools = new IToolingServices.Factory().Create(host.Registry, new FileModuleSource(), new ScriptCatalog());
        string file = Path.Combine(examples.Directory, "Language", "Messaging", "Parent.ctrl");
        AnalysisResult first = await tools.Analyzer.Analyze(file);
        AnalysisResult second = await tools.Analyzer.Analyze(file);
        Assert.Equal(first.Diagnostics.Select(diagnostic => diagnostic.ToString()), second.Diagnostics.Select(diagnostic => diagnostic.ToString()));
    }
}
