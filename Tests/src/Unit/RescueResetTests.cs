namespace Markwardt.AutoSystem.Tests;

public sealed class RescueResetTests : IDisposable
{
    public RescueResetTests()
    {
        paths = new RescuePaths { Data = folder.File("data"), Scripts = folder.File("System"), Factory = folder.File("factory") };
        runner.Setup(r => r.Run(It.IsAny<string>(), It.IsAny<IEnumerable<string>>(), It.IsAny<ProcessOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessResult(0, "", ""));
    }

    private readonly TempFolder folder = new();
    private readonly RescuePaths paths;
    private readonly Mock<IProcessRunner> runner = new();

    public void Dispose()
        => folder.Dispose();

    [Fact]
    public async Task RestoresShippedScriptsAndLeavesTheUsersAlone()
    {
        Write(paths.Factory, "Shell.ctrl", "shipped shell");
        Write(paths.Factory, "Screen/Bar.ctrl", "shipped bar");
        Write(paths.Factory, "Same.ctrl", "same");
        Write(paths.Factory, "Commands/auto-a.ctrl", "command");
        File.SetUnixFileMode(Path.Combine(paths.Factory, "Commands/auto-a.ctrl"), UnixFileMode.UserRead | UnixFileMode.UserExecute);
        Write(paths.Scripts, "Shell.ctrl", "broken");
        Write(paths.Scripts, "Same.ctrl", "same");
        Write(paths.Scripts, "Mine.ctrl", "mine");
        ScriptReset reset = Reset();

        Assert.Equal(
            [("Commands/auto-a.ctrl", ScriptChange.Removed), ("Mine.ctrl", ScriptChange.Added), ("Screen/Bar.ctrl", ScriptChange.Removed), ("Shell.ctrl", ScriptChange.Changed)],
            reset.Differences().Select(difference => (difference.Script, difference.Change)));

        IReadOnlyList<string> restored = await reset.Reset();

        Assert.Equal(["Commands/auto-a.ctrl", "Screen/Bar.ctrl", "Shell.ctrl"], restored);
        Assert.Equal("shipped shell", Read("Shell.ctrl"));
        Assert.Equal("mine", Read("Mine.ctrl"));
        Assert.True(File.GetUnixFileMode(Path.Combine(paths.Scripts, "Commands/auto-a.ctrl")).HasFlag(UnixFileMode.UserExecute | UnixFileMode.UserWrite));
        Assert.Equal(["Mine.ctrl"], reset.Differences().Select(difference => difference.Script));
        runner.Verify(r => r.Run("sudo", It.Is<IEnumerable<string>>(a => a.Contains("chown") && a.Contains("agent:")), null, It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task ReplacesLinksAndThingsInTheWay()
    {
        Write(paths.Factory, "Shell.ctrl", "shipped");
        Write(paths.Factory, "Screen/Bar.ctrl", "bar");
        Write(paths.Factory, "Folder.ctrl", "file");
        Write(folder.Path, "elsewhere/Bar.ctrl", "other");
        Write(folder.Path, "target.ctrl", "shipped");
        Directory.CreateDirectory(paths.Scripts);
        Directory.CreateSymbolicLink(Path.Combine(paths.Scripts, "Screen"), folder.File("elsewhere"));
        File.CreateSymbolicLink(Path.Combine(paths.Scripts, "Shell.ctrl"), folder.File("target.ctrl"));
        Directory.CreateDirectory(Path.Combine(paths.Scripts, "Folder.ctrl"));

        await Reset().Reset();

        Assert.Null(new FileInfo(Path.Combine(paths.Scripts, "Shell.ctrl")).LinkTarget);
        Assert.Null(new DirectoryInfo(Path.Combine(paths.Scripts, "Screen")).LinkTarget);
        Assert.Equal("bar", Read("Screen/Bar.ctrl"));
        Assert.Equal("file", Read("Folder.ctrl"));
        Assert.Equal("other", File.ReadAllText(folder.File("elsewhere/Bar.ctrl")));
    }

    [Fact]
    public async Task RefusesWithoutACopyOfTheShippedScripts()
        => await Assert.ThrowsAsync<InvalidOperationException>(() => Reset().Reset());

    [Fact]
    public async Task NotesKeepTheNewestLines()
    {
        RepairNotes notes = new(paths, new ManualClock());
        Assert.Equal("", await notes.Read());

        await notes.Add("first");
        File.AppendAllText(paths.Notes, "written by the agent");
        await notes.Add("last");

        Assert.Equal("- 2026-06-01: first\nwritten by the agent\n- 2026-06-01: last", await notes.Read());

        for (int i = 0; i < 300; i++)
        {
            await notes.Add($"line {i}");
        }

        string text = await notes.Read();
        Assert.True(text.Length <= 4000);
        Assert.StartsWith("- 2026-06-01: line", text);
        Assert.EndsWith("line 299", text);
    }

    [Fact]
    public void PathsComeFromTheEnvironment()
    {
        RescuePaths defaults = RescuePaths.From(_ => null);
        RescuePaths set = RescuePaths.From(name => "/x/" + name);

        Assert.Equal("/usr/share/auto-system/System", defaults.Scripts);
        Assert.Equal("/var/lib/auto-system/script-history", defaults.History);
        Assert.Equal("/x/AUTOSYS_FACTORY", set.Factory);
        Assert.Equal("/x/AUTOSYS_DATA/rescue/notes.md", set.Notes);
    }

    private ScriptReset Reset()
        => new(paths, new ScriptTree(), runner.Object, "agent");

    private string Read(string script)
        => File.ReadAllText(Path.Combine(paths.Scripts, script));

    private void Write(string root, string script, string content)
    {
        string file = Path.Combine(root, script);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
    }
}
