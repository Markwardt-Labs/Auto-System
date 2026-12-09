namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class CompositorScriptTests : IAsyncLifetime
{
    private readonly UnitHost unit = new();
    private readonly ScriptHarness harness = new();
    private readonly TemporaryFolder folder = new();
    private FakeCompositorSocket socket = null!;
    private CompositorLink link = null!;
    private IInstanceContext context = null!;

    public Task InitializeAsync()
    {
        socket = new FakeCompositorSocket(folder.Combine("auto-system.sock"));
        link = new CompositorLink(new Dictionary<string, string> { ["AUTOSYS_IPC_SOCKET"] = socket.Path });
        new CompositorLibrary(unit.Accessor, link, new JsonFormat(), new CompositorThumbnails(new Dictionary<string, string> { ["XDG_CACHE_HOME"] = folder.Combine("cache") })).Register(harness.Registry);
        new StreamLibrary().Register(harness.Registry);
        context = unit.Context(new PermissionGrant());
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await context.Stop();
        await link.DisposeAsync();
        await socket.DisposeAsync();
        folder.Dispose();
    }

    private async Task<ScriptValue> Run(string body, IInstanceContext? on = null)
    {
        using IDisposable scope = unit.Accessor.Enter(on ?? context);
        return await harness.Run(body);
    }

    [Fact]
    public async Task CallSendsTheCommandWithItsArgumentsAndReturnsTheReplyAsAMap()
    {
        socket.Handler = request => new JsonObject { ["ok"] = true, ["window"] = request["window"]!.DeepClone(), ["tags"] = new JsonArray("a", "b") };

        ScriptValue result = await Run("return Compositor.Call(\"focus\", Map(window: 12))");

        MapValue map = Assert.IsType<MapValue>(result);
        Assert.Equal(12, ((IntegerValue)map.Get("window")).Value);
        Assert.Equal(2, ((ListValue)map.Get("tags")).Items.Count);
        Assert.Equal(12, socket.Received.Single()["window"]!.GetValue<int>());
    }

    [Fact]
    public async Task ARefusedCommandThrowsAProcessErrorTheScriptCanCatch()
    {
        socket.Handler = _ => new JsonObject { ["ok"] = false, ["error"] = "no such window" };

        ScriptValue result = await Run("try\n  Compositor.Call(\"focus\", Map(window: 1))\n  return \"no error\"\ncatch failure\n  return failure.Message");

        Assert.Contains("no such window", ((StringValue)result).Text);
    }

    [Fact]
    public async Task EventsAreAStreamOfMaps()
    {
        Task<ScriptValue> running = Run("constant events = Compositor.Events()\nreturn events.Next()");
        while (!socket.Commands.Contains("subscribe"))
        {
            await Task.Delay(10);
        }

        await socket.Push(new JsonObject { ["event"] = "window_opened", ["window"] = new JsonObject { ["id"] = 3 } });

        MapValue map = Assert.IsType<MapValue>(await running.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Equal("window_opened", ((StringValue)map.Get("event")).Text);
    }

    [Fact]
    public async Task EveryFunctionNeedsTheCompositorPermission()
    {
        IInstanceContext limited = unit.Context(new PermissionGrant { Permissions = new HashSet<string> { "ReadFiles" } });
        try
        {
            ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await Run("return Compositor.Call(\"hello\")", limited));
            Assert.Equal("PermissionError", exception.Error.Kind.Name);
            Assert.Contains("Compositor", exception.Message);
        }
        finally
        {
            await limited.Stop();
        }
    }

    [Fact]
    public async Task TheSocketPathIsReported()
        => Assert.Equal(socket.Path, ((StringValue)await Run("return Compositor.SocketPath()")).Text);
}
