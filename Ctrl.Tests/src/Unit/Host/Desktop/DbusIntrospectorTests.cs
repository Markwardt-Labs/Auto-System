namespace Markwardt.ControlScript.Tests;

public sealed class DbusIntrospectorTests
{
    private readonly string xml = """
        <!DOCTYPE node PUBLIC "-//freedesktop//DTD D-BUS Object Introspection 1.0//EN" "http://www.freedesktop.org/standards/dbus/1.0/introspect.dtd">
        <node>
          <interface name="org.example.Player">
            <method name="Seek"><arg direction="in" type="x" name="Offset"/></method>
            <method name="OpenUri"><arg direction="in" type="s"/><arg direction="out" type="b"/></method>
            <method name="Both"><arg type="s"/><arg direction="in" type="u"/><arg direction="out" type="s"/><arg direction="out" type="as"/></method>
            <signal name="Seeked"><arg type="x"/></signal>
            <property name="Volume" type="d" access="readwrite"/>
            <property name="Metadata" type="a{sv}" access="read"/>
          </interface>
          <interface name="org.freedesktop.DBus.Peer"><method name="Ping"/></interface>
          <node name="child"/>
        </node>
        """;

    private readonly Mock<IClock> clock = new();
    private readonly FakeDbusTransport transport = new();
    private TimeSpan now = TimeSpan.FromSeconds(100);

    private DbusIntrospector Create()
    {
        clock.SetupGet(item => item.Monotonic).Returns(() => now);
        transport.Handler = (_, _) => [DbusValue.String(xml)];
        return new DbusIntrospector(transport, clock.Object);
    }

    [Fact]
    public void ParseListsTheInterfaces()
        => Assert.Equal(["org.example.Player", "org.freedesktop.DBus.Peer"], Create().Parse(xml).Select(item => item.Name));

    [Fact]
    public void MethodsCarryTheirInputSignature()
    {
        DbusInterfaceInfo player = Create().Parse(xml)[0];
        Assert.Equal("x", player.Methods.Single(method => method.Name == "Seek").Signature);
        Assert.Equal("s", player.Methods.Single(method => method.Name == "OpenUri").Signature);
    }

    [Fact]
    public void MethodsCarryTheirOutputSignature()
    {
        DbusInterfaceInfo player = Create().Parse(xml)[0];
        Assert.Equal("b", player.Methods.Single(method => method.Name == "OpenUri").OutSignature);
        Assert.Equal("sas", player.Methods.Single(method => method.Name == "Both").OutSignature);
    }

    [Fact]
    public void ArgumentsWithoutADirectionAreInputs()
        => Assert.Equal("su", Create().Parse(xml)[0].Methods.Single(method => method.Name == "Both").Signature);

    [Fact]
    public void AMethodWithoutArgumentsHasEmptySignatures()
    {
        DbusMemberInfo ping = Create().Parse(xml)[1].Methods.Single();
        Assert.Equal(string.Empty, ping.Signature);
        Assert.Equal(string.Empty, ping.OutSignature);
    }

    [Fact]
    public void SignalsCarryTheirArguments()
        => Assert.Equal("x", Create().Parse(xml)[0].Signals.Single().Signature);

    [Fact]
    public void PropertiesCarryTheirTypeAndAccess()
    {
        DbusInterfaceInfo player = Create().Parse(xml)[0];
        DbusMemberInfo volume = player.Properties.Single(property => property.Name == "Volume");
        Assert.Equal("d", volume.Signature);
        Assert.Equal("readwrite", volume.Access);
        Assert.Equal("a{sv}", player.Properties.Single(property => property.Name == "Metadata").Signature);
        Assert.Equal("read", player.Properties.Single(property => property.Name == "Metadata").Access);
    }

    [Fact]
    public void TheDoctypeIsIgnored()
        => Assert.Equal(2, Create().Parse(xml).Count);

    [Theory]
    [InlineData("")]
    [InlineData("not xml")]
    [InlineData("<interface name='x'/>")]
    [InlineData("<node><interface></node>")]
    public void InvalidDocumentsThrow(string text)
        => Assert.Throws<FormatException>(() => Create().Parse(text));

    [Fact]
    public async Task XmlReturnsTheRawText()
        => Assert.Equal(xml, await Create().Xml("Session", "a.b", "/x"));

    [Fact]
    public async Task XmlCallsTheIntrospectableInterface()
    {
        await Create().Xml("Session", "a.b", "/x");
        Assert.Equal("org.freedesktop.DBus.Introspectable", transport.Last.Interface);
        Assert.Equal("Introspect", transport.Last.Member);
        Assert.Equal("a.b", transport.Last.Destination);
        Assert.Equal("/x", transport.Last.Path);
    }

    [Fact]
    public async Task ANonTextReplyIsRejected()
    {
        DbusIntrospector introspector = Create();
        transport.Handler = (_, _) => [DbusValue.Int32(1)];
        await Assert.ThrowsAsync<DbusException>(async () => await introspector.Xml("Session", "a.b", "/x"));
    }

    [Fact]
    public async Task DescribeIsCachedForAShortTime()
    {
        DbusIntrospector introspector = Create();
        await introspector.Describe("Session", "a.b", "/x");
        now += TimeSpan.FromSeconds(5);
        await introspector.Describe("Session", "a.b", "/x");
        Assert.Single(transport.Calls);
    }

    [Fact]
    public async Task DescribeExpiresTheCache()
    {
        DbusIntrospector introspector = Create();
        await introspector.Describe("Session", "a.b", "/x");
        now += TimeSpan.FromSeconds(30);
        await introspector.Describe("Session", "a.b", "/x");
        Assert.Equal(2, transport.Calls.Count);
    }

    [Fact]
    public async Task DescribeKeysTheCacheByBusServiceAndPath()
    {
        DbusIntrospector introspector = Create();
        await introspector.Describe("Session", "a.b", "/x");
        await introspector.Describe("System", "a.b", "/x");
        await introspector.Describe("Session", "a.c", "/x");
        await introspector.Describe("Session", "a.b", "/y");
        Assert.Equal(4, transport.Calls.Count);
    }
}
