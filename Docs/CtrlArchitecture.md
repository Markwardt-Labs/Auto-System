# Architecture

This document explains the high-level design decisions behind the runtime: why it is built the way it is, not how each class works.

## One runtime process, many instances in it

All running scripts live in a single long-lived runtime process. Each `.ctrl` file runs as an isolated instance with its own scope, entity table, windows, tasks and cancellation.

Alternatives rejected:

- **One process per script.** Each would pay .NET startup, load Skia and SDL, and own its own event loop. Cross-script operations (starting, messaging, listing, stopping) would need IPC for everything, and shared resources such as fonts, glyph caches and the clipboard would be duplicated. The target use is many small, quickly edited scripts, which makes startup cost and per-script memory the thing to minimize.
- **A shared interpreter with no instance boundary.** Scripts would see each other's state, and one error could corrupt another script.

The accepted trade-off: a crash in native code (SDL, Skia) takes every instance down. Managed exceptions are contained per instance, and the runtime is restartable in milliseconds, so the cost is bounded. The runtime never executes script code on its own threads outside an instance's scheduler, so a managed script error cannot reach it.

## Actor-style threading: scripts evaluate, the UI thread renders

There are two kinds of threads and they share no mutable state:

- The **UI thread** owns SDL, every Skia surface, the scene trees and layout. It never runs script code.
- Each instance has a **scheduler** that runs that instance's script code one task at a time, on its own large-stack thread, with its own queue.

All script code, including node property bindings, runs in the instance scheduler. Evaluating a binding produces a resolved value. Changed values are sent to the UI thread as a patch to the scene tree: plain data, no script values. The UI thread applies the patch, lays out, and paints. Input events travel the other way as messages into the instance's queue.

Alternatives rejected:

- **Everything on the UI thread.** The simplest design, but a script that does heavy computation or blocks briefly freezes every window of every instance.
- **A global lock around the interpreter.** It serializes scripts against each other and the UI, so a slow script still stalls rendering and other scripts.
- **Scripts reading the scene directly.** It needs locking on every property access and makes data races possible.

The trade-off: every UI change has one hop of latency (a script slice, then a patch) and scripts cannot synchronously query layout results. Layout-dependent values are exposed as reactive properties (`Width`, `Height`, `X`, `Y` on refs) that arrive a frame later. In return, the render path never waits on a script, and script code has no data races.

## Cooperative tasks inside an instance

Within one instance, tasks never run in parallel. They interleave only at suspension points.

This removes locks from the language entirely. State read and written between two suspension points is consistent without any guard. The cost is that a long-running pure computation delays other tasks in the same instance, which is acceptable for a scripting layer and is mitigated by instances being independent.

The model also defines exactly when UI updates are produced: once per task slice, after batching its writes, so observers never see half-applied changes.

## Concurrency is functions, not keywords

Starting a task is `Task.Start(action, ...arguments)` and waiting for one is `task.Wait()`. There are no `async`, `await` or `spawn` keywords. The language has no async coloring, because I/O suspends implicitly, so the two operations are ordinary calls with ordinary arguments and results, and nothing in the grammar needs to know about them. That removes two reserved words and two prefix operators, makes the waiting operation uniform across handles (`Process.Wait()`, `Instance.Wait()`, `Task.Wait()`), lets a test stub or count calls to them like any function, and keeps the `Task.*` helpers (`All`, `First`, `Select`, `WithTimeout`) in one namespace beside `Start`.

The rule of thumb for what may be a function is that it must be an operation on values with no effect on control flow, scoping or static structure. Anything that jumps (`return`, `break`, `throw` semantics), declares a name, delays evaluation, or must be analyzed before the program runs (`import`, `derive`, `effect`, entity kinds) stays a keyword.

Models will still write `await` and `async` out of habit from other languages, so the analyzer recognizes them and answers with `E0415`, which names the replacements.

## A dynamic language with gradual annotations

Values carry their types at run time and annotations are optional.

- **Fully static typing** would force script authors, often an agent producing a script in one shot, to satisfy a type checker for small utilities. The cost of the first run failing for a type reason is higher than the benefit.
- **No annotations at all** would leave large scripts without any way to state intent, and would remove the analyzer's best source of precise errors.

Annotations are therefore checked at run time at the boundaries where they appear, and the analyzer uses them and literal types to report provable mismatches before running. The analyzer's property and event checks on built-in widgets (unknown names, wrong types, invalid enumerated strings) give the main static safety net, since those are the mistakes scripts actually make.

