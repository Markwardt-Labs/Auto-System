# Usage

Runnable examples of Control Script, ordered from the smallest script to desktop control, followed by the working method for writing scripts with tools and the mistakes the analyzer catches. Each scenario is self-contained.

## The smallest script

```
function Main()
  Print("Hello from ctrl")
```

Save as `Hello.ctrl` and run `ctrl Hello.ctrl`, which runs it in the foreground and shows its output. A script with no windows, timers or services ends when `Main` returns.

## Run a command and use its output

```
function Main()
  constant branch = Process.Output(`git branch --show-current`)
  Print("On branch {branch}")

  constant result = Process.Run(["git", "status", "--short"], timeout: 10Seconds)
  if result.Success
    Print("{result.Output.Lines().Length} changed files")
  else
    Log.Warning("git failed: {result.ErrorOutput}")
```

- `Process.Output` returns trimmed output and throws `ProcessError` on failure, so it fits when failure should stop the script.
- `Process.Run` returns a `ProcessResult` for when failure is expected and handled.
- A command literal in backticks quotes interpolated values for the shell, and a list runs the program directly. Neither can be broken by spaces in a value.
- A script that runs commands declares `Permissions: [Permission.Shell]` in its `application` entity. Leaving `Permissions` out asks the user for everything, so declare what the script uses.

## Read, convert and write data

```
record Contact
  Name: String
  Email: String
  Age: Integer = 0

function Main()
  constant contacts = Csv.ReadFile("Contacts.csv").Select(line => Contact.FromMap(line))
  constant adults = contacts.Where(person => person.Age >= 18)
  Json.WriteFile("Adults.json", adults, 2)
  Print("{adults.Length} of {contacts.Length} are adults")
```

`FromMap` matches the CSV headers to the record's fields ignoring case, converts the text to the declared types, and throws a `ValueError` naming the field when a row cannot be converted. The same code works with `Json.ReadFile`, `Yaml.ReadFile` and `Toml.ReadFile`.

## A command-line tool

```
/// Counts the lines of each file that contain a word.
/// word: the word to look for
/// files: the files to search
/// ignoreCase: match upper and lower case alike
function Main(word: String, ...files: List<String>, ignoreCase: Boolean = false) -> Integer
  let total = 0
  for filePath in files
    constant hits = FileSystem.ReadLines(filePath).Where(line => HasWord(line, word, ignoreCase))
    Print("{filePath}: {hits.Length}")
    total += hits.Length
  if total == 0 then Console.WriteError("No matches")
  return if total > 0 then 0 else 1

function HasWord(line: String, word: String, ignoreCase: Boolean) -> Boolean
  if ignoreCase then return line.ToLowerCase().Contains(word.ToLowerCase())
  return line.Contains(word)
```

Run it as `ctrl Search.ctrl error --ignore-case Server.log Client.log`. The parameters become the usage (`ctrl Search.ctrl --help` prints it), `Boolean` parameters become flags, and option names are the camelCase parameter names hyphenated (`ignoreCase` becomes `--ignore-case`), and the returned integer is the exit code. For a transient failure, wrap the call: `Retry(() => Http.GetJson(address), attempts: 5)`. For many requests at once, `Task.Select(addresses, address => Http.GetJson(address), maximumConcurrency: 8)`.

## Call a web API

```
application
  Permissions: [Permission.Network]

function Main()
  constant place = Http.GetJson("https://api.example.com/places", query: Map(search: "Berlin"))
  Print(Dump(place))
```

`Http.GetJson` throws `NetworkError` on a failed connection or a non-success status. Use `Http.Get` and the `HttpResponse` fields (`Status`, `Text`) when the status itself matters. `Dump` prints any value as readable text, which is the quickest way to learn the shape of unfamiliar data.

## A window with state

```
state count = 0

window MainWindow
  Title: "Counter"

  Column
    Padding: 16
    Gap: 8

    Text "Count: {count}"

    Button "Add" => count += 1
```

