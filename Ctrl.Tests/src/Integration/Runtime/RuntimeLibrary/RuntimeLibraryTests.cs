namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class RuntimeLibraryTests
{
    private string Messaging(string name)
        => Path.Combine(RuntimeFixture.Examples(), "Language", "Messaging", name);

    private async Task<IInstance> StartParent(RuntimeFixture fixture)
        => await fixture.Start(Messaging("Parent.ctrl"));

    [Fact]
    public async Task ParentStartsAWorkerAndSupervisesIt()
    {
        await using RuntimeFixture fixture = new();
        IInstance parent = await StartParent(fixture);
        await parent.Evaluate("StartWorker(WorkerMode.Serve)");
        Assert.Equal("\"Running\"", (await parent.Evaluate("ToString(worker.Status)")).Describe().Replace("\\\"", "\""));
        Assert.Equal("\"supervised-worker\"", (await parent.Evaluate("worker.Name")).Describe());
        IInstance child = fixture.Manager.Find("supervised-worker")!;
        Assert.Same(parent, child.Parent);
        Assert.Equal(InstanceStatus.Running, child.Status);
        Assert.Equal("script " + parent.Id, child.StartedBy);
        await parent.Evaluate("worker.Stop()");
        Assert.Equal(InstanceStatus.Stopped, child.Status);
        await parent.Stop();
    }

    [Fact]
    public async Task CallSendAndLogsWorkOnACallableWorker()
    {
        await using RuntimeFixture fixture = new();
        IInstance parent = await StartParent(fixture);
        await parent.Evaluate("StartWorker(WorkerMode.Serve)");
        await parent.Evaluate("worker.Send(6)");
        IInstance child = fixture.Manager.Find("supervised-worker")!;
        await fixture.WaitFor(() => child.Evaluate("total").AsTask().Result.Describe() == "36");
        Assert.Equal("1", (await parent.Evaluate("worker.Call(\"Summarize\", \"asked\").processed")).Describe());
        Assert.Equal("36", (await parent.Evaluate("worker.Call(\"Work\", 0) + worker.Call(\"Summarize\").total")).Describe());
        await parent.Evaluate("ShowLogs()");
        Assert.Contains("Worked on 6", (await parent.Evaluate("recent.Join(\"|\")")).Describe());
        await parent.Stop();
        Assert.Equal(InstanceStatus.Stopped, child.Status);
    }

    [Fact]
    public async Task ExecuteReturnsTheResultOfAChildThatCompletes()
    {
        await using RuntimeFixture fixture = new();
        IInstance parent = await StartParent(fixture);
        ScriptValue result = await parent.Evaluate("Runtime.Execute(WorkerFile(), [\"Batch\"])");
        Assert.StartsWith("Map(label: \"batch\", processed: 3, total: 14, average: 4.6", result.Describe());
        await parent.Stop();
    }

    [Fact]
    public async Task ExecuteThrowsProcessErrorWithTheChildsFailure()
    {
        await using RuntimeFixture fixture = new();
        IInstance parent = await StartParent(fixture);
        await parent.Evaluate("RunToCompletion(WorkerMode.Unstable)");
        string text = (await parent.Evaluate("batchText")).Describe();
        Assert.Contains("Failed:", text);
        Assert.Contains("exit code 1", text);
        await parent.Stop();
    }

    [Fact]
    public async Task AWorkerThatFailsIsRestartedUpToMaximumRestarts()
    {
        await using RuntimeFixture fixture = new();
        IInstance parent = await StartParent(fixture);
        await parent.Evaluate("StartWorker(WorkerMode.Unstable)");
        IInstance child = fixture.Manager.Find("supervised-worker")!;
        await fixture.WaitFor(() => child.RestartCount == 3 && child.Status == InstanceStatus.Failed, 40);
        Assert.NotNull(child.Error);
        Assert.Equal("The unstable worker gave up", child.Error!.Message);
        InstanceOutcome outcome = await child.Wait();
        Assert.Equal(InstanceStatus.Failed, outcome.Status);
        await parent.Stop();
    }

    [Fact]
    public async Task StatusIsReactiveInTheHoldersBindings()
    {
        await using RuntimeFixture fixture = new();
        IInstance parent = await StartParent(fixture);
        Assert.Equal("\"Not started\"", (await parent.Evaluate("statusText")).Describe());
        await parent.Evaluate("StartWorker(WorkerMode.Serve)");
        await fixture.WaitFor(() => parent.Evaluate("statusText").AsTask().Result.Describe() == "\"Running\"");
        await parent.Evaluate("worker.Stop()");
        await fixture.WaitFor(() => parent.Evaluate("statusText").AsTask().Result.Describe() == "\"Stopped\"");
        await parent.Stop();
    }

    [Fact]
    public async Task ChildrenStopWithTheirParentUnlessDetached()
    {
        await using RuntimeFixture fixture = new();
        IInstance parent = await StartParent(fixture);
        await parent.Evaluate("StartWorker(WorkerMode.Serve)");
        IInstance attached = fixture.Manager.Find("supervised-worker")!;
        await parent.Evaluate("keepRunning = true");
        await parent.Evaluate("StartWorker(WorkerMode.Serve)");
        IInstance detached = fixture.Manager.Instances.Last(instance => instance.Name == "supervised-worker");
        await parent.Stop();
        Assert.Equal(InstanceStatus.Stopped, attached.Status);
        Assert.Equal(InstanceStatus.Running, detached.Status);
        await detached.Stop();
    }

    [Fact]
    public async Task StartWithoutRunScriptsIsAPermissionError()
    {
        await using RuntimeFixture fixture = new();
        string child = fixture.Write("Child.ctrl", "function Main()\n  1\n");
        string parent = fixture.Write("Parent.ctrl", $"application\n  Permissions: [.ReadFiles]\n\nfunction Main()\n  Runtime.Start(\"{child}\")\n");
        InstanceOutcome outcome = await fixture.Run(parent);
        Assert.Equal(InstanceStatus.Failed, outcome.Status);
        Assert.Equal("PermissionError", outcome.Error!.Kind.Name);
    }

    [Fact]
    public async Task AChildGetsTheIntersectionOfItsParentsPermissionsAndItsOwn()
    {
        await using RuntimeFixture fixture = new();
        string child = fixture.Write("Child.ctrl", "application\n  Permissions: [.Shell, .Network]\n\nfunction Main()\n  Runtime.SetResult([Probe.Has(\"Shell\"), Probe.Has(\"Network\"), Probe.Has(\"ReadFiles\")])\n");
        string parent = fixture.Write("Parent.ctrl", $"application\n  Permissions: [.RunScripts, .Network]\n\nfunction Main()\n  Runtime.SetResult(Runtime.Execute(\"{child}\"))\n");
        InstanceOutcome outcome = await fixture.Run(parent);
        Assert.Equal("[false, true, false]", outcome.Result!.Describe());
    }

    [Fact]
    public async Task ACallerCannotCallAnInstanceThatIsNotCallableAndNotItsChild()
    {
        await using RuntimeFixture fixture = new();
        string target = fixture.Write("Target.ctrl", "function Secret()\n  1\n\napplication\n  KeepAlive: true\n");
        IInstance victim = await fixture.Start(target);
        string caller = fixture.Write("Caller.ctrl", $"application\n  Permissions: [.RunScripts]\n\nfunction Main()\n  constant found = Runtime.FindInstance(\"{victim.Id}\")\n  found.Call(\"Secret\")\n");
        InstanceOutcome outcome = await fixture.Run(caller);
        Assert.Equal("PermissionError", outcome.Error!.Kind.Name);
        await victim.Stop();
    }

    [Fact]
    public async Task InstancesAndFindInstanceListRunningInstances()
    {
        await using RuntimeFixture fixture = new();
        IInstance other = await fixture.Start(Path.Combine(RuntimeFixture.Examples(), "Counter.ctrl"));
        string file = fixture.Write("Lister.ctrl", $"application\n  Permissions: [.RunScripts]\n\nfunction Main()\n  Runtime.SetResult(Map(count: Runtime.Instances().Length, found: Runtime.FindInstance(\"{other.Id}\").Name, missing: Runtime.FindInstance(\"nope\"), me: Runtime.CurrentInstance.Name, parent: Runtime.ParentInstance))\n");
        InstanceOutcome outcome = await fixture.Run(file);
        Assert.Equal("Map(count: 2, found: \"Counter\", missing: null, me: \"Lister\", parent: null)", outcome.Result!.Describe());
        await other.Stop();
    }

    [Fact]
    public async Task ValuesThatCannotCrossAnInstanceBoundaryAreRejected()
    {
        await using RuntimeFixture fixture = new();
        string child = fixture.Write("Child.ctrl", "on Message(value)\n  Print(value)\n\napplication\n  Callable: true\n  KeepAlive: true\n");
        string parent = fixture.Write("Parent.ctrl", $"application\n  Permissions: [.RunScripts]\n\nfunction Main()\n  constant child = Runtime.Start(\"{child}\")\n  child.Send(Print)\n");
        InstanceOutcome outcome = await fixture.Run(parent);
        Assert.Equal("TypeError", outcome.Error!.Kind.Name);
    }

    [Fact]
    public async Task AChildCannotNestMoreThanFourLevels()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Deep.ctrl", "application\n  Permissions: [.RunScripts]\n\nfunction Main()\n  constant depth = ToInteger(arguments.First())\n  Runtime.Execute(Runtime.File, [ToString(depth + 1)])\n");
        InstanceOutcome outcome = await fixture.Run(file, "0");
        Assert.Equal(InstanceStatus.Failed, outcome.Status);
        Assert.Contains("nest at most 4", outcome.Error!.Message);
    }

    [Fact]
    public async Task SetResultFeedsExecute()
    {
        await using RuntimeFixture fixture = new();
        string child = fixture.Write("Child.ctrl", "function Main()\n  Runtime.SetResult(Map(value: 5))\n  Exit(0)\n");
        string parent = fixture.Write("Parent.ctrl", $"application\n  Permissions: [.RunScripts]\n\nfunction Main()\n  Runtime.SetResult(Runtime.Execute(\"{child}\").value + 1)\n");
        InstanceOutcome outcome = await fixture.Run(parent);
        Assert.Equal("6", outcome.Result!.Describe());
    }

    [Fact]
    public async Task RuntimePropertiesDescribeTheInstance()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Info.ctrl", "function Main()\n  Runtime.SetResult([Runtime.File, Runtime.Directory, Runtime.IsTest, Runtime.ProcessId > 0, Runtime.Version.Length > 0])\n");
        InstanceOutcome outcome = await fixture.Run(file);
        Assert.Equal($"[\"{file}\", \"{Path.GetDirectoryName(file)}\", false, true, true]", outcome.Result!.Describe());
    }
}
