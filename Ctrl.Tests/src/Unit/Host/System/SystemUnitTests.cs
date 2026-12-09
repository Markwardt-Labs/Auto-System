namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class SystemUnitTests : IDisposable
{
    public SystemUnitTests()
        => clock.Setup(item => item.Sleep(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);

    private readonly TemporaryFolder root = new();
    private readonly Mock<IClock> clock = new();

    public void Dispose()
        => root.Dispose();

    private ProcSystemProbe Probe()
        => new(root.Path, clock.Object);

    [Fact]
    public async Task MemoryIsReadFromMeminfoInBytes()
    {
        root.Write("proc/meminfo", "MemTotal:       16000 kB\nMemFree:         1000 kB\nMemAvailable:    6000 kB\nSwapTotal:       4000 kB\nSwapFree:        3000 kB\n");
        RecordValue memory = (RecordValue)await Probe().Memory();
        V.Eq(V.I(16000 * 1024), memory.Get("Total"));
        V.Eq(V.I(6000 * 1024), memory.Get("Available"));
        V.Eq(V.I(10000 * 1024), memory.Get("Used"));
        V.Eq(V.I(4000 * 1024), memory.Get("SwapTotal"));
        V.Eq(V.I(1000 * 1024), memory.Get("SwapUsed"));
    }

    [Fact]
    public async Task InformationReadsOsReleaseKernelAndUptime()
    {
        root.Write("etc/os-release", "NAME=\"Ubuntu\"\nPRETTY_NAME=\"Ubuntu 26.04 LTS\"\n");
        root.Write("proc/sys/kernel/osrelease", "7.0.0-43-generic\n");
        root.Write("proc/uptime", "3600.55 12345.6\n");
        RecordValue information = (RecordValue)await Probe().Information();
        V.Eq(V.S("Ubuntu 26.04 LTS"), information.Get("OperatingSystem"));
        V.Eq(V.S("7.0.0-43-generic"), information.Get("Kernel"));
        Assert.Equal(3600.55, ((DurationValue)information.Get("Uptime")).In("second"), 3);
        Assert.NotEmpty(information.Get("TimeZone").ToText());
        V.Eq(V.S("Linux"), ((RecordValue)await new ProcSystemProbe(root.Combine("empty"), clock.Object).Information()).Get("OperatingSystem"));
    }

    [Fact]
    public async Task ProcessorUsageIsTheBusyShareSinceThePreviousCall()
    {
        root.Write("proc/stat", "cpu  100 0 100 800 0 0 0 0\ncpu0 1 1 1 1\n");
        ProcSystemProbe probe = Probe();
        Task<double> first = probe.ProcessorUsage().AsTask();
        double sampled = await first;
        Assert.Equal(0, sampled);
        clock.Verify(item => item.Sleep(TimeSpan.FromMilliseconds(100), It.IsAny<CancellationToken>()), Times.Once);
        root.Write("proc/stat", "cpu  200 0 200 900 100 0 0 0\n");
        Assert.Equal(0.5, await probe.ProcessorUsage(), 3);
        root.Write("proc/stat", "cpu  200 0 200 900 100 0 0 0\n");
        Assert.Equal(0, await probe.ProcessorUsage());
        root.Write("proc/stat", "garbage");
        Assert.Equal(0, await probe.ProcessorUsage());
    }

    [Fact]
    public async Task BatteryReadsCapacityStatusAndEstimatesTheRemainingTime()
    {
        root.Write("sys/class/power_supply/AC/type", "Mains\n");
        root.Write("sys/class/power_supply/BAT0/type", "Battery\n");
        root.Write("sys/class/power_supply/BAT0/capacity", "55\n");
        root.Write("sys/class/power_supply/BAT0/status", "Discharging\n");
        root.Write("sys/class/power_supply/BAT0/energy_now", "30000000\n");
        root.Write("sys/class/power_supply/BAT0/energy_full", "60000000\n");
        root.Write("sys/class/power_supply/BAT0/power_now", "15000000\n");
        RecordValue battery = (RecordValue)await Probe().Battery();
        V.Eq(V.F(0.55), battery.Get("Level"));
        V.Eq(V.B(false), battery.Get("IsCharging"));
        Assert.Equal(7200, ((DurationValue)battery.Get("TimeRemaining")).In("second"), 3);

        root.Write("sys/class/power_supply/BAT0/status", "Charging\n");
        RecordValue charging = (RecordValue)await Probe().Battery();
        V.Eq(V.B(true), charging.Get("IsCharging"));
        Assert.Equal(7200, ((DurationValue)charging.Get("TimeRemaining")).In("second"), 3);

        root.Write("sys/class/power_supply/BAT0/time_to_empty_now", "1800\n");
        root.Write("sys/class/power_supply/BAT0/status", "Discharging\n");
        Assert.Equal(1800, ((DurationValue)((RecordValue)await Probe().Battery()).Get("TimeRemaining")).In("second"), 3);

        root.Write("sys/class/power_supply/BAT0/status", "Full\n");
        File.Delete(root.Combine("sys", "class", "power_supply", "BAT0", "time_to_empty_now"));
        V.Eq(V.Null, ((RecordValue)await Probe().Battery()).Get("TimeRemaining"));
    }

    [Fact]
    public async Task NoBatteryGivesNull()
    {
        V.Eq(V.Null, await Probe().Battery());
        root.Write("sys/class/power_supply/AC/type", "Mains\n");
        V.Eq(V.Null, await Probe().Battery());
    }

    [Fact]
    public async Task BatteryChangesStreamsOnlyChanges()
    {
        root.Write("sys/class/power_supply/BAT0/type", "Battery\n");
        root.Write("sys/class/power_supply/BAT0/capacity", "80\n");
        root.Write("sys/class/power_supply/BAT0/status", "Discharging\n");
        int polls = 0;
        clock.Setup(item => item.Sleep(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>())).Returns(() =>
        {
            polls++;
            if (polls == 2)
            {
                root.Write("sys/class/power_supply/BAT0/capacity", "79\n");
            }

            if (polls == 4)
            {
                root.Write("sys/class/power_supply/BAT0/status", "Charging\n");
            }

            return ValueTask.CompletedTask;
        });
        UnitHost host = new();
        Mock<ISessionControl> session = new();
        Mock<IDesktopOpener> opener = new();
        Mock<IRuntimeFolders> folders = new();
        folders.SetupGet(item => item.HomeDirectory).Returns("/home/u");
        SystemLibrary library = new(host.Accessor, Probe(), session.Object, opener.Object, new SignalSender(), folders.Object, clock.Object);
        IBuiltinRegistry registry = host.Registry(library);
        StreamHandle stream = (StreamHandle)await host.Call(registry, host.Context(), "System", "BatteryChanges");
        RecordValue first = (RecordValue)(await stream.Next())!;
        V.Eq(V.F(0.79), first.Get("Level"));
        RecordValue second = (RecordValue)(await stream.Next())!;
        V.Eq(V.B(true), second.Get("IsCharging"));
        Assert.Equal(4, polls);
    }

    [Fact]
    public async Task ProcessesAreReadFromProcWithOwnersAndStartTimes()
    {
        root.Write("etc/passwd", "root:x:0:0:root:/root:/bin/bash\nalice:x:1000:1000::/home/alice:/bin/bash\n");
        root.Write("proc/stat", "cpu 1 1 1 1\nbtime 1700000000\n");
        root.Write("proc/1/stat", "1 (systemd) S 0 1 1 0 -1 4194560 100 0 0 0 1 1 0 0 20 0 1 0 100 1000 100 18446744073709551615\n");
        root.Write("proc/1/status", "Name:\tsystemd\nUid:\t0\t0\t0\t0\nVmRSS:\t   2048 kB\n");
        root.Write("proc/1/cmdline", "/sbin/init\0splash\0");
        root.Write("proc/42/stat", "42 (my (odd) name) R 1 42 42 0 -1 0 0 0 0 0 0 0 0 0 20 0 1 0 6000 1000 100 18446744073709551615\n");
        root.Write("proc/42/status", "Name:\tmy (odd) name\nUid:\t1000\t1000\t1000\t1000\n");
        root.Write("proc/42/cmdline", "");
        root.Write("proc/self/stat", "ignored");
        root.Write("proc/notapid/stat", "ignored");
        ListValue processes = (ListValue)await Probe().Processes();
        Assert.Equal(2, processes.Count);
        RecordValue init = (RecordValue)processes.Items[0];
        V.Eq(V.I(1), init.Get("ProcessId"));
        V.Eq(V.I(0), init.Get("ParentProcessId"));
        V.Eq(V.S("systemd"), init.Get("Name"));
        V.Eq(V.S("/sbin/init splash"), init.Get("CommandLine"));
        V.Eq(V.S("root"), init.Get("User"));
        V.Eq(V.I(2048 * 1024), init.Get("MemoryBytes"));
        V.Eq(V.I(1_700_000_000_000 + 1000), init.Get("StartedAt"));
        RecordValue odd = (RecordValue)processes.Items[1];
        V.Eq(V.S("my (odd) name"), odd.Get("Name"));
        V.Eq(V.I(1), odd.Get("ParentProcessId"));
        V.Eq(V.S("[my (odd) name]"), odd.Get("CommandLine"));
        V.Eq(V.S("alice"), odd.Get("User"));
        V.Eq(V.I(0), odd.Get("MemoryBytes"));
    }

    [Fact]
    public async Task DisksDropPseudoFileSystemsDuplicatesAndUnreadableMounts()
    {
        root.Write("proc/self/mounts", "/dev/sda1 / ext4 rw 0 0\nproc /proc proc rw 0 0\ntmpfs /run tmpfs rw 0 0\n/dev/sda1 / ext4 rw 0 0\n/dev/missing /no/such/mount ext4 rw 0 0\nsysfs /sys sysfs rw 0 0\nnone /sys/fs/cgroup cgroup2 rw 0 0\nshort\n");
        ListValue disks = (ListValue)await Probe().Disks();
        RecordValue only = Assert.IsType<RecordValue>(Assert.Single(disks.Items));
        V.Eq(V.S("/"), only.Get("Mount"));
        V.Eq(V.S("/dev/sda1"), only.Get("Device"));
        V.Eq(V.S("ext4"), only.Get("FileSystemType"));
        Assert.True(((IntegerValue)only.Get("Total")).Value > 0);
    }

    [Fact]
    public async Task SessionControlRunsTheLoginManagerCommandsThroughTheRunner()
    {
        Mock<IProcessRunner> runner = new();
        List<IReadOnlyList<string>> commands = [];
        runner.Setup(item => item.Run(It.IsAny<ProcessSpec>(), It.IsAny<IChildProcessScope>(), It.IsAny<CancellationToken>()))
            .Callback<ProcessSpec, IChildProcessScope, CancellationToken>((spec, _, _) => commands.Add(spec.Command))
            .ReturnsAsync(new ProcessOutcome { ExitCode = 0 });
        Mock<IRuntimeFolders> folders = new();
        folders.SetupGet(item => item.HomeDirectory).Returns("/home/u");
        LoginctlSessionControl control = new(runner.Object, folders.Object);
        await control.Lock();
        await control.Suspend();
        await control.PowerOff();
        await control.Reboot();
        Assert.Equal(["loginctl lock-session", "systemctl suspend", "systemctl poweroff", "systemctl reboot"], commands.Select(command => string.Join(' ', command)));
        runner.Setup(item => item.Run(It.IsAny<ProcessSpec>(), It.IsAny<IChildProcessScope>(), It.IsAny<CancellationToken>())).ReturnsAsync(new ProcessOutcome { ExitCode = 1, ErrorOutput = "denied" });
        ScriptException exception = await V.ThrowsTask("ProcessError", async () => await control.PowerOff());
        Assert.Contains("denied", exception.Message);
    }

    [Fact]
    public async Task TheOpenerStartsXdgOpenDetachedAndReportsItsAbsence()
    {
        Mock<IProcessRunner> runner = new();
        Mock<IRuntimeFolders> folders = new();
        folders.SetupGet(item => item.HomeDirectory).Returns("/home/u");
        XdgDesktopOpener opener = new(runner.Object, folders.Object);
        runner.Setup(item => item.FindExecutable("xdg-open", null)).Returns((string?)null);
        await Assert.ThrowsAsync<ScriptException>(async () => await opener.Open("https://example.com"));
        runner.Setup(item => item.FindExecutable("xdg-open", null)).Returns("/usr/bin/xdg-open");
        runner.Setup(item => item.Start(It.IsAny<ProcessSpec>(), It.IsAny<IChildProcessScope>())).Returns(new Mock<IRunningProcess>().Object);
        await opener.Open("https://example.com");
        runner.Verify(item => item.Start(It.Is<ProcessSpec>(spec => spec.Command.SequenceEqual(new[] { "/usr/bin/xdg-open", "https://example.com" }) && spec.Detached && spec.Environment.ContainsKey("HOME")), It.IsAny<IChildProcessScope>()));
    }

    [Fact]
    public async Task ConsoleLibraryUsesTheInstanceConsole()
    {
        UnitHost host = new();
        Mock<IConsole> console = new();
        console.Setup(item => item.ReadLine(It.IsAny<CancellationToken>())).ReturnsAsync("line");
        console.Setup(item => item.ReadAll(It.IsAny<CancellationToken>())).ReturnsAsync("all");
        IBuiltinRegistry registry = host.Registry(new ConsoleLibrary(host.Accessor));
        IInstanceContext context = host.Context(console: console.Object);
        V.Eq(V.S("line"), await host.Call(registry, context, "Console", "ReadLine"));
        V.Eq(V.S("all"), await host.Call(registry, context, "Console", "ReadAll"));
        await host.Call(registry, context, "Console", "WriteError", V.I(5));
        console.Verify(item => item.WriteError("5", It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task EnvironmentFunctionsNeedThePermissionAndValidateNames()
    {
        UnitHost host = new();
        IBuiltinRegistry registry = host.Registry(new EnvironmentLibrary(host.Accessor));
        IInstanceContext context = host.Context();
        V.Eq(V.S("/usr/bin:/bin"), await host.Call(registry, context, "Environment", "Get", V.S("PATH")));
        V.Eq(V.S("d"), await host.Call(registry, context, "Environment", "Get", V.S("NOPE"), V.S("d")));
        await host.Call(registry, context, "Environment", "Set", V.S("SECRET_KEY"), V.S("s"));
        V.Eq(V.S("s"), await host.Call(registry, context, "Environment", "Get", V.S("SECRET_KEY")));
        MapValue all = (MapValue)await host.Call(registry, context, "Environment", "GetAll");
        Assert.DoesNotContain("SECRET_KEY", all.Entries.Keys);
        Assert.Contains("PATH", all.Entries.Keys);
        await host.Call(registry, context, "Environment", "Set", V.S("X"), V.S("1"));
        V.Eq(V.S("1"), await host.Call(registry, context, "Environment", "Get", V.S("X")));
        await V.ThrowsTask("ValueError", async () => await host.Call(registry, context, "Environment", "Set", V.S("A=B"), V.S("1")));
        await V.ThrowsTask("ValueError", async () => await host.Call(registry, context, "Environment", "Set", V.S(""), V.S("1")));
        IInstanceContext denied = host.Context(new PermissionGrant { Permissions = UnitHost.Set("ReadFiles") });
        await V.ThrowsTask("PermissionError", async () => await host.Call(registry, denied, "Environment", "Get", V.S("X")));
        await V.ThrowsTask("PermissionError", async () => await host.Call(registry, denied, "Environment", "Set", V.S("X"), V.S("1")));
        await V.ThrowsTask("PermissionError", async () => await host.Call(registry, denied, "Environment", "GetAll"));
    }
}
