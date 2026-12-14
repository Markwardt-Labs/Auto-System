namespace Markwardt.AutoSystem.Tests;

public sealed class GraphicsGuardTests
{
    private static string Script => Path.Combine(ChrootRoot.Repository, "Image", "rootfs", "usr", "libexec", "auto-system", "graphics-guard");

    private static async Task<(int Code, string Output)> Run(string root, params string[] arguments)
    {
        System.Diagnostics.ProcessStartInfo info = new("bash") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        info.ArgumentList.Add(Script);
        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment["AUTOSYS_GUARD_ROOT"] = root;
        info.Environment["AUTOSYS_GUARD_DRY"] = "1";
        info.Environment["AUTOSYS_GUARD_WAIT"] = "1";
        info.Environment["AUTOSYS_GUARD_STEP"] = "1";
        using System.Diagnostics.Process process = System.Diagnostics.Process.Start(info)!;
        string text = await process.StandardOutput.ReadToEndAsync() + await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, text);
    }

    private static string Prepare(out string grub, out string modprobe)
    {
        string root = Path.Combine(Path.GetTempPath(), "guard-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "etc", "default"));
        Directory.CreateDirectory(Path.Combine(root, "etc", "modprobe.d"));
        Directory.CreateDirectory(Path.Combine(root, "etc", "auto-system"));
        Directory.CreateDirectory(Path.Combine(root, "var", "lib", "auto-system"));
        Directory.CreateDirectory(Path.Combine(root, "run", "auto-system"));
        grub = Path.Combine(root, "etc", "default", "grub");
        modprobe = Path.Combine(root, "etc", "modprobe.d");
        File.WriteAllText(grub, "GRUB_CMDLINE_LINUX_DEFAULT=\"quiet\"\n");
        File.WriteAllText(Path.Combine(modprobe, "keep.conf"), "options a b\n");
        File.WriteAllText(Path.Combine(root, "packages-now.txt"), "base:amd64\n");
        return root;
    }

    [Fact]
    public async Task RollbackRestoresTheFilesAndPurgesWhatWasInstalledSince()
    {
        string root = Prepare(out string grub, out string modprobe);
        try
        {
            Assert.Equal(0, (await Run(root, "begin")).Code);
            Assert.Equal("armed", (await Run(root, "status")).Output.Trim());

            File.WriteAllText(grub, "GRUB_CMDLINE_LINUX_DEFAULT=\"quiet nvidia-drm.modeset=1\"\n");
            File.WriteAllText(Path.Combine(modprobe, "nvidia.conf"), "blacklist nouveau\n");
            File.WriteAllText(Path.Combine(root, "packages-now.txt"), "base:amd64\nnvidia-driver:amd64\n");

            (int code, string output) = await Run(root, "rollback");
            Assert.Equal(0, code);
            Assert.Equal("GRUB_CMDLINE_LINUX_DEFAULT=\"quiet\"\n", File.ReadAllText(grub));
            Assert.False(File.Exists(Path.Combine(modprobe, "nvidia.conf")));
            Assert.True(File.Exists(Path.Combine(modprobe, "keep.conf")));
            Assert.Contains("DRY env DEBIAN_FRONTEND=noninteractive apt-get purge -y nvidia-driver:amd64", output, StringComparison.Ordinal);
            Assert.Contains("DRY update-initramfs -u -k all", output, StringComparison.Ordinal);
            Assert.Contains("DRY update-grub", output, StringComparison.Ordinal);
            Assert.Contains("DRY systemctl reboot", output, StringComparison.Ordinal);
            Assert.Equal("idle", (await Run(root, "status")).Output.Trim());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task AGuardedStartThatNeverPresentedAFrameIsUndoneAtTheNextBoot()
    {
        string root = Prepare(out string grub, out _);
        try
        {
            await Run(root, "begin");
            File.WriteAllText(grub, "changed\n");

            (int code, string first) = await Run(root, "boot");
            Assert.Equal(0, code);
            Assert.DoesNotContain("reboot", first, StringComparison.Ordinal);
            Assert.Equal("armed", (await Run(root, "status")).Output.Trim());

            Assert.Contains("DRY systemctl reboot", (await Run(root, "boot")).Output, StringComparison.Ordinal);
            Assert.Contains("quiet", File.ReadAllText(grub), StringComparison.Ordinal);
            Assert.Equal("idle", (await Run(root, "status")).Output.Trim());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ArmingWaitsForUpdatesThatAreInstalling()
    {
        string root = Prepare(out _, out _);
        Directory.CreateDirectory(Path.Combine(root, "run", "lock"));
        try
        {
            Task<(int Code, string Output)> begin;
            using (System.Diagnostics.Process holder = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("flock")
            {
                ArgumentList = { Path.Combine(root, "run", "lock", "auto-system-update.lock"), "-c", "echo held; read -r _" },
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                UseShellExecute = false,
            })!)
            {
                await holder.StandardOutput.ReadLineAsync();
                begin = Run(root, "begin");
                await Task.Delay(TimeSpan.FromSeconds(1));
                Assert.False(begin.IsCompleted);
                await holder.StandardInput.WriteLineAsync();
                await holder.WaitForExitAsync();
            }

            (int code, string output) = await begin;
            Assert.Equal(0, code);
            Assert.Contains("waiting for the updates", output, StringComparison.Ordinal);
            Assert.Equal("armed", (await Run(root, "status")).Output.Trim());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ReachingTheFirstFrameKeepsAHardwareChangeArmedUntilConfirmed()
    {
        string root = Prepare(out string grub, out _);
        try
        {
            await Run(root, "begin");
            File.WriteAllText(grub, "changed\n");
            await Run(root, "boot");

            (int code, string output) = await Run(root, "ready");
            Assert.Equal(0, code);
            Assert.DoesNotContain("reboot", output, StringComparison.Ordinal);
            Assert.Equal("armed", (await Run(root, "status")).Output.Trim());
            Assert.Equal("changed\n", File.ReadAllText(grub));

            Assert.DoesNotContain("reboot", (await Run(root, "boot")).Output, StringComparison.Ordinal);
            await Run(root, "ready");
            await Run(root, "confirm");
            Assert.Equal("idle", (await Run(root, "status")).Output.Trim());
            Assert.Equal(0, (await Run(root, "ready")).Code);
            Assert.Equal("changed\n", File.ReadAllText(grub));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task SoftwareRenderingAfterTheChangeUndoesItButNotIfTheMachineAlreadyUsedIt()
    {
        string root = Prepare(out string grub, out _);
        try
        {
            await Run(root, "begin");
            File.WriteAllText(grub, "changed\n");
            File.WriteAllText(Path.Combine(root, "run", "auto-system", "software-render"), string.Empty);
            Assert.Contains("DRY systemctl reboot", (await Run(root, "ready")).Output, StringComparison.Ordinal);
            Assert.Contains("quiet", File.ReadAllText(grub), StringComparison.Ordinal);

            await Run(root, "begin");
            File.WriteAllText(grub, "changed\n");
            Assert.DoesNotContain("reboot", (await Run(root, "ready")).Output, StringComparison.Ordinal);
            Assert.Equal("changed\n", File.ReadAllText(grub));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ThreeFailedStartsUndoAGuardedChangeAndDoNothingWhenNothingIsArmed()
    {
        string root = Prepare(out string grub, out _);
        try
        {
            Assert.DoesNotContain("reboot", (await Run(root, "failed")).Output, StringComparison.Ordinal);
            await Run(root, "begin");
            File.WriteAllText(grub, "changed\n");
            Assert.Contains("DRY systemctl reboot", (await Run(root, "failed")).Output, StringComparison.Ordinal);
            Assert.Contains("quiet", File.ReadAllText(grub), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
