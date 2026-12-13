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
        Assert.Equal("\"Running\"", (await parent.Evaluate("ToText(worker.Status)")).Describe().Replace("\\\"", "\""));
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

    [Theory]
    [InlineData(false, "ran")]
    [InlineData(true, "PermissionError")]
    public async Task AChildIsIsolatedOnlyWhenItsParentIs(bool isolated, string expected)
    {
        await using RuntimeFixture fixture = new();
        string grandchild = fixture.Write("Grandchild.ctrl", "function Main()\n  try\n    Process.Run([\"true\"])\n    Runtime.SetResult(\"ran\")\n  catch failure\n    Runtime.SetResult(\"{failure.Kind}\")\n");
        string child = fixture.Write("Child.ctrl", $"function Main()\n  Runtime.SetResult(Runtime.Execute(\"{grandchild}\"))\n");
        string parent = fixture.Write("Parent.ctrl", $"function Main()\n  Runtime.SetResult(Runtime.Execute(\"{child}\"))\n");

        IInstance instance = await fixture.Manager.Start(new StartRequest { File = parent, Headless = true, Isolated = isolated });
        InstanceOutcome outcome = await instance.Wait().AsTask().WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Equal($"\"{expected}\"", outcome.Result!.Describe());
    }

    [Fact]
    public async Task AnyInstanceMayCallAnyOtherInstance()
    {
        await using RuntimeFixture fixture = new();
        string target = fixture.Write("Target.ctrl", "function Secret()\n  1\n\napplication\n  KeepAlive: true\n");
        IInstance other = await fixture.Start(target);
        string caller = fixture.Write("Caller.ctrl", $"function Main()\n  constant found = Runtime.FindInstance(\"{other.Id}\")\n  Runtime.SetResult(found.Call(\"Secret\"))\n");

        InstanceOutcome outcome = await fixture.Run(caller);

        Assert.Equal("1", outcome.Result!.Describe());
        await other.Stop();
    }

    [Fact]
    public async Task InstancesAndFindInstanceListRunningInstances()
    {
        await using RuntimeFixture fixture = new();
        IInstance other = await fixture.Start(Path.Combine(RuntimeFixture.Examples(), "Counter.ctrl"));
        string file = fixture.Write("Lister.ctrl", $"function Main()\n  Runtime.SetResult(Map(count: Runtime.Instances().Length, found: Runtime.FindInstance(\"{other.Id}\").Name, missing: Runtime.FindInstance(\"nope\"), me: Runtime.CurrentInstance.Name, parent: Runtime.ParentInstance))\n");
        InstanceOutcome outcome = await fixture.Run(file);
        Assert.Equal("Map(count: 2, found: \"Counter\", missing: null, me: \"Lister\", parent: null)", outcome.Result!.Describe());
        await other.Stop();
    }

    [Fact]
    public async Task ValuesThatCannotCrossAnInstanceBoundaryAreRejected()
    {
        await using RuntimeFixture fixture = new();
        string child = fixture.Write("Child.ctrl", "on Message(value)\n  Print(value)\n\napplication\n  KeepAlive: true\n");
        string parent = fixture.Write("Parent.ctrl", $"function Main()\n  constant child = Runtime.Start(\"{child}\")\n  child.Send(Print)\n");
        InstanceOutcome outcome = await fixture.Run(parent);
        Assert.Equal("TypeError", outcome.Error!.Kind.Name);
    }

    [Fact]
    public async Task AChildCannotNestMoreThanFourLevels()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Deep.ctrl", "function Main()\n  constant depth = ToInteger(arguments.First())\n  Runtime.Execute(Runtime.File, [ToText(depth + 1)])\n");
        InstanceOutcome outcome = await fixture.Run(file, "0");
        Assert.Equal(InstanceStatus.Failed, outcome.Status);
        Assert.Contains("nest at most 4", outcome.Error!.Message);
    }

    [Fact]
    public async Task OnlyTheEntryFilesApplicationApplies()
    {
        await using RuntimeFixture fixture = new();
        fixture.Write("Lib.ctrl", "application\n  Name: \"Lib\"\n  KeepAlive: true\n");
        string file = fixture.Write("Entry.ctrl", "import \"Lib.ctrl\"\n\napplication\n  Name: \"Entry\"\n");

        IInstance instance = await fixture.Start(file);
        InstanceOutcome outcome = await instance.Wait().AsTask().WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Equal("Entry", instance.Name);
        Assert.Equal(InstanceStatus.Stopped, outcome.Status);
    }

    [Fact]
    public async Task SetResultFeedsExecute()
    {
        await using RuntimeFixture fixture = new();
        string child = fixture.Write("Child.ctrl", "function Main()\n  Runtime.SetResult(Map(value: 5))\n  Exit(0)\n");
        string parent = fixture.Write("Parent.ctrl", $"function Main()\n  Runtime.SetResult(Runtime.Execute(\"{child}\").value + 1)\n");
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
