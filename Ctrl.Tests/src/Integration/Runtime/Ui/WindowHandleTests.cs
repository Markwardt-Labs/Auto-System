namespace Markwardt.ControlScript.Tests;

public sealed class WindowHandleTests
{
    private string[] Log(UiHarness harness)
        => [.. ((ListValue)harness.State("log")).Items.Select(item => item.ToText())];

    [Fact]
    public async Task OpeningAHiddenWindowReturnsAHandle()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state handle = null

            window Editor(filePath: Text = "x") hidden
              Title: "Editing {filePath}"
              Column
                Text "editor"

            window MainWindow
              Column
                Button "Open" => handle = Editor.Open("Notes.txt")
            """);

        await harness.Click("OpenButton");
        WindowHandle handle = Assert.IsType<WindowHandle>(harness.State("handle"));
        Assert.Equal("Window", handle.TypeName);
        Assert.True(handle.Window.IsOpen);
        Assert.Equal("Editing Notes.txt", ((TextValue)handle.GetMember("Title")).Text);
    }

    [Fact]
    public async Task HandleMembersDescribeTheOpenWindow()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window Editor hidden
              Title: "Doc"
              Width: 300
              Height: 200
              Column
                Text "editor"

            window MainWindow
              Column
                Text "x"
            """);

        WindowHandle? handle = null;
        await harness.OnScheduler(async () =>
        {
            EntityValue editor = (EntityValue)harness.Program.Entry.Scope.FindLocal("Editor")!.Read();
            handle = (WindowHandle)await ((FunctionValue)editor.Members!.GetMember("Open")).Callable.Invoke(CallArguments.Empty);
        });
        await harness.Settle();
        Assert.Equal(300, ((IntegerValue)handle!.GetMember("Width")).Value);
        Assert.Equal(200, ((IntegerValue)handle.GetMember("Height")).Value);
        Assert.True(((ConditionValue)handle.GetMember("IsOpen")).Value);
        Assert.False(((ConditionValue)handle.GetMember("IsMaximized")).Value);
        Assert.False(((ConditionValue)handle.GetMember("IsMinimized")).Value);
    }

    [Fact]
    public async Task UnknownHandleMemberThrowsWithSuggestions()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Text "x"
            """);

        ScriptException exception = Assert.Throws<ScriptException>(() => harness.WindowInstance().Handle.GetMember("Clsoe"));
        Assert.Contains("Close", exception.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HandleCloseClosesThatWindowOnly()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state handle = null

            window Editor hidden
              Column
                Text "editor"

            window MainWindow
              Column
                Button "Open" => handle = Editor.Open()
                Button "Close editor" => handle.Close()
            """);

        await harness.Click("OpenButton");
        Assert.Equal(2, harness.Runtime.Windows.Registry.Windows.Count);
        await harness.Click("CloseEditorButton");
        Assert.Single(harness.Runtime.Windows.Registry.Windows);
        Assert.Equal("MainWindow", harness.WindowInstance().Definition.Name);
        Assert.True(harness.Platform.OffscreenWindows.Count(window => !window.IsClosed) == 1);
    }

    [Fact]
    public async Task ThisWindowRefersToTheWindowInstance()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window Editor hidden
              Column
                Button "Done" => thisWindow.Close()

            window MainWindow
              Column
                Button "Open" => Editor.Open()
            """);

        await harness.Click("OpenButton");
        await harness.Click("DoneButton", 1);
        Assert.Single(harness.Runtime.Windows.Registry.Windows);
    }

    [Fact]
    public async Task ThisWindowIsDistinctPerWindowInstance()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state titles = []

            window Editor(label: Text) hidden
              Title: label
              Column
                Button "Report" => titles.Add(thisWindow.Title)

            window MainWindow
              Column
                Button "One" => Editor.Open("one")
                Button "Two" => Editor.Open("two")
            """);

        await harness.Click("OneButton");
        await harness.Click("TwoButton");
        await harness.Click("ReportButton", 1);
        await harness.Click("ReportButton", 2);
        Assert.Equal(["one", "two"], ((ListValue)harness.State("titles")).Items.Select(item => item.ToText()));
    }

    [Fact]
    public async Task EntityCloseClosesTheOpenWindow()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "Quit" => MainWindow.Close()
            """);

        await harness.Click("QuitButton");
        Assert.Empty(harness.Runtime.Windows.Registry.Windows);
    }

    [Fact]
    public async Task EntityOpenReopensAClosedWindow()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window Panel
              Column
                Button "Close" => Panel.Close()

            window MainWindow
              Column
                Button "Reopen" => Panel.Open()
            """);

        Assert.Equal(2, harness.Runtime.Windows.Registry.Windows.Count);
        await harness.Click("CloseButton", 0);
        Assert.Single(harness.Runtime.Windows.Registry.Windows);
        await harness.Click("ReopenButton");
        Assert.Equal(2, harness.Runtime.Windows.Registry.Windows.Count);
        Assert.Contains(harness.Runtime.Windows.Registry.Windows, window => window.Definition.Name == "Panel");
    }

    [Fact]
    public async Task FocusOnAClosedWindowOpensIt()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window Panel
              Column
                Button "Close" => Panel.Close()

            window MainWindow
              Column
                Button "Focus panel" => Panel.Focus()
            """);

        await harness.Click("CloseButton", 0);
        Assert.Single(harness.Runtime.Windows.Registry.Windows);
        await harness.Click("FocusPanelButton");
        Assert.Equal(2, harness.Runtime.Windows.Registry.Windows.Count);
    }

    [Fact]
    public async Task EntityMembersOfAClosedWindowThrowUnsupported()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state failed = false

            window Panel
              Column
                Button "Close" => Panel.Close()

            window MainWindow
              Column
                Button "Read" => read()

            function read()
              try
                constant ignored = Panel.Title
              catch failure
                failed = true
            """);

        await harness.Click("CloseButton", 0);
        await harness.Click("ReadButton");
        Assert.True(((ConditionValue)harness.State("failed")).Value);
    }

    [Fact]
    public async Task EntityIsOpenTellsWhetherTheWindowIsOpen()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state states = []

            window Panel
              Column
                Button "Close" => Panel.Close()

            window MainWindow
              Column
                Button "Check" => states.Add(Panel.IsOpen)
            """);

        await harness.Click("CheckButton", 1);
        await harness.Click("CloseButton", 0);
        await harness.Click("CheckButton", 0);
        Assert.Equal(["true", "false"], ((ListValue)harness.State("states")).Items.Select(item => item.ToText()));
    }

    [Fact]
    public async Task HandleIsOpenBecomesFalseAfterClose()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state handle = null
            state log = []

            window Editor hidden
              Column
                Text "x"

            window MainWindow
              Column
                Button "Open" => handle = Editor.Open()
                Button "Close" => handle.Close()
                Button "Check" => log.Add(handle.IsOpen)
            """);

        await harness.Click("OpenButton");
        await harness.Click("CheckButton");
        await harness.Click("CloseButton");
        await harness.Click("CheckButton");
        Assert.Equal(["true", "false"], Log(harness));
    }

    [Fact]
    public async Task MinimizeMaximizeAndRestoreReachThePlatformWindow()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "Min" => thisWindow.Minimize()
                Button "Max" => thisWindow.Maximize()
                Button "Res" => thisWindow.Restore()
            """);

        await harness.Click("MaxButton");
        Assert.True(harness.Window().IsMaximized);
        await harness.Click("ResButton");
        Assert.False(harness.Window().IsMaximized);
        await harness.Click("MinButton");
        Assert.True(harness.Window().IsMinimized);
    }

    [Fact]
    public async Task IsMaximizedAndIsMinimizedAreReadable()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                Button "Max" => thisWindow.Maximize()
                Button "Report" => log.Add("{thisWindow.IsMaximized} {thisWindow.IsMinimized}")
            """);

        await harness.Click("MaxButton");
        await harness.Click("ReportButton");
        Assert.Equal(["true false"], Log(harness));
    }

    [Fact]
    public async Task FocusRaisesTheWindowAndNeverThrows()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "Focus" => thisWindow.Focus()
            """);

        await harness.Click("FocusButton");
        Assert.Empty(harness.Failures);
    }

    [Fact]
    public async Task NamedNodesAreMembersOfTheHandle()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window Editor hidden
              Column
                Input
                  Name: SearchBox
                  Value: "needle"

            window MainWindow
              Column
                Button "Peek"
                  on Click
                    constant editor = Editor.Open()
                    log.Add(editor.SearchBox.Value)
            """);

        await harness.Click("PeekButton");
        Assert.Equal(["needle"], Log(harness));
    }

    [Fact]
    public async Task NodeHandleFocusMovesFocusToTheNode()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Input
                  Name: SearchBox
                Button "Find" => SearchBox.Focus()
            """);

        await harness.Click("FindButton");
        Assert.True(harness.Node("SearchBox").Focused);
    }

    [Fact]
    public async Task NodeHandleReadsWidgetPropertiesAndLayout()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                Input "City"
                  Name: Field
                  Value: "Berlin"
                  Width: 200
                Button "Report" => log.Add("{Field.Value} {Field.Width} {Field.Visible}")
            """);

        await harness.Click("ReportButton");
        Assert.Equal(["Berlin 200.0 true"], Log(harness).Select(line => line.Replace("200", "200.0").Replace("200.0.0", "200.0")).ToArray());
    }

    [Fact]
    public async Task UserInterfaceOpenOpensAWindowEntityWithArguments()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window Editor(filePath: Text = "none") hidden
              Title: "Editing {filePath}"
              Column
                Text "x"

            window MainWindow
              Column
                Button "Open" => UserInterface.Open(Editor, "Todo.txt")
            """);

        await harness.Click("OpenButton");
        Assert.Equal("Editing Todo.txt", harness.WindowInstance(1).Title);
    }

    [Fact]
    public async Task UserInterfaceOpenRejectsNonWindows()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "Open" => UserInterface.Open(42)
            """);

        await harness.Click("OpenButton");
        Assert.NotEmpty(harness.Failures);
    }

    [Fact]
    public async Task UserInterfaceWindowsListsTheOpenHandles()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state count = 0

            window Editor hidden
              Column
                Text "x"

            window MainWindow
              Column
                Button "Open" => Editor.Open()
                Button "Count" => count = UserInterface.Windows().Length
            """);

        await harness.Click("OpenButton");
        await harness.Click("CountButton");
        Assert.Equal(2, ((IntegerValue)harness.State("count")).Value);
    }

    [Fact]
    public async Task DialogLikeWindowReturnsItsResultToWait()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state answer = null

            window Confirm(question: Text) hidden
              Kind: .Dialog
              Column
                Text question
                Button "Yes" => thisWindow.Close(true)
                Button "No" => thisWindow.Close(false)

            window MainWindow
              Column
                Button "Delete"
                  on Click
                    answer = Confirm.Open("Delete it?").Wait()
            """);

        await harness.Click("DeleteButton");
        Assert.Equal(2, harness.Runtime.Windows.Registry.Windows.Count);
        Assert.IsType<NullValue>(harness.State("answer"));
        await harness.Click("YesButton", 1);
        await harness.Runtime.Inspector.WaitFor(() => harness.State("answer") is ConditionValue);
        Assert.True(((ConditionValue)harness.State("answer")).Value);
        Assert.Single(harness.Runtime.Windows.Registry.Windows);
    }

    [Fact]
    public async Task WaitYieldsNullWhenTheWindowIsClosedWithoutAResult()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state answer = "pending"

            window Ask hidden
              Column
                Button "Cancel" => thisWindow.Close()

            window MainWindow
              Column
                Button "Ask"
                  on Click
                    answer = Ask.Open().Wait()
            """);

        await harness.Click("AskButton");
        await harness.Click("CancelButton", 1);
        await harness.Runtime.Inspector.WaitFor(() => harness.State("answer") is NullValue);
        Assert.IsType<NullValue>(harness.State("answer"));
    }

    [Fact]
    public async Task CloseReturnsWhetherTheWindowClosed()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state results = []

            window Stubborn hidden
              on Close(event)
                event.Cancel()
              Column
                Text "x"

            window MainWindow
              Column
                Button "Try"
                  on Click
                    constant handle = Stubborn.Open()
                    results.Add(handle.Close())
            """);

        await harness.Click("TryButton");
        Assert.Equal(["false"], ((ListValue)harness.State("results")).Items.Select(item => item.ToText()));
        Assert.Equal(2, harness.Runtime.Windows.Registry.Windows.Count);
    }

    [Fact]
    public async Task ParentGivenAsAWindowEntityNameResolvesToItsOpenWindow()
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
        Assert.Equal("MainWindow", harness.WindowInstance(1).Parent?.Definition.Name);
    }

    [Fact]
    public async Task ClosingAWindowDoesNotCancelTheTasksItStarted()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window Worker hidden
              Column
                Button "Start"
                  on Click
                    Task.Start(Work)
                    thisWindow.Close()

            function Work()
              Time.Sleep(60Milliseconds)
              log.Add("worked")

            window MainWindow
              Column
                Button "Open" => Worker.Open()
            """);

        await harness.Click("OpenButton");
        await harness.Click("StartButton", 1);
        await harness.Runtime.Inspector.WaitFor(() => Log(harness).Length == 1);
        Assert.Equal(["worked"], Log(harness));
    }
}
