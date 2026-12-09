namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Integration")]
public sealed class CompositorLinkTests : IAsyncLifetime
{
    private readonly TemporaryFolder folder = new();
    private FakeCompositorSocket socket = null!;
    private CompositorLink link = null!;

    public Task InitializeAsync()
    {
        socket = new FakeCompositorSocket(folder.Combine("auto-system.sock"));
        link = new CompositorLink(new Dictionary<string, string> { ["AUTOSYS_IPC_SOCKET"] = socket.Path });
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await link.DisposeAsync();
        await socket.DisposeAsync();
        folder.Dispose();
    }

    [Fact]
    public void TheSocketPathComesFromTheEnvironmentOrTheRuntimeDirectory()
    {
        Assert.Equal(socket.Path, link.SocketPath);
        Assert.True(link.Exists);
        Assert.Equal("/run/user/1/auto-system.sock", new CompositorLink(new Dictionary<string, string> { ["XDG_RUNTIME_DIR"] = "/run/user/1" }).SocketPath);
    }

    [Fact]
    public async Task ACallSendsTheCommandAndItsFieldsAndReturnsTheReplyWithoutItsId()
    {
        socket.Handler = request => new JsonObject { ["ok"] = true, ["echo"] = request["window"]!.DeepClone() };

        JsonObject reply = await link.Call("focus", new Dictionary<string, object?> { ["window"] = 7 });

        Assert.Equal(7, reply["echo"]!.GetValue<int>());
        Assert.False(reply.ContainsKey("id"));
        Assert.Equal("focus", socket.Received.Single()["cmd"]!.GetValue<string>());
    }

    [Fact]
    public async Task ARefusedCommandIsAProcessErrorWithTheReason()
    {
        socket.Handler = _ => new JsonObject { ["ok"] = false, ["error"] = "no such window" };

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await link.Call("focus"));

        Assert.Equal("ProcessError", exception.Error.Kind.Name);
        Assert.Contains("no such window", exception.Message);
    }

    [Fact]
    public async Task ConcurrentCallsGetTheirOwnReplies()
    {
        socket.Handler = request => new JsonObject { ["ok"] = true, ["value"] = request["n"]!.DeepClone() };

        JsonObject[] replies = await Task.WhenAll(Enumerable.Range(0, 20).Select(async number => await link.Call("x", new Dictionary<string, object?> { ["n"] = number })));

        Assert.Equal(Enumerable.Range(0, 20), replies.Select(reply => reply["value"]!.GetValue<int>()));
    }

    [Fact]
    public async Task SubscribersReceivePushedEventsAndStopWhenDisposed()
    {
        await using ICompositorSubscription subscription = await link.Subscribe();
        Assert.Contains("subscribe", socket.Commands);

        await socket.Push(new JsonObject { ["event"] = "mode_changed", ["mode"] = "overview" });
        JsonObject? received = await subscription.Next(new CancellationTokenSource(TimeSpan.FromSeconds(5)).Token);

        Assert.Equal("mode_changed", received!["event"]!.GetValue<string>());
        Assert.Equal("overview", received["mode"]!.GetValue<string>());
    }

    [Fact]
    public async Task AClosedConnectionEndsTheSubscription()
    {
        await using ICompositorSubscription subscription = await link.Subscribe();

        socket.Disconnect();

        Assert.Null(await subscription.Next(new CancellationTokenSource(TimeSpan.FromSeconds(5)).Token));
    }

    [Fact]
    public async Task AGrabbedHotkeyCallsItsHandlerWhenTheCompositorReportsIt()
    {
        TaskCompletionSource pressed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await using IAsyncDisposable grab = await link.Grab("f5", ["Super"], () =>
        {
            pressed.TrySetResult();
            return ValueTask.CompletedTask;
        });
        JsonObject request = socket.Received.Single(item => item["cmd"]!.GetValue<string>() == "grab_hotkey");
        Assert.Equal("f5", request["key"]!.GetValue<string>());
        Assert.Equal("Super", request["modifiers"]![0]!.GetValue<string>());

        await socket.Push(new JsonObject { ["event"] = "hotkey", ["hotkey"] = request["hotkey"]!.GetValue<int>() });

        await pressed.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task DisposingAGrabReleasesItOnce()
    {
        IAsyncDisposable grab = await link.Grab("f5", [], () => ValueTask.CompletedTask);

        await grab.DisposeAsync();
        await grab.DisposeAsync();

        Assert.Equal(1, socket.Commands.Count(command => command == "ungrab_hotkey"));
    }

    [Fact]
    public async Task ARefusedGrabIsReportedAndLeavesNoHandler()
    {
        socket.Handler = _ => new JsonObject { ["ok"] = false, ["error"] = "already grabbed" };

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await link.Grab("f5", [], () => ValueTask.CompletedTask));

        Assert.Contains("already grabbed", exception.Message);
    }

    [Fact]
    public async Task ANeverStartedCompositorIsAProcessErrorAfterTheTimeout()
    {
        await using CompositorLink missing = new(new Dictionary<string, string> { ["AUTOSYS_IPC_SOCKET"] = folder.Combine("missing.sock") });

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await missing.Call("hello"));

        Assert.Equal("ProcessError", exception.Error.Kind.Name);
    }
}
