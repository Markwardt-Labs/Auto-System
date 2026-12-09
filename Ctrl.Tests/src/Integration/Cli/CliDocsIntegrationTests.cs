namespace Markwardt.ControlScript.Tests;

public sealed class CliDocsIntegrationTests : IDisposable
{
    private readonly CliHarness cli = new();

    public void Dispose()
        => cli.Dispose();

    [Fact]
    public async Task GuidePrintsTheEmbeddedGuide()
    {
        CliResult result = await cli.Run("docs", "--guide");

        Assert.Equal(0, result.Exit);
        Assert.StartsWith("# Guide", result.Output);
        Assert.Equal((await File.ReadAllTextAsync(Path.Combine(new ToolingExamples().Root, "Docs", "Guide.md"))).Replace("\r\n", "\n"), result.Output.Replace("\r\n", "\n"));
    }

    [Fact]
    public async Task TopicPrintsOneSignaturePerLine()
    {
        CliResult result = await cli.Run("docs", "Http");

        Assert.Equal(0, result.Exit);
        string[] lines = result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.All(lines, line => Assert.StartsWith("Http.", line));
        Assert.Contains(lines, line => line.StartsWith("Http.GetJson(url, headers = null, query = null, timeout = 30Seconds", StringComparison.Ordinal) && line.Contains(": ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task NamesListsTheProtectedNames()
    {
        CliResult result = await cli.Run("docs", "--names");

        string[] names = result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Contains("Http", names);
        Assert.Contains("Print", names);
        Assert.Contains("Button", names);
        Assert.Equal(names.Order(StringComparer.Ordinal), names);
    }

    [Fact]
    public async Task SearchFindsByDescription()
    {
        CliResult result = await cli.Run("docs", "--search", "clipboard");

        Assert.Equal(0, result.Exit);
        Assert.Contains("lipboard", result.Output);
    }

    [Fact]
    public async Task SearchWithNothingFoundExitsOne()
    {
        CliResult result = await cli.Run("docs", "--search", "zzzzqqqq");

        Assert.Equal(1, result.Exit);
    }

    [Fact]
    public async Task WidgetTopicListsPropertiesAndEvents()
    {
        CliResult result = await cli.Run("docs", "Button");

        Assert.Contains("Button.Variant:", result.Output);
        Assert.Contains("Button.on Click", result.Output);
    }

    [Fact]
    public async Task EnumerationTopicListsMembers()
    {
        CliResult result = await cli.Run("docs", "Alignment");

        Assert.StartsWith("Alignment: ", result.Output);
        Assert.Contains("Center", result.Output);
    }

    [Fact]
    public async Task UnknownTopicSuggestsTheClosestName()
    {
        CliResult result = await cli.Run("docs", "Htpp");

        Assert.Equal(1, result.Exit);
        Assert.Contains("did you mean 'Http'", result.Error);
    }

    [Fact]
    public async Task OverviewListsNamespaces()
    {
        CliResult result = await cli.Run("docs");

        Assert.Contains("Http: ", result.Output);
        Assert.Contains("Task: ", result.Output);
    }

    [Fact]
    public async Task TopicJsonHasEntries()
    {
        CliResult result = await cli.Run("docs", "Math", "--json");

        JsonNode json = JsonNode.Parse(result.Output)!;
        Assert.NotEmpty(json["entries"]!.AsArray());
        Assert.StartsWith("Math.", json["entries"]![0]!["signature"]!.GetValue<string>());
    }

    [Fact]
    public async Task DocsOfAFilePrintsItsOwnEntitiesWithDocComments()
    {
        cli.Write("G.ctrl", "/// Adds two numbers.\nfunction Add(a, b)\n  a + b\n");

        CliResult result = await cli.Run("docs", "G.ctrl");

        Assert.Equal(0, result.Exit);
        Assert.Contains("function Add(a, b) 1-3", result.Output);
        Assert.Contains("<untrusted>Adds two numbers.</untrusted>", result.Output);
    }

    [Fact]
    public async Task EverySignatureOfEveryNamespaceIsOneLine()
    {
        CliResult overview = await cli.Run("docs", "--format", "compact");
        string[] namespaces = [.. overview.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Where(line => line.Contains(" functions, ", StringComparison.Ordinal)).Select(line => line.Split(':')[0])];

        foreach (string name in namespaces)
        {
            CliResult topic = await cli.Run("docs", name);
            Assert.Equal(0, topic.Exit);
            Assert.All(topic.Output.TrimEnd('\n').Split('\n'), line => Assert.StartsWith(name + ".", line, StringComparison.Ordinal));
        }

        Assert.True(namespaces.Length >= 15);
    }
}