## Strict operators and conditions

Truthiness is limited to `Boolean` and `null`, `+` refuses to mix strings with other types, and map access to a missing key returns `null` while list access out of range throws. Each is chosen so the common wrong guess fails loudly at the line that caused it instead of continuing with a surprising value. Scripts are often written without being run first, so a clear early failure with a location is worth more than leniency.

## Indentation defines structure

Blocks are the lines indented below their opener. There are no braces, no semicolons, no `end` keywords, and no colon after block openers. Maps are built with `Map(name: value)` calls, so braces survive only inside string interpolation.

The alternatives are braces with optional semicolons (C family) and explicit terminators (`end`, `fi`). Both add punctuation that carries no information a reader does not already get from indentation, since every formatter and every reader already indents blocks. They also create a class of mistakes where the indentation and the braces disagree. With one source of truth, the shape of the code is the structure of the program. Declarative UI is the strongest case: a window is a tree, and the tree reads directly as an outline.

The costs are accepted deliberately:

- **Whitespace errors become syntax errors.** Tabs are rejected outright, and mismatched or unexpected indentation has dedicated diagnostics (`E0102`, `E0103`, `E0104`) that name the line and the expected level. A half-typed edit is already an invalid file under the hot reload rules, so a broken indentation never replaces a running script.
- **Multi-line expressions need structure the grammar can see.** Expressions end at the line unless brackets are open, an operator trails, or the next line starts with a continuation token (`.`, `|>`, `&&`, `||`, `??`). Lambdas are single expressions, because a block inside brackets would have to reconcile two indentation regimes. Anything with statements is a named function.
- **One-line bodies need a spelling.** `=>` introduces an inline body for functions, handlers, timers, services, effects, shortcuts, `test` entities and match arms, and a single-expression lambda, and `if ... then ... else` is the inline conditional. Everything else is a block, so there is no second way to write most constructs.
- **Maps need a constructor.** `{ a: 1 }` would have reintroduced braces and made `{` ambiguous between a block and a map. `Map(a: 1)` reuses the named-argument syntax and reads the same as any other call.

Because blocks carry no delimiter, the lexer emits indent and dedent tokens and the parser treats them like brackets. Everything downstream of the lexer sees the same token stream a braced language would produce, so the analyzer, evaluator and formatter are unaffected by this choice.

## Compact by inference, never by symbols

Tokens go to names, structure and repeated qualification, and the design cuts them by moving work to the analyzer instead of shortening spelling. The enumeration type is inferred from position (`Align: .Center`), nodes are named from their label, a widget's default event is attached to its line (`Button "Add" => Add()`), list identity comes from a `key` field, state types come from initializers, a single-parameter lambda is `_`, and a map entry named after a variable is just the name.

Every shorthand has a long form that always works and an analyzer rule that resolves it and, when it cannot, answers with the candidates (`E0413` for an enumeration whose type is unknown, `E0414` for a misused `_`). That is the accuracy argument: a model that guesses wrong gets an exact correction, and a model that is unsure can write the long form. The alternatives were abbreviating keywords and names and adding symbol operators. Both save little (common spelled-out words are one token), both add things to mispredict, and both fight the naming rule that makes generated code predictable.

Limits keep each shorthand unambiguous. The enumeration shorthand never starts a line, because a leading dot already continues the previous line. `_` appears once per argument and is never nested. The default event takes no parameters, and anything with a payload or several statements is an `on` item. Automatic names only exist for literal labels.

Reading cost is cut in the tooling, where it is larger than syntax: `ctrl show` prints one entity instead of the file, piped output is compact (`ok`, one-line diagnostics and signatures, an indented outline for `inspect`), and the text outline is preferred over screenshots.

## Full words, with the casing C# uses

Every name is spelled out in full (`function`, `arguments`, `UserInterface`, `Milliseconds`), and casing follows what a name is. PascalCase names types and members: entities, records and enumerations and their fields and members, functions, namespaces, widgets, properties, events and node names. camelCase names the values a script binds: variables, states, parameters and named arguments. Keywords are lowercase.

Three reasons. First, the prior: models have seen C#, Java and Go conventions far more than a language where every variable is PascalCase, so camelCase values and PascalCase members are what they write by default, and the analyzer's casing fix is rarely needed. Second, signal: case tells a reader and a model what kind of name it is, so `page.Overview` (a field of a value) and `Page.Overview` (a member of a type) are distinguishable at a glance, and `todo.Done` cannot be mistaken for an enumeration member. Third, collisions: when values and built-ins shared one casing, a long list of protected names, a warning for locals that hid them and repeated review findings (`Path`, `Key`, `Point`, `Button`, `Row`) followed. With two casings, a local `path` cannot hide the `Path` namespace, so only top-level PascalCase declarations are guarded.

