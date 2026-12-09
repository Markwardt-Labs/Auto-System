# Automation and the test runner

Automation is how a script, and an agent writing one, drives the instance's own windows and the clock: the `Automation` library for scripts, and `ctrl test`, which runs the `test` entities of a file. The design goal is that a test exercises the real script in a real instance and replaces only the edge to the machine, so a passing test means the same code path works outside it.

## Where it lives

The library is registered in every instance, but its functions work only when the instance was started by the test runner. Otherwise each call throws `UnsupportedError`, so a script cannot depend on it by accident. The documentation registry registers it with a disabled host so `ctrl docs` lists it. The runner is a service of the runtime, called by the `test` protocol method, and the `ctrl test` command is a thin client of that method.

A host object gives the library three services for one run: UI automation, time automation and the stub service. They are created when the run is created and are bound to that run, which matters for restarts below.

## One test, one instance

Isolation comes from building a complete small runtime per test rather than resetting state between tests:

- A temporary folder holds the configuration, state, data and cache folders, a private data store and the home directory. It is deleted when the test ends, so persisted states, `Storage` and the store never touch the user's data.
- The clock is a virtual clock, shared by the instance, the host libraries and the window host. Time moves only through `AdvanceTime` and `WaitUntil`.
- Windows are offscreen. The window host is shared across the tests of one run because creating a platform is expensive, and a test environment never disposes it.
- The instance manager is private, with automatic approval and no file watching. Approval of the file itself is a separate, earlier step (below).
- The instance is started as a test: `Runtime.IsTest` is true, `Main` does not run, and the instance stays alive after it is idle.

Startup order is `on Prepare`, then the windows open, then `on Start`, then timers and services launch. `on Prepare` runs before any window exists, which is why it is where stubs go: a stub installed there is in place before `on Start` or a window binding calls the replaced function.

## Running the body

The runner starts the first environment to list the file's tests, which are the tests declared in the entry file (imported tests only when the entry declares none). `--filter` selects one by exact name first, otherwise by case-insensitive substring, or by pattern when it contains `*`. A filter that matches nothing is a `NotFoundError` listing the tests. A file with no tests reports zero results and succeeds.

A test body runs as a task of the instance scheduler, one top-level statement at a time in a scope below the test's definition. The statement granularity exists for `Automation.Restart`: it records the requested stored data and throws a restart exception, the executor catches it between statements, restarts the instance, and runs the remaining statements in a fresh scope that receives the variables of the old one as copies.

A restart stops the instance and, when `stored` was given, replaces everything stored for the application with those values under the persisted-state keys, skipping `secret` states, before starting it again. The new run builds a new registry and program, so stubs do not survive it and `on Prepare` runs again to reinstall them.

## Stubs

`Stub` replaces a built-in function or a script function by installing a hook on the function object itself, so every caller sees it, including calls made by other libraries through the registry. The replacement may declare fewer parameters than the original and receives the leading ones. Methods and other callables cannot be stubbed, because they have no single identity to hook. Each stub records the arguments of every call, in parameter order with defaults filled in (a default is evaluated in the stubbed function's own scope, with earlier arguments visible), so a named and a positional call look alike. `CallsTo` of a function that was never stubbed is an error, which stops a test from passing because it asked about the wrong function. Installing a second stub on the same function replaces the replacement and keeps the call history.

Stubbing also bypasses the permission gate of the replaced built-in, since the real implementation never runs.

## Permissions without `--live`

A test must not reach the machine by accident, so the test instance gets a ceiling that removes `Shell`, `Network`, `Dbus`, `Power`, `ReadWindows`, `ControlWindows`, `ControlInput`, `CaptureScreen`, `GlobalHotkeys` and `ClipboardWrite`, and the headless runtime denial covers `ClipboardRead`. A call to one of those functions throws `PermissionError` unless the test stubbed it, which makes the missing stub visible instead of silently running a command. `--live` removes the ceiling and allows the headless-denied permissions, for tests that mean to touch the real machine.

The file itself still has to be trusted, because its tests run its code. `ctrl test` goes through the same trust check as `run`, in the runtime, before any test starts. An untrusted file asks in the approval dialog, and a headless runtime or a declined dialog fails the command with a `PermissionError`, exit `77`.

## Time

`AdvanceTime` first lets the scheduler settle, moves the clock so due timers fire in order, advances the window host by the same amount, and settles again. Settling is a handshake with the scheduler so a timer that re-arms itself fires the right number of times. `WaitUntil` evaluates its condition after each settle and, while it is false, advances virtual time by the real time that passed, with a minimum of 5 ms, up to its timeout, which throws `TimeoutError`. A virtual budget of 24 hours per test bounds `AdvanceTime` so a runaway loop ends.

## Results

A test passes when its body finishes and nothing else went wrong. Errors in other tasks (a timer handler, a service) and window binding errors that appeared while the test ran fail it as well, because a test that hides an error behind a green result is worse than none. The failure carries the error kind, message and the first stack position that points at a source file. Other kinds: `UnexpectedExit` when the script calls `Exit`, `TimeoutError` when the real time limit (60 seconds, `--timeout`) passes, `StartError` when the instance cannot start or restart, and `InternalError` for a runner fault. A failed start of one test's instance does not stop the rest.

For a failing test the runner renders every open window to a PNG in a per-run folder under the cache folder, and reports the paths. The human output prints one `pass` or `FAIL` line per test and a total, the JSON output carries each outcome, and the exit code is `1` when any test failed.
