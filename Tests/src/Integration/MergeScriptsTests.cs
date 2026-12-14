namespace Markwardt.AutoSystem.Tests;

/// <summary>How an update brings new scripts to a machine that changed its own.</summary>
public sealed class MergeScriptsTests : IDisposable
{
    private readonly TempFolder folder = new();

    public void Dispose()
        => folder.Dispose();

    private void Put(string tree, string name, string content)
    {
        string path = Path.Combine(folder.Path, tree, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private string Read(string tree, string name)
        => File.ReadAllText(Path.Combine(folder.Path, tree, name));

    private async Task<string> Merge(string ctrl = "true")
    {
        ProcessStartInfo info = new("sh") { RedirectStandardOutput = true };
        foreach (string argument in new[] { Path.Combine(ChrootRoot.Repository, "Image/rootfs/usr/libexec/auto-system/merge-scripts"), folder.File("previous"), folder.File("factory"), folder.File("live") })
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment["AUTOSYS_MERGE_KEPT"] = folder.File("kept");
        info.Environment["AUTOSYS_CTRL"] = ctrl;
        using Process process = Process.Start(info)!;
        string output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        Assert.Equal(0, process.ExitCode);
        return output;
    }

    [Fact]
    public async Task UnchangedScriptsAreReplacedAndChangedOnesMerged()
    {
        string lines = "one\ntwo\nthree\nfour\nfive\n";
        foreach (string name in new[] { "same.ctrl", "merged.ctrl", "clash.ctrl", "removed.ctrl", "kept.ctrl", "deleted.ctrl" })
        {
            Put("previous", name, lines);
            Put("live", name, lines);
            Put("factory", name, lines);
        }

        File.Delete(folder.File("factory/removed.ctrl"));
        File.Delete(folder.File("factory/kept.ctrl"));
        Put("live", "kept.ctrl", "mine\n");
        File.Delete(folder.File("live/deleted.ctrl"));
        Put("factory", "same.ctrl", "new\n");
        Put("factory", "Pages/added.ctrl", "added\n");
        Put("live", "merged.ctrl", lines.Replace("one", "ONE"));
        Put("factory", "merged.ctrl", lines.Replace("five", "FIVE"));
        Put("live", "clash.ctrl", lines.Replace("three", "mine"));
        Put("factory", "clash.ctrl", lines.Replace("three", "theirs"));

        Assert.Equal("clash.ctrl\n", await Merge());

        Assert.Equal("new\n", Read("live", "same.ctrl"));
        Assert.Equal("added\n", Read("live", "Pages/added.ctrl"));
        Assert.Equal(lines.Replace("one", "ONE").Replace("five", "FIVE"), Read("live", "merged.ctrl"));
        Assert.Equal(lines.Replace("three", "mine"), Read("live", "clash.ctrl"));
        Assert.Equal(lines.Replace("three", "theirs"), Read("kept", "clash.ctrl"));
        Assert.False(File.Exists(folder.File("live/removed.ctrl")));
        Assert.Equal("mine\n", Read("live", "kept.ctrl"));
        Assert.False(File.Exists(folder.File("live/deleted.ctrl")));
    }

    [Fact]
    public async Task AMergeThatDoesNotPassTheCheckKeepsTheMachinesScript()
    {
        string lines = "one\ntwo\nthree\nfour\nfive\n";
        Put("previous", "a.ctrl", lines);
        Put("live", "a.ctrl", lines.Replace("one", "ONE"));
        Put("factory", "a.ctrl", lines.Replace("five", "FIVE"));

        Assert.Equal("a.ctrl\n", await Merge("false"));

        Assert.Equal(lines.Replace("one", "ONE"), Read("live", "a.ctrl"));
    }
}
