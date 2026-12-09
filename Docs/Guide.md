# Guide

Everything needed to write a correct Control Script file, on one page. `ctrl docs --guide` prints this text. The language and library documents are the reference; this is the working summary, written to be read in full before writing a script.

## Shape of a file

Top level, in this order (advisory, all optional): `application` metadata, `import` lines, `enumeration` and `record` declarations, `state`, `derive`, functions, timers and services, `on Start`, components, windows or a `tray`, then `test` entities. Top-level names can be used before they are declared. A file with a `function Main()` runs it at start. A file with a window opens it. The instance ends when nothing is left to do.

`application` takes `Name`, `Description`, `Singleton`, `KeepAlive` and `Permissions`. Permissions are `Shell`, `ReadFiles`, `WriteFiles`, `RunScripts`, `ClipboardRead`, `ClipboardWrite`, `Environment`, `Network`, `Dbus`, `ReadWindows`, `ControlWindows`, `ControlInput`, `CaptureScreen`, `GlobalHotkeys`, `ReadProcesses`, `ReadStore`, `WriteStore`, `Power`, `Compositor` and `Agents`, written `Permission.Shell`. Notifications, `Storage`, `Format`, `Time` and most system information need none. Declare only what the script uses: a script in a trusted folder gets at most that folder's ceiling, and leaving `Permissions` out asks the user for everything.

## Syntax in one screen

```
// Indentation is the structure: two spaces, no tabs, no braces, no semicolons.
let count = 0                              // mutable
constant limit = 10                        // not reassignable
state items: List<String> = [] persisted   // reactive, kept between runs
derive total = items.Length                // recomputed when items changes

function Add(name: String, times = 1) -> Integer
  for index in 0..times                    // 0..3 excludes 3, 0..=3 includes it
    items.Add(name)
  items.Length                             // the last expression is the result

function Double(value) => value * 2        // one-line body
constant label = if total > 3 then "Many" else "Few"
constant quoted = "Total is {total}"       // interpolation, the only use of braces

match page                                 // enumeration members, no strings
  Page.Overview => Show()
  Page.Details =>
    Prepare()
    Show()

try
  Risky()
catch failure
  Log.Error(failure.Message)

constant settings = Map(theme: "dark", size: 12)   // maps use Map(...), keys are camelCase
constant origin = Coordinates(X: 1, Y: 2)          // records use their name and their field names
constant open = items.Where(!_.Done)               // _ is the item in a one-argument lambda
constant entry = Map(mount, size)                  // same as Map(mount: mount, size: size)
constant placement: Alignment = .Center            // enumeration shorthand where the type is known
```

- Conditions are `Boolean` or `null` only. Write `name != null`, never `if name`.
- `+` adds numbers and joins strings only with strings. Use interpolation for mixed text.
- Names are spelled out and cased like C#. PascalCase: entities, functions (built-in and your own, including `Main`), properties, events, node names, widgets, types, enumeration members and record fields (`Description`, `Minimum`, `Click`). camelCase: every value you bind and every parameter, including named arguments in calls, loop variables, lambda parameters, `let`, `constant`, `state` and `derive` names, and the globals `arguments`, `thisWindow` and `event` (`description`, `minimum`). Keywords are lowercase. A name whose casing does not fit what it declares is `W0101`. An unknown name is reported with the nearest real one, and `ctrl fix` applies it.
- Choices are enumeration members, never strings. Write `.Center` where the expected type is known (a property, a parameter, one side of `==`, a return) and `Alignment.Center` anywhere else or at the start of a line, including `match` arms.
- Options are named arguments: `Process.Run(command, timeout: 5Seconds)`.
- Durations are `250Milliseconds`, `2Seconds`, `5Minutes`. Colors are `#3b82f6`. A percent is `50%`.
- A multi-line expression continues inside `(` `[`, after an operator, or when the next line starts with `.`, `|>`, `&&`, `||` or `??`.
- A lambda is a single expression: `item => item.Name`. Anything longer is a named function.

## A window

```
state count = 0

window MainWindow
  Title: "Counter"
  Width: 300

  Column
    Padding: 16
    Gap: 8
    Align: .Center

    Text "Count: {count}"
      FontSize: 24

    Button "Add" => count += 1
      Variant: .Primary
```