Everything under `window` is a node tree. A property line is `Name: Value`, a child is `Widget "primary argument"` with its properties indented below it, and a handler is `=> Statement` at the end of the line for the widget's default event or `on EventName` for any other. Changing a `state` updates exactly the nodes that read it. A node with a literal label is named for you (`Button "Add"` is `AddButton`), which makes the window drivable by tests and by `ctrl input` with no extra line.

## Share a look and components between scripts

Put the theme, styles, components and dialogs in a folder that several scripts import. In `Kit/Look.ctrl`:

```
theme Slate extends Dark
  Accent: #38bdf8

style Primary for Button
  Background: Theme.Accent
  Color: Theme.AccentText

style for Button
  CornerRadius: 8

window Confirm(question: String) hidden
  Kind: .Dialog
  Column
    Text question
    Row
      Button "Cancel" => thisWindow.Close(false)
      Button "Yes" => thisWindow.Close(true)
```

In each script beside the folder:

```
import "Kit/Look" as Kit
import styles from "Kit/Look"

function Remove(name: String)
  if Kit.Confirm.Ask("Remove {name}?") == true
    names.Remove(name)
```

- The first import gives names. The second applies the kit's `style for Button`.
- Compare the answer with `== true`, because a dialog closed from its title bar returns `null`.
- Put a kit shared by scripts in different folders in the shared library folder and import it as `lib:Name`.

## Show tabular data

```
state disks: List<DiskInformation> = []

on Start => disks = System.Disks()

window MainWindow
  TableView
    Items: disks

    TableColumn "Mount"
      Value: disk => disk.Mount

    TableColumn "Used"
      Value: disk => Format.Bytes(disk.Used)
      SortKey: disk => disk.Used
```

Clicking a header sorts. `SortKey` makes the sort follow the number while the cell shows the formatted text.

## Remember settings

```
state volume = 50 persisted
state recentFiles: List<String> = [] persisted
```

`persisted` keeps the value between runs, restored with its annotation checked. For keys that are not known in advance, use `Storage.Get(key)` and `Storage.Set(key, value)`.

## Work in the background

```
enumeration BackupStatus
  Idle
  Running
  Done

state status = BackupStatus.Idle

@Exclusive
function Backup()
  status = BackupStatus.Running
  Process.Output(`rsync -a /home/user/Documents /mnt/backup/`, timeout: 30Minutes)
  status = BackupStatus.Done

timer Nightly every 24Hours => Backup()

state results: List<String> = []

@Debounced(300Milliseconds)
function Search(query: String)
  results = FileSystem.Glob("**/*{query}*", Path.Expand("~/Documents"))
```

A timer, `service` or handler runs as a task and never blocks the window. `@Exclusive` ignores a second call while one runs, and `@Debounced` waits for typing to pause. Use `service` for work that loops, such as following a log or listening for D-Bus signals, and give it `restart` to survive failures.

## Notify and control the desktop

```
application
  Permissions: [Permission.Shell, Permission.ReadWindows, Permission.ControlWindows, Permission.ControlInput, Permission.ClipboardWrite]

function Main()
  Desktop.Notify("Build finished", "All tests passed", urgency: NotificationUrgency.Low)
  Desktop.Clipboard.Write(Process.Output(`git rev-parse HEAD`))

  constant editor = Desktop.FindWindow(applicationName: "code")
  if editor != null
    Desktop.FocusWindow(editor)
    Desktop.SendKey(Key.S, [ModifierKey.Control])
```

Check `Desktop.Supports(DesktopCapability.ControlWindows)` first when a script must also run on Wayland. An unsupported call throws `UnsupportedError` naming the missing capability.

## Control another application's interface

```
function Main()
  constant saveButton = Accessibility.Find(
    application: "gedit",
    role: AccessibleRole.Button,
    name: "Save")
  if saveButton != null && saveButton.IsEnabled
    saveButton.Click()
```

