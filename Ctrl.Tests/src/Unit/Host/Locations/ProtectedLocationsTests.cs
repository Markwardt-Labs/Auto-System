namespace Markwardt.ControlScript.Tests;

public sealed class ProtectedLocationsTests
{
    public ProtectedLocationsTests()
    {
        folders.SetupGet(item => item.HomeDirectory).Returns("/home/u");
        folders.SetupGet(item => item.ConfigurationHome).Returns("/home/u/.config");
        folders.SetupGet(item => item.DataHome).Returns("/home/u/.local/share");
        folders.SetupGet(item => item.StateHome).Returns("/home/u/.local/state");
        folders.SetupGet(item => item.RuntimeDirectories).Returns(["/home/u/.config/ctrl", "/home/u/.local/state/ctrl", "/home/u/.local/share/ctrl", "/run/user/1000/ctrl"]);
        folders.SetupGet(item => item.TrustedDirectories).Returns(["/home/u/trusted", "/opt/scripts/"]);
        locations = new ProtectedLocations(folders.Object);
    }

    private readonly Mock<IRuntimeFolders> folders = new();
    private readonly ProtectedLocations locations;

    [Theory]
    [InlineData("/home/u/.config/ctrl/config.json")]
    [InlineData("/home/u/.config/ctrl/lib/Helpers.txt")]
    [InlineData("/home/u/.local/state/ctrl/trust.json")]
    [InlineData("/home/u/.local/state/ctrl/logs/i1.log")]
    [InlineData("/home/u/.local/share/ctrl/store/default.db")]
    [InlineData("/home/u/trusted/Tool.txt")]
    [InlineData("/opt/scripts/sub/file.txt")]
    [InlineData("/home/u/.config/autostart/thing.desktop")]
    [InlineData("/etc/xdg/autostart/x")]
    [InlineData("/home/u/.local/share/applications/app.desktop")]
    [InlineData("/home/u/Documents/launcher.desktop")]
    [InlineData("/home/u/.bashrc")]
    [InlineData("/home/u/.zshrc")]
    [InlineData("/home/u/.profile")]
    [InlineData("/home/u/.bash_profile")]
    [InlineData("/home/u/.config/fish/config.fish")]
    [InlineData("/home/u/.config/systemd/user/evil.service")]
    [InlineData("/home/u/.ssh/authorized_keys")]
    [InlineData("/home/u/.gnupg/pubring.kbx")]
    public void WritesToProtectedLocationsNeedShell(string path)
        => Assert.Contains("Shell", locations.RequiredForWrite(path));

    [Theory]
    [InlineData("/home/u/Documents/a.txt")]
    [InlineData("/tmp/file")]
    [InlineData("/home/u/.config/ctrl-other/x")]
    [InlineData("/home/u/trusted-other/x")]
    [InlineData("/home/u/.bashrc.d/x")]
    [InlineData("/home/u/projects/.bashrc")]
    public void OrdinaryPathsNeedNothingExtra(string path)
        => Assert.Empty(locations.RequiredForWrite(path));

    [Theory]
    [InlineData("/home/u/a.ctrl")]
    [InlineData("/tmp/x/Tool.ctrl")]
    public void CtrlFilesNeedRunScripts(string path)
        => Assert.Equal(["RunScripts"], locations.RequiredForWrite(path));

    [Fact]
    public void CtrlFilesInProtectedFoldersNeedBoth()
        => Assert.Equal(["Shell", "RunScripts"], locations.RequiredForWrite("/home/u/.config/ctrl/lib/Helpers.ctrl"));

    [Theory]
    [InlineData("/home/u/.ssh/id_ed25519")]
    [InlineData("/home/u/.ssh")]
    [InlineData("/home/u/.gnupg/private-keys-v1.d/x")]
    [InlineData("/home/u/.local/share/keyrings/login.keyring")]
    [InlineData("/home/u/.mozilla/firefox/profile/cookies.sqlite")]
    [InlineData("/home/u/.config/google-chrome/Default/Cookies")]
    [InlineData("/home/u/.config/chromium/Default/Login Data")]
    [InlineData("/home/u/.config/BraveSoftware/Brave-Browser/Default/Cookies")]
    [InlineData("/home/u/.config/ctrl/config.json")]
    [InlineData("/home/u/.local/state/ctrl/trust.json")]
    public void ReadingSecretsAndRuntimeStateNeedsShell(string path)
        => Assert.Equal(["Shell"], locations.RequiredForRead(path));

    [Theory]
    [InlineData("/home/u/Documents/a.txt")]
    [InlineData("/home/u/.sshx/key")]
    [InlineData("/home/u/.bashrc")]
    [InlineData("/home/u/.config/autostart/x.desktop")]
    public void OrdinaryReadsNeedNothingExtra(string path)
        => Assert.Empty(locations.RequiredForRead(path));
}
