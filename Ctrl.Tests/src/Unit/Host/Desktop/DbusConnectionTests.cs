namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class DbusConnectionTests : IAsyncLifetime
{
    private readonly DbusCodec codec = new();
    private readonly MemoryDuplexStream client;
    private readonly MemoryDuplexStream server;
    private readonly List<DbusConnection> connections = [];

    public DbusConnectionTests()
        => (client, server) = MemoryDuplexStream.Pair();

    public Task InitializeAsync()
        => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        foreach (DbusConnection connection in connections)
        {
            await connection.DisposeAsync();
        }

        await server.DisposeAsync();
    }

    private DbusConnection Connect()
    {
        DbusConnection connection = new(client, codec);
        connections.Add(connection);
        return connection;
    }

    private async Task<DbusMessage> Receive()
    {
        byte[] prefix = new byte[16];
        await server.ReadExactlyAsync(prefix);
        byte[] message = new byte[codec.MessageLength(prefix)];
        prefix.CopyTo(message, 0);
        await server.ReadExactlyAsync(message.AsMemory(16));
        return codec.Decode(message);
    }

    private async Task Send(DbusMessage message)
        => await server.WriteAsync(codec.Encode(message));

    private DbusMessage Return(DbusMessage call, params DbusValue[] body)
        => new() { Kind = DbusMessageKind.MethodReturn, Serial = 100, ReplySerial = call.Serial, Body = body };

    private DbusCall Call(string member = "Ping", params DbusValue[] arguments)
        => new() { Destination = "org.example", Path = "/", Interface = "org.example.I", Member = member, Arguments = arguments };

    private async Task Handshake(DbusConnection connection, string unique = ":1.42")
    {
        Task hello = connection.Hello().AsTask();
        DbusMessage call = await Receive();
        Assert.Equal("Hello", call.Member);
        await Send(Return(call, DbusValue.String(unique)));
        await hello;
    }

    [Fact]
    public async Task HelloRecordsTheUniqueName()
    {
        DbusConnection connection = Connect();
        await Handshake(connection);
        Assert.Equal(":1.42", connection.UniqueName);
        Assert.True(connection.IsConnected);
    }

    [Fact]
    public async Task HelloIsAddressedToTheBusDaemon()
    {
        DbusConnection connection = Connect();
        Task hello = connection.Hello().AsTask();
        DbusMessage call = await Receive();
        Assert.Equal("org.freedesktop.DBus", call.Destination);
        Assert.Equal("/org/freedesktop/DBus", call.Path);
        Assert.Equal("org.freedesktop.DBus", call.Interface);
        Assert.Equal(DbusMessageKind.MethodCall, call.Kind);
        await Send(Return(call, DbusValue.String(":1.1")));
        await hello;
    }

    [Fact]
    public async Task CallsGetIncreasingSerialsAndReturnTheReply()
    {
        DbusConnection connection = Connect();
        Task<DbusMessage> first = connection.Call(Call("A", DbusValue.String("x"))).AsTask();
        DbusMessage callA = await Receive();
        Assert.Equal("A", callA.Member);
        Assert.Equal("x", callA.Body[0].Scalar);
        await Send(Return(callA, DbusValue.Int32(7)));
        Assert.Equal(7, (await first).Body[0].Scalar);
        Task<DbusMessage> second = connection.Call(Call("B")).AsTask();
        DbusMessage callB = await Receive();
        Assert.True(callB.Serial > callA.Serial);
        await Send(Return(callB));
        Assert.Empty((await second).Body);
    }

    [Fact]
    public async Task RepliesAreMatchedBySerialEvenWhenTheyArriveOutOfOrder()
    {
        DbusConnection connection = Connect();
        Task<DbusMessage> a = connection.Call(Call("A")).AsTask();
        DbusMessage callA = await Receive();
        Task<DbusMessage> b = connection.Call(Call("B")).AsTask();
        DbusMessage callB = await Receive();
        await Send(Return(callB, DbusValue.String("for B")));
        await Send(Return(callA, DbusValue.String("for A")));
        Assert.Equal("for A", (await a).Body[0].Scalar);
        Assert.Equal("for B", (await b).Body[0].Scalar);
    }

    [Fact]
    public async Task ErrorRepliesThrowWithTheNameAndText()
    {
        DbusConnection connection = Connect();
        Task<DbusMessage> pending = connection.Call(Call()).AsTask();
        DbusMessage call = await Receive();
        await Send(new DbusMessage { Kind = DbusMessageKind.Error, Serial = 5, ReplySerial = call.Serial, ErrorName = "org.example.Error.Nope", Body = [DbusValue.String("it failed")] });
        DbusException error = await Assert.ThrowsAsync<DbusException>(async () => await pending);
        Assert.Equal("org.example.Error.Nope", error.ErrorName);
        Assert.Equal("it failed", error.Detail);
        Assert.Equal("org.example.Error.Nope: it failed", error.Message);
        Assert.True(connection.IsConnected);
    }

    [Fact]
    public async Task AnErrorWithoutATextHasAnEmptyDetail()
    {
        DbusConnection connection = Connect();
        Task<DbusMessage> pending = connection.Call(Call()).AsTask();
        DbusMessage call = await Receive();
        await Send(new DbusMessage { Kind = DbusMessageKind.Error, Serial = 5, ReplySerial = call.Serial, ErrorName = "org.example.E" });
        Assert.Equal(string.Empty, (await Assert.ThrowsAsync<DbusException>(async () => await pending)).Detail);
    }

    [Fact]
    public async Task SignalsArriveOnTheChannel()
    {
        DbusConnection connection = Connect();
        await Send(new DbusMessage { Kind = DbusMessageKind.Signal, Serial = 1, Path = "/p", Interface = "i.f", Member = "S", Sender = ":1.9", Body = [DbusValue.String("payload")] });
        DbusMessage signal = await connection.Signals.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("S", signal.Member);
        Assert.Equal("payload", signal.Body[0].Scalar);
    }

    [Fact]
    public async Task APeerPingIsAnswered()
    {
        Connect();
        await Send(new DbusMessage { Kind = DbusMessageKind.MethodCall, Serial = 9, Sender = ":1.3", Path = "/", Interface = "org.freedesktop.DBus.Peer", Member = "Ping", Destination = ":1.1" });
        DbusMessage reply = await Receive();
        Assert.Equal(DbusMessageKind.MethodReturn, reply.Kind);
        Assert.Equal(9u, reply.ReplySerial);
        Assert.Equal(":1.3", reply.Destination);
    }

    [Fact]
    public async Task OtherPeerCallsGetUnknownMethod()
    {
        Connect();
        await Send(new DbusMessage { Kind = DbusMessageKind.MethodCall, Serial = 9, Sender = ":1.3", Path = "/", Interface = "a.b", Member = "Do", Destination = ":1.1" });
        DbusMessage reply = await Receive();
        Assert.Equal(DbusMessageKind.Error, reply.Kind);
        Assert.Equal("org.freedesktop.DBus.Error.UnknownMethod", reply.ErrorName);
        Assert.Equal(9u, reply.ReplySerial);
    }

    [Fact]
    public async Task ACallThatIsNeverAnsweredTimesOutWithNoReply()
    {
        DbusConnection connection = Connect();
        DbusException error = await Assert.ThrowsAsync<DbusException>(async () => await connection.Call(Call() with { Timeout = TimeSpan.FromMilliseconds(100) }));
        Assert.Equal("org.freedesktop.DBus.Error.NoReply", error.ErrorName);
        Assert.True(connection.IsConnected);
    }

    [Fact]
    public async Task CancellingACallThrowsOperationCanceled()
    {
        DbusConnection connection = Connect();
        using CancellationTokenSource cancel = new(TimeSpan.FromMilliseconds(100));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await connection.Call(Call(), cancel.Token));
    }

    [Fact]
    public async Task ALateReplyAfterATimeoutIsIgnored()
    {
        DbusConnection connection = Connect();
        Task<DbusMessage> timedOut = connection.Call(Call("A") with { Timeout = TimeSpan.FromMilliseconds(80) }).AsTask();
        DbusMessage callA = await Receive();
        await Assert.ThrowsAsync<DbusException>(async () => await timedOut);
        await Send(Return(callA, DbusValue.Int32(1)));
        Task<DbusMessage> next = connection.Call(Call("B")).AsTask();
        DbusMessage callB = await Receive();
        await Send(Return(callB, DbusValue.Int32(2)));
        Assert.Equal(2, (await next).Body[0].Scalar);
    }

    [Fact]
    public async Task ClosingTheStreamFailsPendingCallsAndMarksTheConnectionClosed()
    {
        DbusConnection connection = Connect();
        Task<DbusMessage> pending = connection.Call(Call()).AsTask();
        await Receive();
        await server.DisposeAsync();
        DbusException error = await Assert.ThrowsAsync<DbusException>(async () => await pending.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal("org.freedesktop.DBus.Error.Disconnected", error.ErrorName);
        Assert.False(connection.IsConnected);
    }

    [Fact]
    public async Task CallsOnAClosedConnectionFailAtOnce()
    {
        DbusConnection connection = Connect();
        await server.DisposeAsync();
        await WaitUntilClosed(connection);
        Assert.Equal("org.freedesktop.DBus.Error.Disconnected", (await Assert.ThrowsAsync<DbusException>(async () => await connection.Call(Call()))).ErrorName);
    }

    [Fact]
    public async Task TheSignalChannelCompletesWhenTheConnectionCloses()
    {
        DbusConnection connection = Connect();
        await server.DisposeAsync();
        await WaitUntilClosed(connection);
        Assert.False(await connection.Signals.WaitToReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task GarbageClosesTheConnection()
    {
        DbusConnection connection = Connect();
        await server.WriteAsync(new byte[32]);
        await WaitUntilClosed(connection);
        Assert.False(connection.IsConnected);
    }

    [Fact]
    public async Task DisposingTheConnectionFailsPendingCalls()
    {
        DbusConnection connection = Connect();
        Task<DbusMessage> pending = connection.Call(Call()).AsTask();
        await Receive();
        await connection.DisposeAsync();
        await Assert.ThrowsAnyAsync<Exception>(async () => await pending.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.False(connection.IsConnected);
    }

    [Fact]
    public async Task ManyConcurrentCallsAreAllAnswered()
    {
        DbusConnection connection = Connect();
        Task<DbusMessage>[] calls = Enumerable.Range(0, 50).Select(index => connection.Call(Call("M", DbusValue.Int32(index))).AsTask()).ToArray();
        List<DbusMessage> received = [];
        for (int index = 0; index < 50; index++)
        {
            received.Add(await Receive());
        }

        foreach (DbusMessage call in received.AsEnumerable().Reverse())
        {
            await Send(Return(call, DbusValue.Int32((int)call.Body[0].Scalar! * 2)));
        }

        DbusMessage[] replies = await Task.WhenAll(calls);
        for (int index = 0; index < 50; index++)
        {
            Assert.Equal(index * 2, replies[index].Body[0].Scalar);
        }
    }

    private async Task WaitUntilClosed(DbusConnection connection)
    {
        for (int attempt = 0; attempt < 100 && connection.IsConnected; attempt++)
        {
            await Task.Delay(20);
        }
    }
}
