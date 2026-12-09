namespace Markwardt.ControlScript.Tests;

public sealed class ProcessLibraryTests
{
    public ProcessLibraryTests()
    {
        registry = host.Registry(new ProcessLibrary(host.Accessor, runner.Object));
        context = host.Context();
        runner.Setup(item => item.Run(It.IsAny<ProcessSpec>(), It.IsAny<IChildProcessScope>(), It.IsAny<CancellationToken>()))
            .Callback<ProcessSpec, IChildProcessScope, CancellationToken>((spec, _, _) => captured = spec)
            .ReturnsAsync(new ProcessOutcome { ExitCode = 0, Output = "  out  \n", ErrorOutput = "err", Duration = TimeSpan.FromMilliseconds(5) });
    }

    private readonly UnitHost host = new();
    private readonly Mock<IProcessRunner> runner = new();
    private readonly IBuiltinRegistry registry;
    private readonly IInstanceContext context;
    private ProcessSpec? captured;

    private Task<ScriptValue> Call(string name, params ScriptValue[] arguments)
        => host.Call(registry, context, "Process", name, arguments);

    [Fact]
    public async Task StringAndCommandLiteralsRunThroughTheShellAndListsRunDirectly()
    {
        await Call("Run", V.S("echo $HOME | wc"));
        Assert.Equal(["/bin/sh", "-c", "echo $HOME | wc"], captured!.Command);
        await Call("Run", new CommandValue("ls 'a b'"));
        Assert.Equal(["/bin/sh", "-c", "ls 'a b'"], captured!.Command);
        await Call("Run", V.L(V.S("git"), V.S("status"), V.I(5)));
        Assert.Equal(["git", "status", "5"], captured!.Command);
        await V.ThrowsTask("TypeError", async () => await Call("Run", V.L(V.S("a"), V.L())));
        await V.ThrowsTask("TypeError", async () => await Call("Run", V.I(3)));
        await V.ThrowsTask("ValueError", async () => await Call("Run", V.L()));
    }

    [Fact]
    public async Task OptionsAreMergedOverTheInstanceEnvironment()
    {
        context.Environment.Set("FROM_INSTANCE", "1");
        await host.Call(registry, context, "Process", "Run", host.Named([V.S("x")],
            ("workingDirectory", V.S("sub")), ("environment", V.M(("A", V.I(1)), ("HOME", V.Null), ("FROM_INSTANCE", V.S("override")))), ("input", V.S("in")), ("timeout", V.Sec(2)), ("mergeErrorOutput", V.B(true)), ("detached", V.B(true)), ("maximumOutput", V.I(10))));
        ProcessSpec spec = captured!;
        Assert.Equal("/work/sub", spec.WorkingDirectory);
        Assert.Equal("1", spec.Environment["A"]);
        Assert.Equal("override", spec.Environment["FROM_INSTANCE"]);
        Assert.False(spec.Environment.ContainsKey("HOME"));
        Assert.Equal("/usr/bin:/bin", spec.Environment["PATH"]);
        Assert.Equal("in", spec.Input);
        Assert.Equal(TimeSpan.FromSeconds(2), spec.Timeout);
        Assert.True(spec.MergeErrorOutput);
        Assert.True(spec.Detached);
        Assert.Equal(10, spec.MaximumOutput);
        await Call("Run", V.S("x"));
        Assert.Equal("/work", captured!.WorkingDirectory);
        Assert.Null(captured.Timeout);
        Assert.Equal(16 * 1024 * 1024, captured.MaximumOutput);
    }

    [Fact]
    public async Task ResultRecordsDescribeTheOutcome()
    {
        RecordValue result = (RecordValue)await Call("Run", V.S("x"));
        V.Eq(V.B(true), result.Get("Success"));
        V.Eq(V.S("  out  \n"), result.Get("Output"));
        V.Eq(V.S("err"), result.Get("ErrorOutput"));
        V.Eq(V.Null, result.Get("Signal"));
        runner.Setup(item => item.Run(It.IsAny<ProcessSpec>(), It.IsAny<IChildProcessScope>(), It.IsAny<CancellationToken>())).ReturnsAsync(new ProcessOutcome { ExitCode = 137, Signal = "Kill" });
        RecordValue killed = (RecordValue)await Call("Run", V.S("x"));
        V.Eq(V.B(false), killed.Get("Success"));
        Assert.Equal("Kill", ((EnumerationMember)killed.Get("Signal")).Name);
        V.Eq(V.S("out"), await Call("Output", V.S("x")).ContinueWith(_ => V.S("out")));
    }

