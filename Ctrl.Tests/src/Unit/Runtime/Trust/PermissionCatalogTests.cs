namespace Markwardt.ControlScript.Tests;

public sealed class PermissionCatalogTests
{
    private readonly IPermissionCatalog catalog = new PermissionCatalog();

    [Fact]
    public void AllHoldsEveryMemberOfThePermissionEnumeration()
    {
        Assert.Equal(BuiltinEnumerations.Permission.Members.Count, catalog.All.Count);
        Assert.All(BuiltinEnumerations.Permission.Members, member => Assert.Contains(member.Name, catalog.All));
    }

    [Theory]
    [InlineData("ControlInput")]
    [InlineData("CaptureScreen")]
    [InlineData("ClipboardRead")]
    [InlineData("ClipboardWrite")]
    [InlineData("GlobalHotkeys")]
    [InlineData("Power")]
    [InlineData("Dbus")]
    [InlineData("Compositor")]
    [InlineData("Agents")]
    public void HeadlessDeniesTheRiskyPermissions(string permission)
        => Assert.Contains(permission, catalog.HeadlessDenied);

    [Theory]
    [InlineData("Shell")]
    [InlineData("ReadFiles")]
    [InlineData("Network")]
    [InlineData("RunScripts")]
    public void HeadlessDoesNotDenyTheOrdinaryPermissions(string permission)
        => Assert.DoesNotContain(permission, catalog.HeadlessDenied);

    [Fact]
    public void TheDefaultCeilingIsNetworkAndReadFiles()
        => Assert.Equal(["Network", "ReadFiles"], catalog.DefaultCeiling.Order());

    [Fact]
    public void EveryDeniedAndCeilingNameIsARealPermission()
    {
        Assert.All(catalog.HeadlessDenied, name => Assert.Contains(name, catalog.All));
        Assert.All(catalog.DefaultCeiling, name => Assert.Contains(name, catalog.All));
    }

    [Fact]
    public void EffectiveListsWhatTheGateHolds()
    {
        Mock<IPermissionGate> gate = new();
        gate.Setup(candidate => candidate.Has(It.IsAny<string>())).Returns<string>(name => name is "Shell" or "Network");
        Assert.Equal(["Network", "Shell"], catalog.Effective(gate.Object).Order());
    }

    [Fact]
    public void EffectiveIsEmptyWhenNothingIsHeld()
    {
        Mock<IPermissionGate> gate = new();
        gate.Setup(candidate => candidate.Has(It.IsAny<string>())).Returns(false);
        Assert.Empty(catalog.Effective(gate.Object));
    }
}