The alternatives were all-PascalCase (one rule, but the collision machinery and no signal from case), snake_case (a second casing for no gain, and underscores add tokens), and abbreviating names, which saves little because common spelled-out words are single tokens and adds misspellings. Token cost is about the same across the casing styles, so the choice rests on priors, signal and collisions.

The costs are two casings to learn instead of one, which is the convention most models already know, and two exceptions that follow the thing being named: building a record uses its PascalCase field names, and map keys are data.

## Enumerations instead of magic strings

Every choice between fixed options is an enumeration member (`Alignment.Center`, `ButtonVariant.Primary`, `Key.Enter`, `Permission.Shell`), and scripts declare their own with `enumeration`. A string is never accepted in their place.

String options are the easy design, and the usual one in scripting languages, but a mistyped string is a valid string: `"Centre"` is only found at run time, if at all, and an agent writing from memory has no signal that it guessed wrong. A member that does not exist is a name that does not resolve, which the analyzer reports at check time with the nearest matches, and a string in an enumeration position is reported with the member to use. Matches over enumerations can also be checked for exhaustiveness, so adding a member to an enumeration shows every place that needs to handle it.

The trade-off is more to type and a larger built-in vocabulary (a table of enumerations the library must keep in step with the widgets). Both are mitigated by generating `ctrl docs` from the same registry that defines the enumerations. Strings remain for what is genuinely text: titles, labels, messages, paths and external data, which is turned into members explicitly with `Parse`.

## Tree-walking interpreter with resolved slots

The evaluator walks the analyzed syntax tree. The analyzer resolves each variable to a slot index at analysis time, so lookups are array indexing, not dictionary access.

A bytecode compiler would be faster, but typical scripts are dominated by shell calls, I/O and rendering, not by computation, and a tree walker keeps error locations, hot reload and debugging simple: the executing structure is the structure the user wrote. The evaluator sits behind an interface so a bytecode backend can replace it without changing the language.

## Signal-based reactivity with automatic dependency tracking

State is reactive cells. Reading one while a binding, `derive` or effect runs records a dependency, and writing it updates exactly its dependents.

Alternatives rejected:

- **Re-render the whole tree on every change** (immediate mode or virtual DOM diffing). Simple, but each window would be re-evaluated in full for any change, and the cost grows with UI size.
- **Explicit change notifications** (`notify()` or observable collections with manual wiring). Easy to forget, which produces stale UI and is the kind of bug that is hard to see from the script text.
- **Declared dependency lists** (as in effect hooks). Easy to get wrong silently.

Tracking costs a little work per read, and collections need to notify their owners on mutation, so containers carry a back-reference to the states that hold them. This is the price of letting authors write plain mutation (`todos.Add(item)`) and have the UI follow.

## Bindings are pure and synchronous

Property expressions, `derive`, and canvas draw handlers cannot suspend, start tasks, or assign state. This keeps updates glitch-free: the scene is always the result of evaluating pure functions of the current state, so evaluating it twice gives the same result, and the order of evaluation does not matter. Impure work belongs in handlers, effects and services, where the model says when it runs.

## A retained scene tree and an owned flexbox layout engine

The scripts produce a retained tree of nodes with resolved properties. The runtime owns a layout engine implementing a flexbox subset, instead of binding a native library such as Yoga.

- A native layout dependency would add a package to bundle per architecture and require its own text measurement callbacks across the managed boundary on every layout pass.
- A flexbox subset is small, well specified, and enough for scripts. Owning it keeps layout, text measurement and hit testing in one place that tests can drive without a window.

The trade-off is maintaining the algorithm and matching browser behavior only where scripts rely on it. The supported semantics are exactly those listed in the language documentation, and golden-image tests pin them.

## SDL3 for the platform, Skia for the pixels, one seam between them

SDL3 provides windows, input, IME, clipboard, drag and drop, native dialogs and high-DPI on both X11 and Wayland. GLFW, the usual alternative from managed game libraries, lacks IME composition and rich text input support, which text fields need. SkiaSharp draws everything and shapes text.

All SDL calls live in one `Platform` area behind small interfaces (window, input, clipboard, dialogs). Nothing else references SDL. The renderer takes a Skia canvas. This makes the platform replaceable and, more importantly, lets the entire pipeline run against an offscreen CPU surface for tests and for headless environments.

