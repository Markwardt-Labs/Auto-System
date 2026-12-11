namespace Markwardt.ControlScript.Tests;

internal static class ScenarioApp
{
    public static readonly string Prelude = """
application
  Name: "Scenario"

record Entry
  Name: Text
  Amount: Integer = 1

state count = 0
state draft = ""
state agreed = false
state notify = false
state volume = 50
state urgency = "Low"
state selected = 0
state tab = 0
state notes = ""
state submitted = ""
state log = []
state rows = [Entry(Name: "a"), Entry(Name: "b"), Entry(Name: "c")]
state started = 0
state ticks = 0
state slept = false
state mainRan = false
state scrolledTo = 0
state persistedCount = 0 persisted
state renamed = 0 persisted formerly oldName
state hidden: Text = "" secret

on Prepare
  log.Add("prepare")
  Automation.Stub(Math.Absolute, () => 1234)

on Start
  started += 1
  log.Add("start")

function Main()
  mainRan = true

function Double(x)
  return x * 2

function Greet(name, punctuation = "!")
  return "hello {name}{punctuation}"

function SleepThenSet()
  Time.Sleep(10Seconds)
  slept = true

function SleepBriefly()
  Time.Sleep(50Milliseconds)
  slept = true

function Bomb()
  throw Error(ErrorKind.UserError, "the handler exploded")

timer Tick every 1Minute => ticks += 1

window MainWindow
  Title: "Scenario"
  Width: 640
  Height: 1000

  Column
    Padding: 8
    Gap: 4

    Button "Plus" => count += 1
      Name: PlusButton
      on DoubleClick => log.Add("double")
      on RightClick => log.Add("right")
      on PointerEnter => log.Add("hover")

    Button "Bomb" => Bomb()
      Name: BombButton

    Text "Count: {count}"
      Name: CountText

    Input "Name"
      Name: DraftInput
      Value <=> draft
      on Submit(value) => submitted = value

    TextArea "Notes"
      Name: NotesArea
      Value <=> notes

    CheckBox "Agree"
      Name: AgreeBox
      Checked <=> agreed

    Switch "Notify"
      Name: NotifySwitch
      Checked <=> notify

    Slider
      Name: VolumeSlider
      Minimum: 0
      Maximum: 100
      Value <=> volume

    Dropdown "Urgency"
      Name: UrgencyDropdown
      Items: ["Low", "Medium", "High"]
      Value <=> urgency

    ListView
      Name: RowList
      Items: rows
      ItemHeight: 24
      Height: 80
      SelectedIndex <=> selected

      item(entry, index)
        Text(entry.Name)

    ScrollView
      Name: Scroller
      Height: 40
      on Scroll(event) => scrolledTo = event.Y

      Column
        for index in 0..30
          Text "line {index}"

    TabView
      Name: Tabs
      SelectedIndex <=> tab

      Tab "First"
        Text "first content"

      Tab "Second"
        Text "second content"

""";