- A node is `Widget "primary argument"` with its properties, handlers and children indented below it. A name or dotted name may follow directly (`Text todo.Description`) and any other computed argument is `Text(expression)`. A component's first parameter is its primary argument (`Card "Account"`). The primary argument is also a property (`Placeholder: "x"`).
- `Property: Expression` is reactive. `Property <=> Target` is two-way (`Value <=> draft`).
- Containers: `Row`, `Column`, `Stack`, `Grid`, `ScrollView`, `Splitter`, `TabView`. Content: `Text`, `Button`, `Input`, `TextArea`, `CheckBox`, `Switch`, `Slider`, `Dropdown`, `DatePicker`, `Progress`, `Image`, `ListView`, `TableView`, `Canvas`. Menus: `MenuBar`, `ContextMenu`. `ctrl docs Widget` lists any widget's properties and events.
- `Grow: 1` takes free space. `Align` and `Justify` position children. `Gap` and `Padding` space them.
- Repeat with `for item in items`. A record marks its identifying field with `key` (`Identifier: Integer key`), and strings, numbers and enumeration members identify themselves. Otherwise write `key item.Something`. Conditions use `if` and `match` on their own lines with nodes below.
- A node line ends with `=> Statement` for the widget's default event (`Click` for `Button`, `Submit` for `Input`, `Change` for the other controls, `Select` for lists and tables). Other events use `on Event(payload)` below the node.
- Nodes with a literal label are named for you (`Button "Add"` is `AddButton`). Tests, `ctrl input` and `ctrl inspect` use the name, and `MainWindow.AddButton` reaches it from code. Add `Name:` only for a computed label or a shorter name.
- `component Card(title: String)` with a `slot` makes reusable pieces, and `style Primary` shares properties.
- A dialog is a `hidden` window used like a function: `if Confirm.Ask("Delete?") == true` waits for `thisWindow.Close(true)`. Closing it any other way gives `null`.
- `tray Name` takes `Icon`, `Tooltip`, `on Click` and `MenuItem` children. A visible tray keeps the instance alive after the window closes, so add `MenuItem "Show"` with `on Click => MainWindow.Open()`.

## Reusing code and UI

```
import "Kit/Look" as Look            // Look.Primary, Look.Slate, Look.Card(...)
import styles from "Kit/Look"        // also apply its `style for Widget` blocks

style Danger for Button extends Look.Primary
  Background: Theme.Danger

component Page(title: String, describe: (Function(String) -> String)? = null)
  Column
    Row
      Text title
      slot Actions                   // named slot
    slot                             // everything else

window MainWindow
  Page("Contacts")
    slot Actions
      Button "Add" => Add()
    Text "Main content"
```

- Importing names never changes the look. Another file's `style for Button` applies only after `import styles from`. The entry file's own type styles beat requested ones, and a later request beats an earlier one.
- Anything exported can be written through the alias, including node lines, `style for Look.Card`, and `extends` on styles and themes.
- Type callbacks (`onPick: Function(Item)`) so `ctrl check` catches a wrong argument.

## Which tool for what

| Need | Use |
| --- | --- |
| Run a command | `Process.Output(command)` for the text, `Process.Run(command)` for a `ProcessResult` |
| A shell or program in a window | `Terminal.Open(command)` and the `TerminalView` component of `System/Lib/TerminalView.ctrl` (`Examples/Terminal.ctrl`); `System/Lib/Tmux.ctrl` manages tmux sessions |
| Files | `FileSystem.ListDirectory(path, recursive: true)` gives entries with `Name Path IsFile IsDirectory Size Modified`. Also `FileSystem.ReadText`, `WriteText`, `AppendText`, `Path.Combine`, `Path.Matches`, `FileSystem.Copy`, `Storage.DataDirectory()`. `Time.Sleep(duration)` waits |
| Data formats | `Json.ReadFile(path)`, `Json.WriteFile(path, value, keyStyle: ...)`, the same for `Yaml`, `Toml`, `Csv`, `Xml` |
| Known data shape | `record`, then `Shape.FromMap(parsed)` |
| Strings | `ToLowerCase ToUpperCase Trim Split Contains StartsWith Replace Lines` |
| Lists and maps | `Add Remove Where Select Find Any Sum Join Sorted Distinct Take`. `GroupBy(selector)` returns a map from key to list. `for [name, item] in map`, `map.Get(key)`, `map[key] = value` |
| Time | `Time.Format(Time.UnixMilliseconds(), format: TimeFormat.Date)`, `Time.Today()` (updates bindings at midnight), `Format.Duration`, `Format.Clock` |
| Hash, ids | `Hash.ComputeFile(path)`, `Hash.Compute(value)`, `Base64`, `Uuid.New()` |
| Web, database | `Http.GetJson(url)`, `Http.Post`, `Database.Open(path)` then `Query`, `Execute` |
| Remember settings | `state name = initial persisted`, or `Storage` |
| Share data between scripts | `state theme = .Dark shared "ui/theme"`, or `DataStore.Get(key)`, `Set`, `Update`, `Watch`, `Collection(name)` (permissions `ReadStore`, `WriteStore`) |
| Style controls and windows | `style for Button`, `style Primary for Button`, parts such as `Thumb`, themes with type styles, `Decorated: false` with `TitleBar` |
| System facts | `System.Disks()`, `System.Memory()`, `System.Processes()`, `System.Battery()` |
| Show text for humans | `Format.Bytes`, `Format.Percent`, `Format.Relative`, `Format.Number` |
| Notify, clipboard | `Desktop.Notify(title, body: ...)`, `Desktop.Clipboard.Read()`, `.Write(text)` |
| Hotkey | `Desktop.RegisterHotkey(.S, [.Control, .Alternate], action)` |
| Other apps | `Desktop.Windows()`, `Desktop.SendKey`, `Desktop.Screenshot`, `Accessibility.Find(...)` then `Click()` |
| Desktop services | `Dbus.Proxy(...)`, `Dbus.Call`, `Dbus.Subscribe`, `Dbus.Describe` |
| Repeated work | `timer Name every 5Seconds => Work()`, `service` for loops |
| Run another script | `Runtime.Start(file)`, `Runtime.Execute(file)` |
| Command-line tool | `function Main(source: String, verbose: Boolean = false) -> Integer`: arguments, flags (`--verbose`, and `dryRun` becomes `--dry-run`), `--help` and the exit code come from the signature |
| Retry, parallel | `Retry(action)`, `Task.Select(items, transform)`, or `Task.Start(action, ...arguments)` and `task.Wait()` for explicit concurrency (there is no `await`) |
| Understand a value | `Print(Dump(value))` |
| Look up a built-in | `ctrl docs Namespace`, `ctrl docs --search word` |

