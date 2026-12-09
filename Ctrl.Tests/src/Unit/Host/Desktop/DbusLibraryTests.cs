namespace Markwardt.ControlScript.Tests;

public sealed class DbusLibraryTests
{
    private readonly UnitHost unit = new();
    private readonly FakeDbusTransport transport = new();
    private readonly Mock<IClock> clock = new();
    private readonly IBuiltinRegistry registry;
    private readonly string playerXml = """
        <node>
          <interface name="org.mpris.MediaPlayer2.Player">
            <method name="Seek"><arg direction="in" type="x"/></method>
            <method name="PlayPause"/>
            <method name="SetPosition"><arg direction="in" type="o"/><arg direction="in" type="x"/></method>
            <method name="Options"><arg direction="in" type="a{sv}"/><arg direction="out" type="s"/></method>
            <method name="Pair"><arg direction="out" type="s"/><arg direction="out" type="i"/></method>
            <signal name="Seeked"><arg type="x"/></signal>
            <property name="Volume" type="d" access="readwrite"/>
            <property name="Rate" type="i" access="readwrite"/>
            <property name="Metadata" type="a{sv}" access="read"/>
          </interface>
        </node>
        """;

    public DbusLibraryTests()
    {
        clock.SetupGet(item => item.Monotonic).Returns(TimeSpan.FromSeconds(1));
        transport.Handler = (_, call) => call.Member switch
        {
            "Introspect" => [DbusValue.String(playerXml)],
            "GetNameOwner" => [DbusValue.String(":1.2")],
            "ListNames" => [DbusValue.Array("s", new[] { "org.mpris.MediaPlayer2.vlc", ":1.4", "org.freedesktop.DBus", "org.example.A", ":1.2" }.Select(DbusValue.String))],
            "Get" => [DbusValue.Variant(DbusValue.Dictionary([new("xesam:title", DbusValue.String("Song")), new("length", DbusValue.Int64(9))]))],
            "Options" => [DbusValue.String("ok")],
            "Pair" => [DbusValue.String("a"), DbusValue.Int32(2)],
            _ => [],
        };
        registry = unit.Registry(new DbusLibrary(unit.Accessor, transport, new DbusIntrospector(transport, clock.Object), new DbusConverter(), new DbusPolicy(transport)));
    }

    private ScriptValue Bus(string name)
        => BuiltinEnumerations.Find("MessageBus")!.Member(name);

    private IInstanceContext Context(params string[] permissions)
        => unit.Context(new PermissionGrant { Permissions = UnitHost.Set(permissions) });

    private Task<ScriptValue> Call(IInstanceContext context, string name, params ScriptValue[] arguments)
        => unit.Call(registry, context, "Dbus", name, arguments);

    private ScriptValue Text(string text)
        => new StringValue(text);

    private ScriptValue Items(params ScriptValue[] items)
        => ListValue.Of(items);

    private ScriptValue[] Target(string member, ScriptValue? arguments = null, ScriptValue? signature = null)
        => [Bus("Session"), Text("org.mpris.MediaPlayer2.vlc"), Text("/org/mpris/MediaPlayer2"), Text("org.mpris.MediaPlayer2.Player"), Text(member), arguments ?? new ListValue(), signature ?? NullValue.Instance];

    [Theory]
    [InlineData("Call", "Dbus")]
    [InlineData("GetProperty", "Dbus")]
    [InlineData("SetProperty", "Dbus")]
    [InlineData("Subscribe", "Dbus")]
    [InlineData("ListServices", "Dbus")]
    [InlineData("Describe", "Dbus")]
    [InlineData("Introspect", "Dbus")]
    [InlineData("Proxy", "Dbus")]
    public void FunctionsCarryTheDbusPermission(string name, string permission)
        => Assert.Equal(permission, registry.FindFunction("Dbus", name)!.Permission);

