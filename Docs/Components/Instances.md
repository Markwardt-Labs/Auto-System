# Instances, reload and entities

This component is the runtime proper: it starts scripts as isolated instances, keeps them running and swaps in new versions without losing state. It composes the interpreter, host, UI runtime and tooling; none of them depend on it.

## Instance lifecycle

The instance manager owns every instance of a runtime, whose name selects its data store and logs. Starting one is a sequence in which each step can refuse:

1. **Load.** The file is resolved, a fresh registry is built (core, host, interpreter, concurrency, UI and runtime libraries, plus extras), the program is loaded as a snapshot and the static analyzer runs over the same snapshot texts, so what is analyzed is what will run. Syntax or analysis errors stop the start with the diagnostics. The `application` entity is then evaluated in a throwaway context, before the instance exists, which is why it should contain only constants and plain expressions.
2. **Prepare.** The instance context is created and registered with the router, and an application claims its storage name.
3. **Launch.** A UI runtime, scheduler hooks and a startup task are created. The startup task initializes the program, attaches entities, runs `on Prepare` (tests only), opens windows, runs `on Start`, then launches timers and services and starts `Main` (a test instance does not run `Main` and stays alive until stopped).
4. **Run and stop.** The instance is running until it is idle, asked to stop, or failed. Idle means the scheduler has no tasks or activities, no child process is running and `KeepAlive` is not set, so a script with no windows ends when its work does. Stopping runs `on Stop` with a two second limit, stops entities, cancels tasks with a grace period, closes windows and stops the context (processes and resources). The outcome (stopped or failed, exit code, result, error) is recorded and the manager prunes old ended instances.

One instance object survives restarts, keeping its identifier; failed instances restart up to `maximumRestarts` times after a delay unless they were stopped on request. A singleton application that is started again does not create a second instance: the new one is discarded, the running one reloads and its window is focused. Children started by `Runtime.Start` belong to their parent: nesting depth and children per instance are limited, and stopping the parent stops non-detached children. A memory limit declared by the application is polled and stops the instance as failed when exceeded. The test runner builds a private manager per test, with its own folders, store and virtual clock, and starts the instance with a test flag that selects the behavior above. Without `--live` the instance, and every child it starts, is also isolated from the real machine.

## Hot reload

Reloading builds the new version completely before touching the running one. It loads and analyzes the new files with a handoff object attached, and evaluates the new application entity. Any failure leaves the old version running and returns a report with the reason and diagnostics.

Only then does it swap, inside one scheduled task. The handoff first indexes the old program's state cells by module and name (and the state cells of open windows by window and name). The new program initializes and each state declaration takes the cell of the same name, or its `formerly` name, if its value converts to the new annotation, so bindings, tasks and effects that already hold the cell keep working. A value that had to be converted gets a new cell, because windows of the old program watch the old one and do not know the new types. States that did not convert are reset and reported, dropped ones are reported with a warning when they held data. Entities are matched by name and kind (a changed timer interval replaces the timer, a tray is rebuilt, services keep running), then a new UI runtime selects the chosen theme again, found by name in the new program, and opens each previously open window of the same name with its old arguments, size and focused node, and the old UI is stopped. Only then are the old program's states, functions and other declarations (not `let`s) redirected to their successors, so that code still running, such as a service, calls the new functions and writes the new states. `on Reload` handlers then run and a report lists entities added and removed, states kept, new, dropped and reset, functions whose text changed and windows rebuilt.

Types are compared by identity, so the handoff keeps it: an enumeration with the same members is the same object, and a record with the same fields, key flags and field types continues the identity of its predecessor, which a change anywhere below a field type ends. Values of changed types held by states and window arguments are converted through lists, maps, sets and records.

Reload is triggered by the command, or automatically by a debounced watcher on the files of the import graph that compares content before reloading.

## Entities

Timers, services and trays are runtime entities created from definitions. A timer entity evaluates its interval (at least 10 ms, at most 64 per instance) and wraps a timer controller whose tick evaluates the handler body; a service entity wraps a service runner with a restart policy (restart delay at least one second). Both expose members to scripts (`Start`, `Stop`, `IsRunning`) through a proxy attached to the entity value, so the same name keeps working after a reload swaps the implementation. A tray entity evaluates reactive properties and menu items into a plain model for a tray host interface and runs its click handlers; with no host it logs a warning. Instance-level `on` handlers (`Prepare`, `Start`, `Stop`, `Message`, `Reload`, `Error`) are collected per program and run in declaration order.

## Runtime library

The `Runtime` namespace is a thin script face over the instance manager: starting and executing other scripts, listing and finding instances, and instance handles with status (reactive), logs, calls, messages, stop, restart, reload and wait. Anything that crosses an instance boundary is copied through a value copier that accepts only JSON-compatible data (enumeration members become names, durations milliseconds, cycles rejected), so instances share no objects.
