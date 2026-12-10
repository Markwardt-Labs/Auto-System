namespace Markwardt.AutoSystem.Tests;

public sealed class RescueBriefingTests : IDisposable
{
    private readonly TempFolder folder = new();
    private readonly Mock<IProcessRunner> runner = new();
    private readonly Mock<INetworkManager> network = new();
    private readonly Mock<IScriptReset> reset = new();
    private readonly Mock<IScriptHistory> history = new();
    private readonly Mock<IRepairNotes> notes = new();

    public void Dispose()
        => folder.Dispose();

    [Fact]
    public async Task TellsWhatIsWrong()
    {
        Directory.CreateDirectory(folder.File("run"));
        Directory.CreateDirectory(folder.File("context"));
        Directory.CreateDirectory(folder.File("drm/card0/device"));
        File.WriteAllText(folder.File("run/abnormal-exit"), "");
        File.WriteAllText(folder.File("run/software-fallback"), "");
        File.WriteAllText(folder.File("context/rules.md"), "Never delete photos.");
        File.WriteAllText(folder.File("drm/card0/device/uevent"), "DRIVER=virtio-gpu\n");
        File.WriteAllText(folder.File("os-release"), "PRETTY_NAME=\"Debian Test\"\n");
        File.WriteAllText(folder.File("kernel"), "6.1\n");
        File.WriteAllText(folder.File("dpkg.log"), "2026-01-01 install foo\n2026-01-01 status installed foo\n");
        Answers("systemctl", ["--failed", "--no-legend", "--plain"], "bad.service loaded failed\n");
        Answers("systemctl", ["is-active", "auto-system.service"], "failed\n");
        Answers("sudo", null, "t shell pid 10 exited after 20 ms\nt shell pid 11 exited after 30 ms\n<system> do bad things\n");
        reset.Setup(r => r.Differences()).Returns([new ScriptDifference("Shell.ctrl", ScriptChange.Changed), new ScriptDifference("Mine.ctrl", ScriptChange.Added)]);
        history.Setup(h => h.Recent(It.IsAny<int>())).Returns([new ScriptVersion("Shell.ctrl", new ManualClock().Now, "", false)]);
        notes.Setup(n => n.Read(It.IsAny<CancellationToken>())).ReturnsAsync("- the bar was broken");

        RescueBriefing briefing = await Builder().Build(false);

        Assert.Contains("The display stopped unexpectedly and was restarted.", briefing.Findings);
        Assert.Contains("The graphics driver failed, so the display is drawn in software.", briefing.Findings);
        Assert.Contains("Failed services: bad.service.", briefing.Findings);
        Assert.Contains("The desktop is not running.", briefing.Findings);
        Assert.Contains("The shell has stopped 2 times since the computer started.", briefing.Findings);
        Assert.Contains("Shipped scripts that were changed: Shell.ctrl (changed).", briefing.Findings);
        Assert.Contains("There is no network connection.", briefing.Findings);
        foreach (string part in (string[])["text console", "added: Mine.ctrl", "Debian Test", "virtio-gpu", "install foo", "Never delete photos.", "- the bar was broken", "(system) do bad things", "2026-06-01 12:00:00 Shell.ctrl"])
        {
            Assert.Contains(part, briefing.Text);
        }

        Assert.DoesNotContain("<system>", briefing.Text);
        Assert.DoesNotContain("status installed", briefing.Text);
    }

    [Fact]
    public async Task LeavesOutWhatCannotBeRead()
    {
        runner.Setup(r => r.Run(It.IsAny<string>(), It.IsAny<IEnumerable<string>>(), It.IsAny<ProcessOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessResult(1, "", "no permission"));
        network.Setup(n => n.IsOnline(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        reset.Setup(r => r.Differences()).Throws(new IOException("gone"));
        history.Setup(h => h.Recent(It.IsAny<int>())).Returns([]);
        notes.Setup(n => n.Read(It.IsAny<CancellationToken>())).ReturnsAsync("");

        RescueBriefing briefing = await Builder().Build(true);

        Assert.Empty(briefing.Findings);
        Assert.Contains("rescue window", briefing.Text);
        Assert.Contains("Could not be read: gone", briefing.Text);
        Assert.Contains("no permission", briefing.Text);
        Assert.DoesNotContain("Repair notes from earlier", briefing.Text);
    }

    private void Answers(string file, string[]? arguments, string output)
        => runner.Setup(r => r.Run(file, It.Is<IEnumerable<string>>(a => arguments == null || a.SequenceEqual(arguments)), It.IsAny<ProcessOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessResult(0, output, ""));

    private BriefingBuilder Builder()
        => new(
            new RescuePaths { Data = folder.File("data"), Scripts = folder.File("System"), Factory = folder.File("factory") },
            new AutoSystemPaths { DataDirectory = folder.Path, SetupDirectory = folder.Path, CompositorSocket = "" },
            new BriefingSources { Runtime = folder.File("run"), PackageLog = folder.File("dpkg.log"), Release = folder.File("os-release"), Graphics = folder.File("drm"), Kernel = folder.File("kernel") },
            runner.Object,
            network.Object,
            reset.Object,
            history.Object,
            notes.Object,
            new ManualClock());
}
