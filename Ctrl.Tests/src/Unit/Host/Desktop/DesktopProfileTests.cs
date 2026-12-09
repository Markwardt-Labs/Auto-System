namespace Markwardt.ControlScript.Tests;

public sealed class DesktopProfileTests
{
    private DesktopProfile Profile(params string[] capabilities)
        => new()
        {
            Session = new DesktopSession { Kind = "X11" },
            Backend = new FakeDesktopBackend(),
            Capabilities = new HashSet<string>(capabilities),
            Reasons = new Dictionary<string, string> { ["SendInput"] = "xdotool is not installed" },
        };

    [Fact]
    public void RequireAcceptsAPresentCapability()
        => Profile("SendInput").Require("SendInput");

    [Fact]
    public void RequireThrowsUnsupportedErrorWithTheReason()
    {
        ScriptException error = Assert.Throws<ScriptException>(() => Profile().Require("SendInput"));
        Assert.Equal("UnsupportedError", error.Error.Kind.Name);
        Assert.Equal("The SendInput capability is not available: xdotool is not installed", error.Message);
        Assert.Equal("SendInput", ((StringValue)((MapValue)error.Error.Data).Get("Capability")).Text);
    }

    [Fact]
    public void RequireWithoutAReasonUsesAGenericOne()
        => Assert.Contains("does not provide it", Assert.Throws<ScriptException>(() => Profile().Require("CaptureScreen")).Message);

    [Fact]
    public void TheSessionDefaultsToTheOtherEnvironment()
        => Assert.Equal("Other", new DesktopSession { Kind = "Headless" }.Environment);
}
