namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Integration")]
[Trait("Category", "Slow")]
public sealed class DbusIntegrationTests : IDisposable
{
    private readonly PrivateDbusDaemon daemon = new();
    private readonly List<IAsyncDisposable> disposables = [];

    public void Dispose()
    {
        foreach (IAsyncDisposable disposable in disposables)
        {
            disposable.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        daemon.Dispose();
    }

    private DbusTransport Transport()
    {
        DbusTransport transport = daemon.Transport();
        disposables.Add(transport);
        return transport;
    }

    private DbusCall BusCall(string member, params DbusValue[] arguments)
        => new() { Destination = "org.freedesktop.DBus", Path = "/org/freedesktop/DBus", Interface = "org.freedesktop.DBus", Member = member, Arguments = arguments };

    [ToolFact("dbus-daemon")]
    public async Task ListNamesReturnsTheBusAndOurConnection()
    {
        IReadOnlyList<DbusValue> reply = await Transport().Call("Session", BusCall("ListNames"));
        List<string> names = [.. reply[0].Items.Select(item => (string)item.Scalar!)];
        Assert.Contains("org.freedesktop.DBus", names);
        Assert.Contains(names, name => name.StartsWith(':'));
    }

    [ToolFact("dbus-daemon")]
    public async Task ErrorsCarryTheRealErrorName()
    {
        DbusException error = await Assert.ThrowsAsync<DbusException>(async () => await Transport().Call("Session", BusCall("GetNameOwner", DbusValue.String("no.such.Name"))));
        Assert.Equal("org.freedesktop.DBus.Error.NameHasNoOwner", error.ErrorName);
        Assert.Contains("no.such.Name", error.Detail);
    }

    [ToolFact("dbus-daemon")]
    public async Task AnUnknownServiceIsReportedByTheBus()
    {
        DbusException error = await Assert.ThrowsAsync<DbusException>(async () => await Transport().Call("Session", new DbusCall { Destination = "org.example.Nothing", Path = "/", Interface = "a.b", Member = "C" }));
        Assert.Equal("org.freedesktop.DBus.Error.ServiceUnknown", error.ErrorName);
    }

    [ToolFact("dbus-daemon")]
    public async Task IntrospectionDescribesTheBusObject()
    {
        DbusIntrospector introspector = new(Transport(), new SystemClock());
        IReadOnlyList<DbusInterfaceInfo> interfaces = await introspector.Describe("Session", "org.freedesktop.DBus", "/org/freedesktop/DBus");
        DbusInterfaceInfo bus = interfaces.Single(item => item.Name == "org.freedesktop.DBus");
        Assert.Equal("s", bus.Methods.Single(method => method.Name == "GetNameOwner").Signature);
        Assert.Equal("s", bus.Methods.Single(method => method.Name == "GetNameOwner").OutSignature);
        Assert.Contains(bus.Signals, signal => signal.Name == "NameOwnerChanged" && signal.Signature == "sss");
        Assert.Contains(bus.Properties, property => property.Name == "Features" && property.Signature == "as");
    }

    [ToolFact("dbus-daemon")]
    public async Task PropertiesAreReadThroughTheStandardInterface()
    {
        IReadOnlyList<DbusValue> reply = await Transport().Call("Session", new DbusCall { Destination = "org.freedesktop.DBus", Path = "/org/freedesktop/DBus", Interface = "org.freedesktop.DBus.Properties", Member = "Get", Arguments = [DbusValue.String("org.freedesktop.DBus"), DbusValue.String("Features")] });
        Assert.Equal("v", reply[0].Signature);
        Assert.Equal("as", reply[0].Items[0].Signature);
    }

    [ToolFact("dbus-daemon")]
    public async Task DictionaryResultsDecode()
    {
        IReadOnlyList<DbusValue> reply = await Transport().Call("Session", BusCall("GetConnectionCredentials", DbusValue.String("org.freedesktop.DBus")));
        Assert.Equal("a{sv}", reply[0].Signature);
        Assert.Contains(reply[0].Items, entry => (string)entry.Items[0].Scalar! == "UnixUserID");
    }

    [ToolFact("dbus-daemon")]
    public async Task SubscriptionsReceiveNameOwnerChanges()
    {
        DbusTransport transport = Transport();
        await using IDbusSubscription subscription = await transport.Subscribe("Session", new DbusMatch { Sender = "org.freedesktop.DBus", Member = "NameOwnerChanged" });
        await transport.Call("Session", BusCall("RequestName", DbusValue.String("org.example.Integration"), DbusValue.UInt32(0)));
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
        DbusMessage? message;
        do
        {
            message = await subscription.Next(timeout.Token);
        }
        while (message is not null && (string)message.Body[0].Scalar! != "org.example.Integration");
        Assert.NotNull(message);
        Assert.Equal("NameOwnerChanged", message.Member);
        Assert.Equal(string.Empty, message.Body[1].Scalar);
        Assert.StartsWith(":", (string)message.Body[2].Scalar!, StringComparison.Ordinal);
    }

    [ToolFact("dbus-daemon")]
    public async Task SignalsOfAnotherSenderAreFilteredByTheBus()
    {
        DbusTransport transport = Transport();
        await using IDbusSubscription subscription = await transport.Subscribe("Session", new DbusMatch { Sender = "org.example.Nobody", Member = "NameOwnerChanged" });
        await transport.Call("Session", BusCall("RequestName", DbusValue.String("org.example.Other"), DbusValue.UInt32(0)));
        using CancellationTokenSource timeout = new(TimeSpan.FromMilliseconds(500));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await subscription.Next(timeout.Token));
    }

