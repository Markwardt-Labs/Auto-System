namespace Markwardt.ControlScript.Tests;

public sealed class DbusTransportTests
{
    private readonly Mock<IDbusConnector> connector = new();
    private readonly List<Mock<IDbusConnection>> connections = [];
    private int connects;

    private Mock<IDbusConnection> Connection(Func<DbusCall, DbusMessage>? reply = null)
    {
        Mock<IDbusConnection> connection = new();
        connection.SetupGet(item => item.IsConnected).Returns(true);
        connection.Setup(item => item.Call(It.IsAny<DbusCall>(), It.IsAny<CancellationToken>())).Returns<DbusCall, CancellationToken>((call, _) => ValueTask.FromResult(reply?.Invoke(call) ?? new DbusMessage { Kind = DbusMessageKind.MethodReturn, Body = [DbusValue.String(call.Member)] }));
        connection.SetupGet(item => item.Signals).Returns(Channel.CreateUnbounded<DbusMessage>().Reader);
        connections.Add(connection);
        return connection;
    }

    private DbusTransport Create(params Mock<IDbusConnection>[] queue)
    {
        Queue<Mock<IDbusConnection>> remaining = new(queue);
        connector.Setup(item => item.Connect(It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns<string, CancellationToken>((_, _) =>
        {
            connects++;
            return ValueTask.FromResult(remaining.Dequeue().Object);
        });
        return new DbusTransport(connector.Object);
    }

    private DbusCall Call(string member = "M")
        => new() { Destination = "a.b", Path = "/", Interface = "i.f", Member = member };

    [Fact]
    public async Task CallsReturnTheReplyBody()
    {
        DbusTransport transport = Create(Connection());
        Assert.Equal("Hello", (await transport.Call("Session", Call("Hello")))[0].Scalar);
    }

    [Fact]
    public async Task ASharedConnectionServesManyCalls()
    {
        DbusTransport transport = Create(Connection());
        await transport.Call("Session", Call());
        await transport.Call("Session", Call());
        Assert.Equal(1, connects);
    }

    [Fact]
    public async Task EachBusGetsItsOwnConnection()
    {
        DbusTransport transport = Create(Connection(), Connection());
        await transport.Call("Session", Call());
        await transport.Call("System", Call());
        Assert.Equal(2, connects);
        connector.Verify(item => item.Connect("Session", It.IsAny<CancellationToken>()), Times.Once);
        connector.Verify(item => item.Connect("System", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ADeadConnectionIsReplacedOnTheNextCall()
    {
        Mock<IDbusConnection> first = Connection();
        DbusTransport transport = Create(first, Connection());
        await transport.Call("Session", Call());
        first.SetupGet(item => item.IsConnected).Returns(false);
        await transport.Call("Session", Call());
        Assert.Equal(2, connects);
    }

    [Fact]
    public async Task ACallThatFindsTheConnectionDeadReconnectsOnce()
    {
        Mock<IDbusConnection> first = Connection();
        first.Setup(item => item.Call(It.IsAny<DbusCall>(), It.IsAny<CancellationToken>())).Returns<DbusCall, CancellationToken>((_, _) =>
        {
            first.SetupGet(item => item.IsConnected).Returns(false);
            throw new DbusException("org.freedesktop.DBus.Error.Disconnected", "gone");
        });
        DbusTransport transport = Create(first, Connection());
        Assert.Equal("M", (await transport.Call("Session", Call()))[0].Scalar);
        Assert.Equal(2, connects);
    }

    [Fact]
    public async Task OtherErrorsPropagateWithoutReconnecting()
    {
        Mock<IDbusConnection> first = Connection();
        first.Setup(item => item.Call(It.IsAny<DbusCall>(), It.IsAny<CancellationToken>())).Throws(new DbusException("org.example.Failed", "x"));
        DbusTransport transport = Create(first, Connection());
        Assert.Equal("org.example.Failed", (await Assert.ThrowsAsync<DbusException>(async () => await transport.Call("Session", Call()))).ErrorName);
        Assert.Equal(1, connects);
    }

    [Fact]
    public async Task ConnectionFailuresPropagate()
    {
        connector.Setup(item => item.Connect(It.IsAny<string>(), It.IsAny<CancellationToken>())).Throws(new DbusException("org.freedesktop.DBus.Error.NoServer", "none"));
        DbusTransport transport = new(connector.Object);
        Assert.Equal("org.freedesktop.DBus.Error.NoServer", (await Assert.ThrowsAsync<DbusException>(async () => await transport.Call("Session", Call()))).ErrorName);
    }

    [Fact]
    public async Task ConcurrentFirstCallsConnectOnce()
    {
        DbusTransport transport = Create(Connection());
        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => transport.Call("Session", Call()).AsTask()));
        Assert.Equal(1, connects);
    }

    [Fact]
    public async Task SubscribeUsesADedicatedConnectionAndAddsTheMatchRule()
    {
        Mock<IDbusConnection> shared = Connection();
        Mock<IDbusConnection> dedicated = Connection();
        DbusTransport transport = Create(shared, dedicated);
        await transport.Call("Session", Call());
        await using IDbusSubscription subscription = await transport.Subscribe("Session", new DbusMatch { Sender = "a.b", Member = "S" });
        Assert.Equal(2, connects);
        dedicated.Verify(item => item.Call(It.Is<DbusCall>(call => call.Member == "AddMatch" && (string?)call.Arguments[0].Scalar == "type='signal',sender='a.b',member='S'"), It.IsAny<CancellationToken>()), Times.Once);
        shared.Verify(item => item.Call(It.Is<DbusCall>(call => call.Member == "AddMatch"), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task EachSubscriptionGetsItsOwnConnection()
    {
        DbusTransport transport = Create(Connection(), Connection());
        await using IDbusSubscription first = await transport.Subscribe("Session", new DbusMatch());
        await using IDbusSubscription second = await transport.Subscribe("Session", new DbusMatch());
        Assert.Equal(2, connects);
    }

    [Fact]
    public async Task AFailedAddMatchDisposesTheConnection()
    {
        Mock<IDbusConnection> dedicated = Connection();
        dedicated.Setup(item => item.Call(It.IsAny<DbusCall>(), It.IsAny<CancellationToken>())).Throws(new DbusException("org.freedesktop.DBus.Error.MatchRuleInvalid", "bad"));
        DbusTransport transport = Create(dedicated);
        await Assert.ThrowsAsync<DbusException>(async () => await transport.Subscribe("Session", new DbusMatch()));
        dedicated.Verify(item => item.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task DisposingASubscriptionDisposesItsConnection()
    {
        Mock<IDbusConnection> dedicated = Connection();
        DbusTransport transport = Create(dedicated);
        IDbusSubscription subscription = await transport.Subscribe("Session", new DbusMatch());
        await subscription.DisposeAsync();
        dedicated.Verify(item => item.DisposeAsync(), Times.Once);
    }
}
