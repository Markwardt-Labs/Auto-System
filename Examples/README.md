# Examples

Runnable Control Script files. The top-level files are small, realistic tools and windows. The folders are focused tours: each file does something coherent while showing one group of language features. Every file passes `ctrl check` and `ctrl fmt --check` with no output beyond `ok`.

Run a command-line tool with `ctrl Examples/Greeting.ctrl --shout Ada`, and a window with `ctrl run Examples/Counter.ctrl`. Files under `Interface/` open windows, and so do `Concurrency/ProgressWindow.ctrl` and `Concurrency/StreamsAndServices.ctrl`. The other tours under `Concurrency/` and `Language/` are headless unless they declare a window (`Reactivity`, `Testing`, `Lifecycle`, `Messaging/Parent` and the `SharedStore` pair do). A script outside a trusted folder is approved by the user in the runtime's dialog before it runs, and one that declares `Permissions` gets only those.

## Tools and windows

| File | What it is |
| --- | --- |
| `Hello.ctrl`, `Greeting.ctrl` | The smallest scripts: `Main` printing the arguments and the git branch, and `Main` with parameters bound from the command line |
| `Counter.ctrl`, `Clock.ctrl`, `Graph.ctrl` | Minimal windows: state, a timer, a canvas |
| `Todo.ctrl` | Records with a `key`, persisted state, default events, tests |
| `Notes.ctrl`, `CsvViewer.ctrl` | Dialogs, a menu bar, shortcuts, a table, persisted settings, a test |
| `DiskUsage.ctrl`, `SystemMonitor.ctrl` | System information, tests with `on Prepare` stubs (`DiskUsage`), a table and a tray icon (`SystemMonitor`) |
| `Components.ctrl` | Components, slots, styles, themes, enumerations |
| `Launcher.ctrl`, `LogViewer.ctrl` | Starting and stopping the scripts of a folder (`~/Scripts`, shown empty when it does not exist), a service following a log file as a stream |
| `Terminal.ctrl` | A shell on a pseudo-terminal drawn by the `TerminalView` component of `System/Lib` |
| `Backup.ctrl`, `ClickSave.ctrl` | Command-line tools returning exit codes: `Backup.ctrl <source> <destination>` and `ClickSave.ctrl <application>` (needs an accessibility session) |
| `WeatherLookup.ctrl`, `MediaController.ctrl`, `WindowSwitcher.ctrl` | HTTP, D-Bus, desktop windows and hotkeys |

## Concurrency (`Concurrency/`)

| File | Cases shown |
| --- | --- |
| `StartAndWait.ctrl` | A command-line tool, `ctrl StartAndWait.ctrl <folder>`. `Task.Start` and `Wait()` in different cases: two tasks waited for together; `Wait()` on a task that throws inside `try`; fire-and-forget; a task per item collected in a list and waited for in a second loop; `Cancel()` with a `finally` cleanup; `IsCompleted` and `Result`; `Task.Start` with a lambda closing over local values versus a named function plus arguments; implicit waiting by calling directly; a check-then-act hazard across a suspension point fixed with `@Exclusive` |
| `ParallelFetch.ctrl` | A command-line tool that queries placeholder `registry.example.org` mirrors, so it ends with a `NetworkError` until the addresses are replaced. `Task.All`, `Task.Select` with `maximumConcurrency`, `Task.First` as a race, `Task.WithTimeout`, `Retry` with `shouldRetry`, compared with `Task.Start` |
| `ProgressWindow.ctrl` | A long job started by a button, progress across suspensions, cancelling from another button, `@Exclusive`, `@Queued`, `@Debounced`, `Wait()` in a handler |
| `StreamsAndServices.ctrl` | Expects a `~/Projects/Site` folder with a `make watch` target, and logs errors until it exists. A `service` with `restart` reading a process stream, a started reader for the error stream, `Stream.Next()`, `FileSystem.Watch`, timers (`every`, `after`, `paused`), `Process.Kill` |

## Language (`Language/`)

