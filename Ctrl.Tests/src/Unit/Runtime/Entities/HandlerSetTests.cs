namespace Markwardt.ControlScript.Tests;

public sealed class HandlerSetTests : IAsyncLifetime
{
    private readonly EntityHarness harness = new();

    public Task InitializeAsync()
        => Task.CompletedTask;

    public async Task DisposeAsync()
        => await harness.DisposeAsync();

    private async Task<IHandlerSet> Load(string text)
    {
        await harness.Load(text);
        IHandlerSet handlers = new HandlerSet();
        handlers.Load(harness.Program);
        return handlers;
    }

    [Fact]
    public async Task AnEmptySetHasNothing()
        => Assert.False(new HandlerSet().Has("Start"));

    [Theory]
    [InlineData("Prepare")]
    [InlineData("Start")]
    [InlineData("Stop")]
    [InlineData("Reload")]
    public async Task EachEventIsRegistered(string eventName)
    {
        IHandlerSet handlers = await Load($"on {eventName} => null\n");
        Assert.True(handlers.Has(eventName));
    }

    [Fact]
    public async Task MessageHandlersReceiveTheirArguments()
    {
        IHandlerSet handlers = await Load("state seen = null\non Message(value)\n  seen = value\n");
        await harness.OnScheduler(async () => await handlers.Run("Message", [new StringValue("hi")]));
        Assert.Equal("\"hi\"", harness.State("seen").Describe());
    }

    [Fact]
    public async Task HandlersRunInDeclarationOrder()
    {
        IHandlerSet handlers = await Load("state log = \"\"\non Start => log += \"1\"\non Start => log += \"2\"\non Start => log += \"3\"\n");
        await harness.OnScheduler(async () => await handlers.Run("Start", []));
        Assert.Equal("\"123\"", harness.State("log").Describe());
    }

    [Fact]
    public async Task AHandlerThatThrowsStopsTheRun()
    {
        IHandlerSet handlers = await Load("state log = \"\"\non Start => log += \"1\"\non Start => throw Error(ErrorKind.UserError, \"x\")\non Start => log += \"3\"\n");
        await Assert.ThrowsAsync<ScriptException>(async () => await harness.OnScheduler(async () => await handlers.Run("Start", [])));
        Assert.Equal("\"1\"", harness.State("log").Describe());
    }

    [Fact]
    public async Task RunningAnEventWithoutHandlersDoesNothing()
    {
        IHandlerSet handlers = await Load("let x = 1\n");
        await harness.OnScheduler(async () => await handlers.Run("Start", []));
    }

    [Fact]
    public async Task ExtraArgumentsAreDroppedForAHandlerWithoutParameters()
    {
        IHandlerSet handlers = await Load("state n = 0\non Start => n += 1\n");
        await harness.OnScheduler(async () => await handlers.Run("Start", [new IntegerValue(1), new IntegerValue(2)]));
        Assert.Equal("1", harness.State("n").Describe());
    }

    [Fact]
    public async Task LoadingReplacesTheHandlers()
    {
        IHandlerSet handlers = await Load("on Start => null\n");
        harness.Source.Add("/app/Other.ctrl", "on Stop => null\n");
        IScriptProgram other = await harness.Loader.Load("/app/Other.ctrl", new ProgramLoadOptions { Reactive = harness.Graph });
        handlers.Load(other);
        Assert.False(handlers.Has("Start"));
        Assert.True(handlers.Has("Stop"));
    }
}
