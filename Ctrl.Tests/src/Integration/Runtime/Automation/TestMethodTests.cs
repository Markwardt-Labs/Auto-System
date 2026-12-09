namespace Markwardt.ControlScript.Tests;

public sealed class TestMethodTests
{
    private static TestReport Report(params TestOutcome[] results)
        => new() { File = "/a.ctrl", Results = results, Duration = TimeSpan.FromMilliseconds(1500) };

    [Fact]
    public async Task TheMethodForwardsTheRequestToTheGateway()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        TestRunRequest? seen = null;
        harness.Gateway.Setup(gateway => gateway.Test(It.IsAny<TestRunRequest>(), It.IsAny<CancellationToken>())).Callback<TestRunRequest, CancellationToken>((request, _) => seen = request).ReturnsAsync(Report());
        IIpcClient client = await harness.Client();

        await client.Call("test", new JsonObject { ["file"] = "/a.ctrl", ["filter"] = "Adds", ["live"] = true, ["timeoutMs"] = 2500 });

        Assert.Equal("/a.ctrl", seen!.File);
        Assert.Equal("Adds", seen.Filter);
        Assert.True(seen.Live);
        Assert.Equal(TimeSpan.FromMilliseconds(2500), seen.WallTimeout);
    }

    [Fact]
    public async Task TheMethodUsesDefaultsWhenOnlyAFileIsGiven()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        TestRunRequest? seen = null;
        harness.Gateway.Setup(gateway => gateway.Test(It.IsAny<TestRunRequest>(), It.IsAny<CancellationToken>())).Callback<TestRunRequest, CancellationToken>((request, _) => seen = request).ReturnsAsync(Report());
        IIpcClient client = await harness.Client();

        await client.Call("test", new JsonObject { ["file"] = "/a.ctrl" });

        Assert.Null(seen!.Filter);
        Assert.False(seen.Live);
        Assert.Equal(TimeSpan.FromSeconds(60), seen.WallTimeout);
    }

    [Fact]
    public async Task TheMethodRequiresAFile()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        IIpcClient client = await harness.Client();

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Call("test", new JsonObject()));

        Assert.Equal(IpcErrorCode.InvalidParams, failure.Code);
    }

    [Fact]
    public async Task TheMethodRejectsABadLiveFlag()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        IIpcClient client = await harness.Client();

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Call("test", new JsonObject { ["file"] = "/a.ctrl", ["live"] = "yes" }));

        Assert.Equal(IpcErrorCode.InvalidParams, failure.Code);
    }

    [Fact]
    public async Task TheResultCarriesCountsAndDuration()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        harness.Gateway.Setup(gateway => gateway.Test(It.IsAny<TestRunRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(Report(new TestOutcome { Name = "A", Passed = true }, new TestOutcome { Name = "B", Passed = false, Message = "m" }));
        IIpcClient client = await harness.Client();

        JsonNode result = (await client.Call("test", new JsonObject { ["file"] = "/a.ctrl" }))!;

        Assert.False(result["ok"]!.GetValue<bool>());
        Assert.Equal(1, result["passed"]!.GetValue<int>());
        Assert.Equal(1, result["failed"]!.GetValue<int>());
        Assert.Equal(1500, result["durationMs"]!.GetValue<long>());
        Assert.Equal("/a.ctrl", result["file"]!.GetValue<string>());
    }

    [Fact]
    public async Task EachResultCarriesItsDetails()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        harness.Gateway.Setup(gateway => gateway.Test(It.IsAny<TestRunRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(Report(new TestOutcome { Name = "B", Passed = false, Kind = "AssertionError", Message = "m", Location = "/a.ctrl:9", Screenshot = "/s/1.png", Screenshots = ["/s/1.png", "/s/2.png"], Duration = TimeSpan.FromMilliseconds(42) }));
        IIpcClient client = await harness.Client();

        JsonNode result = (await client.Call("test", new JsonObject { ["file"] = "/a.ctrl" }))!["results"]![0]!;

        Assert.Equal("B", result["name"]!.GetValue<string>());
        Assert.Equal("AssertionError", result["kind"]!.GetValue<string>());
        Assert.Equal("/a.ctrl:9", result["location"]!.GetValue<string>());
        Assert.Equal("/s/1.png", result["screenshot"]!.GetValue<string>());
        Assert.Equal(2, result["screenshots"]!.AsArray().Count);
        Assert.Equal(42, result["durationMs"]!.GetValue<long>());
        Assert.True(result["untrusted"]!.GetValue<bool>());
    }

    [Fact]
    public async Task APassingResultIsNotMarkedUntrusted()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        harness.Gateway.Setup(gateway => gateway.Test(It.IsAny<TestRunRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(Report(new TestOutcome { Name = "A", Passed = true }));
        IIpcClient client = await harness.Client();

        JsonNode result = (await client.Call("test", new JsonObject { ["file"] = "/a.ctrl" }))!["results"]![0]!;

        Assert.False(result["untrusted"]!.GetValue<bool>());
        Assert.Empty(result["screenshots"]!.AsArray());
    }

    [Fact]
    public async Task AGatewayErrorBecomesAnApplicationError()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        harness.Gateway.Setup(gateway => gateway.Test(It.IsAny<TestRunRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(new IpcException(IpcErrorCode.ApplicationError, "No test matches 'x'", "NotFoundError"));
        IIpcClient client = await harness.Client();

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Call("test", new JsonObject { ["file"] = "/a.ctrl" }));

        Assert.Equal("NotFoundError", failure.Kind);
    }

    [Fact]
    public void TheEncoderWritesOneObjectPerOutcome()
    {
        IpcEncoder encoder = new(new DiagnosticRenderer(), new JsonFormat());

        JsonObject json = encoder.Test(new TestOutcome { Name = "T", Passed = true, Duration = TimeSpan.FromSeconds(2) });

        Assert.Equal(2000, json["durationMs"]!.GetValue<long>());
        Assert.Null(json["kind"]);
        Assert.Null(json["message"]);
    }
}
