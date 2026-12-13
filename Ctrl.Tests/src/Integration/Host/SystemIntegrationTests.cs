namespace Markwardt.ControlScript.Tests;

[System.Runtime.Versioning.SupportedOSPlatform("linux")]
[Trait("Category", "Slow")]
public sealed class SystemIntegrationTests : IDisposable
{
    public SystemIntegrationTests()
        => context = fixture.Context();

    private readonly HostFixture fixture = new();
    private readonly IInstanceContext context;

    public void Dispose()
        => fixture.Dispose();

    private Task<ScriptValue> Call(string name, params ScriptValue[] arguments)
        => fixture.Call(context, "System", name, arguments);

    private ScriptValue Constant(string name)
        => fixture.Registry.FindProperty("System", name)!.Getter(null);

    private async Task<bool> BecomesStopped(int processId, bool stopped)
    {
        DateTime end = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < end)
        {
            if (File.ReadAllText($"/proc/{processId}/stat").Contains(") T", StringComparison.Ordinal) == stopped)
            {
                return true;
            }

            await Task.Delay(10);
        }

        return false;
    }

    [Fact]
    public async Task ConstantsDescribeTheMachine()
    {
        Assert.Equal("Linux", ((EnumerationMember)Constant("Platform")).Name);
        Assert.Equal(RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "Arm64" : "X64", ((EnumerationMember)Constant("Architecture")).Name);
        V.Eq(V.S(fixture.Home), Constant("HomeDirectory"));
        Assert.NotEmpty(Constant("UserName").ToText());
        Assert.NotEmpty(Constant("HostName").ToText());
        Assert.True(((IntegerValue)Constant("ProcessorCount")).Value > 0);
        V.Eq(V.S(fixture.Work), await Call("WorkingDirectory"));
    }

    [Fact]
    public async Task InformationMemoryAndProcessorUsageAreSane()
    {
        RecordValue information = (RecordValue)await Call("Information");
        Assert.NotEmpty(information.Get("OperatingSystem").ToText());
        Assert.NotEmpty(information.Get("Kernel").ToText());
        Assert.True(((DurationValue)information.Get("Uptime")).Nanoseconds > 0);
        Assert.NotEmpty(information.Get("TimeZone").ToText());

        RecordValue memory = (RecordValue)await Call("Memory");
        long total = ((IntegerValue)memory.Get("Total")).Value;
        long available = ((IntegerValue)memory.Get("Available")).Value;
        Assert.True(total > 0 && available > 0 && available <= total);
        V.Eq(V.I(total - available), memory.Get("Used"));

        for (int attempt = 0; attempt < 2; attempt++)
        {
            double usage = ((NumberValue)await Call("ProcessorUsage")).Value;
            Assert.InRange(usage, 0, 1);
        }
    }

    [Fact]
    public async Task DisksListRealMountsWithoutPseudoFileSystems()
    {
        ListValue disks = (ListValue)await Call("Disks");
        RecordValue root = disks.Items.Cast<RecordValue>().First(disk => disk.Get("Mount").ToText() == "/");
        long total = ((IntegerValue)root.Get("Total")).Value;
        Assert.True(total > 0);
        Assert.True(((IntegerValue)root.Get("Used")).Value <= total);
        Assert.True(((IntegerValue)root.Get("Available")).Value <= total);
        Assert.NotEmpty(root.Get("FileSystemType").ToText());
        string[] pseudo = ["proc", "sysfs", "devtmpfs", "devpts", "cgroup2", "tmpfs"];
        Assert.DoesNotContain(disks.Items.Cast<RecordValue>(), disk => pseudo.Contains(disk.Get("FileSystemType").ToText()));
        Assert.Equal(disks.Items.Count, disks.Items.Cast<RecordValue>().Select(disk => disk.Get("Mount").ToText()).Distinct().Count());
    }

    [Fact]
    public async Task ProcessesListThisProcessAndNeedReadProcesses()
    {
        ListValue processes = (ListValue)await Call("Processes");
        RecordValue self = processes.Items.Cast<RecordValue>().First(process => ((IntegerValue)process.Get("ProcessId")).Value == Environment.ProcessId);
        Assert.NotEmpty(self.Get("Name").ToText());
        Assert.NotEmpty(self.Get("CommandLine").ToText());
        Assert.NotEmpty(self.Get("User").ToText());
        Assert.True(((IntegerValue)self.Get("MemoryBytes")).Value > 0);
        long started = ((IntegerValue)self.Get("StartedAt")).Value;
        Assert.InRange(started, DateTimeOffset.UtcNow.AddDays(-30).ToUnixTimeMilliseconds(), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 5000);
        long parent = ((IntegerValue)self.Get("ParentProcessId")).Value;
        Assert.Contains(processes.Items.Cast<RecordValue>(), process => ((IntegerValue)process.Get("ProcessId")).Value == parent);

        IInstanceContext limited = fixture.Context(new PermissionGrant { Permissions = new HashSet<string> { "ReadFiles" } }, "limited");
        ScriptException exception = await V.ThrowsTask("PermissionError", async () => await fixture.Call(limited, "System", "Processes"));
        Assert.Contains("ReadProcesses", exception.Message);
    }

    [Fact]
    public async Task SendSignalPausesResumesAndEndsAProcess()
    {
        ScriptValue handle = await fixture.Call(context, "Process", "Start", V.S("exec sleep 30"));
        int processId = ((ProcessValue)handle).Process.ProcessId;
        BuiltinFunction send = fixture.Registry.FindFunction("System", "SendSignal")!;
        EnumerationType signals = BuiltinEnumerations.Find("Signal")!;
        await Call("SendSignal", V.I(processId), signals.Member("Stop"));
        Assert.True(await BecomesStopped(processId, true), "the process did not stop");
        await Call("SendSignal", V.I(processId), signals.Member("Continue"));
        Assert.True(await BecomesStopped(processId, false), "the process did not resume");
        await Call("SendSignal", V.I(processId));
        RecordValue result = (RecordValue)await fixture.Method(context, handle, "Wait");
        Assert.Equal("Terminate", ((EnumerationMember)result.Get("Signal")).Name);
        Assert.Equal("Shell", send.Permission);
        await V.ThrowsTask("ProcessError", async () => await Call("SendSignal", V.I(2_000_000_000)));
        await V.ThrowsTask("ValueError", async () => await Call("SendSignal", V.I(0)));
        IInstanceContext limited = fixture.Context(new PermissionGrant { Permissions = new HashSet<string>() }, "noshell");
        await V.ThrowsTask("PermissionError", async () => await fixture.Call(limited, "System", "SendSignal", V.I(Environment.ProcessId)));
    }

    [Fact]
    public async Task NetworkInterfacesIncludeLoopbackWithCounters()
    {
        ListValue interfaces = (ListValue)await Call("NetworkInterfaces");
        RecordValue loopback = interfaces.Items.Cast<RecordValue>().First(item => item.Get("Name").ToText() == "lo");
        V.Eq(V.B(true), loopback.Get("IsUp"));
        Assert.Contains("127.0.0.1", ((ListValue)loopback.Get("Addresses")).Items.Select(item => item.ToText()));
        Assert.True(((IntegerValue)loopback.Get("ReceivedBytes")).Value >= 0);
        Assert.True(((IntegerValue)loopback.Get("SentBytes")).Value >= 0);
    }

    [Fact]
    public async Task PowerFunctionsGoThroughTheSessionControlOnly()
    {
        Mock<ISessionControl> session = new();
        session.Setup(item => item.Lock(It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);
        session.Setup(item => item.Suspend(It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);
        session.Setup(item => item.PowerOff(It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);
        session.Setup(item => item.Reboot(It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);
        using HostFixture faked = new(session: session.Object);
        IInstanceContext allowed = faked.Context();
        foreach (string name in new[] { "Lock", "Suspend", "PowerOff", "Reboot" })
        {
            V.Eq(V.Null, await faked.Call(allowed, "System", name));
        }

        session.Verify(item => item.Lock(It.IsAny<CancellationToken>()), Times.Once);
        session.Verify(item => item.Suspend(It.IsAny<CancellationToken>()), Times.Once);
        session.Verify(item => item.PowerOff(It.IsAny<CancellationToken>()), Times.Once);
        session.Verify(item => item.Reboot(It.IsAny<CancellationToken>()), Times.Once);

        session.Invocations.Clear();
        IInstanceContext denied = faked.Context(new PermissionGrant { Permissions = new HashSet<string> { "Shell" } }, "denied");
        IInstanceContext headless = faked.Context(new PermissionGrant { Denied = new HashSet<string> { "Power" } }, "headless");
        foreach (IInstanceContext instance in new[] { denied, headless })
        {
            foreach (string name in new[] { "Lock", "Suspend", "PowerOff", "Reboot" })
            {
                ScriptException exception = await V.ThrowsTask("PermissionError", async () => await faked.Call(instance, "System", name));
                Assert.Contains("Power", exception.Message);
            }
        }

        Assert.Empty(session.Invocations);
    }

    [Fact]
    public async Task OpenPassesUrlsAndExistingFilesToTheOpener()
    {
        Mock<IDesktopOpener> opener = new();
        opener.Setup(item => item.Open(It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);
        using HostFixture faked = new(opener: opener.Object);
        IInstanceContext allowed = faked.Context();
        await faked.Call(allowed, "System", "Open", V.S("https://example.com/page"));
        faked.Folder.Write("work/doc.txt", "x");
        await faked.Call(allowed, "System", "Open", V.S("doc.txt"));
        opener.Verify(item => item.Open("https://example.com/page", It.IsAny<CancellationToken>()), Times.Once);
        opener.Verify(item => item.Open(faked.Folder.Combine("work", "doc.txt"), It.IsAny<CancellationToken>()), Times.Once);
        await V.ThrowsTask("NotFoundError", async () => await faked.Call(allowed, "System", "Open", V.S("missing.txt")));
        IInstanceContext denied = faked.Context(new PermissionGrant { Permissions = new HashSet<string>() }, "denied");
        await V.ThrowsTask("PermissionError", async () => await faked.Call(denied, "System", "Open", V.S("https://example.com")));
        opener.Verify(item => item.Open(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task ConsoleReadsAnAttachedTerminalAndIsEmptyOtherwise()
    {
        StringWriter error = new();
        IInstanceContext attached = fixture.Context(name: "tty", console: new OnDemandConsole(asking => asking.Supply("first\nsecond\nrest of\ninput", true), error));
        V.Eq(V.S("first"), await fixture.Call(attached, "Console", "ReadLine"));
        V.Eq(V.S("second"), await fixture.Call(attached, "Console", "ReadLine"));
        V.Eq(V.S("rest of\ninput"), await fixture.Call(attached, "Console", "ReadAll"));
        V.Eq(V.Null, await fixture.Call(attached, "Console", "ReadLine"));
        await fixture.Call(attached, "Console", "WriteError", V.S("something failed"));
        Assert.Equal("something failed" + Environment.NewLine, error.ToString());

        V.Eq(V.Null, await fixture.Call(context, "Console", "ReadLine"));
        V.Eq(V.S(""), await fixture.Call(context, "Console", "ReadAll"));
        await fixture.Call(context, "Console", "WriteError", V.S("dropped"));
    }

    [Fact]
    public async Task LogWritesStructuredEntriesAndPrintGoesToTheSameLog()
    {
        List<LogEntry> live = [];
        using IDisposable subscription = fixture.Services.Log.Subscribe(live.Add);
        await fixture.Call(context, "Log", "Information", V.S("started"), V.M(("count", V.I(2))));
        await fixture.Call(context, "Log", "Debug", V.S("details"));
        await fixture.Call(context, "Log", "Warning", V.S("careful"));
        await fixture.Call(context, "Log", "Error", V.S("failed"), V.Fn(_ => V.Null));
        using (fixture.Services.Accessor.Enter(context))
        {
            await fixture.Services.Output.Print("printed line");
        }

        IReadOnlyList<LogEntry> entries = await fixture.Services.Log.Read("i1", 100);
        Assert.Equal(["Information", "Debug", "Warning", "Error", "Print"], entries.Select(entry => entry.Level));
        Assert.Equal(["started", "details", "careful", "failed", "printed line"], entries.Select(entry => entry.Message));
        Assert.All(entries, entry => Assert.Equal("i1", entry.Instance));
        Assert.All(entries, entry => Assert.InRange(entry.Time, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(1)));
        V.Eq(V.M(("count", V.I(2))), entries[0].Data!);
        Assert.Equal(5, live.Count);
        Assert.Single(await fixture.Services.Log.Read("i1", 1));
        string file = fixture.Folder.Combine("home", ".local", "state", "ctrl", "logs", "i1.log");
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(Path.GetDirectoryName(file)!));
        string first = File.ReadLines(file).First();
        Assert.Matches("^\\{\"time\":\"\\d{4}-\\d\\d-\\d\\dT\\d\\d:\\d\\d:\\d\\d\\.\\d{3}Z\",\"sequence\":\\d+,\"instance\":\"i1\",\"level\":\"information\",\"message\":\"started\"", first);
        Assert.Empty(await fixture.Services.Log.Read("unknown", 10));
    }

    [Fact]
    public async Task EveryLogEntryGetsAHigherSequenceThanTheOneBeforeEvenWithinOneMillisecond()
    {
        List<LogEntry> live = [];
        using IDisposable subscription = fixture.Services.Log.Subscribe(live.Add);

        await Task.WhenAll(Enumerable.Range(0, 20).Select(index => fixture.Call(context, "Log", "Information", V.S("same"))));

        IReadOnlyList<LogEntry> stored = await fixture.Services.Log.Read("i1", 100);
        Assert.Equal(20, live.Count);
        Assert.Equal(live.Select(entry => entry.Sequence), live.Select(entry => entry.Sequence).Order());
        Assert.Equal(20, live.Select(entry => entry.Sequence).Distinct().Count());
        Assert.All(live, entry => Assert.True(entry.Sequence > 0));
        Assert.Equal(live.Select(entry => entry.Sequence), stored.Select(entry => entry.Sequence));
    }

    [Fact]
    public async Task LogsRotateAtTenMebibytes()
    {
        string payload = new('x', 1024 * 1024);
        for (int index = 0; index < 11; index++)
        {
            await fixture.Call(context, "Log", "Information", V.S(payload + index));
        }

        string file = fixture.Folder.Combine("home", ".local", "state", "ctrl", "logs", "i1.log");
        Assert.True(File.Exists(file + ".1"));
        Assert.True(new FileInfo(file).Length < 10L * 1024 * 1024);
        IReadOnlyList<LogEntry> entries = await fixture.Services.Log.Read("i1", 100);
        Assert.Equal(11, entries.Count);
        Assert.EndsWith("10", entries[^1].Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StreamMethodsNextAndClose()
    {
        ScriptValue stream = await fixture.Call(context, "Process", "Start", V.S("echo only"));
        ScriptValue lines = fixture.Property(stream, "Lines");
        V.Eq(V.S("only"), await fixture.Method(context, lines, "Next"));
        V.Eq(V.Null, await fixture.Method(context, lines, "Next"));
        await fixture.Method(context, lines, "Close");
        V.Eq(V.Null, await fixture.Method(context, lines, "Next"));
    }
}
