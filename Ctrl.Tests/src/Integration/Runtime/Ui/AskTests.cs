namespace Markwardt.ControlScript.Tests;

public sealed class AskTests
{
    private readonly string dialog = """
        window Confirm(message: String = "Sure?") hidden
          Title: message
          Kind: .Dialog
          state veto = false
          on Close(event)
            if veto
              veto = false
              event.Cancel()
          Column
            Text message
            Row
              Button "No" => thisWindow.Close(false)
              Button "Yes" => thisWindow.Close(result: true)
              Button "Plain" => thisWindow.Close()
              Button "Veto"
                on Click
                  veto = true
                  thisWindow.Close("discarded")
        """;

    private readonly string main = """


        state answers: List = []
        state running = null

        function Question()
          answers.Add(Confirm.Ask("Delete?"))

        function Start()
          running = Task.Start(Question)

        window MainWindow
          Column
            Button "Ask" => Question()
        """;

    private string[] Answers(UiHarness harness)
        => [.. ((ListValue)harness.State("answers")).Items.Select(item => item.Describe())];

    private async Task<UiHarness> Asking()
    {
        UiHarness harness = await UiHarness.Script(dialog + main);
        await harness.Click("AskButton");
        Assert.Equal(2, harness.Runtime.Windows.Registry.Windows.Count);
        return harness;
    }

    [Theory]
    [InlineData("YesButton", "true")]
    [InlineData("NoButton", "false")]
    [InlineData("PlainButton", "null")]
    public async Task AskOpensTheDialogAndReturnsTheResultOfClose(string button, string expected)
    {
        await using UiHarness harness = await Asking();
        Assert.Equal("Delete?", harness.WindowInstance(1).Title);
        Assert.Empty(Answers(harness));
        await harness.Click(button, 1);
        await harness.Settle();
        Assert.Equal([expected], Answers(harness));
        Assert.Single(harness.Runtime.Windows.Registry.Windows);
    }

    [Fact]
    public async Task ACancelledAskDoesNotRunTheCloseHandlers()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state closes = 0
            state asking = null

            window Confirm hidden
              on Close(event)
                closes += 1
                event.Cancel()
              Text "Sure?"

            function Question()
              Confirm.Ask()

            window MainWindow
              Column
                Button "Ask"
                  on Click => asking = Task.Start(Question)
                Button "Stop" => asking.Cancel()
            """);
        await harness.Click("AskButton");
        Assert.Equal(2, harness.Runtime.Windows.Registry.Windows.Count);
        await harness.Click("StopButton");
        await harness.Settle();
        Assert.Single(harness.Runtime.Windows.Registry.Windows);
        Assert.Equal("0", harness.State("closes").ToText());
    }

    [Fact]
    public async Task TheTitleBarCloseGivesNull()
    {
        await using UiHarness harness = await Asking();
        await harness.Inject(1, window => window.InjectCloseRequest());
        await harness.Settle();
        Assert.Equal(["null"], Answers(harness));
    }

    [Fact]
    public async Task ACancelledCloseKeepsTheWindowAndTheCallerAndDiscardsTheResult()
    {
        await using UiHarness harness = await Asking();
        await harness.Click("VetoButton", 1);
        await harness.Settle();
        Assert.Empty(Answers(harness));
        Assert.Equal(2, harness.Runtime.Windows.Registry.Windows.Count);
        await harness.Click("NoButton", 1);
        await harness.Settle();
        Assert.Equal(["false"], Answers(harness));
    }

    [Fact]
    public async Task ClosingEveryWindowGivesNull()
    {
        await using UiHarness harness = await Asking();
        await harness.OnScheduler(async () => await harness.Runtime.Windows.CloseAll());
        await harness.Settle();
        Assert.Equal(["null"], Answers(harness));
    }

    [Fact]
    public async Task CancellingTheWaitingTaskClosesTheWindowItOpened()
    {
        await using UiHarness harness = await UiHarness.Script(dialog + main);
        await harness.Call("Start");
        Assert.Equal(2, harness.Runtime.Windows.Registry.Windows.Count);
        TaskHandle task = (TaskHandle)harness.State("running");
        await harness.OnScheduler(async () =>
        {
            task.Cancel();
            await task.Finished();
        });
        await harness.Settle();
        Assert.Equal(TaskState.Cancelled, task.State);
        Assert.Single(harness.Runtime.Windows.Registry.Windows);
        Assert.Empty(Answers(harness));
        Assert.Empty(harness.Failures);
    }

    [Fact]
    public async Task ACancelledAskIsACancelledErrorTheScriptCanCatchAndFinallyRuns()
    {
        await using UiHarness harness = await UiHarness.Script(dialog + """


            state answers: List = []

            function Slow()
              Confirm.Ask()

            function Try()
              try
                Task.WithTimeout(20Milliseconds, Slow)
              catch failure
                answers.Add(failure.Kind)

