namespace Markwardt.ControlScript.Tests;

public sealed class TestReportTests
{
    [Fact]
    public void AnEmptyReportPasses()
    {
        TestReport report = new() { File = "/a.ctrl", Results = [] };

        Assert.True(report.Passed);
        Assert.Equal(0, report.Failed);
    }

    [Fact]
    public void FailuresAreCounted()
    {
        TestReport report = new() { File = "/a.ctrl", Results = [new TestOutcome { Name = "A", Passed = true }, new TestOutcome { Name = "B", Passed = false }, new TestOutcome { Name = "C", Passed = false }] };

        Assert.False(report.Passed);
        Assert.Equal(2, report.Failed);
    }

    [Fact]
    public void RequestsHaveSensibleDefaults()
    {
        TestRunRequest request = new() { File = "/a.ctrl" };

        Assert.Null(request.Filter);
        Assert.False(request.Live);
        Assert.Equal(TimeSpan.FromSeconds(60), request.WallTimeout);
        Assert.Equal(TimeSpan.FromHours(24), request.VirtualTimeout);
        Assert.Null(request.ScreenshotDirectory);
        Assert.Null(request.WorkingDirectory);
    }

    [Fact]
    public void OutcomesDefaultToNoScreenshots()
    {
        TestOutcome outcome = new() { Name = "A", Passed = true };

        Assert.Empty(outcome.Screenshots);
        Assert.Null(outcome.Screenshot);
        Assert.Null(outcome.Kind);
        Assert.Equal(TimeSpan.Zero, outcome.Duration);
    }

    [Fact]
    public async Task AutomaticApprovalApprovesEverything()
        => Assert.True(await new AutomaticApproval().Ask(new ApprovalRequest { File = "/a.ctrl", Modules = [], Reason = "r" }));

    [Fact]
    public void TestFoldersLiveUnderTheRoot()
    {
        TestRuntimeFolders folders = new("/tmp/x");

        Assert.All(new[] { folders.HomeDirectory, folders.ConfigurationHome, folders.DataHome, folders.CacheHome, folders.StateHome }, path => Assert.StartsWith("/tmp/x/", path));
        Assert.All(folders.RuntimeDirectories, path => Assert.StartsWith("/tmp/x/", path));
        Assert.Empty(folders.TrustedDirectories);
    }

    [Fact]
    public void TestFoldersAreDistinct()
    {
        TestRuntimeFolders folders = new("/tmp/x");

        string[] all = [folders.HomeDirectory, folders.ConfigurationHome, folders.DataHome, folders.CacheHome, folders.StateHome];

        Assert.Equal(all.Length, all.Distinct().Count());
    }

    [Fact]
    public async Task TheSharedHostProviderDoesNotDisposeTheInnerOne()
    {
        Mock<IWindowHostProvider> inner = new();
        SharedWindowHostProvider shared = new(inner.Object);

        await shared.DisposeAsync();

        inner.Verify(item => item.DisposeAsync(), Times.Never);
    }

    [Fact]
    public void TheSharedHostProviderForwardsHostsAndServices()
    {
        Mock<IWindowHostProvider> inner = new();
        Mock<IWindowHost> host = new();
        inner.Setup(item => item.Get(true)).Returns(host.Object);
        GuiServices services = new();
        inner.SetupGet(item => item.Services).Returns(services);
        SharedWindowHostProvider shared = new(inner.Object);

        Assert.Same(host.Object, shared.Get(true));
        Assert.Same(services, shared.Services);
    }
}
