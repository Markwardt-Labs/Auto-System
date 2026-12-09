namespace Markwardt.AutoSystem.Tests;

public sealed class DesktopStateTests
{
    private static WindowInfo Window(int id, string output = "DP-1", WindowRole role = WindowRole.Normal, bool focused = false)
        => new() { Id = id, Title = $"w{id}", Output = output, Role = role, Focused = focused };

    private static (DesktopState State, Mock<ICompositorClient> Client) Create(params WindowInfo[] windows)
    {
        Mock<ICompositorClient> client = new();
        client.Setup(c => c.Connect(It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        client.Setup(c => c.Subscribe(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        client.Setup(c => c.Hello(It.IsAny<CancellationToken>())).ReturnsAsync(new CompositorHello("wayland-0", ":0", "/t", DesktopMode.Control, false));
        client.Setup(c => c.GetMode(It.IsAny<CancellationToken>())).ReturnsAsync(DesktopMode.Control);
        client.Setup(c => c.ListWindows(It.IsAny<CancellationToken>())).ReturnsAsync(windows);
        client.Setup(c => c.ListOutputs(It.IsAny<CancellationToken>())).ReturnsAsync([new OutputInfo { Name = "DP-1", Primary = true }]);
        return (new DesktopState(client.Object), client);
    }

    [Fact]
    public async Task StartLoadsApplicationsOutputsAndTheGreeting()
    {
        (DesktopState state, _) = Create(Window(1), Window(2, role: WindowRole.Control), Window(3, role: WindowRole.Overview));
        await state.Start("/sock");
        Assert.Equal([1], state.Applications.Select(w => w.Id));
        Assert.Equal("wayland-0", state.Hello?.WaylandDisplay);
        Assert.Equal("DP-1", Assert.Single(state.Outputs).Name);
        Assert.Equal(DesktopMode.Control, state.Mode);
    }

    [Fact]
    public async Task EventsKeepTheWindowListCurrent()
    {
        (DesktopState state, Mock<ICompositorClient> client) = Create(Window(1));
        await state.Start("/sock");
        int changes = 0;
        state.Changed += () => changes++;

        client.Raise(c => c.EventReceived += null, new WindowOpenedEvent(Window(2)));
        Assert.Equal([2, 1], state.Applications.Select(w => w.Id));
        client.Raise(c => c.EventReceived += null, new FocusChangedEvent(1));
        Assert.Equal([1, 2], state.Applications.Select(w => w.Id));
        Assert.True(state.Applications[0].Focused);
        client.Raise(c => c.EventReceived += null, new WindowChangedEvent(Window(2) with { Title = "renamed" }));
        Assert.Equal("renamed", state.Applications.Single(w => w.Id == 2).Title);
        client.Raise(c => c.EventReceived += null, new ModeChangedEvent(DesktopMode.Overview, 1));
        Assert.Equal(DesktopMode.Overview, state.Mode);
        client.Raise(c => c.EventReceived += null, new WindowClosedEvent(1));
        Assert.Equal([2], state.Applications.Select(w => w.Id));
        Assert.True(changes >= 5);
    }

    [Fact]
    public async Task ThumbnailEventsAreForwarded()
    {
        (DesktopState state, Mock<ICompositorClient> client) = Create();
        await state.Start("/sock");
        ThumbnailEvent? seen = null;
        state.ThumbnailUpdated += e => seen = e;
        client.Raise(c => c.EventReceived += null, new ThumbnailEvent(4, 2, "/p"));
        Assert.Equal(4, seen?.WindowId);
    }

    [Fact]
    public async Task AnOutputChangeReloadsTheOutputs()
    {
        (DesktopState state, Mock<ICompositorClient> client) = Create();
        await state.Start("/sock");
        client.Setup(c => c.ListOutputs(It.IsAny<CancellationToken>())).ReturnsAsync([new OutputInfo { Name = "A" }, new OutputInfo { Name = "B" }]);
        client.Raise(c => c.EventReceived += null, new OutputsChangedEvent());
        for (int i = 0; i < 50 && state.Outputs.Count != 2; i++)
        {
            await Task.Delay(20);
        }

        Assert.Equal(2, state.Outputs.Count);
    }
}
