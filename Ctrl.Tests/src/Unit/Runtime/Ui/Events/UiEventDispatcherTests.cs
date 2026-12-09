namespace Markwardt.ControlScript.Tests;

public sealed class UiEventDispatcherTests : IAsyncLifetime
{
    public UiEventDispatcherTests()
        => window.SetupGet(mock => mock.Root).Returns(root);

    private readonly InstanceScheduler scheduler = new();
    private readonly Mock<IUiErrorSink> errors = new();
    private readonly Mock<IWindowInstance> window = new();
    private readonly SceneNode root = new("window", SceneWidgetKind.Window);

    public Task InitializeAsync()
        => Task.CompletedTask;

    public async Task DisposeAsync()
        => await scheduler.Shutdown(TimeSpan.FromSeconds(1));

    private SceneNode Child(string key, SceneNode? parent = null)
    {
        SceneNode node = new(key, SceneWidgetKind.Button);
        (parent ?? root).AddChild(node);
        return node;
    }

    private NodeBehavior Behavior(SceneNode node, params (string Event, Func<ValueTask<ScriptValue>> Body)[] handlers)
    {
        NodeBehavior behavior = new(node, null, new Mock<IScriptScope>().Object);
        foreach ((string name, Func<ValueTask<ScriptValue>> body) in handlers)
        {
            Mock<IScriptCallable> handler = new();
            handler.Setup(mock => mock.Invoke(It.IsAny<CallArguments>(), It.IsAny<CancellationToken>())).Returns<CallArguments, CancellationToken>((_, _) => body());
            behavior.AddHandler(name, handler.Object);
        }

        window.Setup(mock => mock.FindBehavior(node)).Returns(behavior);
        return behavior;
    }

    [Fact]
    public async Task NoHandlerStartsNoTask()
    {
        UiEventDispatcher dispatcher = new(scheduler, errors.Object);
        SceneNode node = Child("a");

        UiEvent? raised = dispatcher.Raise(window.Object, node, "Click", []);

        Assert.Null(raised);
        await scheduler.Settle();
        Assert.Equal(0, scheduler.LiveTaskCount);
    }

    [Fact]
    public async Task AHandlerRunsAsASchedulerTask()
    {
        UiEventDispatcher dispatcher = new(scheduler, errors.Object);
        SceneNode node = Child("a");
        int ran = 0;
        Behavior(node, ("Click", () =>
        {
            ran++;
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        }
        ));

        UiEvent? raised = dispatcher.Raise(window.Object, node, "Click", []);
        await scheduler.Settle();

        Assert.NotNull(raised);
        Assert.Equal(1, ran);
    }

    [Fact]
    public async Task ClickBubblesFromTheTargetToItsAncestors()
    {
        UiEventDispatcher dispatcher = new(scheduler, errors.Object);
        SceneNode parent = Child("p");
        SceneNode node = Child("a", parent);
        List<string> order = [];
        Behavior(node, ("Click", () =>
        {
            order.Add("node");
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        }
        ));
        Behavior(parent, ("Click", () =>
        {
            order.Add("parent");
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        }
        ));

        dispatcher.Raise(window.Object, node, "Click", []);
        await scheduler.Settle();

        Assert.Equal(["node", "parent"], order);
    }

    [Fact]
    public async Task NonBubblingEventsStayOnTheTarget()
    {
        UiEventDispatcher dispatcher = new(scheduler, errors.Object);
        SceneNode parent = Child("p");
        SceneNode node = Child("a", parent);
        int parentRan = 0;
        Behavior(parent, ("GotFocus", () =>
        {
            parentRan++;
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        }
        ));
        Behavior(node, ("GotFocus", () => ValueTask.FromResult<ScriptValue>(NullValue.Instance)));

        dispatcher.Raise(window.Object, node, "GotFocus", []);
        await scheduler.Settle();

        Assert.Equal(0, parentRan);
    }

    [Fact]
    public async Task BeforeRunsFirstInTheSameTask()
    {
        UiEventDispatcher dispatcher = new(scheduler, errors.Object);
        SceneNode node = Child("a");
        List<string> order = [];
        Behavior(node, ("Change", () =>
        {
            order.Add("handler");
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        }
        ));

        dispatcher.Raise(window.Object, node, "Change", [], _ =>
        {
            order.Add("before");
            return ValueTask.CompletedTask;
        });
        await scheduler.Settle();

        Assert.Equal(["before", "handler"], order);
    }

    [Fact]
    public async Task BeforeRunsEvenWithoutHandlers()
    {
        UiEventDispatcher dispatcher = new(scheduler, errors.Object);
        SceneNode node = Child("a");
        int ran = 0;

        UiEvent? raised = dispatcher.Raise(window.Object, node, "Change", [], _ =>
        {
            ran++;
            return ValueTask.CompletedTask;
        });
        await scheduler.Settle();

        Assert.NotNull(raised);
        Assert.Equal(1, ran);
    }

    [Fact]
    public async Task ErrorsInAHandlerGoToTheSinkAndTheTaskCompletes()
    {
        UiEventDispatcher dispatcher = new(scheduler, errors.Object);
        SceneNode node = Child("a");
        Behavior(node, ("Click", () => throw ScriptException.ValueError("boom")));

        dispatcher.Raise(window.Object, node, "Click", []);
        await scheduler.Settle();

        errors.Verify(mock => mock.Report(It.Is<string>(name => name.Contains("Click", StringComparison.Ordinal)), It.Is<Exception>(error => error.Message.Contains("boom", StringComparison.Ordinal) || error is ScriptException), window.Object), Times.Once);
    }

