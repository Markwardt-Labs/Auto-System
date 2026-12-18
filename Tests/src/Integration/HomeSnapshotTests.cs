namespace Markwardt.AutoSystem.Tests;

public sealed class HomeSnapshotTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "home-snapshot-" + Guid.NewGuid().ToString("N"));

    public HomeSnapshotTests()
    {
        Directory.CreateDirectory(Path.Combine(root, "bin"));
        Directory.CreateDirectory(Home);
        Command("btrfs", """
            case "$2" in
              snapshot) cp -a "$4" "$5" ;;
              create) mkdir -p "$3" ;;
              delete) rm -rf "$3" ;;
            esac
            """);
        Command("findmnt", "case \"$*\" in *FSTYPE*) echo btrfs ;; *) echo /dev/fake ;; esac");
        Command("mount", "true");
        Command("umount", "true");
        Command("mountpoint", "true");
        Command("id", "echo 0");
        Command("df", "printf 'Filesystem 1K-blocks Used Available Use%% Mounted\\nfake 100 1 %s 1%% /\\n' \"$(cat \"$FAKE_FREE\" 2>/dev/null || echo 99999999)\"");
    }

    private string Home => Path.Combine(root, "home");

    private string Store => Path.Combine(root, "top", "@home-snapshots");

    public void Dispose()
        => Directory.Delete(root, recursive: true);

    [Fact]
    public async Task ASavedStateKeepsAFileThatWasDeletedAfterwardsAndRestoresItBesideTheOriginal()
    {
        Directory.CreateDirectory(Path.Combine(Home, "apps", "Documents"));
        File.WriteAllText(Path.Combine(Home, "apps", "Documents", "taxes.txt"), "old");
        (int code, string output) = await Run("take", "before cleaning up");
        Assert.Equal(0, code);
        string id = output.Split('\t')[0];

        File.Delete(Path.Combine(Home, "apps", "Documents", "taxes.txt"));
        File.WriteAllText(Path.Combine(Home, "apps", "Documents", "other.txt"), "kept");

        (code, output) = await Run("restore", id, "/home/apps/Documents/taxes.txt");
        Assert.Equal(0, code);
        string restored = output.Trim();
        Assert.StartsWith(Path.Combine(Home, "apps", "Documents", "taxes.txt (restored from "), restored, StringComparison.Ordinal);
        Assert.Equal("old", File.ReadAllText(restored));
        Assert.Equal("kept", File.ReadAllText(Path.Combine(Home, "apps", "Documents", "other.txt")));
        Assert.Contains("taxes.txt", (await Run("ls", id, "apps/Documents")).Output, StringComparison.Ordinal);
        Assert.Contains("before cleaning up", (await Run("list")).Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReplacingPutsTheSavedVersionWhereTheCurrentOneIs()
    {
        File.WriteAllText(Path.Combine(Home, "notes.txt"), "good");
        string id = (await Run("take")).Output.Split('\t')[0];
        File.WriteAllText(Path.Combine(Home, "notes.txt"), "ruined");

        Assert.Equal(0, (await Run("restore", id, "notes.txt", "--replace")).Code);

        Assert.Equal("good", File.ReadAllText(Path.Combine(Home, "notes.txt")));
        Assert.Equal(["notes.txt"], Directory.GetFileSystemEntries(Home).Select(Path.GetFileName));
    }

    [Theory]
    [InlineData("../etc/passwd")]
    [InlineData("apps/../../etc")]
    public async Task APathThatLeavesHomeIsRefused(string path)
    {
        string id = (await Run("take")).Output.Split('\t')[0];

        (int code, string output) = await Run("restore", id, path);

        Assert.Equal(1, code);
        Assert.Contains("may not leave /home", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheTimerTakesOneStatePerDay()
    {
        Assert.Equal(0, (await Run("take", "daily")).Code);
        Assert.Equal(0, (await Run("take", "daily")).Code);
        Assert.Equal(0, (await Run("take", "manual")).Code);

        Assert.Equal(2, (await Run("list")).Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public async Task OnlyTheNewestTwoWeeksOfDailyStatesAreKeptAndOtherLabelsAreCountedApart()
    {
        for (int day = 1; day <= 16; day++)
        {
            Seed(day, "daily");
        }

        Seed(100, "before a clean up");
        Assert.Equal(0, (await Run("take", "daily")).Code);

        string[] kept = (await Run("list")).Output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(14, kept.Count(line => line.EndsWith("\tdaily", StringComparison.Ordinal)));
        Assert.Single(kept, line => line.EndsWith("\tbefore a clean up", StringComparison.Ordinal));
        Assert.DoesNotContain(Directory.GetDirectories(Store), folder => folder.EndsWith("1700000001-1", StringComparison.Ordinal));
    }

    [Fact]
    public async Task NothingIsSavedWhenTheDiskIsNearlyFull()
    {
        File.WriteAllText(Path.Combine(root, "free"), "1000");

        (int code, string output) = await Run("take");

        Assert.Equal(1, code);
        Assert.Contains("too little free space", output, StringComparison.Ordinal);
    }

    private void Seed(int day, string label)
    {
        string id = $"{1_700_000_000 + day}-1";
        Directory.CreateDirectory(Path.Combine(Store, id));
        File.WriteAllText(Path.Combine(Store, id + ".info"), $"{1_700_000_000 + day}\t{label}\n");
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
        info.ArgumentList.Add(Path.Combine(ChrootRoot.Repository, "Image", "rootfs", "usr", "libexec", "auto-system", "home-snapshot"));
        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment["PATH"] = Path.Combine(root, "bin") + ":" + Environment.GetEnvironmentVariable("PATH");
        info.Environment["AUTOSYS_HOME_DIR"] = Home;
        info.Environment["AUTOSYS_HOME_TOP"] = Path.Combine(root, "top");
        info.Environment["FAKE_FREE"] = Path.Combine(root, "free");
        using System.Diagnostics.Process process = System.Diagnostics.Process.Start(info)!;
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, await output + await error);
    }
}
