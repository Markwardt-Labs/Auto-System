namespace Markwardt.ControlScript.Tests;

public sealed class DbusBusLocatorTests
{
    private DbusBusLocator Locator(Dictionary<string, string> variables)
        => new(name => variables.GetValueOrDefault(name));

    [Fact]
    public void TheSessionBusUsesTheEnvironmentAddress()
    {
        IReadOnlyList<DbusEndpoint> endpoints = Locator(new() { ["DBUS_SESSION_BUS_ADDRESS"] = "unix:path=/run/user/1000/bus" }).Endpoints("Session");
        Assert.Equal("/run/user/1000/bus", Assert.Single(endpoints).Path);
        Assert.False(endpoints[0].IsAbstract);
    }

    [Fact]
    public void TheSessionBusFallsBackToTheRuntimeDirectory()
        => Assert.Equal("/run/user/7/bus", Assert.Single(Locator(new() { ["XDG_RUNTIME_DIR"] = "/run/user/7" }).Endpoints("Session")).Path);

    [Fact]
    public void WithoutAnyConfigurationTheSessionBusIsMissing()
        => Assert.Empty(Locator([]).Endpoints("Session"));

    [Fact]
    public void TheSystemBusDefaultsToTheStandardSocket()
        => Assert.Equal("/var/run/dbus/system_bus_socket", Assert.Single(Locator([]).Endpoints("System")).Path);

    [Fact]
    public void TheSystemBusUsesItsEnvironmentAddress()
        => Assert.Equal("/x/y", Assert.Single(Locator(new() { ["DBUS_SYSTEM_BUS_ADDRESS"] = "unix:path=/x/y" }).Endpoints("System")).Path);

    [Fact]
    public void AbstractAddressesAreRecognized()
    {
        DbusEndpoint endpoint = Assert.Single(Locator(new() { ["DBUS_SESSION_BUS_ADDRESS"] = "unix:abstract=/tmp/dbus-ABC,guid=1234" }).Endpoints("Session"));
        Assert.True(endpoint.IsAbstract);
        Assert.Equal("/tmp/dbus-ABC", endpoint.Path);
    }

    [Fact]
    public void SeveralAddressesAreTriedInOrderAndOtherTransportsAreSkipped()
    {
        IReadOnlyList<DbusEndpoint> endpoints = Locator(new() { ["DBUS_SESSION_BUS_ADDRESS"] = "tcp:host=localhost,port=1;unix:path=/a;unix:path=/b,guid=1" }).Endpoints("Session");
        Assert.Equal(["/a", "/b"], endpoints.Select(endpoint => endpoint.Path));
    }

    [Fact]
    public void PercentEscapesAreDecoded()
        => Assert.Equal("/tmp/a b", Assert.Single(Locator(new() { ["DBUS_SESSION_BUS_ADDRESS"] = "unix:path=/tmp/a%20b" }).Endpoints("Session")).Path);

    [Fact]
    public void RuntimeYesUsesTheRuntimeDirectory()
        => Assert.Equal("/run/u/bus", Assert.Single(Locator(new() { ["DBUS_SESSION_BUS_ADDRESS"] = "unix:runtime=yes", ["XDG_RUNTIME_DIR"] = "/run/u" }).Endpoints("Session")).Path);

    [Fact]
    public void ExplicitAddressesCanBeUsedAsTheBusName()
        => Assert.Equal("/tmp/a11y", Assert.Single(Locator([]).Endpoints("Address:unix:path=/tmp/a11y,guid=9")).Path);

    [Fact]
    public void ABlankEnvironmentAddressFallsBack()
        => Assert.Equal("/r/bus", Assert.Single(Locator(new() { ["DBUS_SESSION_BUS_ADDRESS"] = "  ", ["XDG_RUNTIME_DIR"] = "/r" }).Endpoints("Session")).Path);
}
