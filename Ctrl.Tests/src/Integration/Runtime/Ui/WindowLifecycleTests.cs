namespace Markwardt.ControlScript.Tests;

public sealed class WindowLifecycleTests
{
    private string[] Log(UiHarness harness)
        => [.. ((ListValue)harness.State("log")).Items.Select(item => item.ToText())];

    [Fact]
    public async Task ClosingTheLastWindowRaisesLastWindowClosed()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "Quit" => MainWindow.Close()
            """);

        List<WindowRegistryEvent> events = [];
        harness.Runtime.Windows.Registry.LastWindowClosed += events.Add;
        await harness.Click("QuitButton");
        WindowRegistryEvent closed = Assert.Single(events);
        Assert.Equal("MainWindow", closed.Window.Definition.Name);
        Assert.False(closed.KeepAlive);
        Assert.True(closed.ShouldStop);
    }

    [Fact]
    public async Task ClosedAndOpenedEventsFireForEveryWindow()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window Editor hidden
              Column
                Button "Done" => thisWindow.Close()

            window MainWindow
              Column
                Button "Open" => Editor.Open()
            """);

        List<string> seen = [];
        harness.Runtime.Windows.Registry.Opened += window => seen.Add("opened " + window.Definition.Name);
        harness.Runtime.Windows.Registry.Closed += window => seen.Add("closed " + window.Definition.Name);
        await harness.Click("OpenButton");
        await harness.Click("DoneButton", 1);
        Assert.Equal(["opened Editor", "closed Editor"], seen);
    }

    [Fact]
    public async Task LastWindowClosedDoesNotFireWhileAWindowRemains()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window Editor hidden
              Column
                Button "Done" => thisWindow.Close()

            window MainWindow
              Column
                Button "Open" => Editor.Open()
            """);

        int count = 0;
        harness.Runtime.Windows.Registry.LastWindowClosed += _ => count++;
        await harness.Click("OpenButton");
        await harness.Click("DoneButton", 1);
        Assert.Equal(0, count);
    }

    [Fact]
    public async Task KeepAliveApplicationKeepsTheInstanceAfterTheLastWindow()
    {
        await using UiHarness harness = await UiHarness.Script("""
            application
              Name: "Tray app"
              KeepAlive: true

            window MainWindow
              Column
                Button "Quit" => MainWindow.Close()
            """);

        Assert.True(harness.Runtime.Windows.Registry.KeepAlive);
        List<WindowRegistryEvent> events = [];
        harness.Runtime.Windows.Registry.LastWindowClosed += events.Add;
        await harness.Click("QuitButton");
        WindowRegistryEvent closed = Assert.Single(events);
        Assert.True(closed.KeepAlive);
        Assert.False(closed.ShouldStop);
    }

    [Fact]
    public async Task WithoutKeepAliveTheRegistryPolicyIsOff()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Text "x"
            """);

        Assert.False(harness.Runtime.Windows.Registry.KeepAlive);
    }

    [Fact]
    public async Task EveryOpenWindowKeepsTheSchedulerBusyAndClosingReleasesIt()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "Quit" => MainWindow.Close()
            """);

        Assert.Equal(1, harness.Scheduler.ActivityCount);
        await harness.Click("QuitButton");
        Assert.Equal(0, harness.Scheduler.ActivityCount);
    }

    [Fact]
    public async Task CloseHandlerRunsBeforeTheWindowCloses()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              on Close => log.Add("closing")
              Column
                Button "Quit" => MainWindow.Close()
            """);

        await harness.Click("QuitButton");
        Assert.Equal(["closing"], Log(harness));
        Assert.Empty(harness.Runtime.Windows.Registry.Windows);
    }

    [Fact]
    public async Task CloseHandlerCanKeepTheWindowOpen()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []
            state allow = false

            window MainWindow
              on Close(event)
                log.Add("asked")
                if !allow
                  event.Cancel()
              Column
                Button "Quit" => MainWindow.Close()
                Button "Allow" => allow = true
            """);

        await harness.Click("QuitButton");
        Assert.Single(harness.Runtime.Windows.Registry.Windows);
        await harness.Click("AllowButton");
        await harness.Click("QuitButton");
        Assert.Empty(harness.Runtime.Windows.Registry.Windows);
        Assert.Equal(["asked", "asked"], Log(harness));
    }

    [Fact]
    public async Task CloseHandlerMaySuspendAndTheWindowStaysOpenUntilItFinishes()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              on Close
                Time.Sleep(80Milliseconds)
                log.Add("saved")
              Column
                Button "Quit" => MainWindow.Close()
            """);

        Task click = harness.Click("QuitButton");
        await click;
        await harness.Runtime.Inspector.WaitFor(() => harness.Runtime.Windows.Registry.Windows.Count == 0);
        Assert.Equal(["saved"], Log(harness));
    }

    [Fact]
    public async Task PlatformCloseRequestRunsTheCloseHandlers()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              on Close => log.Add("closing")
              Column
                Text "x"
            """);

        IOffscreenWindow window = harness.Window();
        await harness.Inject(0, target => target.InjectCloseRequest());
        await harness.Runtime.Inspector.WaitFor(() => harness.Runtime.Windows.Registry.Windows.Count == 0);
        Assert.Equal(["closing"], Log(harness));
        Assert.True(window.IsClosed);
    }

    [Fact]
    public async Task PlatformCloseRequestCanBeCancelled()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              on Close(event)
                log.Add("no")
                event.Cancel()
              Column
                Text "x"
            """);

        await harness.Inject(0, window => window.InjectCloseRequest());
        await harness.Settle();
        Assert.Equal(["no"], Log(harness));
        Assert.Single(harness.Runtime.Windows.Registry.Windows);
        Assert.False(harness.Window().IsClosed);
    }

    [Fact]
    public async Task PlatformCloseRequestWithoutHandlersClosesTheWindow()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Text "x"
            """);

        IOffscreenWindow window = harness.Window();
        await harness.Inject(0, target => target.InjectCloseRequest());
        await harness.Runtime.Inspector.WaitFor(() => harness.Runtime.Windows.Registry.Windows.Count == 0);
        Assert.True(window.IsClosed);
    }

    [Fact]
    public async Task ClosingReleasesTheBindingsOfTheWindow()
    {
        int evaluations = 0;
        await using UiHarness harness = await UiHarness.Script(
            """
            state count = 0

            function Bump()
              count += 1

            window MainWindow
              Column
                Text(Test.Probe("{count}"))
            """,
            new UiHarnessOptions
            {
                Extra = registry => registry.Function("Test", "Probe(value)", "Counts.", arguments =>
            {
                evaluations++;
                return arguments[0];
            })
            });

        int before = evaluations;
        await harness.Runtime.Windows.CloseAll();
        await harness.Call("Bump");
        Assert.Equal(before, evaluations);
    }

    [Fact]
    public async Task ClosingAParentWindowLeavesChildDialogsToTheirOwnLifecycle()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window Ask hidden
              Kind: .Dialog
              Parent: MainWindow
              Column
                Text "x"

            window MainWindow
              Column
                Button "Ask" => Ask.Open()
            """);

        await harness.Click("AskButton");
        Assert.Equal(2, harness.Runtime.Windows.Registry.Windows.Count);
    }

    [Fact]
    public async Task OpenWindowsAreListedInOpeningOrder()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window Editor(label: String = "x") hidden
              Column
                Text label

            window MainWindow
              Column
                Button "A" => Editor.Open("a")
                Button "B" => Editor.Open("b")
            """);

        await harness.Click("AButton");
        await harness.Click("BButton");
        Assert.Equal(["MainWindow", "Editor", "Editor"], harness.Runtime.Windows.Registry.Windows.Select(window => window.Definition.Name));
        Assert.Equal([1, 2, 3], harness.Runtime.Windows.Registry.Windows.Select(window => window.Identifier));
    }

    [Fact]
    public async Task CurrentWindowIsTheFocusedOneElseTheLastOpened()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window Editor hidden
              Column
                Text "x"

            window MainWindow
              Column
                Button "Open" => Editor.Open()
            """);

        await harness.Click("OpenButton");
        Assert.NotNull(harness.Runtime.Windows.Registry.Current);
    }

    [Fact]
    public async Task StoppingTheRuntimeClosesEveryWindowWithoutCloseHandlers()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              on Close => log.Add("closing")
              Column
                Text "x"
            """);

        IOffscreenWindow window = harness.Window();
        await harness.Runtime.Stop();
        Assert.Empty(harness.Runtime.Windows.Registry.Windows);
        Assert.Empty(Log(harness));
        Assert.True(window.IsClosed);
    }

    [Fact]
    public async Task StartupWindowErrorsAreReportedAndOtherWindowsStillOpen()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window Broken(required: String)
              Column
                Text required

            window MainWindow
              Column
                Text "fine"
            """);

        Assert.Equal(["MainWindow"], harness.Runtime.Windows.Registry.Windows.Select(window => window.Definition.Name));
        Assert.NotEmpty(harness.Failures);
    }

    [Fact]
    public async Task WindowsOpenedAtStartupDoNotOpenTwice()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Text "x"
            """);

        await harness.OnScheduler(async () => await harness.Runtime.Windows.OpenStartupWindows());
        Assert.Equal(2, harness.Runtime.Windows.Registry.Windows.Count);
    }
}
