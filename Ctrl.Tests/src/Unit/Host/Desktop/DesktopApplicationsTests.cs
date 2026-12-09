namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class DesktopApplicationsTests
{
    private readonly Mock<IDesktopEntrySource> source = new();
    private readonly Mock<IProcessRunner> runner = new();
    private readonly FakeDbusTransport transport = new();
    private readonly Mock<IClock> clock = new();
    private readonly Dictionary<string, string> environment = new() { ["PATH"] = "/usr/bin", ["HOME"] = "/home/u", ["XDG_CURRENT_DESKTOP"] = "GNOME", ["LANG"] = "en_US.UTF-8" };
    private readonly List<RawDesktopEntry> files = [];
    private ProcessSpec? launched;
    private TimeSpan now = TimeSpan.FromSeconds(1);

    public DesktopApplicationsTests()
    {
        clock.SetupGet(item => item.Monotonic).Returns(() => now);
        source.Setup(item => item.Read()).Returns(() => files);
        runner.Setup(item => item.FindExecutable(It.IsAny<string>(), It.IsAny<string?>())).Returns<string, string?>((name, _) => name.StartsWith('/') ? name : name is "missing-app" ? null : "/usr/bin/" + name);
        runner.Setup(item => item.Run(It.IsAny<ProcessSpec>(), It.IsAny<IChildProcessScope>(), It.IsAny<CancellationToken>())).Returns<ProcessSpec, IChildProcessScope, CancellationToken>((spec, _, _) =>
        {
            launched = spec;
            return ValueTask.FromResult(new ProcessOutcome { ExitCode = 0 });
        });
    }

    private DesktopApplications Create()
        => new(source.Object, new DesktopEntryParser(), new ExecLine(), runner.Object, transport, clock.Object, environment);

    private void Add(string id, string body)
        => files.Add(new RawDesktopEntry(id, "/usr/share/applications/" + id, "[Desktop Entry]\nType=Application\n" + body));

    [Fact]
    public void ListReturnsVisibleEntriesSortedByName()
    {
        Add("b.desktop", "Name=Banana\nExec=banana");
        Add("a.desktop", "Name=apple\nExec=apple");
        Add("c.desktop", "Name=Cherry\nExec=cherry");
        Assert.Equal(["apple", "Banana", "Cherry"], Create().List().Select(entry => entry.Name));
    }

    [Fact]
    public void EntriesWithTheSameNameAreOrderedById()
    {
        Add("z.desktop", "Name=Same\nExec=z");
        Add("y.desktop", "Name=Same\nExec=y");
        Assert.Equal(["y.desktop", "z.desktop"], Create().List().Select(entry => entry.Id));
    }

    [Theory]
    [InlineData("NoDisplay=true")]
    [InlineData("Hidden=true")]
    [InlineData("OnlyShowIn=KDE;")]
    [InlineData("NotShowIn=GNOME;")]
    [InlineData("TryExec=missing-app")]
    public void HiddenEntriesAreNotListed(string condition)
    {
        Add("x.desktop", $"Name=X\nExec=x\n{condition}");
        Assert.Empty(Create().List());
    }

    [Theory]
    [InlineData("OnlyShowIn=GNOME;")]
    [InlineData("OnlyShowIn=KDE;GNOME;")]
    [InlineData("NotShowIn=KDE;")]
    [InlineData("TryExec=gedit")]
    public void MatchingEntriesAreListed(string condition)
    {
        Add("x.desktop", $"Name=X\nExec=x\n{condition}");
        Assert.Single(Create().List());
    }

    [Fact]
    public void EnvironmentNamesAreMatchedIgnoringCase()
    {
        environment["XDG_CURRENT_DESKTOP"] = "ubuntu:GNOME";
        Add("x.desktop", "Name=X\nExec=x\nOnlyShowIn=gnome;");
        Assert.Single(Create().List());
    }

    [Fact]
    public void NamesAreLocalizedFromTheEnvironment()
    {
        environment["LANG"] = "de_DE.UTF-8";
        Add("x.desktop", "Name=Editor\nName[de]=Bearbeiter\nExec=x");
        Assert.Equal("Bearbeiter", Create().List()[0].Name);
    }

    [Fact]
    public void TheListIsCachedBrieflyAndThenReloaded()
    {
        Add("a.desktop", "Name=A\nExec=a");
        DesktopApplications applications = Create();
        Assert.Single(applications.List());
        Add("b.desktop", "Name=B\nExec=b");
        Assert.Single(applications.List());
        now += TimeSpan.FromSeconds(10);
        Assert.Equal(2, applications.List().Count);
    }

    [Theory]
    [InlineData("a.desktop")]
    [InlineData("a")]
    public void FindAcceptsTheIdWithOrWithoutTheSuffix(string identifier)
    {
        Add("a.desktop", "Name=A\nExec=a");
        Assert.Equal("a.desktop", Create().Find(identifier)!.Id);
    }

    [Fact]
    public void FindReturnsNullForUnknownOrUnlistedEntries()
    {
        Add("a.desktop", "Name=A\nExec=a\nNoDisplay=true");
        DesktopApplications applications = Create();
        Assert.Null(applications.Find("a.desktop"));
        Assert.Null(applications.Find("nothing"));
    }

    [Fact]
    public void AWindowIsMatchedByItsStartupClass()
    {
        Add("gnome-terminal.desktop", "Name=Terminal\nExec=gnome-terminal\nStartupWMClass=Gnome-terminal");
        Add("other.desktop", "Name=Other\nExec=other");
        Assert.Equal("gnome-terminal.desktop", Create().ForWindow("gnome-terminal-server.Gnome-terminal", null)?.Id ?? Create().ForWindow("Gnome-terminal", null)!.Id);
    }

    [Fact]
    public void AWindowIsMatchedByStartupClassIgnoringCase()
    {
        Add("t.desktop", "Name=T\nExec=t\nStartupWMClass=Gnome-terminal");
        Assert.Equal("t.desktop", Create().ForWindow("gnome-terminal", null)!.Id);
    }

    [Fact]
    public void AWindowIsMatchedByTheDesktopIdWithoutTheSuffix()
    {
        Add("org.gnome.TextEditor.desktop", "Name=Text Editor\nExec=gnome-text-editor");
        Assert.Equal("org.gnome.TextEditor.desktop", Create().ForWindow("org.gnome.TextEditor", null)!.Id);
    }

    [Fact]
    public void AWindowIsMatchedByTheLastPartOfAReverseDomainId()
    {
        Add("org.gnome.Nautilus.desktop", "Name=Files\nExec=nautilus");
        Assert.Equal("org.gnome.Nautilus.desktop", Create().ForWindow("Nautilus", null)!.Id);
    }

    [Fact]
    public void AWindowIsMatchedByTheProgramName()
    {
        Add("c.desktop", "Name=Code\nExec=/usr/share/code/code --no-sandbox %F");
        Assert.Equal("c.desktop", Create().ForWindow("Something", "/usr/share/code/code --type=renderer")!.Id);
    }

    [Fact]
    public void AWindowIsMatchedByTheClassAsAProgramName()
    {
        Add("f.desktop", "Name=Web\nExec=firefox %u");
        Assert.Equal("f.desktop", Create().ForWindow("Firefox", null)!.Id);
    }

    [Fact]
    public void AWindowIsMatchedByTheApplicationName()
    {
        Add("n.desktop", "Name=Notes\nExec=notes-app");
        Assert.Equal("n.desktop", Create().ForWindow("notes", null)!.Id);
    }

    [Fact]
    public void AWindowWithoutAnApplicationIsNull()
    {
        Add("n.desktop", "Name=Notes\nExec=notes-app");
        Assert.Null(Create().ForWindow("Unrelated", "/bin/other"));
        Assert.Null(Create().ForWindow(string.Empty, null));
    }

    [Fact]
    public async Task LaunchRunsTheEntryCommandWithoutAShellParsingTheCommandLine()
    {
        Add("a.desktop", "Name=A\nExec=app --opt \"two words\" %U");
        await Create().Launch(Create().Find("a")!);
        ProcessSpec spec = launched!;
        Assert.Equal(["/bin/sh", "-c", "\"$@\" </dev/null >/dev/null 2>&1 &", "ctrl-launch", "/usr/bin/app", "--opt", "two words"], spec.Command);
    }

    [Fact]
    public async Task LaunchUsesTheHomeFolderAndMarksTheDesktopFile()
    {
        Directory.CreateDirectory("/tmp");
        environment["HOME"] = "/tmp";
        Add("a.desktop", "Name=A\nExec=app");
        await Create().Launch(Create().Find("a")!);
        Assert.Equal("/tmp", launched!.WorkingDirectory);
        Assert.Equal("/usr/share/applications/a.desktop", launched.Environment["GIO_LAUNCHED_DESKTOP_FILE"]);
        Assert.Equal("/usr/bin", launched.Environment["PATH"]);
    }

    [Fact]
    public async Task LaunchUsesThePathKeyWhenItExists()
    {
        Add("a.desktop", "Name=A\nExec=app\nPath=/tmp");
        await Create().Launch(Create().Find("a")!);
        Assert.Equal("/tmp", launched!.WorkingDirectory);
    }

    [Fact]
    public async Task LaunchIgnoresAMissingPathKey()
    {
        environment["HOME"] = "/tmp";
        Add("a.desktop", "Name=A\nExec=app\nPath=/definitely/not/here");
        await Create().Launch(Create().Find("a")!);
        Assert.Equal("/tmp", launched!.WorkingDirectory);
    }

    [Fact]
    public async Task LaunchDoesNotAddAnythingFromTheCaller()
    {
        Add("a.desktop", "Name=A\nExec=app %f");
        await Create().Launch(Create().Find("a")!);
        Assert.DoesNotContain("%f", launched!.Command);
        Assert.Equal(5, launched.Command.Count);
    }

    [Fact]
    public async Task LaunchOfAMissingProgramIsNotFound()
    {
        Add("a.desktop", "Name=A\nExec=missing-app");
        DesktopApplications applications = Create();
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await applications.Launch(new DesktopEntry { Id = "a.desktop", Name = "A", Exec = "missing-app" }));
        Assert.Equal("NotFoundError", error.Error.Kind.Name);
        Assert.Null(launched);
    }

    [Fact]
    public async Task LaunchOfAnInvalidCommandIsAValueError()
    {
        DesktopApplications applications = Create();
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await applications.Launch(new DesktopEntry { Id = "a.desktop", Name = "A", Exec = "\"unterminated" }));
        Assert.Equal("ValueError", error.Error.Kind.Name);
    }

    [Fact]
    public async Task ALaunchThatExitsWithAnErrorIsAProcessError()
    {
        runner.Setup(item => item.Run(It.IsAny<ProcessSpec>(), It.IsAny<IChildProcessScope>(), It.IsAny<CancellationToken>())).ReturnsAsync(new ProcessOutcome { ExitCode = 2, ErrorOutput = "sh: boom" });
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await Create().Launch(new DesktopEntry { Id = "a.desktop", Name = "A", Exec = "app" }));
        Assert.Equal("ProcessError", error.Error.Kind.Name);
        Assert.Contains("boom", error.Message);
    }

    [Fact]
    public async Task TerminalApplicationsRunInATerminalEmulator()
    {
        await Create().Launch(new DesktopEntry { Id = "t.desktop", Name = "T", Exec = "htop", Terminal = true });
        Assert.Equal(["/usr/bin/x-terminal-emulator", "-e", "/usr/bin/htop"], launched!.Command.Skip(4));
    }

    [Fact]
    public async Task WithoutATerminalEmulatorTerminalApplicationsAreUnsupported()
    {
        runner.Setup(item => item.FindExecutable(It.IsAny<string>(), It.IsAny<string?>())).Returns<string, string?>((name, _) => name is "htop" ? "/usr/bin/htop" : null);
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await Create().Launch(new DesktopEntry { Id = "t.desktop", Name = "T", Exec = "htop", Terminal = true }));
        Assert.Equal("UnsupportedError", error.Error.Kind.Name);
    }

    [Fact]
    public async Task DBusActivatableEntriesWithoutExecAreActivatedOverTheBus()
    {
        await Create().Launch(new DesktopEntry { Id = "org.example.App-Name.desktop", Name = "A", DbusActivatable = true });
        DbusCall call = transport.Last;
        Assert.Equal("org.example.App-Name", call.Destination);
        Assert.Equal("/org/example/App_Name", call.Path);
        Assert.Equal("org.freedesktop.Application", call.Interface);
        Assert.Equal("Activate", call.Member);
        Assert.Equal("a{sv}", call.Arguments[0].Signature);
        Assert.Null(launched);
    }

    [Fact]
    public async Task ActivationErrorsAreProcessErrors()
    {
        transport.Handler = (_, _) => throw new DbusException("org.freedesktop.DBus.Error.ServiceUnknown", "no such service");
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await Create().Launch(new DesktopEntry { Id = "a.desktop", Name = "A", DbusActivatable = true }));
        Assert.Equal("ProcessError", error.Error.Kind.Name);
        Assert.Contains("ServiceUnknown", error.Message);
    }

    [Fact]
    public async Task AnEntryWithExecIsRunEvenWhenItIsDBusActivatable()
    {
        await Create().Launch(new DesktopEntry { Id = "a.desktop", Name = "A", Exec = "app", DbusActivatable = true });
        Assert.NotNull(launched);
        Assert.Empty(transport.Calls);
    }
}
