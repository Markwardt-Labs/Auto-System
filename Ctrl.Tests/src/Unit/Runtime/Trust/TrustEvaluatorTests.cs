#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the runtime runs on

namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class TrustEvaluatorTests : IDisposable
{
    public TrustEvaluatorTests()
    {
        clock.SetupGet(candidate => candidate.Now).Returns(new DateTimeOffset(2026, 11, 21, 9, 0, 0, TimeSpan.Zero));
        store.SetupGet(candidate => candidate.Directories).Returns([]);
        store.Setup(candidate => candidate.Add(It.IsAny<IEnumerable<TrustRecord>>(), It.IsAny<CancellationToken>())).Callback<IEnumerable<TrustRecord>, CancellationToken>((records, _) => added.AddRange(records)).Returns(ValueTask.CompletedTask);
    }

    private readonly TemporaryFolder folder = new();
    private readonly Mock<ITrustStore> store = new();
    private readonly Mock<IClock> clock = new();
    private readonly List<TrustRecord> added = [];

    private ITrustEvaluator Evaluator => new TrustEvaluator(store.Object, clock.Object);

    private ModuleSnapshot Module(string name, string hash = "aa", bool writable = false)
    {
        string path = folder.Combine(name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "x");
        File.SetUnixFileMode(Path.GetDirectoryName(path)!, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        File.SetUnixFileMode(path, writable ? UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupWrite : UnixFileMode.UserRead | UnixFileMode.UserWrite);
        return new ModuleSnapshot { Path = path, Hash = hash, Text = "x" };
    }

    private TrustRecord Record(string hash, params string[]? permissions)
        => new() { Hash = hash, Path = "/p", ApprovedAt = DateTimeOffset.UnixEpoch, Permissions = permissions is { Length: > 0 } ? permissions : null };

    public void Dispose()
        => folder.Dispose();

    [Fact]
    public void AnUnknownModuleNeedsApproval()
    {
        TrustDecision decision = Evaluator.Evaluate([Module("a.ctrl")], null, new HashSet<string>());
        Assert.True(decision.NeedsApproval);
        Assert.Contains("not trusted", decision.Reason);
        Assert.False(decision.Modules[0].IsTrusted);
        Assert.Null(decision.Ceiling);
    }

    [Fact]
    public void AKnownHashIsTrusted()
    {
        store.Setup(candidate => candidate.Find("aa")).Returns(Record("aa"));
        TrustDecision decision = Evaluator.Evaluate([Module("a.ctrl")], null, new HashSet<string>());
        Assert.False(decision.NeedsApproval);
        Assert.True(decision.Modules[0].IsTrusted);
        Assert.Null(decision.Ceiling);
    }

    [Fact]
    public void TrustIsNeverTransitive()
    {
        store.Setup(candidate => candidate.Find("main")).Returns(Record("main"));
        TrustDecision decision = Evaluator.Evaluate([Module("lib.ctrl", "lib"), Module("main.ctrl", "main")], null, new HashSet<string>());
        Assert.True(decision.NeedsApproval);
        Assert.Equal([false, true], decision.Modules.Select(module => module.IsTrusted));
    }

    [Fact]
    public void ScriptsOfASystemFolderAreSystemScripts()
    {
        store.SetupGet(candidate => candidate.Directories).Returns([new TrustedDirectory { Path = folder.Path, MaximumPermissions = ["Network"], IsSystem = true }]);
        TrustDecision decision = Evaluator.Evaluate([Module("lib.ctrl", "lib"), Module("main.ctrl", "main")], null, new HashSet<string>());
        Assert.False(decision.NeedsApproval);
        Assert.True(decision.IsSystem);
    }

    [Fact]
    public void AScriptTrustedByFolderOrHashAloneIsNotASystemScript()
    {
        store.SetupGet(candidate => candidate.Directories).Returns([new TrustedDirectory { Path = folder.Path, MaximumPermissions = ["Network"] }]);
        Assert.False(Evaluator.Evaluate([Module("a.ctrl")], null, new HashSet<string>()).IsSystem);
        store.SetupGet(candidate => candidate.Directories).Returns([]);
        store.Setup(candidate => candidate.Find("aa")).Returns(Record("aa"));
        Assert.False(Evaluator.Evaluate([Module("b.ctrl")], null, new HashSet<string>()).IsSystem);
    }

    [Fact]
    public void AModuleInATrustedDirectoryIsTrustedWithItsCeiling()
    {
        store.SetupGet(candidate => candidate.Directories).Returns([new TrustedDirectory { Path = folder.Path, MaximumPermissions = ["Network"] }]);
        TrustDecision decision = Evaluator.Evaluate([Module("a.ctrl")], null, new HashSet<string>());
        Assert.False(decision.NeedsApproval);
        Assert.Equal(["Network"], decision.Ceiling!);
    }

    [Fact]
    public void ADeclaredSetWithinTheCeilingNeedsNoApproval()
    {
        store.SetupGet(candidate => candidate.Directories).Returns([new TrustedDirectory { Path = folder.Path, MaximumPermissions = ["Network", "ReadFiles"] }]);
        Assert.False(Evaluator.Evaluate([Module("a.ctrl")], ["Network"], new HashSet<string>()).NeedsApproval);
    }

    [Fact]
    public void ADeclaredSetBeyondTheCeilingNeedsApproval()
    {
        store.SetupGet(candidate => candidate.Directories).Returns([new TrustedDirectory { Path = folder.Path, MaximumPermissions = ["Network"] }]);
        TrustDecision decision = Evaluator.Evaluate([Module("a.ctrl")], ["Network", "Shell"], new HashSet<string>());
        Assert.True(decision.NeedsApproval);
        Assert.Contains("Shell", decision.Reason);
    }

    [Fact]
    public void AHashApprovalLiftsTheCeiling()
    {
        store.SetupGet(candidate => candidate.Directories).Returns([new TrustedDirectory { Path = folder.Path, MaximumPermissions = ["Network"] }]);
        store.Setup(candidate => candidate.Find("aa")).Returns(Record("aa"));
        TrustDecision decision = Evaluator.Evaluate([Module("a.ctrl")], ["Shell"], new HashSet<string>());
        Assert.False(decision.NeedsApproval);
        Assert.Null(decision.Ceiling);
    }

    [Fact]
    public void AModuleInAGroupWritableFolderIsNotTrustedByDirectory()
    {
        store.SetupGet(candidate => candidate.Directories).Returns([new TrustedDirectory { Path = folder.Path, MaximumPermissions = ["Network"] }]);
        Assert.True(Evaluator.Evaluate([Module("a.ctrl", writable: true)], null, new HashSet<string>()).NeedsApproval);
    }

    [Fact]
    public void AGroupWritableModuleIsStillTrustedByHash()
    {
        store.Setup(candidate => candidate.Find("aa")).Returns(Record("aa"));
        Assert.False(Evaluator.Evaluate([Module("a.ctrl", writable: true)], null, new HashSet<string>()).NeedsApproval);
    }

    [Fact]
    public void ExtraPermissionsNeedApprovalUnlessAlreadyApproved()
    {
        store.Setup(candidate => candidate.Find("aa")).Returns(Record("aa"));
        Assert.True(Evaluator.Evaluate([Module("a.ctrl")], null, new HashSet<string> { "Power" }).NeedsApproval);
        store.Setup(candidate => candidate.Find("aa")).Returns(Record("aa", "Power"));
        Assert.False(Evaluator.Evaluate([Module("a.ctrl")], null, new HashSet<string> { "Power" }).NeedsApproval);
    }

    [Fact]
    public void ExtraPermissionsInsideTheCeilingNeedNoApproval()
    {
        store.SetupGet(candidate => candidate.Directories).Returns([new TrustedDirectory { Path = folder.Path, MaximumPermissions = ["Power"] }]);
        Assert.False(Evaluator.Evaluate([Module("a.ctrl")], null, new HashSet<string> { "Power" }).NeedsApproval);
    }

    [Fact]
    public async Task ApproveRecordsEveryUntrustedModuleAndTheEntry()
    {
        string library = Module("lib.ctrl", "lib").Path;
        string entry = Module("main.ctrl", "main").Path;
        TrustDecision decision = new() { Modules = [new ApprovalModule { Path = library, Hash = "lib", IsTrusted = false }, new ApprovalModule { Path = entry, Hash = "main", IsTrusted = false }], NeedsApproval = true };
        await Evaluator.Approve(decision, entry);
        Assert.Equal(["lib", "main"], added.Select(record => record.Hash));
        Assert.All(added, record => Assert.Equal(clock.Object.Now, record.ApprovedAt));
    }

    [Fact]
    public async Task ApproveSkipsTrustedImportsButAlwaysRecordsTheEntry()
    {
        TrustDecision decision = new() { Modules = [new ApprovalModule { Path = "/lib.ctrl", Hash = "lib", IsTrusted = true }, new ApprovalModule { Path = "/main.ctrl", Hash = "main", IsTrusted = true }], NeedsApproval = true };
        await Evaluator.Approve(decision, "/main.ctrl");
        Assert.Equal(["main"], added.Select(record => record.Hash));
    }

    [Fact]
    public async Task ApproveStoresTheExtraPermissionsOnTheEntry()
    {
        TrustDecision decision = new() { Modules = [new ApprovalModule { Path = "/main.ctrl", Hash = "main", IsTrusted = false }], NeedsApproval = true, Extra = new HashSet<string> { "Power", "Dbus" } };
        await Evaluator.Approve(decision, "/main.ctrl");
        Assert.Equal(["Dbus", "Power"], added.Single().Permissions);
    }
}