    [ToolFact("dbus-daemon")]
    public async Task ManyConcurrentCallsShareOneConnection()
    {
        DbusTransport transport = Transport();
        IReadOnlyList<DbusValue>[] replies = await Task.WhenAll(Enumerable.Range(0, 100).Select(_ => transport.Call("Session", BusCall("GetId")).AsTask()));
        Assert.Single(replies.Select(reply => (string)reply[0].Scalar!).Distinct());
    }

    [Fact]
    public async Task AnUnreachableBusIsNoServer()
    {
        DbusTransport transport = new(new SocketDbusConnector(new DbusBusLocator(name => name == "DBUS_SESSION_BUS_ADDRESS" ? "unix:path=/nonexistent/bus" : null), new DbusCodec()));
        DbusException error = await Assert.ThrowsAsync<DbusException>(async () => await transport.Call("Session", BusCall("GetId")));
        Assert.Equal("org.freedesktop.DBus.Error.NoServer", error.ErrorName);
    }

    [Fact]
    public async Task AnUnconfiguredBusIsNoServer()
    {
        DbusTransport transport = new(new SocketDbusConnector(new DbusBusLocator(_ => null), new DbusCodec()));
        Assert.Equal("org.freedesktop.DBus.Error.NoServer", (await Assert.ThrowsAsync<DbusException>(async () => await transport.Call("Session", BusCall("GetId")))).ErrorName);
    }

    [ToolFact("dbus-daemon")]
    public async Task TheLibraryRunsEndToEndAgainstTheRealBus()
    {
        UnitHost unit = new();
        DbusTransport transport = Transport();
        IBuiltinRegistry registry = unit.Registry(new DbusLibrary(unit.Accessor, transport, new DbusIntrospector(transport, new SystemClock()), new DbusConverter(), new DbusPolicy(transport)));
        IInstanceContext context = unit.Context(new PermissionGrant { Permissions = UnitHost.Set("Dbus") });
        ScriptValue session = BuiltinEnumerations.Find("MessageBus")!.Member("Session");
        ListValue services = (ListValue)await unit.Call(registry, context, "Dbus", "ListServices", session);
        Assert.Contains(services.Items, item => ((StringValue)item).Text == "org.freedesktop.DBus");
        ScriptValue owner = await unit.Call(registry, context, "Dbus", "Call", session, new StringValue("org.freedesktop.DBus"), new StringValue("/org/freedesktop/DBus"), new StringValue("org.freedesktop.DBus"), new StringValue("GetNameOwner"), ListValue.Of([new StringValue("org.freedesktop.DBus")]));
        Assert.Equal("org.freedesktop.DBus", ((StringValue)owner).Text);
        ScriptValue features = await unit.Call(registry, context, "Dbus", "GetProperty", session, new StringValue("org.freedesktop.DBus"), new StringValue("/org/freedesktop/DBus"), new StringValue("org.freedesktop.DBus"), new StringValue("Features"));
        Assert.IsType<ListValue>(features);
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await unit.Call(registry, context, "Dbus", "Call", session, new StringValue("org.freedesktop.DBus"), new StringValue("/org/freedesktop/DBus"), new StringValue("org.freedesktop.DBus"), new StringValue("GetNameOwner"), ListValue.Of([new StringValue("no.such.Name")])));
        Assert.Equal("ProcessError", error.Error.Kind.Name);
        Assert.Contains("org.freedesktop.DBus.Error.NameHasNoOwner", error.Message);
        ScriptValue describe = await unit.Call(registry, context, "Dbus", "Describe", session, new StringValue("org.freedesktop.DBus"), new StringValue("/org/freedesktop/DBus"));
        Assert.NotEmpty(((ListValue)describe).Items);
        ScriptValue xml = await unit.Call(registry, context, "Dbus", "Introspect", session, new StringValue("org.freedesktop.DBus"), new StringValue("/org/freedesktop/DBus"));
        Assert.Contains("<node", ((StringValue)xml).Text, StringComparison.Ordinal);
        await context.Stop();
    }

    [ToolFact("dbus-daemon")]
    public async Task TheLibraryStreamsSignalsEndToEnd()
    {
        UnitHost unit = new();
        DbusTransport transport = Transport();
        IBuiltinRegistry registry = unit.Registry(new DbusLibrary(unit.Accessor, transport, new DbusIntrospector(transport, new SystemClock()), new DbusConverter(), new DbusPolicy(transport)));
        IInstanceContext context = unit.Context(new PermissionGrant { Permissions = UnitHost.Set("Dbus") });
        ScriptValue session = BuiltinEnumerations.Find("MessageBus")!.Member("Session");
        StreamHandle stream = (StreamHandle)await unit.Call(registry, context, "Dbus", "Subscribe", session, new StringValue("org.freedesktop.DBus"), NullValue.Instance, NullValue.Instance, new StringValue("NameOwnerChanged"));
        await transport.Call("Session", BusCall("RequestName", DbusValue.String("org.example.Stream"), DbusValue.UInt32(0)));
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
        RecordValue signal;
        do
        {
            signal = (RecordValue)(await stream.Next(timeout.Token))!;
        }
        while (((StringValue)((ListValue)signal.Get("Arguments"))[0]).Text != "org.example.Stream");
        Assert.Equal("NameOwnerChanged", ((StringValue)signal.Get("Member")).Text);
        Assert.Equal("/org/freedesktop/DBus", ((StringValue)signal.Get("ObjectPath")).Text);
        await stream.Close();
        await context.Stop();
    }
}
