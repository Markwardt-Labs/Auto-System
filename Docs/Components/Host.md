# Host layer

The host layer gives scripts everything outside the language: files, processes, HTTP, databases, the environment, logging and system information. Its job is to make each of those calls safe to expose: every capability goes through the calling instance's permission gate, and every resource it opens is tied to the instance's lifetime. (The pure libraries are covered with the value model, and the data store with its own component.)

## Instance context

A library is a singleton shared by all instances of a runtime, so it cannot hold per-instance state. Instead each call asks an accessor for the context of the instance it runs in. The accessor is an async-local holder that the runtime enters around instance work; the runtime's router additionally maps a scheduler's synchronization context to its instance, so calls resumed on a scheduler thread still find the right one.

An instance context bundles the name, working directory, permission gate, a private copy of the environment, the child process scope, the resource scope and the console. Stopping a context terminates its child processes and disposes everything it tracked (open databases, state stores, temporary folders) in that order, ignoring errors from already closed resources.

The environment is filtered once when the context is created: only a short list of names (`HOME`, `PATH`, `LANG`, display and session bus variables, `XDG_*`, the shell's `AUTOSYS_*`) is inherited, and any name containing `TOKEN`, `SECRET`, `KEY` or `PASSWORD` is never inherited nor listed. Scripts change their own copy only, and children receive it.

## Permission gate

The gate combines four independent limits, and a call needs all of them:

- the permissions the script declared (all of them when none were declared),
- a ceiling from trust (a trusted folder's maximum, or the intersection with a parent instance's grant),
- an explicit deny set (what a headless runtime refuses unless allowed),
- scopes: the `Paths` folders for file access and the `StorePaths` prefixes for the data store.

Failing any of them throws `PermissionError` with the permission in its data. File checks work on the resolved path with symbolic links followed, and also on the lexical path, so neither a link into a protected folder nor a link out of an allowed one slips through; for writes that must not follow the final link, the parent is resolved and the name appended. Library functions declare the permission they need in their registration so the analyzer can report it statically, and enforce it again at run time in the implementation: the declaration is documentation for tools, the check is the security boundary.

## Protected locations

Some paths grant more power than their file permission suggests, so touching them needs `Shell` in addition. Writing counts for the runtime's own configuration, state, data and runtime folders, every trusted directory, autostart and desktop entry locations, systemd and D-Bus service folders, shell start-up files and any `.desktop` file; reading counts for credential stores and browser profiles and the runtime's own state. Writing a `.ctrl` file additionally needs `RunScripts`, because it creates something the runtime may execute. The folders come from an XDG-aware folder service and the trusted directories are read from the runtime configuration.

## Files

File operations are separated from the library that checks permissions, so they work on absolute paths and fail with `InputOutputError` carrying `Path` and `Operation`. Writes are atomic: data goes to a temporary file in the same folder and is renamed into place, created files are user-only, existing permissions are kept, and a final symbolic link is replaced rather than followed. Appends refuse a final link. Listings are sorted and never follow links. Move falls back to copy and delete across devices, removal to trash follows the desktop trash layout, glob supports `*`, `?` and `**`, and a watcher coalesces events within a short window into one batch delivered as a stream.

## Processes

A command is a list (run directly), or a string or command literal (run through `/bin/sh -c`; the analyzer rejects interpolated strings). The process starts with the instance's environment, output is pumped into channels as it arrives so it can be streamed or collected up to a cap, and timeouts kill the process. Every non-detached process is registered with the child scope, which enforces a maximum count and on stop sends a terminate signal to each process and its descendants (children first so a parent cannot respawn them), waits a grace period and then kills what remains.

## HTTP

Requests go through a fetcher built on a socket connect callback instead of the default handler. It resolves the host itself and refuses loopback, link-local, private and multicast addresses unless the call passes `allowLocal`, which defeats DNS-based access to internal services. Redirects are followed manually up to five hops, refuse non-HTTP schemes and downgrades from HTTPS, and drop credential headers when the origin changes. The proxy and cookie handlers are off. The body is bounded by `maximumBytes` while it streams. Downloads write to a temporary file and rename it into place after the same write permission check as the file library.

## Databases

SQLite databases open through the file permission checks (read and write on the path). Parameters are always bound, never spliced, and a handle is tracked by the resource scope so it closes with the instance. A transaction runs a function and commits when it returns or rolls back when it throws.

## System, logging and console

System information reads `/proc` and `/sys` behind a probe interface so tests can supply a fake root. Session control and desktop opening run external tools through the same process runner. The `Desktop`, `Dbus` and `Accessibility` libraries are registered with the host libraries and use the same context accessor, permission gate and process runner. Log entries (time, instance, level, message, data) go to a file sink that keeps one log file per instance under the runtime's state folder; `Print` is just an entry at level `Print`, written through the same sink. A console abstraction lets the command line attach standard input and error to an instance, and a null console is the default. The command line's console asks for input a piece at a time, only when the script reads, and the read itself is made away from the script, so the instance's other tasks keep running and a waiting read can be cancelled. Text that arrives for a cancelled read goes to the next one.
