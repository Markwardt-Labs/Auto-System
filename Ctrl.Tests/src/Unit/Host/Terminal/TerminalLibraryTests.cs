namespace Markwardt.ControlScript.Tests;

public sealed class TerminalLibraryTests
{
    public TerminalLibraryTests()
    {
        registry = host.Registry(new TerminalLibrary(host.Accessor, runner.Object, new Dictionary<string, string> { ["PATH"] = "/usr/bin", ["HOME"] = "/home/user", ["SECRET_KEY"] = "s", ["LEFTOVER"] = "1" }, factory.Object, new TerminalSnapshotConverter()));
        context = host.Context();
        factory.Setup(item => item.Open(It.IsAny<TerminalLaunch>())).Callback<TerminalLaunch>(launch => captured = launch).Returns(session.Object);
        runner.Setup(item => item.FindExecutable("sh", "/usr/bin:/bin")).Returns("/bin/sh");
    }

    private readonly UnitHost host = new();
    private readonly Mock<IProcessRunner> runner = new();
    private readonly Mock<ITerminalSession.IFactory> factory = new();
    private readonly Mock<ITerminalSession> session = new();
    private readonly IBuiltinRegistry registry;
    private readonly IInstanceContext context;
    private TerminalLaunch? captured;

    private Task<ScriptValue> Open(params ScriptValue[] arguments)
        => host.Call(registry, context, "Terminal", "Open", arguments);

    private async Task<ScriptValue> Call(ScriptValue receiver, string name, params ScriptValue[] arguments)
    {
        BuiltinFunction method = registry.FindMethod("TerminalSession", name) ?? throw new InvalidOperationException($"TerminalSession.{name} is not registered");
        using IDisposable scope = host.Accessor.Enter(context);
        return await method.Invoke(receiver, CallArguments.Of(arguments));
    }

    private ScriptValue Property(ScriptValue receiver, string name)
    {
        BuiltinProperty property = registry.FindInstanceProperty("TerminalSession", name) ?? throw new InvalidOperationException($"TerminalSession.{name} is not registered");
        return property.Getter!(receiver);
    }

    private ScriptValue Key(string name)
        => V.Member(BuiltinEnumerations.Key, name);

    private ScriptValue Modifier(string name)
        => V.Member(BuiltinEnumerations.Find("ModifierKey")!, name);

    private async Task<ScriptValue> Opened()
        => await Open(V.Strings("sh"));

    [Fact]
    public async Task OpeningNeedsTheShellPermission()
    {
        IInstanceContext limited = host.Context(new PermissionGrant { Permissions = UnitHost.Set("ReadFiles") });
        ScriptException error = await V.ThrowsTask("PermissionError", async () => await host.Call(registry, limited, "Terminal", "Open", V.Strings("sh")));
        Assert.Contains("Shell", error.Message, StringComparison.Ordinal);
        factory.Verify(item => item.Open(It.IsAny<TerminalLaunch>()), Times.Never);
    }

    [Fact]
    public void OpenIsRegisteredWithTheShellPermissionAndTheRecordsExist()
    {
        Assert.Equal("Shell", registry.FindFunction("Terminal", "Open")!.Permission);
        Assert.Equal("Terminal.Open(command, columns = 80, rows = 24, workingDirectory = null, environment = null)", registry.FindFunction("Terminal", "Open")!.Signature);
        Assert.NotNull(registry.FindRecord("TerminalSnapshot"));
        Assert.NotNull(registry.FindRecord("TerminalLine"));
        Assert.NotNull(registry.FindRecord("TerminalRun"));
        Assert.Contains("Terminal", registry.Namespaces);
    }

    [Fact]
    public async Task OpeningLaunchesTheResolvedProgramWithDefaults()
    {
        ScriptValue handle = await Open(V.Strings("sh", "-c", "echo"));
        Assert.Equal("TerminalSession", handle.TypeName);
        Assert.Equal("/bin/sh", captured!.Program);
        Assert.Equal(["-c", "echo"], captured.Arguments);
        Assert.Equal("/work", captured.WorkingDirectory);
        Assert.Equal((80, 24), (captured.Columns, captured.Rows));
    }

    [Fact]
    public async Task SizeWorkingDirectoryAndEnvironmentAreApplied()
    {
        await host.Call(registry, context, "Terminal", "Open", host.Named([V.Strings("sh")], ("columns", V.I(120)), ("rows", V.I(40)), ("workingDirectory", V.S("sub")), ("environment", V.M(("EXTRA", V.S("1")), ("HOME", V.S("/elsewhere")), ("LANG", V.Null)))));
        Assert.Equal((120, 40), (captured!.Columns, captured.Rows));
        Assert.Equal("/work/sub", captured.WorkingDirectory);
        Assert.Equal("1", captured.Environment["EXTRA"]);
        Assert.Equal("/elsewhere", captured.Environment["HOME"]);
        Assert.Null(captured.Environment["LANG"]);
    }

