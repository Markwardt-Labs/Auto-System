namespace Markwardt.ControlScript.Tests;

public sealed class WindowRegistryTests
{
    public WindowRegistryTests()
        => scheduler.Setup(mock => mock.KeepAlive(It.IsAny<string>())).Returns(() =>
        {
            Mock<IDisposable> activity = new();
            activities.Add(activity);
            return activity.Object;
        });

    private readonly Mock<IInstanceScheduler> scheduler = new();
    private readonly List<Mock<IDisposable>> activities = [];

    private Mock<IWindowInstance> Window(string name = "MainWindow", bool focused = false)
    {
        Mock<IWindowInstance> window = new();
        string moduleFile = "/app/Main.ctrl";
        window.SetupGet(mock => mock.Definition).Returns(Definition(name, moduleFile));
        Mock<IWindowSurface> surface = new();
        surface.SetupGet(mock => mock.IsFocused).Returns(focused);
        window.SetupGet(mock => mock.Surface).Returns(surface.Object);
        return window;
    }

    private WindowDefinition Definition(string name, string path)
        => new()
        {
            Name = name,
            ModulePath = path,
            Scope = new Mock<IScriptScope>().Object,
            Span = default,
            Syntax = new WindowSyntax { Span = default, Name = name, Parameters = [], Items = [] },
        };

    [Fact]
    public void AddedWindowsAreListedInOrder()
    {
        WindowRegistry registry = new(scheduler.Object);
        IWindowInstance first = Window("A").Object;
        IWindowInstance second = Window("B").Object;

        registry.Add(first);
        registry.Add(second);

        Assert.Equal([first, second], registry.Windows);
    }

    [Fact]
    public void OpenedIsRaisedForEveryAddedWindow()
    {
        WindowRegistry registry = new(scheduler.Object);
        List<IWindowInstance> opened = [];
        registry.Opened += opened.Add;
        IWindowInstance window = Window().Object;

        registry.Add(window);

        Assert.Equal([window], opened);
    }

    [Fact]
    public void EveryOpenWindowHoldsASchedulerActivity()
    {
        WindowRegistry registry = new(scheduler.Object);
        IWindowInstance window = Window().Object;

        registry.Add(window);
        scheduler.Verify(mock => mock.KeepAlive(It.IsAny<string>()), Times.Once);
        activities[0].Verify(mock => mock.Dispose(), Times.Never);
        registry.Remove(window);

        activities[0].Verify(mock => mock.Dispose(), Times.Once);
    }

    [Fact]
    public void RemoveRaisesClosedOnceAndIgnoresUnknownWindows()
    {
        WindowRegistry registry = new(scheduler.Object);
        List<IWindowInstance> closed = [];
        registry.Closed += closed.Add;
        IWindowInstance window = Window().Object;
        registry.Add(window);

        registry.Remove(window);
        registry.Remove(window);
        registry.Remove(Window("Other").Object);

        Assert.Single(closed);
        Assert.Empty(registry.Windows);
    }

    [Fact]
    public void LastWindowClosedFiresWhenTheFinalWindowCloses()
    {
        WindowRegistry registry = new(scheduler.Object);
        List<WindowRegistryEvent> events = [];
        registry.LastWindowClosed += events.Add;
        IWindowInstance first = Window("A").Object;
        IWindowInstance second = Window("B").Object;
        registry.Add(first);
        registry.Add(second);

        registry.Remove(first);
        Assert.Empty(events);
        registry.Remove(second);

        WindowRegistryEvent closed = Assert.Single(events);
        Assert.Same(second, closed.Window);
        Assert.True(closed.ShouldStop);
    }

    [Fact]
    public void KeepAliveIsReportedInTheEventAndStopsShouldStop()
    {
        WindowRegistry registry = new(scheduler.Object) { KeepAlive = true };
        List<WindowRegistryEvent> events = [];
        registry.LastWindowClosed += events.Add;
        IWindowInstance window = Window().Object;
        registry.Add(window);

        registry.Remove(window);

        Assert.True(events[0].KeepAlive);
        Assert.False(events[0].ShouldStop);
    }

    [Fact]
    public void KeepAliveCanChangeBeforeTheLastWindowCloses()
    {
        WindowRegistry registry = new(scheduler.Object);
        List<WindowRegistryEvent> events = [];
        registry.LastWindowClosed += events.Add;
        IWindowInstance window = Window().Object;
        registry.Add(window);

        registry.KeepAlive = true;
        registry.Remove(window);

        Assert.True(events[0].KeepAlive);
    }

    [Fact]
    public void CurrentPrefersTheFocusedWindowThenTheLastOpened()
    {
        WindowRegistry registry = new(scheduler.Object);
        IWindowInstance first = Window("A", focused: true).Object;
        IWindowInstance second = Window("B").Object;
        registry.Add(first);
        registry.Add(second);

        Assert.Same(first, registry.Current);
        registry.Remove(first);
        Assert.Same(second, registry.Current);
    }

    [Fact]
    public void CurrentIsNullWithoutWindows()
        => Assert.Null(new WindowRegistry(scheduler.Object).Current);

    [Fact]
    public void WindowsIsASnapshot()
    {
        WindowRegistry registry = new(scheduler.Object);
        registry.Add(Window().Object);
        IReadOnlyList<IWindowInstance> snapshot = registry.Windows;

        registry.Add(Window("B").Object);

        Assert.Single(snapshot);
    }

    [Fact]
    public void WindowRegistryEventShouldStopIsTheOppositeOfKeepAlive()
    {
        Assert.True(new WindowRegistryEvent { Window = Window().Object, KeepAlive = false }.ShouldStop);
        Assert.False(new WindowRegistryEvent { Window = Window().Object, KeepAlive = true }.ShouldStop);
    }
}
