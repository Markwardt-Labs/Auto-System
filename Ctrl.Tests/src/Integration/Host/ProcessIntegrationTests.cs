namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class ProcessIntegrationTests : IDisposable
{
    public ProcessIntegrationTests()
        => context = fixture.Context();

    private readonly HostFixture fixture = new();
    private readonly IInstanceContext context;

    public void Dispose()
        => fixture.Dispose();

    private Task<ScriptValue> Call(string name, CallArguments arguments)
        => fixture.Call(context, "Process", name, arguments);

    private Task<ScriptValue> Call(string name, params ScriptValue[] arguments)
        => fixture.Call(context, "Process", name, arguments);

    private CallArguments With(ScriptValue command, params (string Name, ScriptValue Value)[] options)
        => fixture.Named([command], options);

    private bool IsAlive(int processId)
    {
        try
        {
            return !File.ReadAllText($"/proc/{processId}/stat").Contains(") Z", StringComparison.Ordinal);
        }
        catch (IOException)
        {
            return false;
        }
    }

    private async Task<bool> BecomesDead(int processId, TimeSpan limit)
    {
        DateTime end = DateTime.UtcNow + limit;
        while (DateTime.UtcNow < end)
        {
            if (!IsAlive(processId))
            {
                return true;
            }

            await Task.Delay(25);
        }

        return !IsAlive(processId);
    }

    private async Task<List<string>> Drain(StreamHandle stream)
    {
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
        List<string> lines = [];
        while (await stream.Next(timeout.Token) is ScriptValue line)
        {
            lines.Add(line.ToText());
        }

        return lines;
    }

    [Fact]
    public async Task RunStringCommandThroughTheShell()
    {
        RecordValue result = Assert.IsType<RecordValue>(await Call("Run", V.S("echo hello && echo oops 1>&2")));
        V.Eq(V.B(true), result.Get("Success"));
        V.Eq(V.I(0), result.Get("ExitCode"));
        V.Eq(V.S("hello\n"), result.Get("Output"));
        V.Eq(V.S("oops\n"), result.Get("ErrorOutput"));
        V.Eq(V.Null, result.Get("Signal"));
        Assert.True(((DurationValue)result.Get("Duration")).Nanoseconds > 0);
    }

    [Fact]
    public async Task CommandLiteralsAndListsRunWithoutShellQuotingProblems()
    {
        V.Eq(V.S("a b\n"), ((RecordValue)await Call("Run", new CommandValue("echo 'a b'"))).Get("Output"));
        RecordValue list = (RecordValue)await Call("Run", V.Strings("printf", "%s|%s", "a b", "$HOME;ls"));
        V.Eq(V.S("a b|$HOME;ls"), list.Get("Output"));
    }

    [Fact]
    public async Task NonZeroExitIsReportedOrThrown()
    {
        RecordValue result = (RecordValue)await Call("Run", V.S("exit 3"));
        V.Eq(V.B(false), result.Get("Success"));
        V.Eq(V.I(3), result.Get("ExitCode"));
        ScriptException thrown = await V.ThrowsTask("ProcessError", async () => await Call("Run", With(V.S("exit 4"), ("throwOnFailure", V.B(true)))));
        V.Eq(V.I(4), ((RecordValue)thrown.Error.Data).Get("ExitCode"));
    }

    [Fact]
    public async Task OutputReturnsTrimmedTextAndThrowsWithTheResultAsData()
    {
        V.Eq(V.S("hi there"), await Call("Output", V.S("echo '  hi there  '; echo")));
        ScriptException thrown = await V.ThrowsTask("ProcessError", async () => await Call("Output", V.S("echo partial; exit 2")));
        RecordValue data = Assert.IsType<RecordValue>(thrown.Error.Data);
        Assert.Equal("ProcessResult", data.Type.Name);
        V.Eq(V.I(2), data.Get("ExitCode"));
        V.Eq(V.S("partial\n"), data.Get("Output"));
    }

    [Fact]
    public async Task OptionsApply()
    {
        Directory.CreateDirectory(fixture.Folder.Combine("work", "sub"));
        V.Eq(V.S(fixture.Folder.Combine("work", "sub") + "\n"), ((RecordValue)await Call("Run", With(V.S("pwd"), ("workingDirectory", V.S("sub"))))).Get("Output"));
        V.Eq(V.S("42\n"), ((RecordValue)await Call("Run", With(V.S("echo $CTRL_FOO"), ("environment", V.M(("CTRL_FOO", V.I(42))))))).Get("Output"));
        V.Eq(V.S("typed text"), ((RecordValue)await Call("Run", With(V.S("cat"), ("input", V.S("typed text"))))).Get("Output"));
        RecordValue merged = (RecordValue)await Call("Run", With(V.S("echo out; echo err 1>&2"), ("mergeErrorOutput", V.B(true))));
        Assert.Contains("out", merged.Get("Output").ToText());
        Assert.Contains("err", merged.Get("Output").ToText());
        V.Eq(V.S(""), merged.Get("ErrorOutput"));
        string capped = ((RecordValue)await Call("Run", With(new CommandValue("printf '%0500d\\n' 1 1 1 1"), ("maximumOutput", V.I(1000))))).Get("Output").ToText();
        Assert.True(capped.Length <= 1000);
    }

    [Fact]
    public async Task LaterProcessesInheritTheWholeEnvironmentAndWhatWasSet()
    {
        string? before = Environment.GetEnvironmentVariable("CTRL_TEST_TOKEN");
        Environment.SetEnvironmentVariable("CTRL_TEST_TOKEN", "secret-value");
        Environment.SetEnvironmentVariable("CTRL_TEST_PLAIN", "plain");
        try
        {
            IInstanceContext fresh = fixture.Context(name: "env");
            V.Eq(V.S("secret-valueplain\n"), ((RecordValue)await fixture.Call(fresh, "Process", "Run", V.S("echo \"$CTRL_TEST_TOKEN$CTRL_TEST_PLAIN\""))).Get("Output"));
            await fixture.Call(fresh, "Environment", "Set", V.S("CTRL_API_TOKEN"), V.S("explicit"));
            V.Eq(V.S("explicit\n"), ((RecordValue)await fixture.Call(fresh, "Process", "Run", V.S("echo $CTRL_API_TOKEN"))).Get("Output"));
            MapValue all = (MapValue)await fixture.Call(fresh, "Environment", "GetAll");
            Assert.True(all.Entries.ContainsKey("PATH"));
            Assert.True(all.Entries.ContainsKey("CTRL_API_TOKEN"));
            Assert.True(all.Entries.ContainsKey("CTRL_TEST_TOKEN"));
            V.Eq(V.S("explicit"), await fixture.Call(fresh, "Environment", "Get", V.S("CTRL_API_TOKEN")));
            V.Eq(V.S("plain"), await fixture.Call(fresh, "Environment", "Get", V.S("CTRL_TEST_PLAIN"), V.S("fallback")));
            Assert.Equal("secret-value", Environment.GetEnvironmentVariable("CTRL_TEST_TOKEN"));
            Assert.Null(Environment.GetEnvironmentVariable("CTRL_API_TOKEN"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("CTRL_TEST_TOKEN", before);
            Environment.SetEnvironmentVariable("CTRL_TEST_PLAIN", null);
        }
    }

    [Fact]
    public async Task TimeoutKillsTheProcessTreeAndThrowsTimeoutError()
    {
        DateTime start = DateTime.UtcNow;
        ScriptException thrown = await V.ThrowsTask("TimeoutError", async () => await Call("Run", With(V.S("sleep 20; echo late"), ("timeout", V.Ms(300)))));
        Assert.True(DateTime.UtcNow - start < TimeSpan.FromSeconds(8));
        Assert.Equal("ProcessResult", ((RecordValue)thrown.Error.Data).Type.Name);
    }

    [Fact]
    public async Task TimeoutAppliesWhileInputIsStillBeingWritten()
    {
        DateTime start = DateTime.UtcNow;
        await V.ThrowsTask("TimeoutError", async () => await Call("Run", With(V.Strings("sleep", "20"), ("input", V.S(new string('x', 8 * 1024 * 1024))), ("timeout", V.Ms(300)))));
        Assert.True(DateTime.UtcNow - start < TimeSpan.FromSeconds(8));
    }

    [Fact]
    public async Task AStreamGoesOnPastTheMaximumWhenItsLinesAreRead()
    {
        List<string> warnings = [];
        IRunningProcess process = Follow("i=0; while [ $i -lt 50 ]; do echo line$i; read x; i=$((i+1)); done", warnings);
        for (int index = 0; index < 50; index++)
        {
            Assert.Equal($"line{index}", await process.NextLine().AsTask().WaitAsync(TimeSpan.FromSeconds(10)));
            await process.Write("\n");
        }

        Assert.Null(await process.NextLine().AsTask().WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Empty(warnings);
    }

    [Fact]
    public async Task UnreadLinesAreBoundedAndTheLossIsReportedOnce()
    {
        List<string> warnings = [];
        IRunningProcess process = Follow("seq 1 1000; printf '%0500d\\n' 7 >&2", warnings);
        await ((RunningProcess)process).OutputDone.WaitAsync(TimeSpan.FromSeconds(10));
        List<string> lines = [];
        while (await process.NextLine().AsTask().WaitAsync(TimeSpan.FromSeconds(10)) is string line)
        {
            lines.Add(line);
        }

        Assert.InRange(lines.Count, 1, 60);
        Assert.Equal("1", lines[0]);
        Assert.Equal(100, (await process.NextErrorLine().AsTask().WaitAsync(TimeSpan.FromSeconds(10)))!.Length);
        Assert.Equal(2, warnings.Count);
    }

    private IRunningProcess Follow(string script, List<string> warnings)
    {
        ProcessRunner runner = new(new SignalSender());
        ProcessSpec spec = new()
        {
            Command = ["/bin/sh", "-c", script],
            WorkingDirectory = fixture.Work,
            Environment = new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin" },
            MaximumOutput = 100,
            Overflowed = warning =>
            {
                lock (warnings)
                {
                    warnings.Add(warning);
                }
            },
        };
        return runner.Start(spec, context.Children);
    }

    [Fact]
    public async Task ASignalThatEndsTheProcessIsReported()
    {
        RecordValue result = (RecordValue)await Call("Run", V.S("kill -9 $$"));
        Assert.Equal("Kill", ((EnumerationMember)result.Get("Signal")).Name);
        V.Eq(V.B(false), result.Get("Success"));
    }

    [Fact]
    public async Task UnknownProgramsAreProcessErrors()
    {
        await V.ThrowsTask("ProcessError", async () => await Call("Run", V.Strings("definitely-not-a-program-xyz")));
        await V.ThrowsTask("ValueError", async () => await Call("Run", V.L()));
        await V.ThrowsTask("ProcessError", async () => await Call("Run", With(V.S("echo"), ("workingDirectory", V.S("/no/such/folder")))));
    }

    [Fact]
    public async Task StartStreamsLinesAndWaitReturnsAnEmptyOutputResult()
    {
        ScriptValue handle = await Call("Start", V.S("echo a; echo b; echo c 1>&2; exit 5"));
        Assert.Equal("Process", handle.TypeName);
        V.Eq(V.I(handle is ProcessValue value ? value.Process.ProcessId : 0), fixture.Property(handle, "ProcessId"));
        StreamHandle lines = (StreamHandle)fixture.Property(handle, "Lines");
        StreamHandle errors = (StreamHandle)fixture.Property(handle, "ErrorLines");
        Assert.Equal(["a", "b"], await Drain(lines));
        Assert.Equal(["c"], await Drain(errors));
        RecordValue result = (RecordValue)await fixture.Method(context, handle, "Wait");
        V.Eq(V.I(5), result.Get("ExitCode"));
        V.Eq(V.S(""), result.Get("Output"));
        V.Eq(V.S(""), result.Get("ErrorOutput"));
        V.Eq(V.B(false), fixture.Property(handle, "IsRunning"));
        V.Eq(V.I(5), fixture.Property(handle, "ExitCode"));
    }

    [Fact]
    public async Task StartedProcessesAcceptInput()
    {
        ScriptValue handle = await Call("Start", V.S("cat"));
        V.Eq(V.Null, fixture.Property(handle, "ExitCode"));
        V.Eq(V.B(true), fixture.Property(handle, "IsRunning"));
        await fixture.Method(context, handle, "Write", V.S("ping\n"));
        StreamHandle lines = (StreamHandle)fixture.Property(handle, "Lines");
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
        V.Eq(V.S("ping"), (await lines.Next(timeout.Token))!);
        await fixture.Method(context, handle, "CloseInput");
        RecordValue result = (RecordValue)await fixture.Method(context, handle, "Wait");
        V.Eq(V.B(true), result.Get("Success"));
    }

    [Fact]
    public async Task KillSendsTheSignalToTheWholeTree()
    {
        ScriptValue handle = await Call("Start", V.S("sleep 30; echo done"));
        int processId = ((ProcessValue)handle).Process.ProcessId;
        await Task.Delay(200);
        await fixture.Method(context, handle, "Kill");
        RecordValue result = (RecordValue)await fixture.Method(context, handle, "Wait");
        Assert.Equal("Terminate", ((EnumerationMember)result.Get("Signal")).Name);
        Assert.True(await BecomesDead(processId, TimeSpan.FromSeconds(5)));
        V.Eq(V.B(false), fixture.Property(handle, "IsRunning"));
    }

    [Fact]
    public async Task StoppingTheInstanceEndsNonDetachedChildrenOnly()
    {
        IInstanceContext owner = fixture.Context(name: "owner");
        ScriptValue child = await fixture.Call(owner, "Process", "Start", V.S("sleep 60"));
        ScriptValue detached = await fixture.Call(owner, "Process", "Start", fixture.Named([V.S("sleep 60")], ("detached", V.B(true))));
        int childId = ((ProcessValue)child).Process.ProcessId;
        int detachedId = ((ProcessValue)detached).Process.ProcessId;
        try
        {
            Assert.True(IsAlive(childId));
            await owner.Stop();
            Assert.True(await BecomesDead(childId, TimeSpan.FromSeconds(5)));
            Assert.True(IsAlive(detachedId));
        }
        finally
        {
            new SignalSender().SendToTree(detachedId, 9);
        }
    }

    [Fact]
    public async Task ChildrenThatIgnoreTerminateAreKilledAfterTheGracePeriod()
    {
        ProcessRunner runner = new(new SignalSender());
        ChildProcessScope scope = new(32, TimeSpan.FromMilliseconds(300));
        ProcessSpec spec = new() { Command = ["/bin/sh", "-c", "trap '' TERM; sleep 60"], WorkingDirectory = fixture.Work, Environment = new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin" } };
        IRunningProcess process = runner.Start(spec, scope);
        await Task.Delay(300);
        Assert.Equal(1, scope.RunningCount);
        await scope.StopAll();
        Assert.True(await BecomesDead(process.ProcessId, TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task FindExecutableSearchesPath()
    {
        ScriptValue sh = await Call("FindExecutable", V.S("sh"));
        Assert.EndsWith("/sh", sh.ToText(), StringComparison.Ordinal);
        V.Eq(V.Null, await Call("FindExecutable", V.S("definitely-not-a-program-xyz")));
        V.Eq(V.S("/bin/sh"), await Call("FindExecutable", V.S("/bin/sh")));
    }

    [Fact]
    public async Task AnIsolatedInstanceStartsNoProcess()
    {
        IInstanceContext isolated = fixture.Context(name: "isolated", isolated: true);
        foreach (string name in new[] { "Run", "Output", "Start" })
        {
            ScriptException exception = await V.ThrowsTask("PermissionError", async () => await fixture.Call(isolated, "Process", name, V.S("echo hi")));
            Assert.Contains("real machine", exception.Message);
        }

        V.Eq(V.S("/bin/sh"), await fixture.Call(isolated, "Process", "FindExecutable", V.S("/bin/sh")));
    }

    [Fact]
    public async Task TheChildLimitIsEnforced()
    {
        ChildProcessScope scope = new(2);
        Mock<ITrackedProcess> first = new();
        Mock<ITrackedProcess> second = new();
        Mock<ITrackedProcess> third = new();
        foreach (Mock<ITrackedProcess> process in new[] { first, second, third })
        {
            process.SetupGet(item => item.IsRunning).Returns(true);
            process.SetupGet(item => item.IsDetached).Returns(false);
            process.Setup(item => item.WaitForExit(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        }

        scope.Add(first.Object);
        scope.Add(second.Object);
        V.Throws("ValueError", () => scope.Add(third.Object));
        first.SetupGet(item => item.IsRunning).Returns(false);
        scope.Add(third.Object);
        await scope.StopAll();
        second.Verify(item => item.SendSignal(15), Times.Once);
        third.Verify(item => item.SendSignal(15), Times.Once);
        first.Verify(item => item.SendSignal(It.IsAny<int>()), Times.Never);
    }
}