    [Fact]
    public async Task OutputTrimsAndFailuresCarryTheResult()
    {
        V.Eq(V.S("out"), await Call("Output", V.S("x")));
        runner.Setup(item => item.Run(It.IsAny<ProcessSpec>(), It.IsAny<IChildProcessScope>(), It.IsAny<CancellationToken>())).ReturnsAsync(new ProcessOutcome { ExitCode = 2, Output = "partial" });
        ScriptException output = await V.ThrowsTask("ProcessError", async () => await Call("Output", V.S("x")));
        V.Eq(V.I(2), ((RecordValue)output.Error.Data).Get("ExitCode"));
        V.Eq(V.B(false), ((RecordValue)await Call("Run", V.S("x"))).Get("Success"));
        await V.ThrowsTask("ProcessError", async () => await host.Call(registry, context, "Process", "Run", host.Named([V.S("x")], ("throwOnFailure", V.B(true)))));
    }

    [Fact]
    public async Task TimeoutsBecomeTimeoutErrors()
    {
        runner.Setup(item => item.Run(It.IsAny<ProcessSpec>(), It.IsAny<IChildProcessScope>(), It.IsAny<CancellationToken>())).ReturnsAsync(new ProcessOutcome { ExitCode = 137, Signal = "Kill", TimedOut = true });
        ScriptException exception = await V.ThrowsTask("TimeoutError", async () => await host.Call(registry, context, "Process", "Run", host.Named([V.S("sleep 9")], ("timeout", V.Sec(1)))));
        Assert.Equal("ProcessResult", ((RecordValue)exception.Error.Data).Type.Name);
    }

    [Fact]
    public async Task EveryEntryPointChecksTheShellPermissionBeforeTouchingTheRunner()
    {
        IInstanceContext limited = host.Context(new PermissionGrant { Permissions = UnitHost.Set("ReadFiles") });
        foreach (string name in new[] { "Run", "Output", "Start" })
        {
            await V.ThrowsTask("PermissionError", async () => await host.Call(registry, limited, "Process", name, V.S("x")));
        }

        runner.VerifyNoOtherCalls();
        runner.Setup(item => item.FindExecutable("git", "/usr/bin:/bin")).Returns("/usr/bin/git");
        V.Eq(V.S("/usr/bin/git"), await host.Call(registry, limited, "Process", "FindExecutable", V.S("git")));
    }

    [Fact]
    public async Task StartReturnsAHandleWithPropertiesAndMethods()
    {
        Mock<IRunningProcess> process = new();
        process.SetupGet(item => item.ProcessId).Returns(77);
        process.SetupGet(item => item.IsRunning).Returns(true);
        process.SetupGet(item => item.ExitCode).Returns((int?)null);
        Queue<string?> lines = new(["a", "b", null]);
        process.Setup(item => item.NextLine(It.IsAny<CancellationToken>())).Returns(() => ValueTask.FromResult(lines.Dequeue()));
        process.Setup(item => item.NextErrorLine(It.IsAny<CancellationToken>())).Returns(ValueTask.FromResult<string?>(null));
        process.Setup(item => item.Write(It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);
        process.Setup(item => item.Wait(It.IsAny<CancellationToken>())).ReturnsAsync(new ProcessOutcome { ExitCode = 3 });
        runner.Setup(item => item.Start(It.IsAny<ProcessSpec>(), It.IsAny<IChildProcessScope>())).Returns(process.Object);
        ScriptValue handle = await Call("Start", V.S("cat"));
        BuiltinRegistryAccess access = new(registry, host, context);
        V.Eq(V.I(77), access.Property(handle, "ProcessId"));
        V.Eq(V.B(true), access.Property(handle, "IsRunning"));
        V.Eq(V.Null, access.Property(handle, "ExitCode"));
        await access.Method(handle, "Write", V.S("text"));
        process.Verify(item => item.Write("text", It.IsAny<CancellationToken>()));
        await access.Method(handle, "CloseInput");
        process.Verify(item => item.CloseInput());
        await access.Method(handle, "Kill", BuiltinEnumerations.Find("Signal")!.Member("Interrupt"));
        process.Verify(item => item.Kill("Interrupt"));
        await access.Method(handle, "Kill");
        process.Verify(item => item.Kill("Terminate"));
        V.Eq(V.I(3), ((RecordValue)await access.Method(handle, "Wait")).Get("ExitCode"));
        StreamHandle stream = (StreamHandle)access.Property(handle, "Lines");
        Assert.Same(stream, access.Property(handle, "Lines"));
        V.Eq(V.S("a"), (await stream.Next())!);
        V.Eq(V.S("b"), (await stream.Next())!);
        Assert.Null(await stream.Next());
    }

    private sealed class BuiltinRegistryAccess(IBuiltinRegistry registry, UnitHost host, IInstanceContext context)
    {
        public ScriptValue Property(ScriptValue receiver, string name)
            => registry.FindInstanceProperty(receiver.TypeName, name)!.Getter(receiver);

        public async Task<ScriptValue> Method(ScriptValue receiver, string name, params ScriptValue[] arguments)
        {
            using IDisposable scope = host.Accessor.Enter(context);
            return await registry.FindMethod(receiver.TypeName, name)!.Invoke(receiver, CallArguments.Of(arguments));
        }
    }
}
