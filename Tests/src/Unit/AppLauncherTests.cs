namespace Markwardt.AutoSystem.Tests;

public sealed class AppLauncherTests
{
    [Fact]
    public void RunsThroughSudoAsTheAppsUserWithTheDisplayEnvironment()
    {
        AppLauncher launcher = new(Mock.Of<IProcessRunner>(), () => new AppLaunchOptions
        {
            AppsUser = "apps",
            WaylandDisplay = "/run/auto-system/wayland-0",
            XDisplay = ":1",
            RuntimeDirectory = "/run/user/1001",
        });
        ProcessStartInfo info = launcher.BuildStartInfo("steam", ["-silent"]);
        Assert.Equal("sudo", info.FileName);
        Assert.Equal(
            ["-n", "-u", "apps", "env", "GTK_THEME=Adwaita:dark", "ADW_DEBUG_COLOR_SCHEME=prefer-dark", "QT_STYLE_OVERRIDE=Fusion", "GNOME_ACCESSIBILITY=1", "QT_LINUX_ACCESSIBILITY_ALWAYS_ON=1", "WAYLAND_DISPLAY=/run/auto-system/wayland-0", "DISPLAY=:1", "XDG_RUNTIME_DIR=/run/user/1001", "DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1001/bus", "steam", "-silent"],
            info.ArgumentList);
    }

    [Fact]
    public void RunsDirectlyWithoutAnAppsUser()
    {
        AppLauncher launcher = new(Mock.Of<IProcessRunner>(), () => new AppLaunchOptions { WaylandDisplay = "wayland-1" });
        ProcessStartInfo info = launcher.BuildStartInfo("gimp", []);
        Assert.Equal("gimp", info.FileName);
        Assert.Equal("wayland-1", info.Environment["WAYLAND_DISPLAY"]);
    }

    [Fact]
    public async Task LaunchTracksAndClosesAnApplication()
    {
        AppLauncher launcher = new(Mock.Of<IProcessRunner>(), () => new AppLaunchOptions());
        LaunchedApp app = launcher.Launch("sleeper", "sleep", ["30"]);
        Assert.True(app.Pid > 0);
        Assert.True(Assert.Single(launcher.List()).Running);
        Assert.True(await launcher.Close(app.Id));
        await Task.Delay(300);
        Assert.False(launcher.List().Single().Running);
        Assert.False(await launcher.Close(999));
    }

    [Fact]
    public void UnixUsersFindsUidsInAPasswdFile()
    {
        using TempFolder folder = new();
        File.WriteAllText(folder.File("passwd"), "root:x:0:0::/root:/bin/bash\napps:x:1001:1001::/home/apps:/bin/bash\n");
        Assert.Equal(1001, UnixUsers.GetUid("apps", folder.File("passwd")));
        Assert.Equal("/run/user/1001", UnixUsers.RuntimeDirectory("apps", folder.File("passwd")));
        Assert.Null(UnixUsers.GetUid("nobody-here", folder.File("passwd")));
    }
}