            window MainWindow
              Column
                Button "Go" => Try()
            """);
        await harness.Click("GoButton");
        Assert.True(await harness.Runtime.Inspector.WaitFor(() => Answers(harness).Length == 1));
        await harness.Settle();
        Assert.Equal(["ErrorKind.TimeoutError"], Answers(harness));
        Assert.Single(harness.Runtime.Windows.Registry.Windows);
    }

    [Fact]
    public async Task SeveralWaitersGetTheSameResultAndAClosedWindowAnswersAtOnce()
    {
        await using UiHarness harness = await UiHarness.Script(dialog + """


            state answers: List = []
            state handle = null

            function Await(name)
              let result = handle.Wait()
              answers.Add("{name} {result}")

            function Open()
              handle = Confirm.Open()
              Task.Start(Await, "a")
              Task.Start(Await, "b")

            function Late()
              Await("late")

            window MainWindow
              Column
                Button "Go" => Open()
                Button "Late" => Late()
            """);
        await harness.Click("GoButton");
        await harness.Settle();
        await harness.Click("YesButton", 1);
        await harness.Settle();
        await harness.Click("LateButton");
        await harness.Settle();
        Assert.Equal(["\"a true\"", "\"b true\"", "\"late true\""], Answers(harness));
    }

    [Fact]
    public async Task AskWorksThroughAnImportAliasAndFromTheEntityMembers()
    {
        await using UiHarness harness = await UiHarness.Modules("""
            import "Kit" as Kit

            state answers: List = []

            window MainWindow
              Column
                Button "Ask" => answers.Add(Kit.Confirm.Ask("From the kit"))
                Button "Open" => answers.Add(Kit.Other.Open().IsOpen)
                Button "Shut" => Kit.Other.Close("by name")
                Button "Wait" => answers.Add(UserInterface.Windows()[1].Wait())
            """, ("Kit", dialog + "\n\nwindow Other hidden\n  Column\n    Text \"other\"\n"));
        await harness.Click("AskButton");
        await harness.Click("YesButton", 1);
        await harness.Settle();
        await harness.Click("OpenButton");
        await harness.Click("WaitButton");
        await harness.Click("ShutButton");
        await harness.Settle();
        Assert.Equal(["true", "true", "\"by name\""], Answers(harness));
    }

    [Theory]
    [InlineData("window Shown\n  Column\n    Text \"s\"\n", "Shown.Ask()", "Only a hidden window can be asked")]
    [InlineData("window Shown hidden\n  Column\n    Text \"s\"\n", "Shown.Open().Close(1, 2)", "at most one argument")]
    [InlineData("window Shown hidden\n  Column\n    Text \"s\"\n", "Shown.Open().Close(value: 2)", "its parameter is 'result'")]
    public async Task AWrongUseIsAnError(string declaration, string call, string message)
    {
        await using UiHarness harness = await UiHarness.Script($"{declaration}\nfunction Go()\n  {call}\n");
        string caught = string.Empty;
        await harness.OnScheduler(async () =>
        {
            try
            {
                ScriptValue result = await harness.Program.CallFunction("Go", CallArguments.Empty);
                caught = "no error: " + result.Describe();
            }
            catch (ScriptException exception)
            {
                caught = exception.Message;
            }
        });
        Assert.Contains(message, caught);
    }

    [Theory]
    [InlineData("Confirm.Ask()", "Confirm.Ask suspends and cannot be called inside a binding or derive")]
    [InlineData("window.Wait()", "Wait suspends and cannot be called inside a binding or derive")]
    public async Task AskAndWaitCannotBeUsedInABinding(string expression, string message)
    {
        await using UiHarness harness = await UiHarness.Script(dialog + $"\n\nwindow MainWindow\n  Column\n    Text(\"{{Read(thisWindow)}}\")\n\nfunction Read(window)\n  {expression}\n");
        Assert.Contains(message, await harness.Outline());
        Assert.Single(harness.Runtime.Windows.Registry.Windows);
    }

    [Fact]
    public async Task AWaiterSurvivesTheWindowBeingReplaced()
    {
        await using UiHarness harness = await Asking();
        IWindowInstance old = harness.WindowInstance(1);
        WindowHandle handle = old.Handle;
        await harness.OnScheduler(async () =>
        {
            WindowHandle replacement = await harness.Runtime.Windows.Open((WindowDefinition)old.Definition, CallArguments.Empty);
            replacement.Window.Adopt(old);
            Assert.True(handle.ValueEquals(replacement));
            await harness.Runtime.Windows.Close(old, null, true);
        });
        await harness.Settle();
        Assert.Empty(Answers(harness));
        Assert.True(handle.Window.IsOpen);
        await harness.Click("YesButton", 1);
        await harness.Settle();
        Assert.Equal(["true"], Answers(harness));
    }
}
