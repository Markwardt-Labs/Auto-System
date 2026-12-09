namespace Markwardt.ControlScript.Tests;

public sealed class DoNotDisturbControlTests
{
    private readonly FakeDesktopTools tools = new();
    private readonly FakeDbusTransport transport = new();

    private DoNotDisturbControl Create(string environment)
        => new(tools, transport, environment);

    private DesktopToolResult Ok(string output = "")
        => new() { ExitCode = 0, Output = output };

    [Fact]
    public async Task GnomeIsDetectedThroughGsettings()
    {
        tools.Installed.Add("gsettings");
        Assert.Equal("gnome", await Create("Gnome").Probe());
        Assert.Equal("gsettings get org.gnome.desktop.notifications show-banners", tools.Runs.Single());
    }

    [Fact]
    public async Task GsettingsIsIgnoredOutsideGnome()
    {
        tools.Installed.Add("gsettings");
        Assert.Null(await Create("Xfce").Probe());
        Assert.Empty(tools.Runs);
    }

    [Fact]
    public async Task AFailingGsettingsIsNotAMechanism()
    {
        tools.Installed.Add("gsettings");
        tools.Responder = (_, _) => new DesktopToolResult { ExitCode = 1 };
        Assert.Null(await Create("Gnome").Probe());
    }

    [Fact]
    public async Task DunstIsDetected()
    {
        tools.Installed.Add("dunstctl");
        Assert.Equal("dunst", await Create("Xfce").Probe());
    }

    [Fact]
    public async Task MakoIsDetected()
    {
        tools.Installed.Add("makoctl");
        Assert.Equal("mako", await Create("Sway").Probe());
    }

    [Fact]
    public async Task KdeIsDetectedThroughTheInhibitedProperty()
    {
        transport.Handler = (_, _) => [DbusValue.Variant(DbusValue.Boolean(false))];
        Assert.Equal("kde", await Create("Kde").Probe());
        Assert.Equal("Inhibited", transport.Last.Arguments[1].Scalar);
    }

    [Fact]
    public async Task KdeWithoutTheServiceIsNotAMechanism()
    {
        transport.Handler = (_, _) => throw new DbusException("org.freedesktop.DBus.Error.ServiceUnknown", "no");
        Assert.Null(await Create("Kde").Probe());
    }

    [Fact]
    public async Task NothingInstalledMeansNoMechanism()
        => Assert.Null(await Create("Other").Probe());

    [Fact]
    public async Task TheProbeResultIsCached()
    {
        tools.Installed.Add("dunstctl");
        DoNotDisturbControl control = Create("Other");
        await control.Probe();
        await control.Probe();
        Assert.Single(tools.Runs);
    }

    [Theory]
    [InlineData("false", true)]
    [InlineData("true", false)]
    [InlineData("false\n", true)]
    public async Task GnomeShowBannersFalseMeansDoNotDisturb(string output, bool expected)
    {
        tools.Installed.Add("gsettings");
        tools.Responder = (_, _) => Ok(output);
        Assert.Equal(expected, await Create("Gnome").Get());
    }

