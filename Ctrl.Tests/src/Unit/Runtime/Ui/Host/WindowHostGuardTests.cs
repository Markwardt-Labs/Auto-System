namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class WindowHostGuardTests : IAsyncLifetime
{
    public WindowHostGuardTests()
    {
        platform.SetupGet(mock => mock.IsHeadless).Returns(true);
        platform.Setup(mock => mock.CreateWindow(It.IsAny<PlatformWindowOptions>())).Returns(new Mock<IPlatformWindow>().Object);
        window.SetupGet(mock => mock.Updates).Returns(updates.Object);
        window.SetupGet(mock => mock.Root).Returns(new SceneNode("window", SceneWidgetKind.Window));
        window.SetupGet(mock => mock.Behaviors).Returns([]);
        Mock<IWindowController.IFactory> controllers = new();
        controllers.Setup(mock => mock.Create(It.IsAny<IPlatform>(), It.IsAny<IPlatformWindow>(), It.IsAny<SceneNode>(), It.IsAny<IWindowObserver>())).Returns(controller.Object);
        host = new WindowHost(platform.Object, controllers.Object) { Log = logged.Enqueue };
    }

    private readonly Mock<IPlatform> platform = new();
    private readonly Mock<IWindowInstance> window = new();
    private readonly Mock<ISceneUpdateQueue> updates = new();
    private readonly Mock<IWindowController> controller = new();
    private readonly Mock<IInstanceScheduler> scheduler = new();
    private readonly ConcurrentQueue<string> logged = new();
    private readonly WindowHost host;

    public Task InitializeAsync()
    {
        host.Start();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await host.Stop();
        host.Dispose();
    }

    private async Task Open()
        => await host.Open(window.Object, scheduler.Object, new Mock<IWindowObserver>().Object, new Mock<IUiThemeService> { DefaultValue = DefaultValue.Mock }.Object, new PlatformWindowOptions { Title = "t", Width = 10, Height = 10 });

    [Fact]
    public async Task AViewThatFailsToRenderIsReportedOnceAndRetriedSlowly()
    {
        int ticks = 0;
        controller.Setup(mock => mock.Tick()).Returns(() =>
        {
            Interlocked.Increment(ref ticks);
            throw new InvalidOperationException("broken");
        });
        await Open();
        await Task.Delay(500);

        Assert.True(host.IsRunning);
        Assert.InRange(Volatile.Read(ref ticks), 1, 6);
        window.Verify(mock => mock.RecordError("render", It.IsAny<Exception>()), Times.Once);
        scheduler.Verify(mock => mock.ReportFailure("render", It.IsAny<Exception>()), Times.Once);
        Assert.Equal(1, await host.Invoke(() => 1));
    }

    [Fact]
    public async Task APostedActionThatThrowsIsLoggedAndTheLoopGoesOn()
    {
        host.Post(() => throw new InvalidOperationException("posted"));

        Assert.Equal(1, await host.Invoke(() => 1));
        Assert.Contains("posted", Assert.Single(logged));
    }

    [Fact]
    public async Task AFailingSceneUpdateIsReportedToItsInstance()
    {
        int pending = 1;
        updates.SetupGet(mock => mock.Pending).Returns(() => Volatile.Read(ref pending));
        updates.Setup(mock => mock.Drain()).Returns(() =>
        {
            Volatile.Write(ref pending, 0);
            throw new InvalidOperationException("update");
        });
        await Open();
        await host.Flush();
        await host.Flush();

        scheduler.Verify(mock => mock.ReportFailure("ui update", It.IsAny<Exception>()), Times.Once);
        Assert.True(host.IsRunning);
    }
}
