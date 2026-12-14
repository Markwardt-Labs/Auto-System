namespace Markwardt.AutoSystem.Tests;

public sealed class BrowserTests
{
    private static BrowserInstallOptions Options(TempFolder folder)
        => new() { CommandPath = folder.File("firefox-esr"), Elevate = ["sudo", "-n"] };

    [Fact]
    public async Task InstallUpdatesAndInstallsThePackageThroughTheElevationPrefix()
    {
        using TempFolder folder = new();
        BrowserInstallOptions options = Options(folder);
        List<string> calls = [];
        Mock<IProcessRunner> runner = new();
        runner.Setup(r => r.Run(It.IsAny<string>(), It.IsAny<IEnumerable<string>>(), It.IsAny<ProcessOptions?>(), It.IsAny<CancellationToken>()))
            .Callback<string, IEnumerable<string>, ProcessOptions?, CancellationToken>((file, args, _, _) =>
            {
                calls.Add(file + " " + string.Join(' ', args));
                if (args.Contains("install"))
                {
                    File.WriteAllText(options.CommandPath, "x");
                }
            })
            .ReturnsAsync(new ProcessResult(0, string.Empty, string.Empty));
        BrowserInstaller installer = new(runner.Object, options);
        List<string> lines = [];
        Assert.False(installer.IsInstalled);

        await installer.Install(lines.Add);

        Assert.True(installer.IsInstalled);
        Assert.Equal("sudo -n env DEBIAN_FRONTEND=noninteractive dpkg --configure -a --force-confold", calls[0]);
        Assert.Contains(calls, c => c.StartsWith("sudo -n env DEBIAN_FRONTEND=noninteractive apt-get", StringComparison.Ordinal) && c.EndsWith(" update", StringComparison.Ordinal));
        Assert.Contains(calls, c => c.StartsWith("sudo -n env DEBIAN_FRONTEND=noninteractive apt-get", StringComparison.Ordinal) && c.EndsWith(" install -y --no-install-recommends firefox-esr", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("ready", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AFailingAptStepStopsTheInstall()
    {
        using TempFolder folder = new();
        Mock<IProcessRunner> runner = new();
        runner.Setup(r => r.Run(It.IsAny<string>(), It.IsAny<IEnumerable<string>>(), It.IsAny<ProcessOptions?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessResult(100, string.Empty, "apt is locked"));
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => new BrowserInstaller(runner.Object, Options(folder)).Install(_ => { }));
        Assert.Contains("apt is locked", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnInstallThatLeavesNoProgramIsAnError()
    {
        using TempFolder folder = new();
        Mock<IProcessRunner> runner = new();
        runner.Setup(r => r.Run(It.IsAny<string>(), It.IsAny<IEnumerable<string>>(), It.IsAny<ProcessOptions?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessResult(0, string.Empty, string.Empty));
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => new BrowserInstaller(runner.Object, Options(folder)).Install(_ => { }));
        Assert.Contains("missing", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLauncherOpensTheSignInPageInAThrowawayProfile()
    {
        Mock<IAppLauncher> launcher = new();
        launcher.Setup(l => l.Launch(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<string>>())).Returns(new LaunchedApp(1, "Sign in", "sh", 5, true));
        new BrowserLauncher(launcher.Object, "/ext").OpenIsolated("https://claude.com/x");
        launcher.Verify(l => l.Launch("Sign in", "sh", It.Is<IReadOnlyList<string>>(a =>
            a.Count == 5 && a[0] == "-c" && a[1].Contains("mktemp -d /tmp/auto-system-signin-", StringComparison.Ordinal) && a[1].Contains("exec firefox --no-remote", StringComparison.Ordinal) && a[3] == "https://claude.com/x" && a[4] == "/ext")));
    }

    [Fact]
    public void TheSignInWindowIsClassedForTheCompositorAndOnlyHasACloseButton()
    {
        Mock<IAppLauncher> launcher = new();
        launcher.Setup(l => l.Launch(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<string>>())).Returns(new LaunchedApp(1, "Sign in", "sh", 5, true));
        new BrowserLauncher(launcher.Object, "/ext").OpenIsolated("https://claude.com/x");
        launcher.Verify(l => l.Launch("Sign in", "sh", It.Is<IReadOnlyList<string>>(a =>
            a[1].Contains("--class auto-system-signin", StringComparison.Ordinal) && a[1].Contains("gtk-decoration-layout=:close", StringComparison.Ordinal) && a[1].Contains("XDG_CONFIG_HOME", StringComparison.Ordinal))));
    }

    [Fact]
    public async Task TheProvisionerWaitsForTheNetworkAndThenInstalls()
    {
        bool installed = false;
        bool online = false;
        Mock<IBrowserInstaller> installer = new();
        installer.SetupGet(i => i.IsInstalled).Returns(() => installed);
        installer.Setup(i => i.Install(It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()))
            .Callback<Action<string>, CancellationToken>((onLine, _) =>
            {
                onLine("downloading");
                installed = true;
            })
            .Returns(Task.CompletedTask);
        Mock<INetworkManager> network = new();
        network.Setup(n => n.IsOnline(It.IsAny<CancellationToken>())).ReturnsAsync(() => online);
        BrowserProvisioner provisioner = new(installer.Object, network.Object, TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(50));
        provisioner.Start();
        provisioner.Start();
        await Task.Delay(300);
        Assert.False(provisioner.IsInstalled);
        installer.Verify(i => i.Install(It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()), Times.Never);

        online = true;
        provisioner.CheckNow();
        for (int i = 0; i < 100 && !provisioner.IsInstalled; i++)
        {
            await Task.Delay(20);
        }

        Assert.True(provisioner.IsInstalled);
        Assert.Contains("downloading", provisioner.Log);
        installer.Verify(i => i.Install(It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TheProvisionerRetriesAfterAFailure()
    {
        int attempts = 0;
        bool installed = false;
        Mock<IBrowserInstaller> installer = new();
        installer.SetupGet(i => i.IsInstalled).Returns(() => installed);
        installer.Setup(i => i.Install(It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                attempts++;
                if (attempts == 1)
                {
                    throw new HttpRequestException("network error");
                }

                installed = true;
                return Task.CompletedTask;
            });
        Mock<INetworkManager> network = new();
        network.Setup(n => n.IsOnline(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        BrowserProvisioner provisioner = new(installer.Object, network.Object, TimeSpan.FromMilliseconds(20), TimeSpan.FromMilliseconds(50));
        provisioner.Start();
        for (int i = 0; i < 200 && !provisioner.IsInstalled; i++)
        {
            await Task.Delay(20);
        }

        Assert.Equal(2, attempts);
        Assert.True(provisioner.IsInstalled);
    }

    [Fact]
    public async Task CheckingNowStillWorksAfterManyPolls()
    {
        bool installed = false;
        bool online = false;
        int attempts = 0;
        Mock<IBrowserInstaller> installer = new();
        installer.SetupGet(i => i.IsInstalled).Returns(() => installed);
        installer.Setup(i => i.Install(It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                if (++attempts == 1)
                {
                    throw new HttpRequestException("network error");
                }

                installed = true;
                return Task.CompletedTask;
            });
        Mock<INetworkManager> network = new();
        network.Setup(n => n.IsOnline(It.IsAny<CancellationToken>())).ReturnsAsync(() => online);
        BrowserProvisioner provisioner = new(installer.Object, network.Object, TimeSpan.FromMilliseconds(20), TimeSpan.FromMinutes(5));
        provisioner.Start();
        await Task.Delay(200);
        online = true;
        await AgentServiceFixture.Until(() => provisioner.Error is not null && !provisioner.Working);
        await Task.Delay(100);

        provisioner.CheckNow();

        await AgentServiceFixture.Until(() => installed);
    }
}
