namespace Markwardt.AutoSystem.Tests;

public sealed class BackupTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "backup-" + Guid.NewGuid().ToString("N"));

    public BackupTests()
    {
        Directory.CreateDirectory(Path.Combine(root, "bin"));
        Directory.CreateDirectory(Home);
        Directory.CreateDirectory(Drive);
        Command("id", "echo 0");
        Command("df", "case \"$2\" in */drive*) device=/dev/usb ;; *) device=/dev/disk ;; esac; printf 'Filesystem 1K Used Available Use%% Mounted\\n%s 100 1 99 1%% /\\n' \"$device\"");
        Command("findmnt", "echo ext4");
    }

    private string Home => Path.Combine(root, "home");

    private string Drive => Path.Combine(root, "drive");

    private string Data => Path.Combine(root, "data");

    public void Dispose()
        => Directory.Delete(root, recursive: true);

    [Fact]
    public async Task TheFilesAreMirroredAndWhatWasDroppedIsKeptApart()
    {
        Directory.CreateDirectory(Path.Combine(Home, "apps", "Documents"));
        Directory.CreateDirectory(Path.Combine(Home, "apps", ".cache"));
        File.WriteAllText(Path.Combine(Home, "apps", "Documents", "taxes.txt"), "one");
        File.WriteAllText(Path.Combine(Home, "apps", "Documents", "old.txt"), "gone soon");
        File.WriteAllText(Path.Combine(Home, "apps", ".cache", "junk"), "x");
        Assert.Equal(0, (await Run("run", Drive)).Code);

        string copy = Path.Combine(Drive, "Auto-System-Backup", "home", "apps");
        Assert.Equal("one", File.ReadAllText(Path.Combine(copy, "Documents", "taxes.txt")));
        Assert.False(File.Exists(Path.Combine(copy, ".cache", "junk")));

        File.Delete(Path.Combine(Home, "apps", "Documents", "old.txt"));
        File.WriteAllText(Path.Combine(Home, "apps", "Documents", "taxes.txt"), "second version");
        Assert.Equal(0, (await Run("run", Drive)).Code);

        Assert.Equal("second version", File.ReadAllText(Path.Combine(copy, "Documents", "taxes.txt")));
        Assert.False(File.Exists(Path.Combine(copy, "Documents", "old.txt")));
        string[] kept = Directory.GetFiles(Path.Combine(Drive, "Auto-System-Backup", "removed"), "*", SearchOption.AllDirectories);
        Assert.Contains(kept, path => File.ReadAllText(path) == "gone soon");
        Assert.Contains(kept, path => File.ReadAllText(path) == "one");
    }

    [Fact]
    public async Task TheLastBackupIsRememberedAndNeverBeforeTheFirst()
    {
        Assert.Equal("never", (await Run("last")).Output.Trim());
        Assert.Equal(0, (await Run("run", Drive)).Code);
        string[] last = (await Run("last")).Output.Trim().Split('\t');
        Assert.True(long.Parse(last[0]) > 0);
        Assert.Equal(Drive, last[1]);
    }

    [Fact]
    public async Task ADriveThatIsTheSameDiskAsTheFilesIsRefused()
    {
        string same = Path.Combine(root, "elsewhere");
        Directory.CreateDirectory(same);
        (int code, string output) = await Run("run", same);
        Assert.NotEqual(0, code);
        Assert.Contains("same disk", output, StringComparison.Ordinal);
        Assert.Equal("never", (await Run("last")).Output.Trim());
    }

    [Fact]
    public async Task AFileComesBackBesideTheCurrentOneOrInItsPlace()
    {
        Directory.CreateDirectory(Path.Combine(Home, "apps"));
        File.WriteAllText(Path.Combine(Home, "apps", "notes.txt"), "good");
        Assert.Equal(0, (await Run("run", Drive)).Code);
        File.WriteAllText(Path.Combine(Home, "apps", "notes.txt"), "ruined");

        (int code, string output) = await Run("restore", Drive, "/home/apps/notes.txt");
        Assert.Equal(0, code);
        Assert.Equal("good", File.ReadAllText(output.Trim()));
        Assert.Equal("ruined", File.ReadAllText(Path.Combine(Home, "apps", "notes.txt")));

        Assert.Equal(0, (await Run("restore", Drive, "apps/notes.txt", "--replace")).Code);
        Assert.Equal("good", File.ReadAllText(Path.Combine(Home, "apps", "notes.txt")));
        Assert.NotEqual(0, (await Run("restore", Drive, "../etc/passwd")).Code);
    }

    private void Command(string name, string body)
    {
        string path = Path.Combine(root, "bin", name);
        File.WriteAllText(path, "#!/bin/bash\n" + body + "\n");
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private async Task<(int Code, string Output)> Run(params string[] arguments)
    {
        System.Diagnostics.ProcessStartInfo info = new("sh") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        info.ArgumentList.Add(Path.Combine(ChrootRoot.Repository, "Image", "rootfs", "usr", "libexec", "auto-system", "backup"));
        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment["PATH"] = Path.Combine(root, "bin") + ":" + Environment.GetEnvironmentVariable("PATH");
        info.Environment["AUTOSYS_HOME_DIR"] = Home;
        info.Environment["AUTOSYS_DATA"] = Data;
        using System.Diagnostics.Process process = System.Diagnostics.Process.Start(info)!;
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, await output + await error);
    }
}