    [Fact]
    public async Task TheChildGetsTheInstanceEnvironmentAndTheTerminalVariables()
    {
        context.Environment.Set("MINE", "yes");
        await Opened();
        IReadOnlyDictionary<string, string?> environment = captured!.Environment;
        Assert.Equal("xterm-256color", environment["TERM"]);
        Assert.Equal("truecolor", environment["COLORTERM"]);
        Assert.Equal("yes", environment["MINE"]);
        Assert.Equal("/usr/bin:/bin", environment["PATH"]);
        Assert.Null(environment["LEFTOVER"]);
        Assert.Null(environment["SECRET_KEY"]);
    }

    [Fact]
    public async Task ThePathOfTheCommandIsResolvedAgainstTheWorkingDirectory()
    {
        await Open(V.Strings("./tool", "arg"));
        Assert.Equal("/work/tool", captured!.Program);
        await Open(V.Strings("/usr/bin/env"));
        Assert.Equal("/usr/bin/env", captured.Program);
    }

    [Fact]
    public async Task BadArgumentsAreRejected()
    {
        await V.ThrowsTask("ValueError", async () => await Open(V.L()));
        await V.ThrowsTask("TypeError", async () => await Open(V.S("sh")));
        await V.ThrowsTask("TypeError", async () => await Open(V.L(V.S("sh"), V.I(1))));
        await V.ThrowsTask("ValueError", async () => await host.Call(registry, context, "Terminal", "Open", host.Named([V.Strings("sh")], ("columns", V.I(0)))));
        await V.ThrowsTask("ValueError", async () => await host.Call(registry, context, "Terminal", "Open", host.Named([V.Strings("sh")], ("rows", V.I(5000)))));
        await V.ThrowsTask("ProcessError", async () => await Open(V.Strings("missing-program")));
    }

