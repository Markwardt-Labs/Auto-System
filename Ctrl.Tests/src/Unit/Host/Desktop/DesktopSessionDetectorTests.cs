namespace Markwardt.ControlScript.Tests;

public sealed class DesktopSessionDetectorTests
{
    private readonly DesktopSessionDetector detector = new();

    private DesktopSession Detect(params (string Name, string Value)[] variables)
        => detector.Detect(name => variables.Where(pair => pair.Name == name).Select(pair => pair.Value).FirstOrDefault());

    [Theory]
    [InlineData("x11", ":0", null, "X11")]
    [InlineData(null, ":0", null, "X11")]
    [InlineData("wayland", ":0", "wayland-0", "Wayland")]
    [InlineData("wayland", null, null, "Wayland")]
    [InlineData(null, null, "wayland-0", "Wayland")]
    [InlineData(null, ":1", "wayland-0", "Wayland")]
    [InlineData("x11", ":0", "wayland-0", "X11")]
    [InlineData("tty", null, null, "Headless")]
    [InlineData(null, null, null, "Headless")]
    [InlineData("x11", null, null, "Headless")]
    [InlineData("WAYLAND", null, null, "Wayland")]
    public void TheKindFollowsTheSessionVariables(string? type, string? display, string? wayland, string kind)
        => Assert.Equal(kind, Detect(("XDG_SESSION_TYPE", type ?? string.Empty), ("DISPLAY", display ?? string.Empty), ("WAYLAND_DISPLAY", wayland ?? string.Empty)).Kind);

    [Theory]
    [InlineData("wayland", ":0", "wayland-0")]
    [InlineData(null, null, null)]
    public void TheCompositorSocketMakesAnAutoSystemSession(string? type, string? display, string? wayland)
    {
        DesktopSession session = Detect(("AUTOSYS_IPC_SOCKET", "/run/auto-system/auto-system.sock"), ("XDG_SESSION_TYPE", type ?? string.Empty), ("DISPLAY", display ?? string.Empty), ("WAYLAND_DISPLAY", wayland ?? string.Empty), ("XDG_CURRENT_DESKTOP", "GNOME"));
        Assert.Equal("AutoSystem", session.Kind);
        Assert.Equal("AutoSystem", session.Environment);
    }

    [Theory]
    [InlineData("GNOME", "Gnome")]
    [InlineData("ubuntu:GNOME", "Gnome")]
    [InlineData("Unity", "Gnome")]
    [InlineData("KDE", "Kde")]
    [InlineData("X-Cinnamon", "Cinnamon")]
    [InlineData("Cinnamon", "Cinnamon")]
    [InlineData("XFCE", "Xfce")]
    [InlineData("MATE", "Mate")]
    [InlineData("sway", "Sway")]
    [InlineData("Hyprland", "Hyprland")]
    [InlineData("plasma", "Kde")]
    [InlineData("LXQt", "Other")]
    [InlineData("i3", "Other")]
    [InlineData("", "Other")]
    public void TheEnvironmentFollowsTheCurrentDesktop(string current, string environment)
        => Assert.Equal(environment, Detect(("XDG_CURRENT_DESKTOP", current), ("DISPLAY", ":0")).Environment);

    [Fact]
    public void TheDesktopSessionVariableIsAFallback()
        => Assert.Equal("Xfce", Detect(("DESKTOP_SESSION", "xfce"), ("DISPLAY", ":0")).Environment);

    [Fact]
    public void AnEmptyEnvironmentIsHeadlessAndOther()
    {
        DesktopSession session = Detect();
        Assert.Equal("Headless", session.Kind);
        Assert.Equal("Other", session.Environment);
    }

    [Fact]
    public void KindsAndEnvironmentsAreMembersOfTheLanguageEnumerations()
    {
        foreach (string kind in new[] { "AutoSystem", "X11", "Wayland", "Headless" })
        {
            Assert.NotNull(BuiltinEnumerations.Find("SessionKind")!.Find(kind));
        }

        foreach (string environment in new[] { "Gnome", "Kde", "Xfce", "Cinnamon", "Mate", "Sway", "Hyprland", "AutoSystem", "Other" })
        {
            Assert.NotNull(BuiltinEnumerations.Find("DesktopEnvironment")!.Find(environment));
        }
    }
}