    public static readonly IReadOnlyList<(string Name, string Body, string Failure)> Scenarios =
    [
        ("ClickRunsTheDefaultHandler", "Automation.Click(MainWindow.PlusButton)\nAssertEqual(1, count)", ""),
        ("ClickTwiceCountsTwice", "Automation.Click(MainWindow.PlusButton)\nAutomation.Click(MainWindow.PlusButton)\nAssertEqual(2, count)", ""),
        ("ClickUpdatesTheDisplayedText", "Automation.Click(MainWindow.PlusButton)\nAssertEqual(\"Count: 1\", Automation.Text(MainWindow.CountText))", ""),
        ("DoubleClickFiresTheDoubleClickHandler", "Automation.DoubleClick(MainWindow.PlusButton)\nAssert(log.Contains(\"double\"))", ""),
        ("RightClickFiresTheRightClickHandler", "Automation.RightClick(MainWindow.PlusButton)\nAssert(log.Contains(\"right\"))", ""),
        ("HoverFiresThePointerEnterHandler", "Automation.Hover(MainWindow.PlusButton)\nAssert(log.Contains(\"hover\"))", ""),
        ("ClickAFoundNode", "Automation.Click(Automation.FindText(\"Plus\"))\nAssertEqual(1, count)", ""),
        ("ClickWithAStringIsATypeError", "Automation.Click(\"Plus\")", "must be a Node"),
        ("TypeTextSetsTheValue", "Automation.TypeText(MainWindow.DraftInput, \"Milk\")\nAssertEqual(\"Milk\", draft)", ""),
        ("TypeTextReplacesWhatWasThere", "Automation.TypeText(MainWindow.DraftInput, \"Milk\")\nAutomation.TypeText(MainWindow.DraftInput, \"Tea\")\nAssertEqual(\"Tea\", draft)", ""),
        ("TypeTextCanAppend", "Automation.TypeText(MainWindow.DraftInput, \"ab\")\nAutomation.TypeText(MainWindow.DraftInput, \"cd\", replace: false)\nAssertEqual(\"abcd\", draft)", ""),
        ("TypeTextWithEmptyTextClears", "Automation.TypeText(MainWindow.DraftInput, \"ab\")\nAutomation.TypeText(MainWindow.DraftInput, \"\")\nAssertEqual(\"\", draft)", ""),
        ("TypeTextIntoATextArea", "Automation.TypeText(MainWindow.NotesArea, \"line\")\nAssertEqual(\"line\", notes)", ""),
        ("TypeTextShowsInTheTree", "Automation.TypeText(MainWindow.DraftInput, \"visible\")\nAssert(Automation.Tree().Contains(\"visible\"))", ""),
        ("PressKeyEnterSubmitsTheFocusedInput", "Automation.TypeText(MainWindow.DraftInput, \"hello\")\nAutomation.PressKey(Key.Enter)\nAssertEqual(\"hello\", submitted)", ""),
        ("PressKeyWithAModifierIsAccepted", "Automation.TypeText(MainWindow.DraftInput, \"hello\")\nAutomation.PressKey(Key.A, [ModifierKey.Control])", ""),
        ("PressKeyNeedsAKey", "Automation.PressKey(\"Enter\")", "Key member"),
        ("FocusThenPressEnterSubmits", "draft = \"kept\"\nAutomation.Focus(MainWindow.DraftInput)\nAutomation.PressKey(Key.Enter)\nAssertEqual(\"kept\", submitted)", ""),
        ("SetValueChecksACheckBox", "Automation.SetValue(MainWindow.AgreeBox, true)\nAssert(agreed)", ""),
        ("SetValueUnchecksACheckBox", "Automation.SetValue(MainWindow.AgreeBox, true)\nAutomation.SetValue(MainWindow.AgreeBox, false)\nAssert(!agreed)", ""),
        ("SetValueTurnsASwitchOn", "Automation.SetValue(MainWindow.NotifySwitch, true)\nAssert(notify)", ""),
        ("SetValueMovesASlider", "Automation.SetValue(MainWindow.VolumeSlider, 75)\nAssertEqual(75, volume)", ""),
        ("SetValueAcceptsAFractionForASlider", "Automation.SetValue(MainWindow.VolumeSlider, 12.5)\nAssertEqual(12.5, volume)", ""),
        ("SetValueWritesAnInput", "Automation.SetValue(MainWindow.DraftInput, \"typed\")\nAssertEqual(\"typed\", draft)", ""),
        ("SetValueRejectsTheWrongType", "Automation.SetValue(MainWindow.AgreeBox, 1)", "Condition"),
        ("SetValueOnAButtonIsUnsupported", "Automation.SetValue(MainWindow.PlusButton, 1)", "Automation.SetValue works on"),
        ("SelectChoosesADropdownItem", "Automation.Select(MainWindow.UrgencyDropdown, \"High\")\nAssertEqual(\"High\", urgency)", ""),
        ("SelectOfAMissingDropdownItemFails", "Automation.Select(MainWindow.UrgencyDropdown, \"Nope\")", "Nope"),
        ("SelectChoosesAListRowByItem", "Automation.Select(MainWindow.RowList, rows[1])\nAssertEqual(1, selected)", ""),
        ("SelectChoosesAListRowByPosition", "Automation.Select(MainWindow.RowList, 2)\nAssertEqual(2, selected)", ""),
        ("SelectOfAMissingRowFails", "Automation.Select(MainWindow.RowList, Entry(Name: \"zzz\"))", "no item equal"),
        ("SelectChoosesATab", "Automation.Select(MainWindow.Tabs, \"Second\")\nAssertEqual(1, tab)", ""),
        ("SelectOfAMissingTabFails", "Automation.Select(MainWindow.Tabs, \"Third\")", "Third"),
        ("SelectOnAButtonIsUnsupported", "Automation.Select(MainWindow.PlusButton, \"x\")", "Automation.Select works on"),
        ("TextReadsALabel", "AssertEqual(\"Count: 0\", Automation.Text(MainWindow.CountText))", ""),
        ("TextReadsTheValueOfAnInput", "draft = \"abc\"\nAssertEqual(\"abc\", Automation.Text(MainWindow.DraftInput))", ""),
        ("TextOfAContainerIsEmpty", "AssertEqual(\"\", Automation.Text(MainWindow.Scroller))", ""),
        ("FindTextFindsALabel", "Automation.FindText(\"Count: 0\")", ""),
        ("FindTextOfAMissingTextIsNotFound", "AssertThrows(ErrorKind.NotFoundError, () => Automation.FindText(\"Ghost\"))", ""),
        ("FindTextListsTheTextsThatExist", "Automation.FindText(\"Ghost\")", "Count: 0"),
        ("FindTextFindsTextInAList", "Automation.FindText(\"b\")", ""),
        ("TreeShowsTheNodes", "Assert(Automation.Tree().Contains(\"PlusButton\"))\nAssert(Automation.Tree().Contains(\"CountText\"))", ""),
        ("TreeOfAWindowShowsItsNodes", "Assert(Automation.Tree(Automation.Windows().First()).Contains(\"DraftInput\"))", ""),
        ("TreeFollowsState", "count = 5\nAssert(Automation.Tree().Contains(\"Count: 5\"))", ""),
        ("WindowsListsTheOpenWindow", "AssertEqual(1, Automation.Windows().Length)", ""),
        ("ScreenshotWritesAPng", "constant path = Automation.Screenshot()\nAssert(FileSystem.Exists(path))\nAssert(path.EndsWith(\".png\"))", ""),
        ("ScreenshotHonorsAnExplicitPath", "constant path = Automation.Screenshot(path: \"scenario-shot.png\")\nAssert(path.EndsWith(\"scenario-shot.png\"))\nAssert(FileSystem.Exists(path))\nFileSystem.Remove(path)", ""),
        ("ScrollMovesAScrollView", "Automation.Scroll(MainWindow.Scroller, 0, -3)\nAssert(scrolledTo > 0)", ""),
        ("StatesAreReadableAndWritable", "count = 7\nAssertEqual(7, count)", ""),
        ("FunctionsCanBeCalled", "AssertEqual(\"hello Bob!\", Greet(\"Bob\"))", ""),
        ("OnPrepareRunsBeforeOnStart", "AssertEqual([\"prepare\", \"start\"], log)", ""),
        ("OnStartRunsOnce", "AssertEqual(1, started)", ""),
        ("MainDoesNotRun", "Assert(!mainRan)", ""),
        ("RuntimeIsTestIsTrue", "Assert(Runtime.IsTest)", ""),
        ("TheTimerFiresOnAdvance", "Automation.AdvanceTime(3Minutes)\nAssertEqual(3, ticks)", ""),
        ("TheTimerDoesNotFireEarly", "Automation.AdvanceTime(59Seconds)\nAssertEqual(0, ticks)\nAutomation.AdvanceTime(1Second)\nAssertEqual(1, ticks)", ""),
        ("TimersDoNotRunOnTheirOwn", "AssertEqual(0, ticks)", ""),
        ("ASleepingTaskResumesOnAdvance", "Task.Start(SleepThenSet)\nAutomation.AdvanceTime(5Seconds)\nAssert(!slept)\nAutomation.AdvanceTime(5Seconds)\nAssert(slept)", ""),
        ("WaitUntilReturnsWhenTrue", "Automation.WaitUntil(() => count == 0)", ""),
        ("WaitUntilWaitsForATask", "Task.Start(SleepBriefly)\nAutomation.WaitUntil(() => slept, 5Seconds)\nAssert(slept)", ""),
        ("WaitUntilTimesOut", "AssertThrows(ErrorKind.TimeoutError, () => Automation.WaitUntil(() => false, 50Milliseconds))", ""),
        ("WaitUntilTimeoutFailsTheTest", "Automation.WaitUntil(() => false, 50Milliseconds)", "still false"),
        ("WaitUntilNeedsABoolean", "Automation.WaitUntil(() => 1, 50Milliseconds)", "Condition"),
        ("AdvanceTimeNeedsADuration", "Automation.AdvanceTime(5)", "Duration"),
        ("StubReplacesABuiltin", "Automation.Stub(Uuid.New, () => \"fixed\")\nAssertEqual(\"fixed\", Uuid.New())", ""),
        ("StubReplacesABuiltinWithArguments", "Automation.Stub(Math.Maximum, () => 99)\nAssertEqual(99, Math.Maximum(1, 2))", ""),
        ("StubMayDeclareFewerParameters", "Automation.Stub(Math.Maximum, a => a)\nAssertEqual(4, Math.Maximum(4, 2))", ""),
        ("StubReplacesAScriptFunction", "Automation.Stub(Double, () => 7)\nAssertEqual(7, Double(3))", ""),
        ("CallsToRecordsBuiltinCalls", "Automation.Stub(Math.Maximum, () => 0)\nMath.Maximum(1, 2)\nMath.Maximum(3, 4)\nAssertEqual([[1, 2], [3, 4]], Automation.CallsTo(Math.Maximum))", ""),
        ("CallsToFillsDefaults", "Automation.Stub(Greet, () => \"\")\nGreet(\"a\")\nAssertEqual([[\"a\", \"!\"]], Automation.CallsTo(Greet))", ""),
        ("CallsToTreatsNamedAndPositionalAlike", "Automation.Stub(Greet, () => \"\")\nGreet(\"a\", \"?\")\nGreet(punctuation: \"?\", name: \"a\")\nAssertEqual(Automation.CallsTo(Greet)[0], Automation.CallsTo(Greet)[1])", ""),
        ("StubbingAgainKeepsTheCalls", "Automation.Stub(Double, () => 1)\nDouble(5)\nAutomation.Stub(Double, () => 2)\nAssertEqual(2, Double(6))\nAssertEqual([[5], [6]], Automation.CallsTo(Double))", ""),
        ("StubWithTooManyParametersFails", "Automation.Stub(Math.Maximum, (a, b, c) => 1)", "fewer"),
        ("StubNeedsAFunction", "Automation.Stub(Math.Maximum, 5)", "function"),
        ("CallsToOfAnUnstubbedFunctionFails", "Automation.CallsTo(Math.Maximum)", "not stubbed"),
        ("StubsFromOnPrepareApply", "AssertEqual(1234, Math.Absolute(-5))", ""),
        ("StubsDoNotLeakIntoOtherTests", "Assert(Uuid.New() != \"fixed\")", ""),
        ("AStubDoesNotChangeOtherFunctions", "Automation.Stub(Math.Maximum, () => 99)\nAssertEqual(1, Math.Minimum(1, 2))", ""),
        ("ProcessRunIsDeniedWithoutAStub", "AssertThrows(ErrorKind.PermissionError, () => Process.Run([\"true\"]))", ""),
        ("HttpIsDeniedWithoutAStub", "AssertThrows(ErrorKind.PermissionError, () => Http.Get(\"http://127.0.0.1:1/\"))", ""),
        ("ClipboardWritesAreDeniedWithoutAStub", "AssertThrows(ErrorKind.PermissionError, () => Desktop.Clipboard.Write(\"x\"))", ""),
        ("AStubbedProcessRunIsAllowed", "Automation.Stub(Process.Run, () => null)\nProcess.Run([\"true\"])\nAssertEqual(1, Automation.CallsTo(Process.Run).Length)", ""),
        ("FileSystemReadsRemainAvailable", "Assert(FileSystem.Exists(\"/\"))", ""),
        ("RestartKeepsPersistedStates", "persistedCount = 5\nAutomation.Restart()\nAssertEqual(5, persistedCount)", ""),
        ("RestartStartsFromStoredValues", "Automation.Restart(stored: Map(persistedCount: 42))\nAssertEqual(42, persistedCount)", ""),
        ("RestartAcceptsAFormerStateName", "Automation.Restart(stored: Map(oldName: 9))\nAssertEqual(9, renamed)", ""),
        ("RestartAcceptsTheCurrentStateName", "Automation.Restart(stored: Map(renamed: 11))\nAssertEqual(11, renamed)", ""),
        ("RestartIgnoresSecretStates", "Automation.Restart(stored: Map(hidden: \"leak\"))\nAssertEqual(\"\", hidden)", ""),
        ("RestartWithStoredValuesReplacesWhatWasSaved", "persistedCount = 5\nAutomation.Restart(stored: Map())\nAssertEqual(0, persistedCount)", ""),
        ("RestartResetsStatesThatAreNotPersisted", "count = 5\nAutomation.Restart()\nAssertEqual(0, count)", ""),
        ("RestartRunsPrepareAndStartAgain", "log.Add(\"before\")\nAutomation.Restart()\nAssertEqual([\"prepare\", \"start\"], log)", ""),
        ("RestartKeepsThePrepareStubs", "Automation.Restart()\nAssertEqual(1234, Math.Absolute(-5))", ""),
        ("RestartDropsStubsInstalledByTheBody", "Automation.Stub(Uuid.New, () => \"fixed\")\nAutomation.Restart()\nAssert(Uuid.New() != \"fixed\")", ""),
        ("RestartReopensTheWindow", "Automation.Restart()\nAssertEqual(1, Automation.Windows().Length)\nAutomation.Click(MainWindow.PlusButton)\nAssertEqual(1, count)", ""),
        ("RestartKeepsLocalsOfTheBody", "constant mark = 7\nAutomation.Restart()\nAssertEqual(7, mark)", ""),
        ("RestartTwice", "Automation.Restart(stored: Map(persistedCount: 1))\nAutomation.Restart()\nAssertEqual(1, persistedCount)", ""),
        ("RestartNeedsAMap", "Automation.Restart(5)", "map of saved values"),
        ("AFailingAssertionFailsTheTest", "AssertEqual(1, 2)", "Values are not equal"),
        ("AThrownErrorFailsTheTest", "throw Error(ErrorKind.UserError, \"custom failure\")", "custom failure"),
        ("ExitFailsTheTest", "Exit(3)", "Exit(3)"),
        ("AnErrorInAHandlerFailsTheTest", "Automation.Click(MainWindow.BombButton)", "the handler exploded"),
        ("AssertThrowsPassesForTheExpectedKind", "AssertThrows(ErrorKind.ValueError, () => Automation.AdvanceTime(0Seconds - 1Second))", ""),
    ];
}
