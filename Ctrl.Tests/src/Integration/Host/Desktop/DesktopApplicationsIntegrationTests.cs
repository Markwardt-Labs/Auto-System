namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Integration")]
public sealed class DesktopApplicationsIntegrationTests : IDisposable
{
    private readonly TemporaryFolder folder = new();
    private readonly Dictionary<string, string> environment;

    public DesktopApplicationsIntegrationTests()
    {
        environment = new Dictionary<string, string>
        {
            ["PATH"] = Environment.GetEnvironmentVariable("PATH") ?? "/usr/bin:/bin",
            ["HOME"] = folder.Path,
            ["XDG_CURRENT_DESKTOP"] = "GNOME",
            ["LANG"] = "C",
        };
    }

    public void Dispose()
        => folder.Dispose();

    private DesktopApplications Create(params string[] directories)
        => new(new DesktopEntryFiles(directories), new DesktopEntryParser(), new ExecLine(), new ProcessRunner(new SignalSender()), new FakeDbusTransport(), new SystemClock(), environment);

    private string Entry(string directory, string relative, string body)
        => folder.Write(Path.Combine(directory, "applications", relative), "[Desktop Entry]\nType=Application\n" + body);

    [Fact]
    public void EntriesAreReadFromTheApplicationsFolder()
    {
        Entry("data", "editor.desktop", "Name=Editor\nExec=editor");
        Assert.Equal("editor.desktop", Assert.Single(Create(folder.Combine("data")).List()).Id);
    }

    [Fact]
    public void SubfoldersBecomeDashesInTheId()
    {
        Entry("data", "org/example/app.desktop", "Name=App\nExec=app");
        Assert.Equal("org-example-app.desktop", Assert.Single(Create(folder.Combine("data")).List()).Id);
    }

    [Fact]
    public void TheFirstDataDirectoryWinsForTheSameId()
    {
        Entry("first", "x.desktop", "Name=First\nExec=x");
        Entry("second", "x.desktop", "Name=Second\nExec=x");
        Assert.Equal("First", Assert.Single(Create(folder.Combine("first"), folder.Combine("second")).List()).Name);
    }

    [Fact]
    public void EntriesFromSeveralDirectoriesAreMerged()
    {
        Entry("first", "a.desktop", "Name=A\nExec=a");
        Entry("second", "b.desktop", "Name=B\nExec=b");
        Assert.Equal(["A", "B"], Create(folder.Combine("first"), folder.Combine("second")).List().Select(entry => entry.Name));
    }

    [Fact]
    public void OtherFilesAndMissingFoldersAreIgnored()
    {
        folder.Write(Path.Combine("data", "applications", "readme.txt"), "x");
        Entry("data", "ok.desktop", "Name=Ok\nExec=ok");
        Assert.Single(Create(folder.Combine("nothing"), folder.Combine("data")).List());
    }

    [Fact]
    public void HugeFilesAreSkipped()
    {
        folder.Write(Path.Combine("data", "applications", "huge.desktop"), "[Desktop Entry]\nType=Application\nName=Huge\nExec=h\n#" + new string('x', 300 * 1024));
        Assert.Empty(Create(folder.Combine("data")).List());
    }

    [Fact]
    public async Task LaunchStartsTheProgramWithoutAShellInterpretingTheCommand()
    {
        string marker = Path.Combine(folder.Path, "a;b $(echo hacked) `x`");
        Entry("data", "touch.desktop", $"Name=Touch\nExec=touch \"{marker.Replace("\\", "\\\\\\\\", StringComparison.Ordinal).Replace("\"", "\\\\\"", StringComparison.Ordinal).Replace("$", "\\\\$", StringComparison.Ordinal).Replace("`", "\\\\`", StringComparison.Ordinal)}\"");
        DesktopApplications applications = Create(folder.Combine("data"));
        await applications.Launch(applications.Find("touch")!);
        for (int attempt = 0; attempt < 100 && !File.Exists(marker); attempt++)
        {
            await Task.Delay(50);
        }

        Assert.True(File.Exists(marker), marker);
        Assert.DoesNotContain(Directory.GetFiles(folder.Path), file => file.Contains("hacked", StringComparison.Ordinal) && !file.Contains("echo", StringComparison.Ordinal));
    }

    [Fact]
    public async Task LaunchDetachesTheApplicationFromTheCaller()
    {
        string marker = folder.Combine("after-sleep");
        Entry("data", "slow.desktop", $"Name=Slow\nExec=sh -c \"sleep 1; touch {marker}\"");
        DesktopApplications applications = Create(folder.Combine("data"));
        System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
        await applications.Launch(applications.Find("slow")!);
        Assert.True(watch.Elapsed < TimeSpan.FromMilliseconds(900), $"launch waited {watch.Elapsed}");
        for (int attempt = 0; attempt < 100 && !File.Exists(marker); attempt++)
        {
            await Task.Delay(100);
        }

        Assert.True(File.Exists(marker));
    }

    [Fact]
    public async Task LaunchRunsInThePathFolderAndPassesTheDesktopFileToTheApplication()
    {
        string work = Directory.CreateDirectory(folder.Combine("work")).FullName;
        string output = folder.Combine("env.txt");
        Entry("data", "env.desktop", $"Name=Env\nPath={work}\nExec=sh -c \"pwd > {output}; echo $GIO_LAUNCHED_DESKTOP_FILE >> {output}\"");
        DesktopApplications applications = Create(folder.Combine("data"));
        await applications.Launch(applications.Find("env")!);
        for (int attempt = 0; attempt < 100 && !(File.Exists(output) && File.ReadAllLines(output).Length >= 2); attempt++)
        {
            await Task.Delay(50);
        }

        string[] lines = File.ReadAllLines(output);
        Assert.Equal(work, lines[0]);
        Assert.EndsWith("applications/env.desktop", lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task LaunchOfAMissingProgramIsNotFound()
    {
        Entry("data", "gone.desktop", "Name=Gone\nExec=definitely-not-installed-xyz");
        DesktopApplications applications = Create(folder.Combine("data"));
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await applications.Launch(applications.Find("gone")!));
        Assert.Equal("NotFoundError", error.Error.Kind.Name);
    }
}