Rendering starts on a CPU surface blitted to the window, and moves to a GL-backed Skia surface with dirty-rectangle repaint once the rest works. The renderer always produces a display list first, so the same list can be drawn by either surface.

## Own text stack boundaries

Text is shaped with HarfBuzz through SkiaSharp and font selection uses the system font configuration with fallback. Caret movement, selection and editing semantics live in the runtime, not in SDL, and IME composition text arrives from SDL as events. Layout measures text through the same shaper that paints it, so measured and painted sizes cannot diverge.

## Hot reload keyed on identity

On a file change the runtime reparses and analyzes first, and swaps the running program only if it is valid. State survives by name and enclosing entity. Nodes and component state survive by structural position plus an explicit `key`.

The alternative of restarting the instance is simpler but destroys window state, focus and unsaved input on every edit, which defeats the goal of seeing a change immediately. Matching by identity needs rules authors can predict, which is why `for` encourages `key` and warns without one.

An invalid edit never replaces a working script. The user keeps a running window and gets precise diagnostics, so a half-finished edit costs nothing.

## Error containment at the smallest unit

An error in a handler affects that handler call, in a binding it affects that node, in a tick it affects that tick. The window and the instance keep running.

The alternative of failing the instance on any uncaught error is predictable but turns every small mistake in a long-lived window into a full restart. The design instead surfaces the error where it happened, in the log, on the owning window, and on the failing node, and continues.

## Trust before execution, with narrowing permissions

A script can run any command as the user, and the intended workflow has agents writing scripts that run immediately. The runtime therefore gates execution on trust: a content hash recorded after approval, or a directory the user chose to trust. A script can also declare the capabilities it needs, which the runtime enforces on host calls and shows during approval.

Permissions are not a sandbox, because `Shell` reaches everything. They exist so that a script that does not need a shell cannot use one, and so approval has something concrete to show. The approval path is interactive on purpose: approval through the same channel an agent uses would be no check at all, and users who want agents to run scripts freely say so by trusting a folder.

## Permissions are ceilings, and nothing widens them silently

