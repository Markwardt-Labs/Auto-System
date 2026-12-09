namespace Markwardt.AutoSystem.Tests;

public sealed class BootVerboseTests : IDisposable
{
    private static string Script => Path.Combine(ChrootRoot.Repository, "Image", "rootfs", "usr", "libexec", "auto-system", "boot-verbose");

    private readonly TempFolder folder = new();

    private (int Code, string Output) Run(params string[] arguments)
    {
        System.Diagnostics.ProcessStartInfo info = new("bash") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        info.ArgumentList.Add(Script);
        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment["AUTOSYS_VERBOSE_ROOT"] = folder.File("root");
        info.Environment["AUTOSYS_VERBOSE_DRY"] = "1";
        using System.Diagnostics.Process process = System.Diagnostics.Process.Start(info)!;
        string text = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, text);
    }

    public void Dispose()
        => folder.Dispose();

    [Fact]
    public void OnAndOffSwitchTheSettingAndRebuildTheBootLoaderMenu()
    {
        Assert.Equal("off", Run("status").Output.Trim());
        (int code, string output) = Run("on");
        Assert.Equal(0, code);
        Assert.Contains("DRY update-grub", output, StringComparison.Ordinal);
        Assert.Equal("on", Run("status").Output.Trim());

        Assert.Contains("DRY update-grub", Run("off").Output, StringComparison.Ordinal);
        Assert.Equal("off", Run("status").Output.Trim());
    }

    [Fact]
    public void TheWrittenSettingRemovesTheQuietOptionsAndAddsTheVerboseOnes()
    {
        Run("on");
        string config = folder.File("root/etc/default/grub.d/auto-system-verbose.cfg");
        System.Diagnostics.ProcessStartInfo info = new("bash") { UseShellExecute = false, RedirectStandardOutput = true };
        info.ArgumentList.Add("-c");
        info.ArgumentList.Add($"GRUB_CMDLINE_LINUX_DEFAULT='quiet splash loglevel=3 systemd.show_status=auto console=tty0 plymouth.ignore-serial-consoles'; . '{config}'; echo \"$GRUB_CMDLINE_LINUX_DEFAULT\"");
        using System.Diagnostics.Process process = System.Diagnostics.Process.Start(info)!;
        string result = process.StandardOutput.ReadToEnd().Trim();
        process.WaitForExit();

        Assert.DoesNotContain("quiet", result, StringComparison.Ordinal);
        Assert.DoesNotContain("splash", result.Replace("plymouth.ignore", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains("console=tty0", result, StringComparison.Ordinal);
        Assert.Contains("loglevel=7", result, StringComparison.Ordinal);
        Assert.Contains("systemd.show_status=1", result, StringComparison.Ordinal);
        Assert.DoesNotContain("show_status=auto", result, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownCommandPrintsTheUsage()
    {
        (int code, string output) = Run("sideways");
        Assert.Equal(2, code);
        Assert.Contains("boot-verbose on", output, StringComparison.Ordinal);
    }
}
