namespace Markwardt.ControlScript.Tests;

public sealed class DesktopProberTests
{
    private readonly FakeDesktopTools tools = new();
    private readonly FakeDbusTransport transport = new();
    private readonly Mock<IAccessibilityBackend> accessibility = new();
    private readonly Mock<ICompositorLink> compositor = new();
    private readonly Dictionary<string, string> environment = [];
    private string[] names = ["org.freedesktop.Notifications", ":1.4"];
    private string[] activatable = [];
    private bool trayHost = true;

    public DesktopProberTests()
    {
        accessibility.Setup(item => item.Probe(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        transport.Handler = (_, call) => call.Member switch
        {
            "ListNames" => [DbusValue.Array("s", names.Select(DbusValue.String))],
            "ListActivatableNames" => [DbusValue.Array("s", activatable.Select(DbusValue.String))],
            "Get" when call.Destination == "org.kde.StatusNotifierWatcher" => [DbusValue.Variant(DbusValue.Boolean(trayHost))],
            _ => [],
        };
        tools.Responder = (tool, arguments) => tool == "xprop" && string.Join(' ', arguments) == "-root _NET_SUPPORTING_WM_CHECK" ? new DesktopToolResult { ExitCode = 0, Output = "_NET_SUPPORTING_WM_CHECK(WINDOW): window id # 0x1" } : new DesktopToolResult { ExitCode = 0 };
    }

    private DesktopProber Create()
        => new(new DesktopSessionDetector(), environment, tools, transport, new X11OutputParser(), new DesktopKeys(), accessibility.Object, compositor.Object, new CompositorKeys());

    private void X11()
    {
        environment["DISPLAY"] = ":9999";
        environment["XDG_SESSION_TYPE"] = "x11";
        foreach (string tool in new[] { "xprop", "wmctrl", "xdotool", "scrot" })
        {
            tools.Installed.Add(tool);
        }
    }

    [Fact]
    public async Task AnX11SessionUsesTheToolsBackend()
    {
        X11();
        DesktopProfile profile = await Create().Probe();
        Assert.Equal("X11", profile.Session.Kind);
        Assert.IsType<X11ToolsBackend>(profile.Backend);
        Assert.Contains("ListWindows", profile.Capabilities);
        Assert.Contains("ControlWindows", profile.Capabilities);
        Assert.Contains("SendInput", profile.Capabilities);
        Assert.Contains("CaptureScreen", profile.Capabilities);
    }

    [Fact]
    public async Task GlobalHotkeysDependOnReachingTheDisplay()
    {
        X11();
        DesktopProfile profile = await Create().Probe();
        Assert.DoesNotContain("GlobalHotkeys", profile.Capabilities);
        Assert.Contains("9999", profile.Reasons["GlobalHotkeys"]);
    }

    [Fact]
    public async Task AnAutoSystemSessionUsesTheCompositorBackendWithEveryWindowCapability()
    {
        environment["AUTOSYS_IPC_SOCKET"] = "/run/auto-system/auto-system.sock";
        environment["WAYLAND_DISPLAY"] = "wayland-1";
        DesktopProfile profile = await Create().Probe();
        Assert.Equal("AutoSystem", profile.Session.Kind);
        Assert.Equal("AutoSystem", profile.Session.Environment);
        Assert.IsType<AutoSystemBackend>(profile.Backend);
        foreach (string capability in new[] { "ListWindows", "ControlWindows", "SendInput", "CaptureScreen", "GlobalHotkeys" })
        {
            Assert.Contains(capability, profile.Capabilities);
        }
    }

    [Fact]
    public async Task AWaylandSessionUsesThePortalBackend()
    {
        environment["XDG_SESSION_TYPE"] = "wayland";
        environment["WAYLAND_DISPLAY"] = "wayland-0";
        names = ["org.freedesktop.Notifications", "org.freedesktop.portal.Desktop"];
        DesktopProfile profile = await Create().Probe();
        Assert.Equal("Wayland", profile.Session.Kind);
        Assert.IsType<WaylandPortalBackend>(profile.Backend);
        Assert.Contains("CaptureScreen", profile.Capabilities);
        Assert.DoesNotContain("ListWindows", profile.Capabilities);
        Assert.DoesNotContain("SendInput", profile.Capabilities);
        Assert.DoesNotContain("ControlWindows", profile.Capabilities);
        Assert.DoesNotContain("GlobalHotkeys", profile.Capabilities);
        Assert.Contains("Wayland", profile.Reasons["ListWindows"]);
    }

    [Fact]
    public async Task ThePortalMayBeBusActivatable()
    {
        environment["WAYLAND_DISPLAY"] = "wayland-0";
        names = [];
        activatable = ["org.freedesktop.portal.Desktop"];
        Assert.Contains("CaptureScreen", (await Create().Probe()).Capabilities);
    }

    [Fact]
    public async Task WithoutAPortalWaylandCannotCapture()
    {
        environment["WAYLAND_DISPLAY"] = "wayland-0";
        names = ["org.freedesktop.Notifications"];
        DesktopProfile profile = await Create().Probe();
        Assert.DoesNotContain("CaptureScreen", profile.Capabilities);
        Assert.Contains("screenshot portal", profile.Reasons["CaptureScreen"]);
    }

    [Fact]
    public async Task AHeadlessSessionOffersNoDesktopControl()
    {
        DesktopProfile profile = await Create().Probe();
        Assert.Equal("Headless", profile.Session.Kind);
        foreach (string capability in new[] { "ListWindows", "ControlWindows", "SendInput", "CaptureScreen", "GlobalHotkeys" })
        {
            Assert.DoesNotContain(capability, profile.Capabilities);
            Assert.Contains("no desktop session", profile.Reasons[capability]);
        }

        Assert.DoesNotContain("Clipboard", profile.Capabilities);
        Assert.Contains("Clipboard", profile.Reasons.Keys);
    }

    [Fact]
    public async Task NotificationsComeFromTheSessionBus()
    {
        Assert.Contains("Notifications", (await Create().Probe()).Capabilities);
        names = [];
        DesktopProfile without = await Create().Probe();
        Assert.DoesNotContain("Notifications", without.Capabilities);
        Assert.Contains("org.freedesktop.Notifications", without.Reasons["Notifications"]);
    }

    [Fact]
    public async Task ABusActivatableNotificationServiceCounts()
    {
        names = [];
        activatable = ["org.freedesktop.Notifications"];
        Assert.Contains("Notifications", (await Create().Probe()).Capabilities);
    }

    [Fact]
    public async Task TheTrayNeedsAWatcherWithARegisteredHost()
    {
        names = ["org.kde.StatusNotifierWatcher"];
        Assert.Contains("TrayIcon", (await Create().Probe()).Capabilities);
        trayHost = false;
        Assert.DoesNotContain("TrayIcon", (await Create().Probe()).Capabilities);
        trayHost = true;
        names = [];
        Assert.DoesNotContain("TrayIcon", (await Create().Probe()).Capabilities);
    }

    [Fact]
    public async Task ClipboardIsAvailableInAnyWindowedSession()
    {
        X11();
        Assert.Contains("Clipboard", (await Create().Probe()).Capabilities);
    }

    [Fact]
    public async Task DoNotDisturbFollowsTheMechanisms()
    {
        tools.Installed.Add("dunstctl");
        Assert.Contains("DoNotDisturb", (await Create().Probe()).Capabilities);
        tools.Installed.Clear();
        DesktopProfile without = await Create().Probe();
        Assert.DoesNotContain("DoNotDisturb", without.Capabilities);
        Assert.Contains("pause notifications", without.Reasons["DoNotDisturb"]);
    }

    [Fact]
    public async Task AccessibilityFollowsTheBackendProbe()
    {
        Assert.Contains("Accessibility", (await Create().Probe()).Capabilities);
        accessibility.Setup(item => item.Probe(It.IsAny<CancellationToken>())).ReturnsAsync(false);
        accessibility.SetupGet(item => item.Reason).Returns("the accessibility bus is off");
        DesktopProfile without = await Create().Probe();
        Assert.DoesNotContain("Accessibility", without.Capabilities);
        Assert.Equal("the accessibility bus is off", without.Reasons["Accessibility"]);
    }

    [Fact]
    public async Task AnUnusableSessionBusExplainsItselfInEveryServiceReason()
    {
        transport.Handler = (_, _) => throw new DbusException("org.freedesktop.DBus.Error.NoServer", "no bus");
        DesktopProfile profile = await Create().Probe();
        foreach (string capability in new[] { "Notifications", "TrayIcon", "Accessibility" })
        {
            Assert.DoesNotContain(capability, profile.Capabilities);
            Assert.Contains("session bus", profile.Reasons[capability]);
        }

        accessibility.Verify(item => item.Probe(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ToolBasedDoNotDisturbDoesNotNeedTheBus()
    {
        tools.Installed.Add("dunstctl");
        transport.Handler = (_, _) => throw new DbusException("org.freedesktop.DBus.Error.NoServer", "no bus");
        Assert.Contains("DoNotDisturb", (await Create().Probe()).Capabilities);
    }

    [Fact]
    public async Task ABusFailureDoesNotHideTheDesktopCapabilities()
    {
        X11();
        transport.Handler = (_, _) => throw new DbusException("org.freedesktop.DBus.Error.NoServer", "no bus");
        Assert.Contains("SendInput", (await Create().Probe()).Capabilities);
    }

    [Fact]
    public async Task EveryCapabilityIsEitherPresentOrExplained()
    {
        X11();
        DesktopProfile profile = await Create().Probe();
        foreach (EnumerationMember member in BuiltinEnumerations.Find("DesktopCapability")!.Members)
        {
            Assert.True(profile.Capabilities.Contains(member.Name) || profile.Reasons.ContainsKey(member.Name), member.Name);
        }
    }

    [Fact]
    public async Task TheEnvironmentComesFromTheCurrentDesktop()
    {
        environment["XDG_CURRENT_DESKTOP"] = "KDE";
        Assert.Equal("Kde", (await Create().Probe()).Session.Environment);
    }

    [Fact]
    public async Task CancellationPropagates()
    {
        using CancellationTokenSource cancel = new();
        await cancel.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await Create().Probe(cancel.Token));
    }
}
