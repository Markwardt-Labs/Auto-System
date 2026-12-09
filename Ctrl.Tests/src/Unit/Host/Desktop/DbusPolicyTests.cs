namespace Markwardt.ControlScript.Tests;

public sealed class DbusPolicyTests
{
    private readonly FakeDbusTransport transport = new();

    private DbusPolicy Create()
    {
        transport.Handler = (_, call) => call.Member switch
        {
            "ListNames" => [DbusValue.Array("s", new[] { ":1.5", ":1.6", ":1.9", "org.freedesktop.login1", "org.example.Player", "org.freedesktop.secrets" }.Select(DbusValue.String))],
            "GetNameOwner" => [DbusValue.String((string)call.Arguments[0].Scalar! switch { "org.freedesktop.login1" => ":1.5", "org.freedesktop.secrets" => ":1.6", _ => ":1.8" })],
            _ => [],
        };
        return new DbusPolicy(transport);
    }

    [Fact]
    public async Task TheSystemBusAlwaysNeedsShell()
        => Assert.True(await Create().RequiresShell("System", "org.example.Anything", null, null));

    [Fact]
    public async Task TheSystemBusNeedsShellEvenWithoutAService()
        => Assert.True(await Create().RequiresShell("System", null, null, null));

    [Theory]
    [InlineData("org.freedesktop.systemd1")]
    [InlineData("org.freedesktop.login1")]
    [InlineData("org.freedesktop.PackageKit")]
    [InlineData("org.freedesktop.Flatpak")]
    [InlineData("org.freedesktop.secrets")]
    [InlineData("org.freedesktop.PolicyKit1")]
    [InlineData("org.freedesktop.impl.portal.desktop.gnome")]
    [InlineData("org.gnome.Shell")]
    [InlineData("org.gnome.Shell.Screenshot")]
    [InlineData("org.gnome.Mutter.RemoteDesktop")]
    [InlineData("org.gnome.SessionManager")]
    [InlineData("org.gnome.keyring")]
    [InlineData("org.kde.KWin")]
    [InlineData("org.kde.plasmashell")]
    [InlineData("org.kde.kwalletd6")]
    [InlineData("org.xfce.Session.Manager")]
    public async Task SensitiveSessionServicesNeedShell(string service)
        => Assert.True(await Create().RequiresShell("Session", service, null, null));

    [Theory]
    [InlineData("org.mpris.MediaPlayer2.vlc")]
    [InlineData("org.freedesktop.Notifications")]
    [InlineData("org.freedesktop.DBus")]
    [InlineData("org.gnome.TextEditor")]
    [InlineData("org.freedesktop.portal.Desktop")]
    [InlineData("org.example.Service")]
    public async Task OrdinarySessionServicesNeedOnlyDbus(string service)
        => Assert.False(await Create().RequiresShell("Session", service, "org.example.Iface", "Method"));

    [Theory]
    [InlineData("org.freedesktop.portal.RemoteDesktop")]
    [InlineData("org.freedesktop.portal.GlobalShortcuts")]
    [InlineData("org.freedesktop.portal.InputCapture")]
    [InlineData("org.freedesktop.portal.Secret")]
    [InlineData("org.freedesktop.portal.Flatpak")]
    public async Task SensitivePortalInterfacesNeedShellOnTheSharedPortalService(string iface)
        => Assert.True(await Create().RequiresShell("Session", "org.freedesktop.portal.Desktop", iface, "Method"));

    [Fact]
    public async Task TheScreenshotPortalNeedsOnlyDbus()
        => Assert.False(await Create().RequiresShell("Session", "org.freedesktop.portal.Desktop", "org.freedesktop.portal.Screenshot", "Screenshot"));

    [Theory]
    [InlineData("UpdateActivationEnvironment")]
    [InlineData("BecomeMonitor")]
    [InlineData("ReloadConfig")]
    public async Task DangerousBusMembersNeedShell(string member)
        => Assert.True(await Create().RequiresShell("Session", "org.freedesktop.DBus", "org.freedesktop.DBus", member));

    [Fact]
    public async Task OrdinaryBusMembersNeedOnlyDbus()
        => Assert.False(await Create().RequiresShell("Session", "org.freedesktop.DBus", "org.freedesktop.DBus", "ListNames"));

    [Fact]
    public async Task AUniqueNameOwningASensitiveServiceNeedsShell()
        => Assert.True(await Create().RequiresShell("Session", ":1.5", null, null));

    [Fact]
    public async Task AnotherSensitiveOwnerIsAlsoDetected()
        => Assert.True(await Create().RequiresShell("Session", ":1.6", null, null));

    [Fact]
    public async Task AUniqueNameOwningNothingSensitiveNeedsOnlyDbus()
        => Assert.False(await Create().RequiresShell("Session", ":1.9", null, null));

    [Fact]
    public async Task NoServiceNeedsOnlyDbus()
        => Assert.False(await Create().RequiresShell("Session", null, null, null));

    [Fact]
    public async Task OwnerLookupFailuresAreTolerated()
    {
        DbusPolicy policy = Create();
        Func<string, DbusCall, IReadOnlyList<DbusValue>> inner = transport.Handler;
        transport.Handler = (bus, call) => call.Member == "GetNameOwner" ? throw new DbusException("org.freedesktop.DBus.Error.NameHasNoOwner", "gone") : inner(bus, call);
        Assert.False(await policy.RequiresShell("Session", ":1.5", null, null));
    }
}
