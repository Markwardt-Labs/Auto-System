namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class StorageCommandTests
{
    public StorageCommandTests()
    {
        fixture.Services.Setup(item => item.LocalStore(It.IsAny<string>())).Callback<string>(runtimes.Add).Returns(local.Object);
        fixture.Runtime.Setup(item => item.Optional(It.IsAny<CommandInvocation>(), It.IsAny<CancellationToken>())).ReturnsAsync((IIpcClient?)null);
    }

    private readonly CommandFixture fixture = new();
    private readonly Mock<IStoreAdmin> local = new();
    private readonly List<string> runtimes = [];

    private StorageCommand Command()
        => new(fixture.Services.Object);

    [Fact]
    public async Task ListIsTheDefaultAction()
    {
        local.Setup(item => item.StorageList("Todos", It.IsAny<CancellationToken>())).ReturnsAsync(new JsonObject { ["states"] = new JsonArray("items"), ["rejected"] = new JsonArray("count"), ["storage"] = new JsonArray() });

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "Todos");

        Assert.Equal("states items\nrejected count\n", result.Output.Replace("\r\n", "\n"));
    }

    [Fact]
    public async Task ShowPrintsTheValueAndTheRejectedValue()
    {
        local.Setup(item => item.StorageShow("Todos", "count", It.IsAny<CancellationToken>())).ReturnsAsync(new JsonObject { ["state"] = "count", ["found"] = true, ["value"] = 3, ["rejected"] = "old" });

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "Todos", "show", "count");

        Assert.Equal(0, result.Exit);
        Assert.Contains("count = <untrusted>3</untrusted>", result.Output);
        Assert.Contains("rejected count = <untrusted>\"old\"</untrusted>", result.Output);
    }

    [Fact]
    public async Task ShowOfNothingSavedExitsOne()
    {
        local.Setup(item => item.StorageShow("Todos", "count", It.IsAny<CancellationToken>())).ReturnsAsync(new JsonObject { ["state"] = "count", ["found"] = false, ["value"] = null, ["rejected"] = null });

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "Todos", "show", "count");

        Assert.Equal(1, result.Exit);
        Assert.Contains("is not saved", result.Output);
    }

    [Fact]
    public async Task ShowWithOnlyARejectedValueExitsZero()
    {
        local.Setup(item => item.StorageShow("Todos", "count", It.IsAny<CancellationToken>())).ReturnsAsync(new JsonObject { ["state"] = "count", ["found"] = false, ["value"] = null, ["rejected"] = "x" });

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "Todos", "show", "count");

        Assert.Equal(0, result.Exit);
    }

    [Fact]
    public async Task ResetReportsWhetherAnythingWasSaved()
    {
        local.Setup(item => item.StorageReset("Todos", "count", It.IsAny<CancellationToken>())).ReturnsAsync(true);
        local.Setup(item => item.StorageReset("Todos", "none", It.IsAny<CancellationToken>())).ReturnsAsync(false);

        CliResult done = await fixture.Invoke(Command(), OutputFormat.Compact, "Todos", "reset", "count");
        CliResult nothing = await fixture.Invoke(Command(), OutputFormat.Compact, "Todos", "reset", "none");

        Assert.Equal(0, done.Exit);
        Assert.Equal(1, nothing.Exit);
    }

    [Fact]
    public async Task ExportPrintsTheObject()
    {
        local.Setup(item => item.StorageExport("Todos", It.IsAny<CancellationToken>())).ReturnsAsync(new JsonObject { ["states"] = new JsonObject { ["a"] = 1 } });

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "Todos", "export");

        Assert.Equal(1, JsonNode.Parse(result.Output)!["states"]!["a"]!.GetValue<int>());
    }

    [Fact]
    public async Task UsesTheChosenRuntimesStorage()
    {
        local.Setup(item => item.StorageList(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(new JsonObject());

        await fixture.InvokeWith(Command(), OutputFormat.Compact, string.Empty, "agent", false, "Todos");

        Assert.Equal(["agent"], runtimes);
    }

    [Fact]
    public async Task SharedStorageUsesTheDefaultRuntime()
    {
        local.Setup(item => item.StorageList(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(new JsonObject());

        await fixture.InvokeWith(Command(), OutputFormat.Compact, string.Empty, "agent", true, "Todos");

        Assert.Equal(["default"], runtimes);
    }

    [Fact]
    public async Task ARunningRuntimeIsAskedOverTheProtocol()
    {
        fixture.Runtime.Setup(item => item.Optional(It.IsAny<CommandInvocation>(), It.IsAny<CancellationToken>())).ReturnsAsync(fixture.Client.Object);
        fixture.Reply("storage", """{"application":"Todos","states":["items"],"rejected":[],"storage":[]}""");

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "Todos");

        Assert.Equal("states items\n", result.Output.Replace("\r\n", "\n"));
        Assert.Equal("Todos", fixture.ParametersOf("storage")!["application"]!.GetValue<string>());
    }

    [Fact]
    public async Task JsonPrintsTheObject()
    {
        local.Setup(item => item.StorageList("Todos", It.IsAny<CancellationToken>())).ReturnsAsync(new JsonObject { ["states"] = new JsonArray("a") });

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Json, "Todos");

        Assert.Equal("a", JsonNode.Parse(result.Output)!["states"]![0]!.GetValue<string>());
    }

    [Theory]
    [InlineData("Todos", "show")]
    [InlineData("Todos", "reset")]
    [InlineData("Todos", "wipe")]
    [InlineData("Todos", "list", "x")]
    [InlineData("Todos", "export", "x")]
    public async Task BadArgumentsAreUsageErrors(params string[] words)
        => await Assert.ThrowsAsync<UsageException>(async () => await fixture.Invoke(Command(), OutputFormat.Compact, words));
}
