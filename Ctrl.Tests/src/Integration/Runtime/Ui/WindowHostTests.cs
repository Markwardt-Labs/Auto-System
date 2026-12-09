namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class WindowHostTests
{
    private readonly string counter = """
        state count = 0

        function Bump() => count += 1

        window MainWindow
          Column
            Text "Count {count}"
            Button "Bump" => Bump()
        """;

    [Fact]
    public async Task TheLoopRunsOnItsOwnThread()
    {
        await using UiHarness harness = await UiHarness.Script(counter);

        Assert.True(harness.Windows.IsRunning);
        Assert.False(harness.Windows.IsUiThread);
        int uiThread = await harness.Windows.Invoke(() => Environment.CurrentManagedThreadId);
        Assert.NotEqual(Environment.CurrentManagedThreadId, uiThread);
        Assert.True(await harness.Windows.Invoke(() => harness.Windows.IsUiThread));
    }

    [Fact]
    public async Task StartTwiceKeepsTheSameLoop()
    {
        await using UiHarness harness = await UiHarness.Script(counter);

        int first = await harness.Windows.Invoke(() => Environment.CurrentManagedThreadId);
        harness.Windows.Start();
        int second = await harness.Windows.Invoke(() => Environment.CurrentManagedThreadId);
        Assert.Equal(first, second);
    }

    [Fact]
    public async Task InvokePropagatesExceptionsToTheCaller()
    {
        await using UiHarness harness = await UiHarness.Script(counter);

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await harness.Windows.Invoke<int>(() => throw new InvalidOperationException("boom")));
    }

    [Fact]
    public async Task InvokeCanBeCancelled()
    {
        await using UiHarness harness = await UiHarness.Script(counter);
        using CancellationTokenSource source = new();
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await harness.Windows.Invoke(() => 1, source.Token));
    }

    [Fact]
    public async Task PostedWorkRunsInOrderOnTheUiThread()
    {
        await using UiHarness harness = await UiHarness.Script(counter);
        List<int> order = [];
        for (int index = 0; index < 20; index++)
        {
            int captured = index;
            harness.Windows.Post(() => order.Add(captured));
        }

        await harness.Windows.Flush();
        Assert.Equal(Enumerable.Range(0, 20), order);
    }

    [Fact]
    public async Task FlushCompletesAfterAWholeIteration()
    {
        await using UiHarness harness = await UiHarness.Script(counter);
        bool ran = false;
        harness.Windows.Post(() => ran = true);

        await harness.Windows.Flush();
        Assert.True(ran);
    }

    [Fact]
    public async Task ViewsListsTheOpenWindowsWithTheirControllers()
    {
        await using UiHarness harness = await UiHarness.Script(counter);

        WindowView view = Assert.Single(harness.Windows.Views);
        Assert.Same(harness.WindowInstance(), view.Window);
        Assert.Same(view, harness.Windows.Find(harness.WindowInstance()));
        Assert.Equal(300 + 340, view.Width);
    }

    [Fact]
    public async Task FindReturnsNullForAWindowThatIsNotShown()
    {
        await using UiHarness harness = await UiHarness.Script(counter);
        IWindowInstance window = harness.WindowInstance();
        await harness.Runtime.Windows.CloseAll();

        Assert.Null(harness.Windows.Find(window));
    }

    [Fact]
    public async Task ViewClosedIsRaisedWhenThePlatformClosesTheWindow()
    {
        await using UiHarness harness = await UiHarness.Script(counter);
        List<WindowView> closed = [];
        harness.Windows.ViewClosed += closed.Add;

        await harness.Inject(0, window => window.Close());
        await harness.Settle();

        Assert.Single(closed);
        Assert.Empty(harness.Windows.Views);
        Assert.Empty(harness.Runtime.Windows.Registry.Windows);
    }

    [Fact]
    public async Task OnlyChangedScenesAreRenderedAgain()
    {
        await using UiHarness harness = await UiHarness.Script(counter);
        await harness.Settle();
        int before = harness.Window().PresentCount;

        await harness.Settle();
        await harness.Windows.Flush();
        await harness.Windows.Flush();
        Assert.Equal(before, harness.Window().PresentCount);

        await harness.Click("BumpButton");
        await harness.Windows.Flush();
        Assert.True(harness.Window().PresentCount > before);
    }

    [Fact]
    public async Task AFreshWindowIsRenderedWithoutAnyInput()
    {
        await using UiHarness harness = await UiHarness.Script(counter);
        await harness.Settle();

        Assert.True(harness.Window().PresentCount >= 1);
    }

    [Fact]
    public async Task ScriptCallsMadeOutsideAnyEventStillReachTheScene()
    {
        await using UiHarness harness = await UiHarness.Script(counter);

        await harness.Call("Bump");
        await harness.Call("Bump");

        Assert.Contains(harness.WindowInstance().Root.Descendants(), node => node.Text == "Count 2");
    }

    [Fact]
    public async Task SettleWaitsForBothTheScriptsAndTheUi()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state count = 0

            window MainWindow
              Column
                Text "Count {count}"
                  Name: Shown
                Button "Many"
                  on Click
                    for index in 0..50
                      count += 1
            """);

        await harness.Click("ManyButton");
        Assert.Equal("Count 50", harness.Text("Shown"));
    }

    [Fact]
    public async Task AdvanceMovesTheOffscreenClockAndTicksTheWindows()
    {
        await using UiHarness harness = await UiHarness.Script(counter);
        double before = harness.Platform.NowMilliseconds;

        await harness.Windows.Advance(TimeSpan.FromMilliseconds(750));

        Assert.True(harness.Platform.NowMilliseconds >= before + 750);
    }

    [Fact]
    public async Task AdvanceMakesATooltipAppearAfterItsDelay()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Width: 300
              Height: 200
              Column
                Button "Hover me"
                  Tooltip: "Helpful tooltip text"
            """);

        await harness.Input(UiInputKind.Hover, "HoverMeButton");
        byte[] before = (await harness.Screenshot()).ToArray();
        await harness.Windows.Advance(TimeSpan.FromSeconds(2));
        byte[] after = (await harness.Screenshot()).ToArray();
        Assert.False(before.AsSpan().SequenceEqual(after));
    }

    [Fact]
    public async Task StopClosesEveryWindowAndEndsTheLoop()
    {
        await using UiHarness harness = await UiHarness.Script(counter);
        IOffscreenWindow window = harness.Window();

        await harness.Windows.Stop();

        Assert.False(harness.Windows.IsRunning);
        Assert.True(window.IsClosed);
        Assert.Empty(harness.Windows.Views);
    }

    [Fact]
    public async Task StopTwiceIsHarmless()
    {
        await using UiHarness harness = await UiHarness.Script(counter);

        await harness.Windows.Stop();
        await harness.Windows.Stop();
        Assert.False(harness.Windows.IsRunning);
    }

    [Fact]
    public async Task TheHostCanRunAgainAfterAStop()
    {
        await using UiHarness harness = await UiHarness.Script(counter);

        await harness.Windows.Stop();
        harness.Windows.Start();
        Assert.Equal(1, await harness.Windows.Invoke(() => 1));
    }

    [Fact]
    public async Task WakeDoesNotThrowAndTheLoopKeepsServing()
    {
        await using UiHarness harness = await UiHarness.Script(counter);

        for (int index = 0; index < 50; index++)
        {
            harness.Windows.Wake();
        }

        Assert.Equal(7, await harness.Windows.Invoke(() => 7));
    }

    [Fact]
    public async Task ManyWindowsAreServedByOneLoop()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window Editor(label: String = "x") hidden
              Column
                Text label

            window MainWindow
              Column
                Button "Open" => Editor.Open("another")
            """);

        for (int index = 0; index < 8; index++)
        {
            await harness.Click("OpenButton");
        }

        Assert.Equal(9, harness.Windows.Views.Count);
        Assert.Equal(9, harness.Platform.OffscreenWindows.Count);
    }

    [Fact]
    public async Task SceneUpdatesFromTheScriptNeverTouchTheSceneOffTheUiThread()
    {
        await using UiHarness harness = await UiHarness.Script(counter);
        SceneNode text = harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.Text);

        harness.WindowInstance().Updates.IsAttached = true;
        bool queued = false;
        harness.WindowInstance().Updates.Post(() => queued = harness.Windows.IsUiThread);
        await harness.Windows.Flush();

        Assert.True(queued);
        Assert.Equal("Count 0", text.Text);
    }

    [Fact]
    public async Task PlatformWindowIsCreatedWithTheComputedOptions()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Title: "Opts"
              Width: 311
              Height: 222
              Resizable: false
              Column
                Text "x"
            """);

        Assert.Equal("Opts", harness.Window().Title);
        Assert.Equal(311, harness.Window().Width);
        Assert.Equal(222, harness.Window().Height);
        Assert.False(harness.Window().Resizable);
    }

    [Fact]
    public async Task ThemeSwitchesRepaintEveryWindow()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window First
              Column
                Button "Light" => UserInterface.SetTheme(Light)

            window Second
              Column
                Text "other"
            """);

        int before = harness.Window(1).PresentCount;
        await harness.Click("LightButton");
        await harness.Windows.Flush();
        Assert.True(harness.Window(1).PresentCount > before);
    }
}