    [Theory]
    [InlineData("Call(bus: MessageBus, service, objectPath, interface, member, arguments = [], signature = null)")]
    [InlineData("GetProperty(bus: MessageBus, service, objectPath, interface, property)")]
    [InlineData("SetProperty(bus: MessageBus, service, objectPath, interface, property, value)")]
    [InlineData("Subscribe(bus: MessageBus, service = null, objectPath = null, interface = null, member = null)")]
    [InlineData("ListServices(bus: MessageBus)")]
    [InlineData("Describe(bus: MessageBus, service, objectPath)")]
    [InlineData("Introspect(bus: MessageBus, service, objectPath)")]
    [InlineData("Proxy(bus: MessageBus, service, objectPath, interface)")]
    public void SignaturesFollowTheSpecification(string signature)
        => Assert.Equal("Dbus." + signature, registry.Functions.Single(function => function.Owner == "Dbus" && signature.StartsWith(function.Name + "(", StringComparison.Ordinal)).Signature);

    [Theory]
    [InlineData("Call(member, arguments = [])")]
    [InlineData("GetProperty(property)")]
    [InlineData("SetProperty(property, value)")]
    [InlineData("Subscribe(member = null)")]
    public void ProxyMethodsFollowTheSpecification(string signature)
        => Assert.Equal("DbusProxy." + signature, registry.Functions.Single(function => function.Owner == "DbusProxy" && function.IsMethod && signature.StartsWith(function.Name + "(", StringComparison.Ordinal)).Signature);

    [Fact]
    public void TheRecordsAreRegistered()
    {
        Assert.NotNull(registry.FindRecord("DbusSignal"));
        Assert.NotNull(registry.FindRecord("DbusInterface"));
        Assert.NotNull(registry.FindRecord("DbusMember"));
    }

