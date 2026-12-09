namespace Markwardt.AutoSystem.Tests;

public sealed class StartCompositorTests : IDisposable
{
    private static void MakeExecutable(string path)
        => System.Diagnostics.Process.Start("chmod", ["755", path]).WaitForExit();

    public StartCompositorTests()
    {
        Directory.CreateDirectory(Runtime);
        File.WriteAllText(folder.File("systemctl"), $"#!/bin/sh\necho \"$@\" >> {folder.File("systemctl.log")}\n");
        File.WriteAllText(
            folder.File("compositor"),
            $"#!/bin/sh\necho \"$WLR_RENDERER\" > {folder.File("renderer.txt")}\ncase \"$(cat {folder.File("mode")})\" in\n  fail) exit 1;;\n  ready) touch {Runtime}/compositor-ready; exit 0;;\n  crash) touch {Runtime}/compositor-ready; exit 139;;\n  term) exit 143;;\nesac\n");
        MakeExecutable(folder.File("systemctl"));
        MakeExecutable(folder.File("compositor"));
    }

    private readonly TempFolder folder = new();

    private string Script => Path.Combine(ChrootRoot.Repository, "Image", "rootfs", "usr", "libexec", "auto-system", "start-compositor");

    private string Runtime => folder.File("run");

    private string Failures => File.Exists(Path.Combine(Runtime, "failures")) ? File.ReadAllText(Path.Combine(Runtime, "failures")).Trim() : "none";

    private string Calls => File.Exists(folder.File("systemctl.log")) ? File.ReadAllText(folder.File("systemctl.log")) : string.Empty;

    private int Start(string mode)
    {
        File.WriteAllText(folder.File("mode"), mode);
        System.Diagnostics.ProcessStartInfo info = new("sh") { UseShellExecute = false, RedirectStandardError = true };
        info.ArgumentList.Add(Script);
        info.Environment["AUTOSYS_RUNTIME"] = Runtime;
        info.Environment["AUTOSYS_COMPOSITOR"] = folder.File("compositor");
        info.Environment["AUTOSYS_SYSTEMCTL"] = folder.File("systemctl");
        using System.Diagnostics.Process process = System.Diagnostics.Process.Start(info)!;
        process.StandardError.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode;
    }

    public void Dispose()
        => folder.Dispose();

    [Fact]
    public void ThreeFailuresInARowUndoAGuardedChangeAndTheNextStartDrawsInSoftware()
    {
        Assert.Equal(1, Start("fail"));
        Assert.Equal(1, Start("fail"));
        Assert.DoesNotContain("guard-failed", Calls, StringComparison.Ordinal);
        Assert.Equal(1, Start("fail"));
        Assert.Equal("3", Failures);
        Assert.Contains("start --no-block auto-system-guard-failed.service", Calls, StringComparison.Ordinal);

        Start("ready");
        Assert.Equal("pixman", File.ReadAllText(folder.File("renderer.txt")).Trim());
        Assert.True(File.Exists(Path.Combine(Runtime, "software-render")));
        Assert.True(File.Exists(Path.Combine(Runtime, "software-fallback")));
        Assert.Equal("0", Failures);
    }

    [Fact]
    public void FiveFailuresInARowShowTheLogConsole()
    {
        for (int i = 0; i < 4; i++)
        {
            Start("fail");
        }

        Assert.DoesNotContain("boot-failure", Calls, StringComparison.Ordinal);
        Start("fail");
        Assert.Contains("start --no-block auto-system-boot-failure.service", Calls, StringComparison.Ordinal);
    }

    [Fact]
    public void AStartThatReachedItsFirstFrameResetsTheCountHoweverLongTheFailuresWere()
    {
        Start("fail");
        Start("fail");
        Assert.Equal("2", Failures);
        Assert.Equal(0, Start("ready"));
        Assert.Equal("0", Failures);
        Start("fail");
        Start("fail");
        Assert.DoesNotContain("guard-failed", Calls, StringComparison.Ordinal);
    }

    [Fact]
    public void ACrashAfterTheFirstFrameIsOnlyNotedAndNeverCounts()
    {
        for (int i = 0; i < 6; i++)
        {
            Assert.Equal(139, Start("crash"));
        }

        Assert.Equal("0", Failures);
        Assert.True(File.Exists(Path.Combine(Runtime, "abnormal-exit")));
        Assert.Equal(string.Empty, Calls);
        Assert.False(File.Exists(Path.Combine(Runtime, "software-render")));
    }

    [Fact]
    public void AStopBeforeTheFirstFrameIsNotAFailure()
    {
        Assert.Equal(143, Start("term"));
        Assert.Equal("none", Failures);
    }
}
