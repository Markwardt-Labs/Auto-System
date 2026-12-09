namespace Markwardt.ControlScript.Tests;

public sealed class TrustServiceTests : IDisposable
{
    public TrustServiceTests()
    {
        store.SetupGet(candidate => candidate.Records).Returns([]);
        store.SetupGet(candidate => candidate.Directories).Returns([]);
        store.Setup(candidate => candidate.IsAcceptableDirectory(It.IsAny<string>())).Returns(true);
        prompt.Setup(candidate => candidate.Ask(It.IsAny<ApprovalRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
    }

    private readonly TemporaryFolder folder = new();
    private readonly Mock<ITrustStore> store = new();
    private readonly Mock<ITrustEvaluator> evaluator = new();
    private readonly Mock<IApprovalPrompt> prompt = new();
    private readonly IPermissionCatalog catalog = new PermissionCatalog();

    private ITrustService Service(bool headless = false)
        => new TrustService(store.Object, evaluator.Object, prompt.Object, catalog, new SystemPathContext(), headless);

    private void Decide(bool needs)
        => evaluator.Setup(candidate => candidate.Evaluate(It.IsAny<IReadOnlyList<ModuleSnapshot>>(), It.IsAny<IReadOnlyList<string>?>(), It.IsAny<IReadOnlySet<string>>()))
            .Returns<IReadOnlyList<ModuleSnapshot>, IReadOnlyList<string>?, IReadOnlySet<string>>((modules, _, _) => new TrustDecision { Modules = [.. modules.Select(module => new ApprovalModule { Path = module.Path, Hash = module.Hash, IsTrusted = !needs })], NeedsApproval = needs, Reason = "why" });

    public void Dispose()
        => folder.Dispose();

    [Fact]
    public void ListAndDirectoriesComeFromTheStore()
    {
        TrustRecord record = new() { Hash = "h", Path = "/p", ApprovedAt = DateTimeOffset.UnixEpoch };
        TrustedDirectory directory = new() { Path = "/d", MaximumPermissions = [] };
        store.SetupGet(candidate => candidate.Records).Returns([record]);
        store.SetupGet(candidate => candidate.Directories).Returns([directory]);
        Assert.Equal([record], Service().List());
        Assert.Equal([directory], Service().Directories());
    }

    [Fact]
    public async Task RemoveDelegatesToTheStore()
    {
        store.Setup(candidate => candidate.Remove("abc", It.IsAny<CancellationToken>())).ReturnsAsync(2);
        Assert.Equal(2, await Service().Remove("abc"));
    }

    [Fact]
    public async Task AddingAMissingFileIsNotFound()
    {
        InstanceStartException failure = await Assert.ThrowsAsync<InstanceStartException>(async () => await Service().Add(folder.Combine("missing.ctrl")));
        Assert.Equal(InstanceStartFailure.NotFound, failure.Failure);
    }

    [Fact]
    public async Task AddingATrustedFileAsksNothing()
    {
        Decide(false);
        string file = folder.Write("a.ctrl", "let x = 1\n");
        Assert.True(await Service().Add(file));
        prompt.Verify(candidate => candidate.Ask(It.IsAny<ApprovalRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AddingAnUntrustedFileAsksAndRecordsTheApproval()
    {
        Decide(true);
        string file = folder.Write("a.ctrl", "let x = 1\n");
        Assert.True(await Service().Add(file));
        prompt.Verify(candidate => candidate.Ask(It.Is<ApprovalRequest>(request => request.File == file && request.Reason == "why" && request.Modules.Count == 1 && request.Modules[0].Hash.Length == 64), It.IsAny<CancellationToken>()), Times.Once);
        evaluator.Verify(candidate => candidate.Approve(It.IsAny<TrustDecision>(), file, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ADeclinedRequestRecordsNothing()
    {
        Decide(true);
        prompt.Setup(candidate => candidate.Ask(It.IsAny<ApprovalRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        string file = folder.Write("a.ctrl", "let x = 1\n");
        Assert.False(await Service().Add(file));
        evaluator.Verify(candidate => candidate.Approve(It.IsAny<TrustDecision>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AHeadlessRuntimeNeverAsks()
    {
        Decide(true);
        string file = folder.Write("a.ctrl", "let x = 1\n");
        Assert.False(await Service(true).Add(file));
        prompt.Verify(candidate => candidate.Ask(It.IsAny<ApprovalRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ImportsAreHashedAndListedWithTheEntryLast()
    {
        Decide(true);
        folder.Write("lib.ctrl", "function Lib() => 1\n");
        string file = folder.Write("main.ctrl", "import \"lib.ctrl\"\n\nfunction Main() => Lib()\n");
        await Service().Add(file);
        prompt.Verify(candidate => candidate.Ask(It.Is<ApprovalRequest>(request => request.Modules.Count == 2 && request.Modules[0].Path.EndsWith("lib.ctrl", StringComparison.Ordinal) && request.Modules[1].Path.EndsWith("main.ctrl", StringComparison.Ordinal)), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AddingADirectoryAsksAndStoresItWithTheDefaultCeiling()
    {
        string directory = folder.Combine("scripts");
        Directory.CreateDirectory(directory);
        Assert.True(await Service().Add(directory));
        store.Verify(candidate => candidate.AddDirectory(It.Is<TrustedDirectory>(entry => entry.Path == directory && entry.MaximumPermissions.Contains("Network")), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AUnsuitableDirectoryIsRefusedWithoutAsking()
    {
        store.Setup(candidate => candidate.IsAcceptableDirectory(It.IsAny<string>())).Returns(false);
        string directory = folder.Combine("scripts");
        Directory.CreateDirectory(directory);
        Assert.False(await Service().Add(directory));
        prompt.Verify(candidate => candidate.Ask(It.IsAny<ApprovalRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ADeclinedDirectoryIsNotAdded()
    {
        prompt.Setup(candidate => candidate.Ask(It.IsAny<ApprovalRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        string directory = folder.Combine("scripts");
        Directory.CreateDirectory(directory);
        Assert.False(await Service().Add(directory));
        store.Verify(candidate => candidate.AddDirectory(It.IsAny<TrustedDirectory>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AHeadlessRuntimeNeverTrustsADirectory()
    {
        string directory = folder.Combine("scripts");
        Directory.CreateDirectory(directory);
        Assert.False(await Service(true).Add(directory));
    }
}
