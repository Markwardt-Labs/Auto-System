namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class EventTests
{
    private string[] Log(UiHarness harness)
        => [.. ((ListValue)harness.State("log")).Items.Select(item => item.ToText())];

    [Fact]
    public async Task OnClickHandlerRunsWhenTheNodeIsClicked()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                Button "Go"
                  on Click => log.Add("clicked")
            """);

        await harness.Click("GoButton");
        await harness.Click("GoButton");
        Assert.Equal(["clicked", "clicked"], Log(harness));
    }

    [Fact]
    public async Task DefaultEventHandlerOnTheNodeLine()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                Button "Go" => log.Add("go")
            """);

        await harness.Click("GoButton");
        Assert.Equal(["go"], Log(harness));
    }

    [Fact]
    public async Task DefaultEventLineCanStillHaveABody()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                Button "Go" => log.Add("go")
                  Variant: .Primary
                  Name: Runner
            """);

        await harness.Click("Runner");
        Assert.Equal(["go"], Log(harness));
        Assert.Equal("Primary", harness.Node("Runner").Properties.Get("Variant", string.Empty));
    }

    [Fact]
    public async Task ClickEventCarriesPointerFields()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                Button "Go"
                  Width: 100
                  Height: 40
                  on Click(event)
                    log.Add("{event.X},{event.Y},{event.ClickCount},{event.Button}")
            """);

        await harness.Click("GoButton");
        string[] parts = Log(harness)[0].Split(',');
        Assert.Equal(50, double.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture), 1);
        Assert.Equal(20, double.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture), 1);
        Assert.Equal("1", parts[2]);
        Assert.Equal("Left", parts[3]);
    }

    [Fact]
    public async Task DefaultEventCarriesTheEventGlobal()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                Button "Go" => log.Add("{event.X > 0}")
            """);

        await harness.Click("GoButton");
        Assert.Equal(["true"], Log(harness));
    }

    [Fact]
    public async Task ClickBubblesToAncestors()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                on Click => log.Add("column")
                Row
                  on Click => log.Add("row")
                  Button "Go"
                    on Click => log.Add("button")
            """);

        await harness.Click("GoButton");
        Assert.Equal(["button", "row", "column"], Log(harness));
    }

    [Fact]
    public async Task StopPropagationEndsTheBubble()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                on Click => log.Add("column")
                Button "Go"
                  on Click(event)
                    log.Add("button")
                    event.StopPropagation()
            """);

        await harness.Click("GoButton");
        Assert.Equal(["button"], Log(harness));
    }

    [Fact]
    public async Task SeveralHandlersOfOneEventAllRun()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                Button "Go"
                  on Click => log.Add("one")
                  on Click => log.Add("two")
            """);

        await harness.Click("GoButton");
        Assert.Equal(["one", "two"], Log(harness));
    }

    [Fact]
    public async Task HandlerStatementsAreBatchedIntoOneUpdate()
    {
        List<string> seen = [];
        await using UiHarness harness = await UiHarness.Script(
            """
            state first = 0
            state second = 0

            window MainWindow
              Column
                Text(Test.Probe("{first}-{second}"))
                  Name: Shown
                Button "Both"
                  on Click
                    first = 1
                    second = 2
            """,
            new UiHarnessOptions
            {
                Extra = registry => registry.Function("Test", "Probe(value)", "Records the value.", arguments =>
            {
                seen.Add(arguments[0].ToText());
                return arguments[0];
            })
            });

        Assert.Equal(["0-0"], seen);
        await harness.Click("BothButton");
        Assert.Equal(["0-0", "1-2"], seen);
        Assert.Equal("1-2", harness.Text("Shown"));
    }

    [Fact]
    public async Task HandlerMaySuspendAndTheUiKeepsWorking()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []
            state release = false

            window MainWindow
              Column
                Button "Slow"
                  on Click
                    while !release
                      Time.Sleep(5Milliseconds)
                    log.Add("slow done")
                Button "Fast"
                  on Click
                    log.Add("fast")
                    release = true
            """);

        await harness.Click("SlowButton");
        await harness.Click("FastButton");
        await harness.Runtime.Inspector.WaitFor(() => Log(harness).Length == 2);
        Assert.Equal(["fast", "slow done"], Log(harness));
    }

    [Fact]
    public async Task ErrorInAHandlerGoesToTheErrorSinkAndOtherHandlersStillWork()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                Button "Bad" => Fail()
                Button "Good" => log.Add("good")

            function Fail()
              throw "boom"
            """);

        await harness.Click("BadButton");
        await harness.Click("GoodButton");
        Assert.Equal(["good"], Log(harness));
        Assert.Contains(harness.Failures, failure => failure.Error.Message.Contains("boom", StringComparison.Ordinal));
        Assert.Contains(harness.WindowInstance().Errors, error => error.Message.Contains("boom", StringComparison.Ordinal));
        Assert.Contains("boom", await harness.Outline(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EventWithoutHandlersStartsNoTask()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "Idle"
            """);

        int before = harness.Scheduler.LiveTaskCount;
        await harness.Click("IdleButton");
        Assert.Equal(before, harness.Scheduler.LiveTaskCount);
        Assert.Empty(harness.Failures);
    }

    [Fact]
    public async Task HandlerForAnEventTheWidgetDoesNotEmitIsAnError()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "Go"
                  on Submit => Print("x")
            """);

        Assert.Contains(harness.WindowInstance().Errors, error => error.Message.Contains("Submit", StringComparison.Ordinal));
    }

    [Fact]
    public async Task InputTypingWritesBackThroughTwoWayBinding()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state query = ""

            window MainWindow
              Column
                Input
                  Name: Box
                  Value <=> query
            """);

        await harness.Type("Box", "hello");
        Assert.Equal("hello", ((TextValue)harness.State("query")).Text);
    }

    [Fact]
    public async Task InputFollowsTheTargetWhenTheScriptChangesIt()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state query = "start"

            window MainWindow
              Column
                Input
                  Name: Box
                  Value <=> query
                Button "Reset" => query = "reset"
            """);

        Assert.Equal("start", harness.Node("Box").Properties.Get("Value", string.Empty));
        await harness.Click("ResetButton");
        Assert.Equal("reset", harness.Node("Box").Properties.Get("Value", string.Empty));
    }

    [Fact]
    public async Task ChangeFiresForUserEditsButNotForScriptAssignments()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state query = ""
            state log = []

            window MainWindow
              Column
                Input
                  Name: Box
                  Value <=> query
                  on Change(value) => log.Add(value)
                Button "Script" => query = "from script"
            """);

        await harness.Type("Box", "ab");
        await harness.Click("ScriptButton");
        Assert.NotEmpty(Log(harness));
        Assert.DoesNotContain("from script", Log(harness));
    }

    [Fact]
    public async Task InputSubmitIsTheDefaultEventAndCarriesTheValue()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                Input "Type" => log.Add(event.Value)
                  Name: Box
            """);

        await harness.Type("Box", "ready");
        await harness.Press(Key.Enter);
        Assert.Equal(["ready"], Log(harness));
    }

    [Fact]
    public async Task CheckBoxTwoWayBindingAndChangeEvent()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state done = false
            state log = []

            window MainWindow
              Column
                CheckBox "Done" => log.Add("{event.Checked}")
                  Checked <=> done
            """);

        await harness.Click("DoneCheckBox");
        Assert.True(((ConditionValue)harness.State("done")).Value);
        await harness.Click("DoneCheckBox");
        Assert.False(((ConditionValue)harness.State("done")).Value);
        Assert.Equal(["true", "false"], Log(harness));
    }

    [Fact]
    public async Task SwitchTogglesItsTarget()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state enabled = false

            window MainWindow
              Column
                Switch "Notifications"
                  Checked <=> enabled
            """);

        await harness.Click("NotificationsSwitch");
        Assert.True(((ConditionValue)harness.State("enabled")).Value);
    }

    [Fact]
    public async Task SliderSetValueWritesBack()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state volume = 10
            state log = []

            window MainWindow
              Column
                Slider
                  Name: Level
                  Minimum: 0
                  Maximum: 100
                  Value <=> volume
                  on Change(value) => log.Add("{value}")
            """);

        await harness.Input(UiInputKind.SetValue, "Level", "40");
        Assert.Equal(40, ((NumberValue)harness.State("volume")).Value, 3);
        Assert.Equal(["40.0"], Log(harness));
    }

    [Fact]
    public async Task TwoWayBindingToAMemberOfARecordWritesBack()
    {
        await using UiHarness harness = await UiHarness.Script("""
            record Item
              Identifier: Integer key
              Done: Condition = false

            state item = Item(Identifier: 1)

            window MainWindow
              Column
                CheckBox "Done"
                  Checked <=> item.Done
            """);

        await harness.Click("DoneCheckBox");
        Assert.True(((ConditionValue)((RecordValue)harness.State("item")).Get("Done")).Value);
    }

    [Fact]
    public async Task TwoWayBindingToAMapMemberWritesBack()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state settings = Map(compact: false)

            window MainWindow
              Column
                Switch "Compact"
                  Checked <=> settings.compact
                Text "compact {settings.compact}"
                  Name: Shown
            """);

        await harness.Click("CompactSwitch");
        Assert.Equal("compact true", harness.Text("Shown"));
    }

    [Fact]
    public async Task TwoWayBindingToAListIndexWritesBack()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state flags = [false, false]

            window MainWindow
              Column
                CheckBox "Second"
                  Checked <=> flags[1]
                Text "{flags}"
                  Name: Shown
            """);

        await harness.Click("SecondCheckBox");
        Assert.Equal("[false, true]", harness.Text("Shown")?.ToLowerInvariant());
    }

    [Fact]
    public async Task TwoWayBindingToAComponentParameterFieldWritesThroughToTheCaller()
    {
        await using UiHarness harness = await UiHarness.Script("""
            record Item
              Identifier: Integer key
              Done: Condition = false

            component Row2(item: Item)
              CheckBox "Done"
                Checked <=> item.Done

            state item = Item(Identifier: 1)

            window MainWindow
              Column
                Row2(item)
            """);

        await harness.Click("DoneCheckBox");
        Assert.True(((ConditionValue)((RecordValue)harness.State("item")).Get("Done")).Value);
    }

    [Fact]
    public async Task TwoWayBindingOnAPropertyTheUserCannotChangeIsAnError()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state text = "x"

            window MainWindow
              Column
                Text "x"
                  Text <=> text
            """);

        Assert.NotEmpty(harness.WindowInstance().Errors);
    }

    [Fact]
    public async Task KeyDownReachesTheFocusedNodeAndBubbles()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                on KeyDown(event)
                  log.Add("column {event.Key}")
                Input
                  Name: Box
            """);

        await harness.Input(UiInputKind.Focus, "Box");
        await harness.Press(Key.F5);
        Assert.Equal(["column F5"], Log(harness));
    }

    [Fact]
    public async Task WindowLevelKeyDownHandlerSeesKeysToo()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              on KeyDown(event)
                log.Add("{event.Key}")
              Column
                Input
                  Name: Box
            """);

        await harness.Input(UiInputKind.Focus, "Box");
        await harness.Press(Key.F6);
        Assert.Equal(["F6"], Log(harness));
    }

    [Fact]
    public async Task ShortcutRunsWhileTheWindowIsFocused()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state count = 0

            window MainWindow
              shortcut Key.N with ModifierKey.Control => count += 1
              Column
                Text "{count}"
                  Name: Shown
            """);

        await harness.Press(Key.N, ModifierKey.Control);
        await harness.Press(Key.N, ModifierKey.Control);
        Assert.Equal("2", harness.Text("Shown"));
    }

    [Fact]
    public async Task ShortcutWithTheWrongModifiersDoesNothing()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state count = 0

            window MainWindow
              shortcut Key.N with ModifierKey.Control => count += 1
              Column
                Text "{count}"
                  Name: Shown
            """);

        await harness.Press(Key.N);
        await harness.Press(Key.N, ModifierKey.Shift);
        Assert.Equal("0", harness.Text("Shown"));
    }

    [Fact]
    public async Task ShortcutWithSeveralModifiers()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state count = 0

            window MainWindow
              shortcut Key.P with [ModifierKey.Control, ModifierKey.Shift]
                count += 10
              Column
                Text "{count}"
                  Name: Shown
            """);

        await harness.Press(Key.P, ModifierKey.Control);
        Assert.Equal("0", harness.Text("Shown"));
        await harness.Press(Key.P, ModifierKey.Control | ModifierKey.Shift);
        Assert.Equal("10", harness.Text("Shown"));
    }

    [Fact]
    public async Task MenuItemShortcutRunsTheItemBodyAndIsShownBesideTheLabel()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state count = 0

            window MainWindow
              MenuBar
                Menu "File"
                  MenuItem "Bump"
                    shortcut Key.B with ModifierKey.Control => count += 1
              Column
                Text "{count}"
                  Name: Shown
            """);

        await harness.Press(Key.B, ModifierKey.Control);
        Assert.Equal("1", harness.Text("Shown"));
        Assert.Equal("Ctrl+B", harness.Node("BumpMenuItem").Properties.Get("Shortcut", string.Empty));
    }

    [Fact]
    public async Task DisabledMenuItemDisablesItsShortcut()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state count = 0
            state allowed = false

            window MainWindow
              MenuBar
                Menu "File"
                  MenuItem "Bump"
                    Enabled: allowed
                    shortcut Key.B with ModifierKey.Control => count += 1
              Column
                Text "{count}"
                  Name: Shown
                Button "Allow" => allowed = true
            """);

        await harness.Press(Key.B, ModifierKey.Control);
        Assert.Equal("0", harness.Text("Shown"));
        await harness.Click("AllowButton");
        await harness.Press(Key.B, ModifierKey.Control);
        Assert.Equal("1", harness.Text("Shown"));
    }

    [Fact]
    public async Task MenuItemClickRunsItsHandler()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              MenuBar
                Menu "File"
                  MenuItem "Open" => log.Add("open")
              Column
                Text "x"
            """);

        await harness.Click("File");
        await harness.Click("OpenMenuItem");
        Assert.Equal(["open"], Log(harness));
    }

    [Fact]
    public async Task HoverRaisesPointerEnterAndLeave()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                Button "A"
                  on PointerEnter => log.Add("enter A")
                  on PointerLeave => log.Add("leave A")
                Button "B"
            """);

        await harness.Input(UiInputKind.Hover, "AButton");
        await harness.Input(UiInputKind.Hover, "BButton");
        Assert.Equal(["enter A", "leave A"], Log(harness));
    }

    [Fact]
    public async Task DoubleClickAndRightClickEvents()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                Button "Go"
                  on DoubleClick => log.Add("double")
                  on RightClick => log.Add("right")
            """);

        await harness.Input(UiInputKind.DoubleClick, "GoButton");
        await harness.Input(UiInputKind.RightClick, "GoButton");
        Assert.Contains("double", Log(harness));
        Assert.Contains("right", Log(harness));
    }

    [Fact]
    public async Task PressAndReleaseEventsFireAroundAClick()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                Button "Go"
                  on Press => log.Add("press")
                  on Release => log.Add("release")
                  on Click => log.Add("click")
            """);

        await harness.Click("GoButton");
        Assert.Equal(["press", "release", "click"], Log(harness));
    }

    [Fact]
    public async Task WheelEventCarriesDeltas()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                Column
                  Name: Pad
                  Height: 100
                  on Wheel(event) => log.Add("{event.DeltaY}")
            """);

        await harness.Runtime.Inspector.Input(harness.WindowInstance(), new UiInputAction { Kind = UiInputKind.Scroll, Target = "Pad", DeltaY = 2 });
        Assert.Single(Log(harness));
        Assert.NotEqual("0", Log(harness)[0]);
    }

    [Fact]
    public async Task GotFocusAndLostFocusEvents()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                Input
                  Name: First
                  on GotFocus => log.Add("got first")
                  on LostFocus => log.Add("lost first")
                Input
                  Name: Second
            """);

        await harness.Input(UiInputKind.Focus, "First");
        await harness.Input(UiInputKind.Focus, "Second");
        Assert.Equal(["got first", "lost first"], Log(harness));
    }

    [Fact]
    public async Task ListViewSelectEventAndSelectedIndexBinding()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state items = ["a", "b", "c"]
            state current = null
            state log = []

            window MainWindow
              Column
                ListView
                  Name: Picker
                  Items: items
                  ItemHeight: 24
                  SelectedIndex <=> current
                  on Select(index) => log.Add("{index}")
                  item(entry, index)
                    Text entry
            """);

        await harness.Input(UiInputKind.Select, "Picker", "1");
        Assert.Equal(["1"], Log(harness));
        Assert.Equal(1, ((IntegerValue)harness.State("current")).Value);
    }

    [Fact]
    public async Task ListViewSelectIsTheDefaultEvent()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state items = ["a", "b"]
            state log = []

            window MainWindow
              Column
                ListView => log.Add("selected {event.Index}")
                  Name: Picker
                  Items: items
                  ItemHeight: 24
                  item(entry, index)
                    Text entry
            """);

        await harness.Input(UiInputKind.Select, "Picker", "0");
        Assert.Equal(["selected 0"], Log(harness));
    }

    [Fact]
    public async Task DropdownSelectWritesBackItsValue()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state choice = "b"
            state log = []

            window MainWindow
              Column
                Dropdown
                  Name: Picker
                  Items: ["a", "b", "c"]
                  Value <=> choice
                  on Change(value) => log.Add("{value}")
            """);

        Assert.Equal("b", harness.Node("Picker").Text);
        await harness.Input(UiInputKind.Select, "Picker", "c");
        Assert.Equal("c", ((TextValue)harness.State("choice")).Text);
        Assert.Equal("c", harness.Node("Picker").Text);
        Assert.Equal(["c"], Log(harness));
    }

    [Fact]
    public async Task TabViewSelectionIsTwoWay()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state tab = 0

            window MainWindow
              Column
                TabView
                  Name: Tabs
                  SelectedIndex <=> tab
                  Tab "One"
                    Text "first"
                  Tab "Two"
                    Text "second"
            """);

        await harness.Input(UiInputKind.Select, "Tabs", "Two");
        Assert.Equal(1, ((IntegerValue)harness.State("tab")).Value);
    }

    [Fact]
    public async Task WindowResizeEventUpdatesTheSizeValues()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Width: 400
              Height: 300
              on Resize(event) => log.Add("{event.Width}x{event.Height}")
              Column
                Text "x"
            """);

        await harness.Inject(0, window => window.InjectResize(500, 350));
        await harness.Settle();
        Assert.Contains("500x350", Log(harness));
        Assert.Equal(500, harness.Window().Width);
    }

    [Fact]
    public async Task OpenEventRunsWhenTheWindowOpens()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              on Open => log.Add("opened")
              Column
                Text "x"
            """);

        Assert.Equal(["opened"], Log(harness));
    }

    [Fact]
    public async Task DropEventCarriesThePaths()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              on Drop(paths) => log.Add(paths.Join("|"))
              Column
                Text "x"
            """);

        await harness.Inject(0, window => window.InjectDrop(["/tmp/a.txt", "/tmp/b.txt"], 5, 5));
        await harness.Settle();
        Assert.Equal(["/tmp/a.txt|/tmp/b.txt"], Log(harness));
    }

    [Fact]
    public async Task HandlerParametersTakePayloadFieldsByName()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                Input
                  Name: Box
                  on Change(value) => log.Add("v={value}")
            """);

        await harness.Type("Box", "x");
        Assert.Contains("v=x", Log(harness));
    }
}