    [Fact]
    public async Task CallWithoutThePermissionIsDenied()
    {
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await Call(Context(), "Call", Target("PlayPause")));
        Assert.Equal("PermissionError", error.Error.Kind.Name);
        Assert.Empty(transport.Calls);
    }

    [Fact]
    public async Task CallSendsTheMethodAndReturnsNullForNoResult()
    {
        ScriptValue result = await Call(Context("Dbus"), "Call", Target("PlayPause"));
        Assert.IsType<NullValue>(result);
        DbusCall call = transport.Last;
        Assert.Equal("org.mpris.MediaPlayer2.vlc", call.Destination);
        Assert.Equal("/org/mpris/MediaPlayer2", call.Path);
        Assert.Equal("org.mpris.MediaPlayer2.Player", call.Interface);
        Assert.Equal("PlayPause", call.Member);
        Assert.Empty(call.Arguments);
    }

    [Fact]
    public async Task CallConvertsArgumentsToTheIntrospectedTypes()
    {
        await Call(Context("Dbus"), "Call", Target("Seek", Items(new IntegerValue(5000000))));
        Assert.Equal("x", transport.Last.Arguments[0].Signature);
        Assert.Equal(5000000L, transport.Last.Arguments[0].Scalar);
    }

    [Fact]
    public async Task CallConvertsObjectPathArguments()
    {
        await Call(Context("Dbus"), "Call", Target("SetPosition", Items(Text("/track/1"), new IntegerValue(1))));
        Assert.Equal("o", transport.Last.Arguments[0].Signature);
    }

    [Fact]
    public async Task CallWrapsVariantDictionaryValues()
    {
        MapValue options = MapValue.Of([new("verbose", BooleanValue.True)]);
        ScriptValue result = await Call(Context("Dbus"), "Call", Target("Options", Items(options)));
        Assert.Equal("a{sv}", transport.Last.Arguments[0].Signature);
        Assert.Equal("v", transport.Last.Arguments[0].Items[0].Items[1].Signature);
        Assert.Equal("ok", ((StringValue)result).Text);
    }

    [Fact]
    public async Task SeveralResultsBecomeAList()
    {
        ListValue result = Assert.IsType<ListValue>(await Call(Context("Dbus"), "Call", Target("Pair")));
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task AValueThatDoesNotFitTheDeclaredTypeIsAValueError()
    {
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await Call(Context("Dbus"), "Call", Target("Seek", Items(Text("x")))));
        Assert.Equal("ValueError", error.Error.Kind.Name);
        Assert.DoesNotContain(transport.Calls, entry => entry.Call.Member == "Seek");
    }

    [Fact]
    public async Task TheWrongNumberOfArgumentsIsAValueError()
        => Assert.Equal("ValueError", (await Assert.ThrowsAsync<ScriptException>(async () => await Call(Context("Dbus"), "Call", Target("Seek", Items(new IntegerValue(1), new IntegerValue(2)))))).Error.Kind.Name);

    [Fact]
    public async Task ASignatureArgumentOverridesIntrospection()
    {
        await Call(Context("Dbus"), "Call", Target("Anything", Items(new IntegerValue(3)), Text("u")));
        Assert.Equal("u", transport.Last.Arguments[0].Signature);
        Assert.DoesNotContain(transport.Calls, entry => entry.Call.Member == "Introspect");
    }

    [Fact]
    public async Task AMethodThatCannotBeIntrospectedNeedsASignatureWhenItHasArguments()
    {
        transport.Handler = (_, call) => call.Member == "Introspect" ? throw new DbusException("org.freedesktop.DBus.Error.UnknownMethod", "no") : [];
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await Call(Context("Dbus"), "Call", Target("Seek", Items(new IntegerValue(1)))));
        Assert.Equal("ValueError", error.Error.Kind.Name);
        Assert.Contains("signature", error.Message);
    }

    [Fact]
    public async Task AMethodWithoutArgumentsNeedsNoIntrospection()
    {
        transport.Handler = (_, call) => call.Member == "Introspect" ? throw new DbusException("org.freedesktop.DBus.Error.UnknownMethod", "no") : [];
        await Call(Context("Dbus"), "Call", Target("Quit"));
        Assert.Equal("Quit", transport.Last.Member);
    }

    [Fact]
    public async Task ServiceErrorsThrowProcessErrorWithTheErrorNameInTheMessage()
    {
        transport.Handler = (_, call) => call.Member == "Introspect" ? [DbusValue.String(playerXml)] : throw new DbusException("org.mpris.Error.Busy", "player is busy");
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await Call(Context("Dbus"), "Call", Target("PlayPause")));
        Assert.Equal("ProcessError", error.Error.Kind.Name);
        Assert.Contains("org.mpris.Error.Busy", error.Message);
        Assert.Contains("player is busy", error.Message);
        Assert.Equal("org.mpris.Error.Busy", ((StringValue)((MapValue)error.Error.Data).Get("ErrorName")).Text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not/a/path")]
    [InlineData("/trailing/")]
    public async Task AnInvalidObjectPathIsAValueError(string path)
    {
        ScriptValue[] arguments = Target("PlayPause");
        arguments[2] = Text(path);
        Assert.Equal("ValueError", (await Assert.ThrowsAsync<ScriptException>(async () => await Call(Context("Dbus"), "Call", arguments))).Error.Kind.Name);
    }

    [Fact]
    public async Task AnEmptyServiceIsAValueError()
    {
        ScriptValue[] arguments = Target("PlayPause");
        arguments[1] = Text(string.Empty);
        Assert.Equal("ValueError", (await Assert.ThrowsAsync<ScriptException>(async () => await Call(Context("Dbus"), "Call", arguments))).Error.Kind.Name);
    }

    [Fact]
    public async Task TheSystemBusNeedsShellAsWell()
    {
        ScriptValue[] arguments = Target("PlayPause");
        arguments[0] = Bus("System");
        ScriptException denied = await Assert.ThrowsAsync<ScriptException>(async () => await Call(Context("Dbus"), "Call", arguments));
        Assert.Equal("PermissionError", denied.Error.Kind.Name);
        Assert.Contains("Shell", denied.Message);
        await Call(Context("Dbus", "Shell"), "Call", arguments);
        Assert.Equal("System", transport.Calls[^1].Bus);
    }

    [Fact]
    public async Task SensitiveSessionServicesNeedShellAsWell()
    {
        ScriptValue[] arguments = Target("Reboot");
        arguments[1] = Text("org.freedesktop.systemd1");
        ScriptException denied = await Assert.ThrowsAsync<ScriptException>(async () => await Call(Context("Dbus"), "Call", arguments));
        Assert.Contains("Shell", denied.Message);
        Assert.Empty(transport.Calls);
    }

    [Fact]
    public async Task GetPropertyUnwrapsTheVariant()
    {
        ScriptValue result = await Call(Context("Dbus"), "GetProperty", Bus("Session"), Text("org.mpris.MediaPlayer2.vlc"), Text("/org/mpris/MediaPlayer2"), Text("org.mpris.MediaPlayer2.Player"), Text("Metadata"));
        MapValue map = Assert.IsType<MapValue>(result);
        Assert.Equal("Song", ((StringValue)map.Get("xesam:title")).Text);
        Assert.Equal(9, ((IntegerValue)map.Get("length")).Value);
        Assert.Equal("org.freedesktop.DBus.Properties", transport.Last.Interface);
        Assert.Equal("Get", transport.Last.Member);
        Assert.Equal("org.mpris.MediaPlayer2.Player", transport.Last.Arguments[0].Scalar);
        Assert.Equal("Metadata", transport.Last.Arguments[1].Scalar);
    }

    [Fact]
    public async Task SetPropertyWrapsTheValueInTheDeclaredType()
    {
        await Call(Context("Dbus"), "SetProperty", Bus("Session"), Text("org.mpris.MediaPlayer2.vlc"), Text("/org/mpris/MediaPlayer2"), Text("org.mpris.MediaPlayer2.Player"), Text("Volume"), new IntegerValue(1));
        DbusCall call = transport.Last;
        Assert.Equal("Set", call.Member);
        Assert.Equal("v", call.Arguments[2].Signature);
        Assert.Equal("d", call.Arguments[2].Items[0].Signature);
        Assert.Equal(1.0, call.Arguments[2].Items[0].Scalar);
    }

    [Fact]
    public async Task SetPropertyRejectsAValueOfTheWrongType()
        => Assert.Equal("ValueError", (await Assert.ThrowsAsync<ScriptException>(async () => await Call(Context("Dbus"), "SetProperty", Bus("Session"), Text("org.mpris.MediaPlayer2.vlc"), Text("/org/mpris/MediaPlayer2"), Text("org.mpris.MediaPlayer2.Player"), Text("Rate"), Text("fast")))).Error.Kind.Name);

    [Fact]
    public async Task SetPropertyInfersTheTypeWhenTheObjectCannotBeIntrospected()
    {
        transport.Handler = (_, call) => call.Member == "Introspect" ? throw new DbusException("org.freedesktop.DBus.Error.UnknownMethod", "no") : [];
        await Call(Context("Dbus"), "SetProperty", Bus("Session"), Text("a.b"), Text("/x"), Text("i.f"), Text("Name"), Text("value"));
        Assert.Equal("s", transport.Last.Arguments[2].Items[0].Signature);
    }

    [Fact]
    public async Task ListServicesReturnsSortedWellKnownNames()
    {
        ListValue list = Assert.IsType<ListValue>(await Call(Context("Dbus"), "ListServices", Bus("Session")));
        Assert.Equal(["org.example.A", "org.freedesktop.DBus", "org.mpris.MediaPlayer2.vlc"], list.Items.Select(item => ((StringValue)item).Text));
    }

    [Fact]
    public async Task ListServicesUsesTheRequestedBus()
    {
        await Call(Context("Dbus", "Shell"), "ListServices", Bus("System"));
        Assert.Equal("System", transport.Calls[^1].Bus);
    }

    [Fact]
    public async Task ListServicesOnTheSystemBusNeedsShell()
        => await Assert.ThrowsAsync<ScriptException>(async () => await Call(Context("Dbus"), "ListServices", Bus("System")));

    [Fact]
    public async Task DescribeReturnsInterfaceRecords()
    {
        ListValue list = Assert.IsType<ListValue>(await Call(Context("Dbus"), "Describe", Bus("Session"), Text("org.mpris.MediaPlayer2.vlc"), Text("/org/mpris/MediaPlayer2")));
        RecordValue player = Assert.IsType<RecordValue>(Assert.Single(list.Items));
        Assert.Equal("DbusInterface", player.Type.Name);
        Assert.Equal("org.mpris.MediaPlayer2.Player", ((StringValue)player.Get("Name")).Text);
        ListValue methods = (ListValue)player.Get("Methods");
        RecordValue seek = (RecordValue)methods.Items.First(item => ((StringValue)((RecordValue)item).Get("Name")).Text == "Seek");
        Assert.Equal("DbusMember", seek.Type.Name);
        Assert.Equal("x", ((StringValue)seek.Get("Signature")).Text);
        Assert.Equal(3, ((ListValue)player.Get("Properties")).Count);
        Assert.Single(((ListValue)player.Get("Signals")).Items);
    }

    [Fact]
    public async Task IntrospectReturnsTheRawXml()
    {
        ScriptValue result = await Call(Context("Dbus"), "Introspect", Bus("Session"), Text("org.mpris.MediaPlayer2.vlc"), Text("/org/mpris/MediaPlayer2"));
        Assert.Equal(playerXml, ((StringValue)result).Text);
    }

    [Fact]
    public async Task DescribeAndIntrospectNeedDbus()
    {
        await Assert.ThrowsAsync<ScriptException>(async () => await Call(Context(), "Describe", Bus("Session"), Text("a.b"), Text("/")));
        await Assert.ThrowsAsync<ScriptException>(async () => await Call(Context(), "Introspect", Bus("Session"), Text("a.b"), Text("/")));
    }

    [Fact]
    public async Task ProxyRemembersTheCoordinates()
    {
        ScriptValue proxy = await Call(Context("Dbus"), "Proxy", Bus("Session"), Text("org.mpris.MediaPlayer2.vlc"), Text("/org/mpris/MediaPlayer2"), Text("org.mpris.MediaPlayer2.Player"));
        DbusProxyValue value = Assert.IsType<DbusProxyValue>(proxy);
        Assert.Equal("DbusProxy", value.TypeName);
        Assert.Equal("Session", value.Bus);
        Assert.Equal("org.mpris.MediaPlayer2.vlc", value.Service);
        Assert.Equal("/org/mpris/MediaPlayer2", value.ObjectPath);
        Assert.Equal("org.mpris.MediaPlayer2.Player", value.Interface);
    }

    [Fact]
    public async Task ProxyNeedsTheDbusPermission()
        => await Assert.ThrowsAsync<ScriptException>(async () => await Call(Context(), "Proxy", Bus("Session"), Text("a.b"), Text("/"), Text("i.f")));

    [Fact]
    public async Task ProxyRejectsAnInvalidPath()
        => Assert.Equal("ValueError", (await Assert.ThrowsAsync<ScriptException>(async () => await Call(Context("Dbus"), "Proxy", Bus("Session"), Text("a.b"), Text("nope"), Text("i.f")))).Error.Kind.Name);

    private async Task<(IInstanceContext Context, ScriptValue Proxy)> Proxy(params string[] permissions)
    {
        IInstanceContext context = Context(permissions);
        return (context, await Call(context, "Proxy", Bus("Session"), Text("org.mpris.MediaPlayer2.vlc"), Text("/org/mpris/MediaPlayer2"), Text("org.mpris.MediaPlayer2.Player")));
    }

    private HostFixtureMethod Methods()
        => new(unit, registry);

    [Fact]
    public async Task ProxyCallUsesItsInterface()
    {
        (IInstanceContext context, ScriptValue proxy) = await Proxy("Dbus");
        await Methods().Call(context, proxy, "Call", Text("Seek"), Items(new IntegerValue(1)));
        Assert.Equal("Seek", transport.Last.Member);
        Assert.Equal("org.mpris.MediaPlayer2.Player", transport.Last.Interface);
    }

    [Fact]
    public async Task ProxyGetPropertyReads()
    {
        (IInstanceContext context, ScriptValue proxy) = await Proxy("Dbus");
        ScriptValue result = await Methods().Call(context, proxy, "GetProperty", Text("Metadata"));
        Assert.IsType<MapValue>(result);
    }

    [Fact]
    public async Task ProxySetPropertyWrites()
    {
        (IInstanceContext context, ScriptValue proxy) = await Proxy("Dbus");
        await Methods().Call(context, proxy, "SetProperty", Text("Volume"), new FloatValue(0.5));
        Assert.Equal(0.5, transport.Last.Arguments[2].Items[0].Scalar);
    }

    [Fact]
    public async Task ProxyCallWithoutThePermissionIsDenied()
    {
        (_, ScriptValue proxy) = await Proxy("Dbus");
        await Assert.ThrowsAsync<ScriptException>(async () => await Methods().Call(Context(), proxy, "Call", Text("PlayPause")));
    }

    [Fact]
    public async Task ProxyPropertiesExposeTheCoordinates()
    {
        (_, ScriptValue proxy) = await Proxy("Dbus");
        Assert.Equal("org.mpris.MediaPlayer2.vlc", ((StringValue)registry.FindInstanceProperty("DbusProxy", "Service")!.Getter(proxy)).Text);
        Assert.Equal("/org/mpris/MediaPlayer2", ((StringValue)registry.FindInstanceProperty("DbusProxy", "ObjectPath")!.Getter(proxy)).Text);
        Assert.Equal("org.mpris.MediaPlayer2.Player", ((StringValue)registry.FindInstanceProperty("DbusProxy", "Interface")!.Getter(proxy)).Text);
    }

    [Fact]
    public async Task SubscribeRequiresAFilter()
    {
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await Call(Context("Dbus"), "Subscribe", Bus("Session"), NullValue.Instance, NullValue.Instance, NullValue.Instance, Text("PropertiesChanged")));
        Assert.Equal("ValueError", error.Error.Kind.Name);
        Assert.Empty(transport.Subscriptions);
    }

    [Fact]
    public async Task SubscribePassesTheFiltersToTheBus()
    {
        await Call(Context("Dbus"), "Subscribe", Bus("Session"), Text("org.mpris.MediaPlayer2.vlc"), Text("/org/mpris/MediaPlayer2"), NullValue.Instance, Text("PropertiesChanged"));
        DbusMatch match = transport.Subscriptions.Single().Match;
        Assert.Equal("org.mpris.MediaPlayer2.vlc", match.Sender);
        Assert.Equal("/org/mpris/MediaPlayer2", match.Path);
        Assert.Null(match.Interface);
        Assert.Equal("PropertiesChanged", match.Member);
    }

    [Fact]
    public async Task SubscribeWithoutAServiceButWithAPathIsAllowed()
    {
        await Call(Context("Dbus"), "Subscribe", Bus("Session"), NullValue.Instance, Text("/org/mpris/MediaPlayer2"), NullValue.Instance, Text("PropertiesChanged"));
        Assert.Null(transport.Subscriptions.Single().Match.Sender);
    }

    [Fact]
    public async Task SubscribeDeliversSignalRecords()
    {
        StreamHandle stream = Assert.IsType<StreamHandle>(await Call(Context("Dbus"), "Subscribe", Bus("Session"), Text("org.mpris.MediaPlayer2.vlc")));
        transport.Subscription.Messages.Writer.TryWrite(new DbusMessage
        {
            Kind = DbusMessageKind.Signal,
            Sender = ":1.2",
            Path = "/org/mpris/MediaPlayer2",
            Interface = "org.freedesktop.DBus.Properties",
            Member = "PropertiesChanged",
            Body = [DbusValue.String("org.mpris.MediaPlayer2.Player"), DbusValue.Dictionary([new("PlaybackStatus", DbusValue.String("Playing"))]), DbusValue.Array("s", [])],
        });
        RecordValue signal = Assert.IsType<RecordValue>(await stream.Next());
        Assert.Equal("DbusSignal", signal.Type.Name);
        Assert.Equal(":1.2", ((StringValue)signal.Get("Sender")).Text);
        Assert.Equal("/org/mpris/MediaPlayer2", ((StringValue)signal.Get("ObjectPath")).Text);
        Assert.Equal("PropertiesChanged", ((StringValue)signal.Get("Member")).Text);
        ListValue arguments = (ListValue)signal.Get("Arguments");
        Assert.Equal(3, arguments.Count);
        Assert.Equal("org.mpris.MediaPlayer2.Player", ((StringValue)arguments[0]).Text);
        Assert.Equal("Playing", ((StringValue)((MapValue)arguments[1]).Get("PlaybackStatus")).Text);
        Assert.Equal(0, ((ListValue)arguments[2]).Count);
    }

    [Fact]
    public async Task ASignalWithoutArgumentsHasAnEmptyList()
    {
        StreamHandle stream = Assert.IsType<StreamHandle>(await Call(Context("Dbus"), "Subscribe", Bus("Session"), Text("a.b")));
        transport.Subscription.Messages.Writer.TryWrite(new DbusMessage { Kind = DbusMessageKind.Signal, Sender = ":1.1", Path = "/", Interface = "a.b", Member = "Ping" });
        Assert.Equal(0, ((ListValue)((RecordValue)(await stream.Next())!).Get("Arguments")).Count);
    }

    [Fact]
    public async Task ClosingTheStreamDisposesTheSubscription()
    {
        StreamHandle stream = Assert.IsType<StreamHandle>(await Call(Context("Dbus"), "Subscribe", Bus("Session"), Text("a.b")));
        await stream.Close();
        Assert.True(transport.Subscription.Disposed);
    }

    [Fact]
    public async Task TheStreamEndsWhenTheSubscriptionEnds()
    {
        StreamHandle stream = Assert.IsType<StreamHandle>(await Call(Context("Dbus"), "Subscribe", Bus("Session"), Text("a.b")));
        transport.Subscription.Messages.Writer.TryComplete();
        Assert.Null(await stream.Next());
    }

    [Fact]
    public async Task StoppingTheInstanceDisposesTheSubscription()
    {
        IInstanceContext context = Context("Dbus");
        await Call(context, "Subscribe", Bus("Session"), Text("a.b"));
        await context.Stop();
        Assert.True(transport.Subscription.Disposed);
    }

    [Fact]
    public async Task SubscribeToASensitiveServiceNeedsShell()
        => await Assert.ThrowsAsync<ScriptException>(async () => await Call(Context("Dbus"), "Subscribe", Bus("Session"), Text("org.freedesktop.login1")));

    [Fact]
    public async Task SubscribeWithoutAServiceHidesSignalsOfSensitiveServices()
    {
        transport.Handler = (_, call) => call.Member switch
        {
            "ListNames" => [DbusValue.Array("s", new[] { ":1.5", "org.freedesktop.login1" }.Select(DbusValue.String))],
            "GetNameOwner" => [DbusValue.String(":1.5")],
            _ => [],
        };
        StreamHandle stream = Assert.IsType<StreamHandle>(await Call(Context("Dbus"), "Subscribe", Bus("Session"), NullValue.Instance, Text("/org/x")));
        transport.Subscription.Messages.Writer.TryWrite(new DbusMessage { Kind = DbusMessageKind.Signal, Sender = ":1.5", Path = "/org/x", Interface = "a.b", Member = "Secret" });
        transport.Subscription.Messages.Writer.TryWrite(new DbusMessage { Kind = DbusMessageKind.Signal, Sender = ":1.9", Path = "/org/x", Interface = "a.b", Member = "Fine" });
        RecordValue signal = (RecordValue)(await stream.Next())!;
        Assert.Equal("Fine", ((StringValue)signal.Get("Member")).Text);
    }

    [Fact]
    public async Task SubscribeErrorsBecomeProcessErrors()
    {
        UnitHost other = new();
        FakeDbusTransport failing = new() { Handler = (_, _) => [] };
        IBuiltinRegistry local = other.Registry(new DbusLibrary(other.Accessor, new ThrowingTransport(), new DbusIntrospector(failing, clock.Object), new DbusConverter(), new DbusPolicy(failing)));
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await other.Call(local, other.Context(new PermissionGrant { Permissions = UnitHost.Set("Dbus") }), "Dbus", "Subscribe", Bus("Session"), Text("a.b")));
        Assert.Equal("ProcessError", error.Error.Kind.Name);
        Assert.Contains("NoServer", error.Message);
    }

    private sealed class ThrowingTransport : IDbusTransport
    {
        public ValueTask<IReadOnlyList<DbusValue>> Call(string bus, DbusCall call, CancellationToken cancellation = default)
            => throw new DbusException("org.freedesktop.DBus.Error.NoServer", "no bus");

        public ValueTask<IDbusSubscription> Subscribe(string bus, DbusMatch match, CancellationToken cancellation = default)
            => throw new DbusException("org.freedesktop.DBus.Error.NoServer", "no bus");
    }

    private sealed class HostFixtureMethod(UnitHost unit, IBuiltinRegistry registry)
    {
        public async Task<ScriptValue> Call(IInstanceContext context, ScriptValue receiver, string name, params ScriptValue[] arguments)
        {
            BuiltinFunction function = registry.FindMethod(receiver.TypeName, name) ?? throw new InvalidOperationException(name);
            using IDisposable scope = unit.Accessor.Enter(context);
            return await function.Invoke(receiver, CallArguments.Of(arguments));
        }
    }
}
