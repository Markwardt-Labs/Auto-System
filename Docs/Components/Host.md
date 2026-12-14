# Host layer

The host layer gives scripts everything outside the language: files, processes, HTTP, databases, the environment, logging and system information. Nothing here limits what a script may do, apart from test isolation, and every resource a call opens is tied to the instance's lifetime. (The pure libraries are covered with the value model, and the data store with its own component.)

## Instance context

A library is a singleton shared by all instances of a runtime, so it cannot hold per-instance state. Instead each call asks an accessor for the context of the instance it runs in. The accessor is an async-local holder that the runtime enters around instance work; the runtime's router additionally maps a scheduler's synchronization context to its instance, so calls resumed on a scheduler thread still find the right one.

An instance context bundles the name, working directory, whether it is isolated for a test, a private copy of the environment, the child process scope, the resource scope and the console. Stopping a context terminates its child processes and disposes everything it tracked (open databases, state stores, temporary folders) in that order, ignoring errors from already closed resources.

Each context starts with its own copy of the runtime's whole environment. Scripts change their own copy only, and children receive it.

## Test isolation

An instance started by `ctrl test` without `--live`, and any child it starts, is marked isolated. Functions that reach the real machine check that mark and throw `PermissionError`, so a test with a missing stub fails instead of acting on the machine.

## Files

File operations are separated from the library that exposes them, so they work on absolute paths and fail with `InputOutputError` carrying `Path` and `Operation`. Writes are atomic: data goes to a temporary file in the same folder and is renamed into place, created files are user-only, existing permissions are kept, and a final symbolic link is replaced rather than followed. Appends refuse a final link. Listings are sorted and never follow links. Move falls back to copy and delete across devices, removal to trash follows the desktop trash layout, glob supports `*`, `?` and `**`, and a watcher coalesces events within a short window into one batch delivered as a stream.

## Processes

A command is a list (run directly), or a string or command literal (run through `/bin/sh -c`; the analyzer rejects interpolated strings). The process starts with the instance's environment, output is pumped into channels as it arrives so it can be streamed or collected up to a cap, and timeouts kill the process. A stream has no total cap, because a monitor runs for as long as the system does; what is bounded is the lines waiting to be read and the length of one line, and losing any is logged. Input is written while the exit is awaited, so a process that does not read it cannot hold the timeout. Every non-detached process is registered with the child scope, which enforces a maximum count and on stop sends a terminate signal to each process and its descendants (children first so a parent cannot respawn them), waits a grace period and then kills what remains.

## HTTP

Requests go through a fetcher that may reach any address. Redirects are followed manually up to five hops, refuse non-HTTP schemes and downgrades from HTTPS, and drop credential headers when the origin changes. The proxy and cookie handlers are off. The body is bounded by `maximumBytes` while it streams. Downloads write to a temporary file and rename it into place.

## Databases

Parameters of SQLite statements are always bound, never spliced. `ATTACH` and `DETACH` are allowed and extension loading is switched off. A handle is tracked by the resource scope so it closes with the instance. A transaction runs a function and commits when it returns or rolls back when it throws.

## System, logging and console

System information reads `/proc` and `/sys` behind a probe interface so tests can supply a fake root. Session control and desktop opening run external tools through the same process runner. The `Desktop`, `Dbus` and `Accessibility` libraries are registered with the host libraries and use the same context accessor and process runner. Log entries (time, instance, level, message, data) go to a file sink that keeps one log file per instance under the runtime's state folder; `Print` is just an entry at level `Print`, written through the same sink. A console abstraction lets the command line attach standard input and error to an instance, and a null console is the default. The command line's console asks for input a piece at a time, only when the script reads, and the read itself is made away from the script, so the instance's other tasks keep running and a waiting read can be cancelled. Text that arrives for a cancelled read goes to the next one.