Anything that fails throws an error with a kind, a message and a location. `try` and `catch` handle it, and an unhandled error in a handler shows on its window and in the log without stopping the script.

## Rules that prevent most mistakes

1. Run `ctrl check File.ctrl --json` after every edit, then `ctrl fix File.ctrl`. Repeat until clean.
2. Bindings (`Property: Expression`, `derive`) must be pure. Do work in handlers, effects and functions.
3. Use `@Exclusive` on a function triggered by a button that runs something slow, and `@Debounced(300Milliseconds)` on one triggered by typing.
4. Prefer a command literal in backticks (values are quoted) or a list of arguments over a plain string when running commands.
5. Use a `record` for data with known fields and a map only for unknown keys. Records catch a misspelled field before running.
6. Values and parameters are camelCase, so they cannot collide with PascalCase built-ins. Only top-level PascalCase declarations (entities, functions, records, enumerations) must avoid built-in names such as `Path`, `Process`, `Theme`, `Time`, `Key`, `Task`, `Row` or `Text` (`E0402`). `ctrl docs --names` lists them.
7. Check `Desktop.Supports(DesktopCapability.ControlWindows)` and similar before controlling windows, input or screenshots, because Wayland restricts them.
8. `constant` fixes the binding, not the contents: a constant list can still be added to. Use `Print` for output, `Log.*` for diagnostics, `Console.WriteError` for errors.
9. Files use their own key spelling: keep PascalCase records, write with `KeyStyle.LowerCamelCase` or `KeyStyle.SnakeCase`, read with `FromMap`.
10. Put behavior worth keeping in a `test` entity. Isolate the machine with `Automation.Stub(Desktop.Windows, () => fakeWindows)` and stubs in `on Prepare`; without `ctrl test --live`, unstubbed calls that reach the machine fail with `PermissionError`.
11. Text from the web, files, databases, window titles, the clipboard or process output is untrusted. Pass it to commands as a list or command literal and to SQL as parameters, never inside an interpolated shell or SQL string (`E0410`, `E0411`), and check paths built from it with `Path.Within`. Mark secrets with `secret`.

## The loop, and changing a script

1. `ctrl outline File.ctrl` to see what is where, `ctrl show File.ctrl Name` to read just one entity instead of the file, and `ctrl usages File.ctrl Name` for everything that depends on a name. Piped output is compact by default (`ok`, or one line per diagnostic), and `ctrl inspect` is cheaper and more exact than a screenshot.
2. Edit, then `ctrl check File.ctrl --json` and `ctrl fix File.ctrl`. For one precise change, `ctrl edit` checks the result and writes nothing if it would break the file.
3. Start a private runtime with `ctrl daemon --headless --runtime agent`. It has its own storage, so experiments never touch the user's saved data. Run with `ctrl run --runtime agent --attach File.ctrl` (flags before the file, script arguments after).
4. `ctrl inspect <id> --state` shows what exists, `ctrl screenshot <id>` how it looks, `ctrl input <id> click AddButton` uses it, `ctrl logs <id>` shows errors, `ctrl test File.ctrl` keeps what works.
5. Rename with `ctrl rename`, which follows every use and adds `formerly`. Give a new record field a default, and use `formerly OldName` for a renamed record field and `formerly oldName` for a renamed persisted state, so saved data keeps loading. Data that cannot convert is kept under `rejected`, visible in `ctrl storage`.
6. Edits to a running file hot reload and keep state. `ctrl reload` prints what changed, and a state reported dropped or reset while holding data means a rename or type change lost something.