    [Theory]
    [InlineData(true, "false")]
    [InlineData(false, "true")]
    public async Task GnomeSetWritesShowBanners(bool enabled, string value)
    {
        tools.Installed.Add("gsettings");
        DoNotDisturbControl control = Create("Gnome");
        await control.Set(enabled);
        Assert.Equal($"gsettings set org.gnome.desktop.notifications show-banners {value}", tools.Runs[^1]);
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public async Task DunstIsPausedWhenDoNotDisturb(string output, bool expected)
    {
        tools.Installed.Add("dunstctl");
        tools.Responder = (_, _) => Ok(output);
        Assert.Equal(expected, await Create("Other").Get());
    }

    [Theory]
    [InlineData(true, "true")]
    [InlineData(false, "false")]
    public async Task DunstSetPauses(bool enabled, string value)
    {
        tools.Installed.Add("dunstctl");
        await Create("Other").Set(enabled);
        Assert.Equal($"dunstctl set-paused {value}", tools.Runs[^1]);
    }

    [Theory]
    [InlineData("default\ndo-not-disturb", true)]
    [InlineData("default", false)]
    public async Task MakoModesListDoNotDisturb(string output, bool expected)
    {
        tools.Installed.Add("makoctl");
        tools.Responder = (_, _) => Ok(output);
        Assert.Equal(expected, await Create("Sway").Get());
    }

    [Theory]
    [InlineData(true, "-a")]
    [InlineData(false, "-r")]
    public async Task MakoSetAddsOrRemovesTheMode(bool enabled, string flag)
    {
        tools.Installed.Add("makoctl");
        await Create("Sway").Set(enabled);
        Assert.Equal($"makoctl mode {flag} do-not-disturb", tools.Runs[^1]);
    }

    [Fact]
    public async Task KdeGetReadsTheInhibitedProperty()
    {
        transport.Handler = (_, _) => [DbusValue.Variant(DbusValue.Boolean(true))];
        Assert.True(await Create("Kde").Get());
    }

    [Fact]
    public async Task KdeSetInhibitsAndKeepsTheCookie()
    {
        transport.Handler = (_, call) => call.Member == "Inhibit" ? [DbusValue.UInt32(42)] : [DbusValue.Variant(DbusValue.Boolean(false))];
        DoNotDisturbControl control = Create("Kde");
        await control.Set(true);
        Assert.Equal("Inhibit", transport.Last.Member);
        await control.Set(true);
        Assert.Single(transport.Calls, entry => entry.Call.Member == "Inhibit");
        await control.Set(false);
        Assert.Equal("UnInhibit", transport.Last.Member);
        Assert.Equal(42u, transport.Last.Arguments[0].Scalar);
    }

    [Fact]
    public async Task KdeCannotClearAnInhibitionItDidNotMake()
    {
        transport.Handler = (_, _) => [DbusValue.Variant(DbusValue.Boolean(true))];
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await Create("Kde").Set(false));
        Assert.Equal("UnsupportedError", error.Error.Kind.Name);
    }

    [Fact]
    public async Task KdeClearingWhenNotInhibitedIsHarmless()
    {
        transport.Handler = (_, _) => [DbusValue.Variant(DbusValue.Boolean(false))];
        await Create("Kde").Set(false);
        Assert.DoesNotContain(transport.Calls, entry => entry.Call.Member == "UnInhibit");
    }

    [Fact]
    public async Task KdeServiceErrorsAreProcessErrors()
    {
        DoNotDisturbControl control = Create("Kde");
        transport.Handler = (_, _) => [DbusValue.Variant(DbusValue.Boolean(false))];
        await control.Probe();
        transport.Handler = (_, _) => throw new DbusException("org.freedesktop.DBus.Error.NoReply", "slow");
        Assert.Equal("ProcessError", (await Assert.ThrowsAsync<ScriptException>(async () => await control.Set(true))).Error.Kind.Name);
        Assert.Equal("ProcessError", (await Assert.ThrowsAsync<ScriptException>(async () => await control.Get())).Error.Kind.Name);
    }

    [Fact]
    public async Task WithoutAMechanismGetAndSetAreUnsupported()
    {
        DoNotDisturbControl control = Create("Other");
        ScriptException get = await Assert.ThrowsAsync<ScriptException>(async () => await control.Get());
        Assert.Equal("UnsupportedError", get.Error.Kind.Name);
        Assert.Contains("DoNotDisturb", get.Message);
        Assert.Equal("UnsupportedError", (await Assert.ThrowsAsync<ScriptException>(async () => await control.Set(true))).Error.Kind.Name);
    }

    [Theory]
    [InlineData("gsettings")]
    [InlineData("dunstctl")]
    [InlineData("makoctl")]
    public async Task ToolFailuresAreProcessErrors(string tool)
    {
        tools.Installed.Add(tool);
        DoNotDisturbControl control = Create(tool == "gsettings" ? "Gnome" : "Other");
        await control.Probe();
        tools.Responder = (_, _) => new DesktopToolResult { ExitCode = 1, Error = "bad" };
        Assert.Equal("ProcessError", (await Assert.ThrowsAsync<ScriptException>(async () => await control.Get())).Error.Kind.Name);
        Assert.Equal("ProcessError", (await Assert.ThrowsAsync<ScriptException>(async () => await control.Set(true))).Error.Kind.Name);
    }
}
