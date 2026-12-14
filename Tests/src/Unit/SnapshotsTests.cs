namespace Markwardt.AutoSystem.Tests;

public sealed class SnapshotsTests : IDisposable
{
    private readonly TempFolder folder = new();
    private readonly Mock<IProcessRunner> runner = new();

    public SnapshotsTests()
        => File.WriteAllText(folder.File("snapshot"), string.Empty);

    public void Dispose()
        => folder.Dispose();

    private Snapshots Snapshots()
        => new(runner.Object, folder.File("snapshot"));

    private void Answer(string command, int code, string output, string error = "")
        => runner.Setup(item => item.Run("sudo", It.Is<IReadOnlyList<string>>(arguments => arguments[2] == command), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessResult(code, output, error));

    [Fact]
    public async Task SnapshotsAreReadFromTheProgramNewestFirst()
    {
        Answer("list", 0, "100-1\t100\t\tbefore an update\n200-1\t200\ts1\tlarge work\nnot a line\n");
        IReadOnlyList<Snapshot> all = await Snapshots().List();
        Assert.Equal(["200-1", "100-1"], all.Select(snapshot => snapshot.Id));
        Assert.Equal(("s1", "large work", DateTimeOffset.FromUnixTimeSeconds(200)), (all[0].Session, all[0].Label, all[0].Taken));
        Assert.Null(all[1].Session);
    }

    [Fact]
    public async Task TakingAsksForTheLabelAndSession()
    {
        Answer("take", 0, "200-1\t200\ts1\tlarge work\n");
        Assert.Equal("200-1", (await Snapshots().Take("large\nwork", "s1"))!.Id);
        runner.Verify(item => item.Run("sudo", It.Is<IReadOnlyList<string>>(arguments => arguments.SequenceEqual(new[] { "-n", folder.File("snapshot"), "take", "large work", "s1" })), null, It.IsAny<CancellationToken>()));

        Answer("take", 1, string.Empty, "not btrfs");
        Assert.Null(await Snapshots().Take("x"));
    }

    [Fact]
    public async Task FailuresOfChangesAndRestoreAreReported()
    {
        Answer("changes", 0, "installed htop 3\n");
        Assert.Equal("installed htop 3", await Snapshots().Changes("200-1"));
        Answer("restore", 1, string.Empty, "There is no snapshot '9'.\n");
        InvalidOperationException failure = await Assert.ThrowsAsync<InvalidOperationException>(() => Snapshots().Restore("9"));
        Assert.Equal("There is no snapshot '9'.", failure.Message);
    }

    [Fact]
    public async Task ASystemWithoutTheProgramHasNoSnapshots()
    {
        Snapshots none = new(runner.Object, folder.File("missing"));
        Assert.Null(await none.Take("x"));
        Assert.Empty(await none.List());
        runner.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("API Error: 429 rate_limit_error", "limit")]
    [InlineData("Claude usage limit reached", "limit")]
    [InlineData("401 Unauthorized: please run /login", "signin")]
    [InlineData("OAuth token has expired", "signin")]
    [InlineData("getaddrinfo ENOTFOUND api.anthropic.com", "offline")]
    [InlineData("fetch failed: connection refused", "offline")]
    [InlineData("the tool wrote nonsense", null)]
    [InlineData("", null)]
    public void FailuresAreSortedByWhatTheUserCanDo(string message, string? reason)
        => Assert.Equal(reason, new FailureReasons().Of(message));
}