| File | Features |
| --- | --- |
| `Basics.ctrl` | Comments (line, doc, nested block), every literal, interpolation with nested strings, every operator, slices, spread, destructuring, `let` and `constant`, block values, continuation lines |
| `Functions.ctrl` | Run as `ctrl Functions.ctrl <label> [files...]`. Defaults, rest parameters, named arguments, closures, lambdas and `_`, pipelines, recursion, annotations (nullable, union, generic), inline bodies, `private`, annotations `@Exclusive`, `@Queued`, `@Debounced`, `Main` with typed parameters |
| `ControlFlow.ctrl` | `if` chains, inline `if`, every `for` form, `while`, `break` and `continue`, `match` with every pattern kind, `try`, `catch`, `finally`, `throw`, custom error kinds, `match` as a block value |
| `Data.ctrl` | Records (`key`, `formerly`, `With`, `FromMap`, `ToMap`), enumerations, maps, sets, bytes, Json, Csv, Yaml and Toml round trips, `Format`, `Time`, regular expressions, hashing |
| `Modules/` | `Main.ctrl` with every import form, `Geometry.ctrl` and `Shared/Strings.ctrl` with `private` items |
| `Reactivity.ctrl` | `state`, `derive` chains, `effect` with `OnCleanup`, `Untrack`, `persisted`, `formerly`, `secret`, batching shown in tests |
| `Testing.ctrl` | `test` entities with the full `Automation` API, `on Prepare`, `Stub` and `CallsTo`, `Restart(stored:)`, assertions |
| `Lifecycle.ctrl` | `application` with every property, every instance handler, timers, a `service`, a `tray`, `Exit` codes |
| `SharedStoreWriter.ctrl`, `SharedStoreReader.ctrl` | The machine-wide `DataStore`: `Set`, `Update`, collections, `Watch`, and a `shared "key"` state kept live between two scripts |
| `Messaging/` | `Parent.ctrl` starting and supervising `Worker.ctrl`: `Runtime.Start` options, `Instance` members, `Send`, `Call`, `Runtime.Execute`, `SetResult` |

## Interface (`Interface/`)

| File | Features |
| --- | --- |
| `Widgets.ctrl` | Every widget in a `TabView` gallery: inputs, selection controls, `DatePicker`, progress, `Image`, `ListView` with `item`, `TableView` with `cell`, `Canvas` |
| `Layout.ctrl` | `Row`, `Column`, `Stack`, `Grid`, `ScrollView`, `Splitter`, growing and shrinking, alignment, wrapping, absolute positioning, sizes in pixels, percent and automatic |
| `Styling.ctrl` | `style` with all state blocks, style lists, themes with `extends`, tokens, gradients, shadows, cursors, transitions, typography, color helpers |
| `WindowChrome.ctrl` | An undecorated, transparent window with a `TitleBar`, `WindowDrag`, `ResizeBorder`, `CornerRadius`, `Shadow`, and the window handle's `Minimize`, `Maximize` and `Restore` |
| `NodesAndEvents.ctrl` | Components and `slot`, callbacks as parameters, `for`, `if` and `match` in trees, named nodes in `for` reached as a `NodeSet`, every binding form, events, default events, shortcuts, `MenuBar`, `ContextMenu`, hidden windows with parameters, `Close` cancelling |

## Shared UI (`SharedUi/`)

Two scripts built from one kit, showing how a look and its components are reused across files.

| File | What it shows |
| --- | --- |
| `Kit/Look.ctrl` | A theme, named styles that build on each other with `extends`, and type styles that apply only on request |
| `Kit/Widgets.ctrl` | A component with named slots, a component with typed callbacks, and a `Confirm` dialog |
| `Tasks.ctrl` | The kit through an alias (`Kit.Page(...)`), `import styles from`, `Kit.Confirm.Ask(...)`, and tests that answer the dialog |
| `Contacts.ctrl` | The same kit by imported names, with its own style extending one of the kit's |

## Notes

- The files use only documented library functions. Where an example needs something the docs leave open, the spec was clarified in the same change.
- `lib:` imports are not shown, because they need a shared library folder.
- `Assets/Logo.png` in `Widgets.ctrl` does not exist; it shows how an unreadable image renders a placeholder.
