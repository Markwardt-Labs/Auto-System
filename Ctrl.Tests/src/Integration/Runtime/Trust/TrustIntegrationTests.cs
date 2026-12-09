#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the runtime runs on

namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class TrustIntegrationTests
{
    private readonly string plain = "function Main()\n  Runtime.SetResult(1)\n";

    [Fact]
    public async Task AnUntrustedScriptWaitsForApprovalBeforeAnyCodeRuns()
    {
        await using RuntimeFixture fixture = new();
        fixture.Approval.Gate = new TaskCompletionSource<bool>();
        string file = fixture.Write("Marker.ctrl", $"function Main()\n  FileSystem.WriteText(\"{fixture.Work}/ran.txt\", \"yes\")\n\napplication\n  Permissions: [.WriteFiles]\n");
        Task<IInstance> start = fixture.Manager.Start(new StartRequest { File = file, Headless = true }).AsTask();
        await fixture.WaitFor(() => fixture.Approval.Requests.Count == 1);
        Assert.False(start.IsCompleted);
        Assert.True(fixture.Manager.Instances.Single().ApprovalPending);
        Assert.False(File.Exists(Path.Combine(fixture.Work, "ran.txt")));
        ApprovalRequest request = fixture.Approval.Requests[0];
        Assert.Equal(file, request.File);
        Assert.Equal(["WriteFiles"], request.Declared);
        Assert.Single(request.Modules);
        Assert.False(request.Modules[0].IsTrusted);
        Assert.Equal(64, request.Modules[0].Hash.Length);
        fixture.Approval.Gate.SetResult(true);
        IInstance instance = await start;
        await instance.Wait();
        Assert.True(File.Exists(Path.Combine(fixture.Work, "ran.txt")));
    }

    [Fact]
    public async Task ADeclinedApprovalEndsTheStartWithoutRunningAnything()
    {
        await using RuntimeFixture fixture = new(approve: false);
        string file = fixture.Write("Declined.ctrl", plain);
        InstanceStartException failure = await Assert.ThrowsAsync<InstanceStartException>(async () => await fixture.Start(file));
        Assert.Equal(InstanceStartFailure.ApprovalDeclined, failure.Failure);
        Assert.Empty(fixture.Manager.Instances);
        Assert.Empty(fixture.Manager.Trust.List());
    }

    [Fact]
    public async Task AnApprovalIsRememberedByHashAndChangedContentAsksAgain()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Remember.ctrl", plain);
        await fixture.Run(file);
        await fixture.Run(file);
        Assert.Single(fixture.Approval.Requests);
        Assert.Single(fixture.Manager.Trust.List());
        File.WriteAllText(file, plain + "\n// changed\n");
        await fixture.Run(file);
        Assert.Equal(2, fixture.Approval.Requests.Count);
        Assert.Equal(2, fixture.Manager.Trust.List().Count);
    }

    [Fact]
    public async Task TheTrustFileIsPrivateAndHoldsTheHash()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Private.ctrl", plain);
        await fixture.Run(file);
        string trust = Path.Combine(fixture.Home, ".local", "state", "ctrl", "trust.json");
        Assert.True(File.Exists(trust));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(trust));
        Assert.Contains(fixture.Manager.Trust.List()[0].Hash, await File.ReadAllTextAsync(trust));
    }

    [Fact]
    public async Task EveryModuleOfAnImportGraphIsCheckedOnItsOwn()
    {
        await using RuntimeFixture fixture = new();
        fixture.Write("Helper.ctrl", "function Helper()\n  1\n");
        string file = fixture.Write("Main.ctrl", "import \"Helper.ctrl\"\n\nfunction Main()\n  Runtime.SetResult(Helper())\n");
        await fixture.Run(file);
        ApprovalRequest first = fixture.Approval.Requests.Single();
        Assert.Equal(2, first.Modules.Count);
        Assert.All(first.Modules, module => Assert.False(module.IsTrusted));
        File.WriteAllText(Path.Combine(fixture.Work, "Helper.ctrl"), "function Helper()\n  2\n");
        InstanceOutcome outcome = await fixture.Run(file);
        Assert.Equal(2, fixture.Approval.Requests.Count);
        ApprovalRequest second = fixture.Approval.Requests[1];
        Assert.Contains(second.Modules, module => module.IsTrusted && module.Path.EndsWith("Main.ctrl", StringComparison.Ordinal));
        Assert.Contains(second.Modules, module => !module.IsTrusted && module.Path.EndsWith("Helper.ctrl", StringComparison.Ordinal));
        Assert.Equal("2", outcome.Result!.Describe());
    }

    [Fact]
    public async Task ATrustedDirectoryRunsWithoutApprovalUpToItsCeiling()
    {
        await using RuntimeFixture fixture = new();
        fixture.TrustDirectory(fixture.Work);
        string undeclared = fixture.Write("Undeclared.ctrl", "function Main()\n  Runtime.SetResult([Probe.Has(\"Network\"), Probe.Has(\"ReadFiles\"), Probe.Has(\"Shell\"), Probe.Has(\"WriteFiles\")])\n");
        InstanceOutcome outcome = await fixture.Run(undeclared);
        Assert.Empty(fixture.Approval.Requests);
        Assert.Equal("[true, true, false, false]", outcome.Result!.Describe());
    }

    [Fact]
    public async Task ADeclaredSetIsIntersectedWithTheCeiling()
    {
        await using RuntimeFixture fixture = new();
        fixture.TrustDirectory(fixture.Work, "Network", "ReadFiles", "WriteFiles");
        string file = fixture.Write("Declared.ctrl", "application\n  Permissions: [.ReadFiles, .Network]\n\nfunction Main()\n  Runtime.SetResult([Probe.Has(\"Network\"), Probe.Has(\"ReadFiles\"), Probe.Has(\"WriteFiles\")])\n");
        InstanceOutcome outcome = await fixture.Run(file);
        Assert.Empty(fixture.Approval.Requests);
        Assert.Equal("[true, true, false]", outcome.Result!.Describe());
    }

    [Fact]
    public async Task AskingForMoreThanTheCeilingShowsTheApprovalDialog()
    {
        await using RuntimeFixture fixture = new();
        fixture.TrustDirectory(fixture.Work);
        string file = fixture.Write("Greedy.ctrl", "application\n  Permissions: [.Shell]\n\nfunction Main()\n  Runtime.SetResult(Probe.Has(\"Shell\"))\n");
        InstanceOutcome outcome = await fixture.Run(file);
        Assert.Single(fixture.Approval.Requests);
        Assert.Contains("more permissions", fixture.Approval.Requests[0].Reason);
        Assert.Equal("true", outcome.Result!.Describe());
    }

    [Fact]
    public async Task AUntrustedDirectoryThatIsGroupWritableIsIgnored()
    {
        await using RuntimeFixture fixture = new();
        File.SetUnixFileMode(fixture.Work, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupWrite);
        fixture.TrustDirectory(fixture.Work);
        await fixture.Run(fixture.Write("Writable.ctrl", plain));
        Assert.Single(fixture.Approval.Requests);
        Assert.Empty(fixture.Manager.Trust.Directories());
    }

    [Fact]
    public async Task TrustedDirectoryEntriesForTheHomeFolderOrTmpAreRejected()
    {
        await using RuntimeFixture fixture = new();
        fixture.TrustDirectory(fixture.Home);
        await fixture.Run(fixture.Write("Home.ctrl", plain));
        Assert.Single(fixture.Approval.Requests);
        Assert.Empty(fixture.Manager.Trust.Directories());
    }

    [Fact]
    public async Task ADeclaredPermissionListDeniesEverythingElse()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Narrow.ctrl", "application\n  Permissions: [.ReadFiles]\n\nfunction Main()\n  Process.Run(`echo hi`)\n");
        InstanceOutcome outcome = await fixture.Run(file);
        Assert.Equal(InstanceStatus.Failed, outcome.Status);
        Assert.Equal("PermissionError", outcome.Error!.Kind.Name);
        Assert.Contains("Shell", outcome.Error.Message);
    }

    [Fact]
    public async Task AScriptWithoutPermissionsGetsEverythingAfterApproval()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Open.ctrl", "function Main()\n  Runtime.SetResult(Process.Run(`echo hi`).Output.Trim())\n");
        InstanceOutcome outcome = await fixture.Run(file);
        Assert.Equal("\"hi\"", outcome.Result!.Describe());
        Assert.Null(fixture.Approval.Requests.Single().Declared);
    }

    [Fact]
    public async Task AHeadlessRuntimeNeverApprovesAndExitsWithTheDeclinedFailure()
    {
        await using RuntimeFixture fixture = new(headlessRuntime: true);
        string file = fixture.Write("Headless.ctrl", plain);
        InstanceStartException failure = await Assert.ThrowsAsync<InstanceStartException>(async () => await fixture.Start(file));
        Assert.Equal(InstanceStartFailure.ApprovalDeclined, failure.Failure);
        Assert.Empty(fixture.Approval.Requests);
    }

    [Fact]
    public async Task AHeadlessRuntimeDeniesRiskyPermissionsUnlessAllowed()
    {
        string[] risky = ["ControlInput", "CaptureScreen", "ClipboardRead", "ClipboardWrite", "GlobalHotkeys", "Power", "Dbus"];
        await using RuntimeFixture denied = new(headlessRuntime: true, runtimeName: "agent");
        denied.TrustDirectory(denied.Work, ["Network", .. risky]);
        string probes = string.Join(", ", risky.Select(name => $"Probe.Has(\"{name}\")"));
        InstanceOutcome none = await denied.RunText($"function Main()\n  Runtime.SetResult([{probes}, Probe.Has(\"Network\")])\n");
        Assert.Equal("[false, false, false, false, false, false, false, true]", none.Result!.Describe());
        await using RuntimeFixture allowed = new(headlessRuntime: true, allow: new HashSet<string>(["ClipboardRead", "Power"]), runtimeName: "agent");
        allowed.TrustDirectory(allowed.Work, ["Network", .. risky]);
        InstanceOutcome some = await allowed.RunText($"function Main()\n  Runtime.SetResult([{probes}])\n");
        Assert.Equal("[false, false, true, false, false, true, false]", some.Result!.Describe());
    }

    [Fact]
    public async Task HeadlessRuntimesKeepTheirOwnTrustRecords()
    {
        await using RuntimeFixture first = new(runtimeName: "default");
        string file = first.Write("Own.ctrl", plain);
        await first.Run(file);
        Assert.True(File.Exists(Path.Combine(first.Home, ".local", "state", "ctrl", "trust.json")));
        await using RuntimeFixture second = new(runtimeName: "agent");
        string other = second.Write("Own.ctrl", plain);
        await second.Run(other);
        Assert.True(File.Exists(Path.Combine(second.Home, ".local", "state", "ctrl", "trust-agent.json")));
        Assert.False(File.Exists(Path.Combine(second.Home, ".local", "state", "ctrl", "trust.json")));
    }

    [Fact]
    public async Task ExtraPermissionsRequestedWithAllowNeedApproval()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Allow.ctrl", "function Main()\n  Runtime.SetResult(Probe.Has(\"ClipboardRead\"))\n");
        await fixture.Manager.Start(new StartRequest { File = file, Headless = true, Allow = new HashSet<string>(["ClipboardRead"]) }).AsTask().ContinueWith(task => task.Result.Wait());
        Assert.Contains("ClipboardRead", fixture.Approval.Requests.Single().Requested);
        Assert.Equal(["ClipboardRead"], fixture.Manager.Trust.List().Single().Permissions);
    }

    [Fact]
    public async Task ChildrenNeverExceedTheirParentsPermissions()
    {
        await using RuntimeFixture fixture = new();
        string child = fixture.Write("Child.ctrl", "function Main()\n  Runtime.SetResult(Probe.Has(\"Shell\"))\n");
        string parent = fixture.Write("Parent.ctrl", $"application\n  Permissions: [.RunScripts]\n\nfunction Main()\n  Runtime.SetResult(Runtime.Execute(\"{child}\"))\n");
        InstanceOutcome outcome = await fixture.Run(parent);
        Assert.Equal("false", outcome.Result!.Describe());
    }
}
