namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class CliExamplesTests : IDisposable
{
    public static TheoryData<string> Files { get; } = Collect();

    private static TheoryData<string> Collect()
    {
        TheoryData<string> data = [];
        foreach (string file in new ToolingExamples().Files)
        {
            data.Add(new ToolingExamples().Relative(file));
        }

        return data;
    }

    private readonly CliHarness cli = new();
    private readonly ToolingExamples examples = new();

    public void Dispose()
        => cli.Dispose();

    [Fact]
    public void TheExamplesWereFound()
        => Assert.True(new ToolingExamples().Files.Count >= 40);

    [Theory]
    [MemberData(nameof(Files))]
    public async Task CheckSucceedsForEveryExample(string relative)
    {
        CliResult result = await cli.Run("check", Path.Combine(examples.Directory, relative));

        Assert.True(result.Exit == 0, result.Output + result.Error);
        Assert.Equal("ok" + Environment.NewLine, result.Output);
    }

    [Theory]
    [MemberData(nameof(Files))]
    public async Task FmtCheckSucceedsForEveryExample(string relative)
    {
        CliResult result = await cli.Run("fmt", "--check", Path.Combine(examples.Directory, relative));

        Assert.True(result.Exit == 0, result.Output + result.Error);
    }

    [Theory]
    [MemberData(nameof(Files))]
    public async Task OutlineSucceedsForEveryExample(string relative)
    {
        CliResult result = await cli.Run("outline", Path.Combine(examples.Directory, relative), "--json");

        Assert.True(result.Exit == 0, result.Output + result.Error);
        Assert.NotEmpty(JsonNode.Parse(result.Output)!["entities"]!.AsArray());
    }

    [Fact]
    public async Task CheckOfEveryExampleAtOnceSucceeds()
    {
        string[] files = [.. examples.Files];

        CliResult result = await cli.Run(["check", .. files]);

        Assert.Equal(0, result.Exit);
        Assert.Equal("ok" + Environment.NewLine, result.Output);
    }

    [Fact]
    public async Task FmtCheckOfEveryExampleAtOnceSucceeds()
    {
        string[] files = [.. examples.Files];

        CliResult result = await cli.Run(["fmt", "--check", .. files]);

        Assert.Equal(0, result.Exit);
    }

    [Fact]
    public async Task CheckOfEveryExampleInJsonIsAnArrayOfOkObjects()
    {
        string[] files = [.. examples.Files];

        CliResult result = await cli.Run(["check", "--json", .. files]);

        JsonArray reports = JsonNode.Parse(result.Output)!.AsArray();
        Assert.Equal(files.Length, reports.Count);
        Assert.All(reports, report => Assert.True(report!["ok"]!.GetValue<bool>()));
    }

    [Fact]
    public async Task ExamplesAreNotModifiedByFmt()
    {
        string file = Path.Combine(examples.Directory, "Greeting.ctrl");
        byte[] before = await File.ReadAllBytesAsync(file);

        await cli.Run("fmt", file);

        Assert.Equal(before, await File.ReadAllBytesAsync(file));
    }

    [Fact]
    public async Task ShowOnAnExampleFunctionPrintsJustThatFunction()
    {
        CliResult result = await cli.Run("show", Path.Combine(examples.Directory, "Greeting.ctrl"), "Main");

        Assert.Equal(0, result.Exit);
        Assert.StartsWith("<untrusted>\n/// Prints a greeting.", result.Output.TrimStart());
        Assert.True(result.Output.Split('\n').Length < File.ReadAllLines(Path.Combine(examples.Directory, "Greeting.ctrl")).Length + 2);
    }
}