Accessibility addresses controls by role and name, so it keeps working when the window moves or the theme changes. Use `Accessibility.FindAll(application: "gedit")` and print the names and roles with `Dump` to learn what an unfamiliar application exposes. When an application exposes nothing, fall back to `Desktop.SendKey`, `Desktop.TypeText` and `Desktop.ClickPointer`.

## Use a desktop service over D-Bus

```
function Main()
  constant names = Dbus.ListServices(MessageBus.Session)
  Print(names.Where(service => service.StartsWith("org.freedesktop.")))

  for entry in Dbus.Describe(MessageBus.Session, "org.freedesktop.Notifications", "/org/freedesktop/Notifications")
    Print(entry.Name, entry.Methods.Select(member => member.Name))

  constant notifications = Dbus.Proxy(
    MessageBus.Session,
    "org.freedesktop.Notifications",
    "/org/freedesktop/Notifications",
    "org.freedesktop.Notifications")
  Print(notifications.Call("GetServerInformation"))
```

The first call finds which services exist, and `Describe` lists the methods, properties and signals of one of them with their argument types. A `Proxy` remembers the bus, service, object and interface, so repeated calls name only the member. With that, `Dbus.Call`, `Dbus.GetProperty` and `Dbus.Subscribe` can drive media players, network settings, power management and other services without bindings.

## Test what you built

```
test AddingIncrementsTheCount
  Automation.Click(MainWindow.AddButton)
  Automation.Click(MainWindow.AddButton)
  AssertEqual(2, count)

test TheCounterShowsItsValue
  Automation.Click(MainWindow.AddButton)
  Assert(Automation.Tree().Contains("Count: 1"))
```

