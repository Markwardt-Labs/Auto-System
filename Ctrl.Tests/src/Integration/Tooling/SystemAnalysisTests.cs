namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class SystemAnalysisTests
{
    private readonly ToolingExamples examples = new();

    private IReadOnlyList<string> Files
        => [.. Directory.GetFiles(Path.Combine(examples.Root, "System"), "*.ctrl", SearchOption.AllDirectories).Order(StringComparer.Ordinal)];

    private IToolingServices Tools(HostFixture host)
    {
        if (!host.Registry.Namespaces.Contains("Sessions"))
        {
            Mock<IAutoSystemServices> services = new();
            new AgentsLibrary(new Mock<IInstanceContextAccessor>().Object, new Lazy<IAutoSystemServices>(() => services.Object)).Register(host.Registry);
        }

        return new IToolingServices.Factory().Create(host.Registry, new FileModuleSource(), new ScriptCatalog());
    }

    [Fact]
    public async Task Every_system_script_is_clean()
    {
        using HostFixture host = new();
        IToolingServices tools = Tools(host);
        List<string> failures = [];
        Assert.True(Files.Count >= 9);
        foreach (string file in Files)
        {
            AnalysisResult result = await tools.Analyzer.Analyze(file);
            if (result.Diagnostics.Count > 0)
            {
                failures.Add($"{Path.GetRelativePath(examples.Root, file)}:\n{string.Join('\n', result.Diagnostics.Select(diagnostic => $"  {diagnostic.Span.Line}:{diagnostic.Span.Column} {diagnostic.Code} {diagnostic.Message}"))}");
            }
        }

        Assert.True(failures.Count == 0, string.Join('\n', failures));
    }

    [Fact]
    public async Task The_pages_declare_the_agents_permission_they_need()
    {
        using HostFixture host = new();
        IToolingServices tools = Tools(host);
        AnalysisResult chat = await tools.Analyzer.Analyze(Path.Combine(examples.Root, "System", "Pages", "AgentChat.ctrl"));

        Assert.Contains("Agents", chat.Permissions.Required);
    }
}