The runtime hosts many scripts as one user, and most are written by agents that start them at once, so the weakest approval path decides the real security. The design therefore closes escalations instead of trusting each permission to be harmless alone: a smaller permission cannot reach a bigger one (a child starts with the intersection of its parent's permissions and its own, `Desktop.Launch` cannot take a command line, typing into other applications counts as `Shell`, writing a `.ctrl` file or the trust store needs `Shell`). A trusted directory is a ceiling and not a blank check, because the recommended setup for agents is exactly a folder that runs without asking. A hot reload cannot widen permissions, and approval is a surface scripts and agents cannot press, because input synthesis and accessibility are part of the same product.

The costs are a longer list of permissions and an approval dialog that is more demanding than a button. The alternatives were a coarse `ControlDesktop` that mixes reading window titles with typing into a terminal, and a terminal prompt for `ctrl trust`, which agent harnesses can answer. Both are easier and both make the permission list decorative.

Untrusted data is handled the same way: the language refuses the common injection forms outright (`E0410`, `E0411`), and the analyzer follows untrusted text to the places where it acts (`W0410`), because the author of a script is often a model that has just read that text.

## Agent-first authoring surface

These decisions exist mainly so that scripts can be written reliably by a program:

- **A small, regular grammar** with one way to write each construct, enforced by `ctrl fmt`.
- **Machine-readable diagnostics** with stable codes, exact spans, and suggested edits, so a failed check can be repaired mechanically.
- **Documentation generated from the built-in registry**, so the description of every function, widget, property and event is exactly the set the analyzer accepts.
- **Non-blocking commands and JSON output**, so a caller can start a script, read its log, evaluate against it, and stop it without a terminal session.
- **Structured errors everywhere.** Run-time errors carry a kind from an enumeration, the location of the throw, the script stack and data, in the same shape as check diagnostics, so a failure in a running instance is as actionable as a static one.
- **Names that tools can address.** Nodes are named, entities are PascalCase identifiers, and every interactive element can be found, inspected and driven by that name.

## Records for known shapes, maps for unknown ones

Data with a known set of fields is a `record`: named, typed, with defaults. Data whose keys are not known in advance (parsed Json, query results, options) is a map. Results of built-in functions are records too (`ProcessResult`, `HttpResponse`, `DiskInformation`).

Maps alone would be simpler, but a map turns every misspelled field into a silent `null`, which is the most common way a generated script goes wrong without any error. Records let the analyzer check member access and construction statically and give `ctrl docs` something concrete to show, at the cost of one more declaration kind. Records are structural data without methods or inheritance, so they stay a data description rather than becoming a second object system. `FromMap` and `FromJson` are the explicit boundary where untyped external data becomes typed.

Options of built-in functions are named arguments instead of option maps, for the same reason: `Process.Run(command, timeout: 5Seconds)` is checked, while a map with a misspelled `Timout` key would be ignored.

## Reaching the machine through typed, capability-checked APIs

A script is useful in proportion to what it can reach. The runtime provides, as built-in namespaces with typed results, the things scripts otherwise assemble from shell tools: files, processes, system facts (memory, disks, processes, battery, network), HTTP, SQLite, Json, Yaml, Toml, Csv, Xml, D-Bus, the desktop session, other applications' windows and controls, input synthesis, screenshots, notifications and the tray.

**Why not shell out to `xdotool`, `wmctrl`, `notify-send`, `df`, `ps` and `curl`?** They remain available through `Process`, and many scripts will use them. But parsing their text output is the part generated scripts get wrong, their behavior differs between distributions and between X11 and Wayland, and they are absent from minimal systems. A typed namespace gives structured results, one set of error kinds, permission checks, and one place that knows how each session type does the job.

**Desktop control is capability based.** Linux desktops differ sharply: X11 allows nearly everything, while Wayland deliberately restricts listing windows, injecting input and capturing the screen to portals and compositor-specific interfaces. The runtime probes what the session offers at startup and exposes it as `DesktopCapability` members. Calling something the session cannot do throws `UnsupportedError` that names the capability and the reason, and `Desktop.Supports` lets a script choose a fallback in advance. The documentation lists what each session type provides rather than pretending the platform is uniform.

**Controlling other applications uses the accessibility interface first.** AT-SPI exposes applications' controls by role and name over D-Bus, on both X11 and Wayland. A script that clicks the button named "Save" in a text editor is robust to theme, size and position, which pixel coordinates and synthesized keystrokes are not. Input synthesis and screenshots are the fallback for applications without accessibility data.

**D-Bus is a first-class namespace** because it is how the Linux desktop exposes media players, network state, power, notifications and system services. With introspection-based argument conversion and `Dbus.Introspect`, a script (or an agent) can discover and use a service without bindings. Everything that touches other applications, the bus or the network sits behind its own permission (`ReadWindows`, `ControlWindows`, `ControlInput`, `CaptureScreen`, `GlobalHotkeys`, `Dbus`, `Network`, `Power`), so an approval can show what a script reaches for.

## A verification loop built into the runtime

Authoring by an agent is a loop: change, check, observe, correct. The runtime is shaped so each step is cheap, mechanical and structured:

- **Check without running** (`ctrl check`, with fix suggestions applied by `ctrl fix`).
- **Look at structure without reading bodies** (`ctrl outline`), so an edit can be targeted.
- **Observe the running program** (`ctrl inspect` for nodes, properties, layout and state, `ctrl screenshot` for pixels), not just its log.
- **Act on it as a user would** (`ctrl input`, and `Automation` inside tests), through the real input path, addressing nodes by `Name`.
- **Keep what was learned** as `test` entities that run headless with a virtual clock, so they are fast and deterministic.
- **Do all of it without disturbing the user**, on a named headless runtime whose windows exist only offscreen.

The alternative is for the author to guess whether a window looks right and works, or for a person to run it and report back. The costs of this design are that the offscreen platform backend and the inspection model must be maintained alongside the real ones (they are the same code with a different surface), and that tests run the real host functions unless a test stubs them with `Automation.Stub`, so a test that touches the machine should stub it, or say so in its name and clean up after itself.

## Tests replace host functions instead of mocking layers

Tests run real scripts in real instances, and only the edge to the machine is replaceable: `Automation.Stub` swaps one built-in or script function for another for the length of a test, and `Automation.CallsTo` reports how a stub was called. A test of the window-layout logic stubs `Desktop.Windows` and a dialog, and nothing else.

The alternatives were a general mocking framework, which is large, easy to misuse, and invites models to invent mocks that do not exist, and no isolation at all, which makes tests touch user data, show dialogs that never return, and depend on the machine they run on. A single function-level seam is small enough to document in one paragraph, and it works for script functions too, so a test can cut out a slow or destructive helper. The trade-off is that a stub may declare fewer parameters than the function it replaces but not more or unknown ones (checked when it is installed), and that code which reads the machine through several functions needs several stubs.

## Saved data evolves by rule, and is never discarded silently

A script that has been used has saved data, and a modification that makes the saved data unreadable is the most expensive mistake an automated editor can make, because nothing fails at edit time. The rules are therefore chosen so the common edits are safe by default. Adding a field with a default, adding an enumeration member, and widening a type convert on restore. Renames are explicit (`formerly`) so they cannot be guessed wrong. A value that still cannot convert is kept under `rejected` with a warning, never overwritten with the initializer, so the worst case is a visible warning and recoverable data. `ctrl rename` writes `formerly` itself and `ctrl storage` shows what is saved.

The alternatives were versioned migrations (a version number and a migration function per state), which are powerful but make every state carry ceremony most never need, and silent reset on mismatch, which is simple and loses data. Rule-based conversion covers the common edits with no code, and a failed conversion is the rare case where a person or an agent should look. The cost is that arbitrary reshaping (merging two fields, changing a unit) has no hook yet and needs a manual step.

Hot reload follows the same philosophy: its report lists dropped and reset states, with a warning for ones holding data, so a rename that would have lost live state announces itself.

## Validated structural edits

Agents edit by rewriting text, and text edits fail in ways a program can prevent: a misplaced indent, a changed line elsewhere, a formatter that reflows a file and buries the real change. `ctrl edit` applies an edit to one named entity or node, checks and formats the result, and writes nothing if it would introduce an error, and `ctrl fmt` and `ctrl fix` change only the lines they must. `ctrl usages` shows the consequences before the edit, and `ctrl rename` handles the one class of edit (names) that is both common and unsafe by hand. Together they keep a diff proportional to the intent of the change.

Free-text editing remains available and is checked after the fact by `ctrl check`. The structural commands exist because they fail early and leave the file untouched.

## Command-line behavior comes from the signature of Main

A script's `Main` parameters are bound from the command line, so a script written for a person to click can also be a tool another program calls, and an agent can write a tool without writing an argument parser. Parsing hand-written by each script is where generated tools diverge: flags spelled differently, no `--help`, no type conversion, wrong exit codes. Deriving usage, conversion and error reporting from one declaration gives every script the same behavior, and gives `ctrl docs` and `ctrl outline` the usage to show. The cost is that the command-line shape is a function of camelCase parameter names, mapped mechanically to hyphenated options (`dryRun` becomes `--dry-run`), and richer forms (subcommands, option groups) need a hand-written `arguments` loop.

## One machine-wide data store for scripts to share

Scripts that run on one machine usually need to share small amounts of data: a theme, a list of contacts, a counter, a flag that another script should react to. The alternatives are each script inventing a settings file and reading it back, which is where generated scripts diverge and corrupt each other's data, and passing everything through messages between instances, which needs both scripts to be running and to know each other.

The runtime already hosts every script in one process, so the store is one SQLite file (write-ahead mode, so reads never block writes) with an in-process change feed. A write is durable, and every script watching the key sees it within a frame, which makes `shared` states behave like ordinary reactive state that happens to be common to the machine. Atomic update and transactions exist because the one thing two scripts sharing a counter cannot do safely is read, add one and write.

Sharing is opt-in and bounded: `ReadStore` and `WriteStore` are permissions, `StorePaths` limits a script to key prefixes, other applications' private `app/` areas are unreachable by default, and values are capped. The store is plain readable data, so secrets do not belong in it, and a `secret` state cannot be shared. The cost is that everything in the store is visible to any script with `ReadStore`, which is why the permissions are separate from file access and shown in approvals.

## Persistence as a state modifier

`state volume = 50 persisted` keeps a value between runs, and `Storage` offers the same store with dynamic keys. Almost every GUI script wants window preferences, last-used paths or drafts to survive a restart, and the alternative is each script inventing a settings file and reading it back correctly. As a modifier it costs one word, restores values type-checked against the annotation, and rides on the same batching as reactivity. The accepted limitation is that persisted values must be Json-serializable.

## Packaging

The application ships as a self-contained single-file executable for Linux (also distributed as a `.deb` package) with native libraries (Skia, HarfBuzz, SDL3) bundled and extracted on first run. Bundling SDL3 instead of depending on a system package avoids requiring a distribution release that carries it. The only system dependencies are those Skia needs for font discovery (fontconfig and FreeType), which are standard on Debian-based desktops.
