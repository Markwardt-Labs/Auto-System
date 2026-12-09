namespace Markwardt.ControlScript.Tests;

public sealed class OutputRelayTests
{
    private readonly Mock<IIpcSession> session = new();
    private readonly List<(string Stream, string Text)> sent = [];

    public OutputRelayTests()
        => session.Setup(item => item.Notify("output", It.IsAny<JsonNode?>(), It.IsAny<CancellationToken>()))
            .Callback<string, JsonNode?, CancellationToken>((_, parameters, _) => sent.Add((parameters!["stream"]!.GetValue<string>(), parameters["text"]!.GetValue<string>())))
            .Returns(ValueTask.CompletedTask);

    [Fact]
    public async Task WhatIsWrittenArrivesInOrderWithItsStream()
    {
        await using (OutputRelay relay = new(session.Object, () => { }))
        {
            relay.Output.WriteLine("one");
            await relay.Error.WriteLineAsync("two".AsMemory(), CancellationToken.None);
            relay.Output.Write('3');
        }

        Assert.Equal([("out", "one\n"), ("error", "two\n"), ("out", "3")], sent);
    }

    [Fact]
    public async Task LongTextIsSentInPieces()
    {
        string text = new('x', 600_000);

        await using (OutputRelay relay = new(session.Object, () => { }))
        {
            relay.Output.Write(text);
        }

        Assert.Equal(3, sent.Count);
        Assert.Equal(text, string.Concat(sent.Select(item => item.Text)));
    }

    [Fact]
    public async Task AClientTooFarBehindIsGivenUpOnOnce()
    {
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        session.Setup(item => item.Notify("output", It.IsAny<JsonNode?>(), It.IsAny<CancellationToken>())).Returns(new ValueTask(release.Task));
        int overflows = 0;
        OutputRelay relay = new(session.Object, () => overflows++, maximumWaiting: 10);

        relay.Output.Write("12345678");
        relay.Output.Write("12345678");
        relay.Output.Write("12345678");

        Assert.Equal(1, overflows);
        release.SetResult();
        await relay.DisposeAsync();
    }
}