    [Fact]
    public async Task ErrorsInAHandlerShowANoticeOnTheOwningWindow()
    {
        UiEventDispatcher dispatcher = new(scheduler, errors.Object);
        SceneNode node = Child("a");
        Behavior(node, ("Click", () => throw ScriptException.ValueError("boom")));

        dispatcher.Raise(window.Object, node, "Click", []);
        await scheduler.Settle();

        window.Verify(mock => mock.ShowNotice(It.Is<string>(source => source.Contains("Click", StringComparison.Ordinal)), "boom"), Times.Once);
    }

    [Fact]
    public async Task HandlersThatSucceedShowNoNotice()
    {
        UiEventDispatcher dispatcher = new(scheduler, errors.Object);
        SceneNode node = Child("a");
        Behavior(node, ("Click", () => ValueTask.FromResult<ScriptValue>(NullValue.Instance)));

        dispatcher.Raise(window.Object, node, "Click", []);
        await scheduler.Settle();

        window.Verify(mock => mock.ShowNotice(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task CancelledWorkShowsNoNotice()
    {
        UiEventDispatcher dispatcher = new(scheduler, errors.Object);

        TaskHandle task = dispatcher.Start("custom", window.Object, _ => throw ScriptException.CancelledError("cancelled"));
        await Assert.ThrowsAsync<ScriptException>(async () => await task.Wait());

        window.Verify(mock => mock.ShowNotice(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task BubblingStopsAtANodeThatStopsBubbling()
    {
        UiEventDispatcher dispatcher = new(scheduler, errors.Object);
        SceneNode parent = Child("parent");
        SceneNode child = Child("child", parent);
        List<string> calls = [];
        Behavior(parent, ("Click", () =>
        {
            calls.Add("parent");
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        }
        ));
        NodeBehavior stopping = new(child, null, new Mock<IScriptScope>().Object) { StopsBubbling = true };
        Mock<IScriptCallable> handler = new();
        handler.Setup(mock => mock.Invoke(It.IsAny<CallArguments>(), It.IsAny<CancellationToken>())).Returns(() =>
        {
            calls.Add("child");
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        });
        stopping.AddHandler("Click", handler.Object);
        window.Setup(mock => mock.FindBehavior(child)).Returns(stopping);

        dispatcher.Raise(window.Object, child, "Click", []);
        await scheduler.Settle();

        Assert.Equal(["child"], calls);
    }

    [Fact]
    public async Task BubblingContinuesPastNodesThatDoNotStopIt()
    {
        UiEventDispatcher dispatcher = new(scheduler, errors.Object);
        SceneNode parent = Child("parent");
        SceneNode child = Child("child", parent);
        List<string> calls = [];
        Behavior(parent, ("Click", () =>
        {
            calls.Add("parent");
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        }
        ));
        Behavior(child, ("Click", () =>
        {
            calls.Add("child");
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        }
        ));

        dispatcher.Raise(window.Object, child, "Click", []);
        await scheduler.Settle();

        Assert.Equal(["child", "parent"], calls);
    }

    [Fact]
    public async Task StartRunsWorkAsATaskAndReportsScriptErrors()
    {
        UiEventDispatcher dispatcher = new(scheduler, errors.Object);

        TaskHandle task = dispatcher.Start("custom", window.Object, _ => throw ScriptException.TypeError("bad"));
        await task.Wait();

        errors.Verify(mock => mock.Report("custom", It.IsAny<Exception>(), window.Object), Times.Once);
    }

    [Fact]
    public async Task StartDoesNotReportCancellation()
    {
        UiEventDispatcher dispatcher = new(scheduler, errors.Object);

        TaskHandle task = dispatcher.Start("custom", null, _ => throw ScriptException.CancelledError("cancelled"));
        await Assert.ThrowsAsync<ScriptException>(async () => await task.Wait());

        errors.Verify(mock => mock.Report(It.IsAny<string>(), It.IsAny<Exception>(), It.IsAny<IWindowInstance?>()), Times.Never);
    }

    [Fact]
    public async Task TheInstanceIsEnteredAroundEveryHandlerTask()
    {
        int entered = 0;
        int left = 0;
        UiEventDispatcher dispatcher = new(scheduler, errors.Object, () =>
        {
            entered++;
            return new ActionDisposable(() => left++);
        });

        TaskHandle task = dispatcher.Start("custom", null, _ => ValueTask.CompletedTask);
        await task.Wait();

        Assert.Equal(1, entered);
        Assert.Equal(1, left);
    }

    [Fact]
    public async Task RaiseAndWaitWithoutHandlersReturnsAnUncancelledEvent()
    {
        UiEventDispatcher dispatcher = new(scheduler, errors.Object);

        UiEvent closing = await dispatcher.RaiseAndWait(window.Object, "Close", []);

        Assert.False(closing.IsCancelled);
    }

    [Fact]
    public async Task RaiseAndWaitRunsTheHandlersAndWaitsForThem()
    {
        UiEventDispatcher dispatcher = new(scheduler, errors.Object);
        int ran = 0;
        Behavior(root, ("Close", async () =>
        {
            await Task.Delay(20);
            ran++;
            return NullValue.Instance;
        }
        ));

        UiEvent? closing = null;
        TaskHandle task = scheduler.Start(async _ =>
        {
            closing = await dispatcher.RaiseAndWait(window.Object, "Close", []);
            return NullValue.Instance;
        });
        await task.Wait();

        Assert.Equal(1, ran);
        Assert.NotNull(closing);
    }
}