`ctrl test Counter.ctrl` runs each test in a fresh offscreen instance and reports failures with the difference between expected and actual and a screenshot of each window. Time is virtual, so `Automation.AdvanceTime(5Seconds)` fires every timer due in that time at once. A test also fails when a timer, service or window binding fails while it runs, and without `--live` a call that reaches the machine (a command, the network, another application's windows) fails with `PermissionError` unless the test stubbed it.

## Test against a fake machine

```
test SavesTheLayoutOfTheOpenWindows
  Automation.Stub(Desktop.Windows, () => [
    DesktopWindow(
      Identifier: "1", Title: "Notes", ApplicationName: "gedit", ProcessId: 10,
      X: 0, Y: 0, Width: 800, Height: 600,
      IsFocused: true, IsMinimized: false, IsMaximized: false, IsOwn: false)])
  Automation.Stub(UserInterface.Dialog.Prompt, () => "Writing")
  SaveCurrentLayout()
  AssertEqual(["Writing"], layouts.Select(item => item.Name))
```

Anything that touches the machine can be replaced for one test: the desktop, dialogs, `Http`, `Database.Open`, `Process.Run`. `Automation.CallsTo(Process.Run)` lists the calls made to a stub, so a test can also check that the script ran the right command. Built-in records such as `DesktopWindow` are constructed by name like any record.

## Change a script that already has saved data

A to-do list saves its items with `state todos: List<TodoItem> = [] persisted`. Adding due dates and renaming a field must not lose what users already have:

```
record TodoItem
  Identifier: Integer
  Description: String
  Done: Boolean = false
  DueDate: Integer? = null
  Notes: String = "" formerly Comment

state filter: TodoFilter = TodoFilter.All persisted
state todos: List<TodoItem> = [] persisted

on Prepare
  Automation.Stub(Desktop.Notify, () => null)

test OldSavedTodosStillLoad
  Automation.Restart(stored: Map(todos: [
    Map(Identifier: 1, Description: "Pay rent", Done: false, Comment: "March")]))
  AssertEqual(null, todos.First().DueDate)
  AssertEqual("March", todos.First().Notes)
```

`DueDate` has a default, so records saved before it existed load with `null`. `Notes` was called `Comment`, and `formerly` makes the saved data convert. `Automation.Restart` starts the file from data shaped like an older version's storage, so the test proves the migration instead of hoping. To see what a user's file actually contains, `ctrl storage Todos show todos`, and anything that could not be converted is under `rejected` instead of lost.

For a renamed state, `ctrl rename Todos.ctrl items todos` does the edit and the `formerly` together, and `ctrl usages Todos.ctrl todos` first shows every place it is used.

## Working method with the command line

Each step answers one question. Use the cheapest step that can answer it.

| Question | Command |
| --- | --- |
| What is in this file, and where? | `ctrl outline File.ctrl --json` |
| Is the edit valid? | `ctrl check File.ctrl --json`, then `ctrl fix File.ctrl` |
| What does a built-in take or return? | `ctrl docs Http`, `ctrl docs --search clipboard` |
| Does it start? | `ctrl daemon --headless --runtime agent`, then `ctrl run --runtime agent --attach File.ctrl` |
| What is it showing and what is its state? | `ctrl inspect <id> --state --runtime agent` |
| Does it look right? | `ctrl screenshot <id> -o Check.png --runtime agent` |
| Does it respond? | `ctrl input <id> click AddButton --runtime agent` |
| Does it keep working? | `ctrl test File.ctrl` |

A headless runtime keeps windows off the user's screen while a script is being developed. Edits to a running file hot reload with state preserved, so the loop is: edit, `check`, look at `inspect` or `logs`, repeat.

## Mistakes the analyzer catches

Most mistakes in a new script are caught by `ctrl check` with a suggested fix that `ctrl fix` can apply.

| Mistake | Report |
| --- | --- |
| A string where an option is expected: `Align: "Center"` | `E0301` expected `Alignment`, found `String`. Fix: `Alignment.Center`. |
| A misspelled property: `Colour: #fff` | `E0204` unknown property on `Text`. Fix: `Color`. |
| A misspelled record field: `todo.Descripton` | `E0205` unknown field on `TodoItem`. Fix: `Description`. |
| A string used as a condition: `if name` | `E0302` conditions must be `Boolean` or `null`. Fix: `name != null`. |
| Adding a string and a number: `"Total: " + count` | `E0303` mixed types. Fix: `"Total: {count}"`. |
| A binding that changes state or calls a suspending function | `E0304` bindings must be pure. Move the work to a handler or effect. |
| A tab in indentation | `E0102`. Fix: two spaces. |
| A line indented deeper than its opener allows | `E0103` unexpected indent. |
| A dedent to a level no block uses | `E0104` inconsistent indent. |
| Braces or semicolons | `E0101` blocks are indented. Fix: remove them and indent the block. |
| A name whose casing does not fit what it declares: a state `Count`, a function `add` | `W0101` casing does not fit. Fix: the corrected spelling, here `count` and `Add`. |
| `for` in a node tree without `key` | `W0401`. Fix: `key item.Identifier`. |
| A top-level function, entity, record or enumeration named like a built-in: `function Path()` | `E0402` the name is a protected built-in. Rename it. Values and parameters are camelCase, so they cannot collide. |
| `await`, `async` or `spawn` | `E0415` these are not part of the language. Calling a suspending function waits for it already. For concurrency use `Task.Start(action, ...arguments)` and `task.Wait()`. |
| A style that extends a type style, a non-style or itself | `E0420` extend a named style. |
| A `slot Name` block outside a component usage, an unknown or twice-filled slot, or content for a component with no unnamed `slot` | `E0421` fill only slots the component declares, directly under its usage. |
| A component that always contains itself, or UI nested more than 200 components deep or past 20,000 elements | `E0422` (or `StackError` at run time) end the recursion with `if`, `for` or `match`, and show long lists in a `ListView` or `TableView`. |
| An imported `style for Button` that seems to do nothing | Importing names does not apply type styles. Add `import styles from "path"`. |
