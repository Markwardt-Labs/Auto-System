namespace Markwardt.AutoSystem.Tests;

public sealed class UpdateGrubWrapperTests
{
    [Fact]
    public void TheMenuLosesItsLoadingLinesAndKeepsEverythingElse()
    {
        using TempFolder folder = new();
        string config = folder.File("grub.cfg");
        File.WriteAllText(config, "menuentry 'x' {\n\techo\t'Loading Linux 6.12 ...'\n\tlinux /boot/vmlinuz root=UUID=1 ro quiet\n\techo\t'Loading initial ramdisk ...'\n\tinitrd /boot/initrd.img\n\techo\t'Something else'\n}\n");
        string fake = folder.File("real");
        string script = File.ReadAllText(Path.Combine(ChrootRoot.Repository, "Image", "rootfs", "usr", "local", "sbin", "update-grub")).Replace("/usr/sbin/update-grub", "true", StringComparison.Ordinal);
        File.WriteAllText(fake, script);

        System.Diagnostics.ProcessStartInfo info = new("sh") { UseShellExecute = false };
        info.ArgumentList.Add(fake);
        info.Environment["AUTOSYS_GRUB_CFG"] = config;
        using System.Diagnostics.Process process = System.Diagnostics.Process.Start(info)!;
        process.WaitForExit();

        string result = File.ReadAllText(config);
        Assert.Equal(0, process.ExitCode);
        Assert.DoesNotContain("Loading", result, StringComparison.Ordinal);
        Assert.Contains("linux /boot/vmlinuz", result, StringComparison.Ordinal);
        Assert.Contains("Something else", result, StringComparison.Ordinal);
    }
}