    [Fact]
    public async Task AFailureToStartIsAProcessError()
    {
        factory.Setup(item => item.Open(It.IsAny<TerminalLaunch>())).Throws(new IOException("no pty"));
        ScriptException error = await V.ThrowsTask("ProcessError", async () => await Opened());
        Assert.Contains("no pty", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheSessionEndsWhenTheInstanceStops()
    {
        await Opened();
        await context.Stop();
        session.Verify(item => item.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task CloseEndsTheSessionOnceAndReleasesIt()
    {
        ScriptValue handle = await Opened();
        await Call(handle, "Close");
        await context.Stop();
        session.Verify(item => item.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task PropertiesReadTheSession()
    {
        session.SetupGet(item => item.IsRunning).Returns(true);
        session.SetupGet(item => item.ExitCode).Returns((int?)null);
        session.SetupGet(item => item.Title).Returns("vim");
        session.SetupGet(item => item.Columns).Returns(90);
        session.SetupGet(item => item.Rows).Returns(30);
        ScriptValue handle = await Opened();
        V.Eq(V.B(true), Property(handle, "IsRunning"));
        V.Eq(V.Null, Property(handle, "ExitCode"));
        V.Eq(V.S("vim"), Property(handle, "Title"));
        V.Eq(V.I(90), Property(handle, "Columns"));
        V.Eq(V.I(30), Property(handle, "Rows"));
        session.SetupGet(item => item.ExitCode).Returns(2);
        V.Eq(V.I(2), Property(handle, "ExitCode"));
    }

    [Fact]
    public async Task WriteSendsUtf8()
    {
        ReadOnlyMemory<byte> sent = default;
        session.Setup(item => item.Write(It.IsAny<ReadOnlyMemory<byte>>())).Callback<ReadOnlyMemory<byte>>(data => sent = data);
        await Call(await Opened(), "Write", V.S("ls é\r"));
        Assert.Equal("ls é\r", Encoding.UTF8.GetString(sent.Span));
    }

    [Fact]
    public async Task SendKeyPassesTheKeyModifiersAndText()
    {
        ScriptValue handle = await Opened();
        await Call(handle, "SendKey", Key("Up"));
        await Call(handle, "SendKey", Key("C"), V.L(Modifier("Control"), Modifier("Shift")));
        await Call(handle, "SendKey", Key("X"), V.L(Modifier("Alternate"), Modifier("Super")), V.S("x"));
        await Call(handle, "SendKey", V.Null, V.L(), V.S("é"));
        session.Verify(item => item.SendKey("Up", TerminalModifiers.None, null), Times.Once);
        session.Verify(item => item.SendKey("C", TerminalModifiers.Control | TerminalModifiers.Shift, null), Times.Once);
        session.Verify(item => item.SendKey("X", TerminalModifiers.Alternate | TerminalModifiers.Super, "x"), Times.Once);
        session.Verify(item => item.SendKey(null, TerminalModifiers.None, "é"), Times.Once);
    }

    [Fact]
    public async Task SendKeyChecksItsArguments()
    {
        ScriptValue handle = await Opened();
        await V.ThrowsTask("TypeError", async () => await Call(handle, "SendKey", V.S("Up")));
        await V.ThrowsTask("TypeError", async () => await Call(handle, "SendKey", Key("Up"), V.L(V.S("Control"))));
        await V.ThrowsTask("TypeError", async () => await Call(handle, "SendKey", Key("Up"), V.S("Control")));
    }

    [Fact]
    public async Task PasteResizeAndScrollBackPassThrough()
    {
        ScriptValue handle = await Opened();
        await Call(handle, "Paste", V.S("text"));
        await Call(handle, "Resize", V.I(100), V.I(30));
        await Call(handle, "ScrollBack", V.I(-4));
        session.Verify(item => item.Paste("text"), Times.Once);
        session.Verify(item => item.Resize(100, 30), Times.Once);
        session.Verify(item => item.ScrollBack(-4), Times.Once);
        await V.ThrowsTask("ValueError", async () => await Call(handle, "Resize", V.I(0), V.I(30)));
        await V.ThrowsTask("ValueError", async () => await Call(handle, "Resize", V.I(10), V.I(1001)));
    }

    [Fact]
    public async Task SnapshotConvertsToRecords()
    {
        TerminalRunData run = new() { Column = 2, Width = 3, Text = "abc", Foreground = new TerminalRgb(1, 2, 3), Background = new TerminalRgb(4, 5, 6), Bold = true, Strike = true };
        session.Setup(item => item.Snapshot()).Returns(new TerminalSnapshotData
        {
            Columns = 80,
            Rows = 24,
            CursorColumn = 5,
            CursorRow = 1,
            CursorVisible = true,
            Title = "t",
            ScrollOffset = 2,
            ScrollbackLines = 9,
            Lines = [new TerminalLineData { Runs = [run] }, new TerminalLineData { Runs = [] }],
            Version = 12,
            DefaultBackground = new TerminalRgb(0x1e, 0x1e, 0x1e),
            DefaultForeground = new TerminalRgb(0xd4, 0xd4, 0xd4),
        });
        RecordValue snapshot = Assert.IsType<RecordValue>(await Call(await Opened(), "Snapshot"));
        Assert.Equal("TerminalSnapshot", snapshot.Type.Name);
        V.Eq(V.I(80), snapshot.Get("Columns"));
        V.Eq(V.I(24), snapshot.Get("Rows"));
        V.Eq(V.I(5), snapshot.Get("CursorColumn"));
        V.Eq(V.I(1), snapshot.Get("CursorRow"));
        V.Eq(V.B(true), snapshot.Get("CursorVisible"));
        V.Eq(V.S("t"), snapshot.Get("Title"));
        V.Eq(V.I(2), snapshot.Get("ScrollOffset"));
        V.Eq(V.I(9), snapshot.Get("ScrollbackLines"));
        V.Eq(V.I(12), snapshot.Get("Version"));
        V.Eq(new ColorValue(0x1e, 0x1e, 0x1e), snapshot.Get("Background"));
        V.Eq(new ColorValue(0xd4, 0xd4, 0xd4), snapshot.Get("Foreground"));
        ListValue lines = Assert.IsType<ListValue>(snapshot.Get("Lines"));
        Assert.Equal(2, lines.Count);
        RecordValue first = Assert.IsType<RecordValue>(lines[0]);
        Assert.Equal("TerminalLine", first.Type.Name);
        ListValue runs = Assert.IsType<ListValue>(first.Get("Runs"));
        RecordValue converted = Assert.IsType<RecordValue>(Assert.Single(runs.Items));
        Assert.Equal("TerminalRun", converted.Type.Name);
        V.Eq(V.I(2), converted.Get("Column"));
        V.Eq(V.I(3), converted.Get("Width"));
        V.Eq(V.S("abc"), converted.Get("Text"));
        V.Eq(new ColorValue(1, 2, 3), converted.Get("Foreground"));
        V.Eq(new ColorValue(4, 5, 6), converted.Get("Background"));
        V.Eq(V.B(true), converted.Get("Bold"));
        V.Eq(V.B(false), converted.Get("Italic"));
        V.Eq(V.B(false), converted.Get("Underline"));
        V.Eq(V.B(true), converted.Get("Strike"));
        V.Eq(V.B(false), converted.Get("Faint"));
        Assert.Empty(Assert.IsType<ListValue>(Assert.IsType<RecordValue>(lines[1]).Get("Runs")).Items);
    }

    [Fact]
    public async Task WaitPassesTheTimeoutAndReturnsTheAnswer()
    {
        session.Setup(item => item.Wait(TimeSpan.FromSeconds(2), It.IsAny<CancellationToken>())).Returns(new ValueTask<bool>(true));
        session.Setup(item => item.Wait(null, It.IsAny<CancellationToken>())).Returns(new ValueTask<bool>(false));
        ScriptValue handle = await Opened();
        V.Eq(V.B(true), await Call(handle, "Wait", V.Sec(2)));
        V.Eq(V.B(false), await Call(handle, "Wait", V.Null));
        await V.ThrowsTask("TypeError", async () => await Call(handle, "Wait", V.I(2)));
    }

    [Fact]
    public async Task MethodsNeedASessionReceiver()
    {
        await V.ThrowsTask("TypeError", async () => await Call(V.S("not a session"), "Snapshot"));
    }
}
