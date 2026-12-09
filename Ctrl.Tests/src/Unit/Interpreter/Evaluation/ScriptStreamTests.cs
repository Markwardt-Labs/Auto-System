namespace Markwardt.ControlScript.Tests;

public sealed class ScriptStreamTests
{
    private readonly ScriptHarness harness = new();

    private async Task<ScriptValue> Consume(IScriptStream stream, string body)
    {
        IScriptProgram program = await harness.LoadText("function Main(lines)\n" + string.Join('\n', body.Split('\n').Select(line => "  " + line)) + "\n");
        return await program.CallFunction("Main", CallArguments.Of((ScriptValue)stream));
    }

    [Fact]
    public async Task AForLoopIteratesAStreamAndClosesItAtTheEnd()
    {
        FakeItemStream stream = new(new StringValue("a"), new StringValue("b"));

        ScriptValue result = await Consume(stream, "let seen = []\nfor line in lines\n  seen.Add(line)\nseen");

        Assert.Equal("[\"a\", \"b\"]", result.Describe());
        Assert.Equal(1, stream.Closed);
    }

    [Fact]
    public async Task BreakClosesTheStream()
    {
        FakeItemStream stream = new(new IntegerValue(1), new IntegerValue(2), new IntegerValue(3));

        ScriptValue result = await Consume(stream, "let last = 0\nfor n in lines\n  last = n\n  if n == 2\n    break\nlast");

        Assert.Equal("2", result.Describe());
        Assert.Equal(1, stream.Closed);
    }

    [Fact]
    public async Task ContinueSkipsToTheNextStreamItem()
    {
        FakeItemStream stream = new(new IntegerValue(1), new IntegerValue(2), new IntegerValue(3));

        ScriptValue result = await Consume(stream, "let sum = 0\nfor n in lines\n  if n == 2 then continue\n  sum += n\nsum");

        Assert.Equal("4", result.Describe());
    }

    [Fact]
    public async Task ReturnAndErrorsInsideTheLoopCloseTheStream()
    {
        FakeItemStream returned = new(new IntegerValue(1));
        FakeItemStream thrown = new(new IntegerValue(1));

        ScriptValue early = await Consume(returned, "for n in lines\n  return n * 10\n0");
        await Assert.ThrowsAsync<ScriptException>(async () => await Consume(thrown, "for n in lines\n  throw \"bad\""));

        Assert.Equal("10", early.Describe());
        Assert.Equal(1, returned.Closed);
        Assert.Equal(1, thrown.Closed);
    }

    [Fact]
    public async Task DestructuringWorksOnStreamItems()
    {
        FakeItemStream stream = new(ListValue.Of([new StringValue("k"), new IntegerValue(1)]));

        ScriptValue result = await Consume(stream, "let out = []\nfor [name, value] in lines\n  out.Add(\"{name}={value}\")\nout");

        Assert.Equal("[\"k=1\"]", result.Describe());
    }

    [Fact]
    public async Task AnEmptyStreamRunsTheBodyZeroTimes()
    {
        FakeItemStream stream = new();

        ScriptValue result = await Consume(stream, "let n = 0\nfor line in lines\n  n += 1\nn");

        Assert.Equal("0", result.Describe());
        Assert.Equal(1, stream.Closed);
    }

    [Fact]
    public async Task StreamReadsReceiveTheCancellationToken()
    {
        FakeItemStream stream = new(new IntegerValue(1));
        IScriptProgram program = await harness.LoadText("function Main(lines)\n  for n in lines\n    n\n");
        using CancellationTokenSource cancellation = new();

        await program.CallFunction("Main", CallArguments.Of((ScriptValue)stream), cancellation.Token);

        Assert.Equal(cancellation.Token, stream.LastToken);
    }

    [Fact]
    public async Task ACancelledWaitSurfacesAsACancelledErrorAndClosesTheStream()
    {
        FakeSlowStream stream = new();
        IScriptProgram program = await harness.LoadText("function Main(lines)\n  for n in lines\n    n\n");
        using CancellationTokenSource cancellation = new();

        Task<ScriptValue> running = program.CallFunction("Main", CallArguments.Of((ScriptValue)stream), cancellation.Token).AsTask();
        cancellation.Cancel();
        Exception exception = await Assert.ThrowsAnyAsync<Exception>(async () => await running);

        Assert.True(exception is OperationCanceledException or ScriptException);
        Assert.Equal(1, stream.Closed);
    }

    [Fact]
    public async Task ACancelledStreamWaitCanBeCaughtInTheScript()
    {
        FakeSlowStream stream = new();
        IScriptProgram program = await harness.LoadText("function Main(lines)\n  try\n    for n in lines\n      n\n  catch failure\n    \"caught\"\n");
        using CancellationTokenSource cancellation = new();

        Task<ScriptValue> running = program.CallFunction("Main", CallArguments.Of((ScriptValue)stream), cancellation.Token).AsTask();
        cancellation.Cancel();

        Assert.Equal("\"caught\"", (await running).Describe());
    }

    [Fact]
    public async Task ANonStreamHandleIsNotIterable()
        => Assert.Equal("TypeError", await harness.FailureKind("for x in Dark\n  x"));
}
