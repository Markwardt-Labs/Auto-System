namespace Markwardt.ControlScript.Tests;

public sealed class DbusSubscriptionTests
{
    private readonly Mock<IDbusConnection> connection = new();
    private readonly Channel<DbusMessage> channel = Channel.CreateUnbounded<DbusMessage>();

    public DbusSubscriptionTests()
    {
        connection.SetupGet(item => item.Signals).Returns(channel.Reader);
        connection.Setup(item => item.Call(It.IsAny<DbusCall>(), It.IsAny<CancellationToken>())).ReturnsAsync(new DbusMessage { Kind = DbusMessageKind.MethodReturn });
    }

    private DbusMessage Signal(string member, string? destination = null)
        => new() { Kind = DbusMessageKind.Signal, Path = "/p", Interface = "i.f", Member = member, Destination = destination };

    [Fact]
    public async Task StartAddsTheMatchRuleToTheBus()
    {
        await new DbusSubscription(connection.Object, new DbusMatch { Member = "S" }).Start();
        connection.Verify(item => item.Call(It.Is<DbusCall>(call => call.Destination == "org.freedesktop.DBus" && call.Member == "AddMatch" && (string?)call.Arguments[0].Scalar == "type='signal',member='S'"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task NextReturnsMatchingSignalsInOrder()
    {
        DbusSubscription subscription = new(connection.Object, new DbusMatch { Member = "S" });
        channel.Writer.TryWrite(Signal("S"));
        channel.Writer.TryWrite(Signal("S"));
        Assert.Equal("S", (await subscription.Next())!.Member);
        Assert.Equal("S", (await subscription.Next())!.Member);
    }

    [Fact]
    public async Task NextSkipsSignalsThatDoNotMatch()
    {
        DbusSubscription subscription = new(connection.Object, new DbusMatch { Member = "Wanted" });
        channel.Writer.TryWrite(Signal("Other"));
        channel.Writer.TryWrite(Signal("Wanted", destination: ":1.1"));
        channel.Writer.TryWrite(Signal("Wanted"));
        DbusMessage message = (await subscription.Next())!;
        Assert.Equal("Wanted", message.Member);
        Assert.Null(message.Destination);
    }

    [Fact]
    public async Task NextReturnsNullWhenTheChannelCompletes()
    {
        DbusSubscription subscription = new(connection.Object, new DbusMatch());
        channel.Writer.TryComplete();
        Assert.Null(await subscription.Next());
    }

    [Fact]
    public async Task NextWaitsForASignal()
    {
        DbusSubscription subscription = new(connection.Object, new DbusMatch());
        Task<DbusMessage?> next = subscription.Next().AsTask();
        await Task.Delay(50);
        Assert.False(next.IsCompleted);
        channel.Writer.TryWrite(Signal("Late"));
        Assert.Equal("Late", (await next.WaitAsync(TimeSpan.FromSeconds(5)))!.Member);
    }

    [Fact]
    public async Task NextHonoursCancellation()
    {
        DbusSubscription subscription = new(connection.Object, new DbusMatch());
        using CancellationTokenSource cancel = new(TimeSpan.FromMilliseconds(50));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await subscription.Next(cancel.Token));
    }

    [Fact]
    public async Task DisposeDisposesTheConnection()
    {
        await new DbusSubscription(connection.Object, new DbusMatch()).DisposeAsync();
        connection.Verify(item => item.DisposeAsync(), Times.Once);
    }
}
