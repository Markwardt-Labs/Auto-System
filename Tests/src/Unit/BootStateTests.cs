namespace Markwardt.AutoSystem.Tests;

public sealed class BootStateTests : IDisposable
{
    public BootStateTests()
        => Directory.CreateDirectory(folder.File("run"));

    private readonly TempFolder folder = new();

    private AutoSystemPaths Paths => new() { DataDirectory = folder.File("data"), SetupDirectory = folder.File("setup"), CompositorSocket = folder.File("sock"), RuntimeDirectory = folder.File("run") };

    public void Dispose()
        => folder.Dispose();

    [Fact]
    public void ANormalStartHasNoNotice()
        => Assert.Null(new BootState(Paths).Notice);

    [Fact]
    public void AnUnexpectedRestartIsReportedUntilDismissedForGood()
    {
        File.WriteAllText(folder.File("run/abnormal-exit"), string.Empty);
        BootState state = new(Paths);
        Assert.Contains("restarted", state.Notice!.Text, StringComparison.Ordinal);
        state.Dismiss();
        Assert.Null(state.Notice);
        Assert.False(File.Exists(folder.File("run/abnormal-exit")));
    }

    [Fact]
    public void SoftwareRenderingIsReportedAndDismissedForTheSession()
    {
        File.WriteAllText(folder.File("run/software-fallback"), string.Empty);
        BootState state = new(Paths);
        Assert.Contains("software", state.Notice!.Text, StringComparison.Ordinal);
        state.Dismiss();
        Assert.Null(state.Notice);
        Assert.True(File.Exists(folder.File("run/software-fallback")));
    }

    [Fact]
    public void ARendererThatWasNeverAvailableIsNotAProblem()
    {
        File.WriteAllText(folder.File("run/software-render"), string.Empty);
        Assert.Null(new BootState(Paths).Notice);
    }

    [Fact]
    public void AnUnexpectedRestartComesBeforeSoftwareRendering()
    {
        File.WriteAllText(folder.File("run/software-fallback"), string.Empty);
        File.WriteAllText(folder.File("run/abnormal-exit"), string.Empty);
        BootState state = new(Paths);
        Assert.Contains("restarted", state.Notice!.Text, StringComparison.Ordinal);
        state.Dismiss();
        Assert.Contains("software", state.Notice!.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheLogReadsWarningsOrEverythingOfTheChosenBoot()
    {
        Mock<IProcessRunner> runner = new();
        List<string> calls = [];
        runner.Setup(r => r.Run("sudo", It.IsAny<IEnumerable<string>>(), It.IsAny<ProcessOptions>(), It.IsAny<CancellationToken>()))
            .Callback<string, IEnumerable<string>, ProcessOptions?, CancellationToken>((_, a, _, _) => calls.Add(string.Join(' ', a)))
            .ReturnsAsync(new ProcessResult(0, "line one\nline two\n", string.Empty));
        BootLog log = new(runner.Object);

        Assert.Equal("line one\nline two", await log.Read(false, false));
        await log.Read(true, true);

        Assert.Equal("-n journalctl -b 0 --no-pager -n 400 -p warning", calls[0]);
        Assert.Equal("-n journalctl -b -1 --no-pager -n 400", calls[1]);
    }

    [Fact]
    public async Task TheLogExplainsWhenItIsEmptyOrCannotBeRead()
    {
        Mock<IProcessRunner> runner = new();
        runner.SetupSequence(r => r.Run("sudo", It.IsAny<IEnumerable<string>>(), It.IsAny<ProcessOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessResult(0, "  \n", string.Empty))
            .ReturnsAsync(new ProcessResult(1, string.Empty, "No journal files were found."));
        BootLog log = new(runner.Object);
        Assert.Equal("No warnings or errors.", await log.Read(false, false));
        Assert.Equal("No journal files were found.", await log.Read(false, true));
    }
}
