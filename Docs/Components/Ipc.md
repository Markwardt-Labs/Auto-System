# Local protocol and runtime process

This component is the other half of the command line: a JSON-RPC server inside the runtime, the client that the commands use, and the process-level machinery around them (startup, locking, hardening and shutdown). Instance behavior itself lives in the instance manager; this layer only translates requests into calls on it and results into JSON.

## Framing

One JSON-RPC 2.0 message per line over a Unix stream socket. Newline framing keeps the protocol debuggable with `socat` and trivial to implement in any language. The line reader enforces the message limit while it accumulates bytes, so an oversized or never-ending line is rejected without buffering it whole, and the offending connection gets an error and is closed. A request without an `id` is a notification: it is executed and gets no reply. Parameters are always an object. A server handles each request on its own task and writes replies through one serialized writer, so a slow request (a `--wait` run) never blocks the others on the same connection, and replies can arrive in any order, matched by id.

Errors carry a numeric code in the JSON-RPC ranges and a `data.kind` that is a language error kind, so a client sees `PermissionError`, `NotFoundError`, `ValueError` or `UnsupportedError` for the same causes a script would. A script exception that escapes a handler keeps its own kind. The CLI maps these kinds to exit codes.

## Method table

The server knows no methods. Each method group (hello, tooling, instances, programs, logs, UI, store) registers named handlers into a table at startup, and registering a name twice is a startup error. A handler receives the request, the session and a cancellation token that fires when the connection closes, so abandoning a client cancels its work, including a wait on an instance. Groups hold only a gateway or admin interface, never the manager, which keeps the wire layer testable with fakes and keeps result encoding (instances, logs, diagnostics, reload reports, values) in one encoder. Values with no JSON form degrade to their description instead of failing the call.

## Security checks

The socket is bound inside a folder that is created `0700` and must be exactly that mode, must not be a symbolic link, and must prove writable by the user, so a pre-planted folder is refused instead of trusted. The runtime directory is used only when it is an existing absolute path; otherwise a per-user folder under `/tmp` is used. The socket file is `0600`. A stale socket is removed only after a probe connection fails, and a live one aborts startup.

Both ends check the peer user id with the kernel's socket credentials. The server drops a connection from another user before reading a byte. The client refuses to send anything to a socket owned by another user, which stops a planted socket from collecting requests. The connection count is capped, and an extra connection receives an error and is closed.

A policy object runs before dispatch. On a non-headless runtime it refuses `eval`, `call`, `input`, `store`, `storage` and `inspect` with state unless `remoteControl` was set in the configuration. The setting is read once when the runtime starts, so changing it needs a restart, and a headless runtime skips the check by design.

The process also hardens itself: it disables core dumps and marks itself non-dumpable, so another process of the same user cannot read its memory through ptrace or a core file.

## Streaming

A subscription is an ordinary request that returns an id and then pushes notifications (`log`, `status` or `store`) tagged with that id. The session keeps a list of disposable resources, and every subscription registers itself there, so closing the connection tears down all of them and an explicit unsubscribe removes just one. Clients should subscribe, then read history, then de-duplicate by entry, because entries can arrive between the two. Log history excludes entries from before the instance's current start.

## Code-running requests

`run` returns the instance id at once, or with `wait` the exit code, result and error after the instance ends. A start that cannot proceed is reported in the shape the cause needs: diagnostics for a file with errors, a usage text when the script asked for `--help`, and an error with kind `PermissionError` (declined approval), `ValueError` or `NotFoundError` and the CLI exit code in its details. Starting a file that is already running as a singleton returns the existing instance instead of a second one.

`exec` runs a file like a command line program, with the same runner as `ctrl <file>`, and sends what it writes as `output` notifications ahead of its reply. Writing never waits for the client, because output is written while the runtime's log is locked; a client more than 16 million characters behind has its program stopped instead. Standard input goes the other way only on demand. Since a runtime sends no requests of its own, a client that sets `input` is sent an `exec.read` notification, in order with the output, when the script reads and nothing it has already received answers the read, and replies with an `exec.input` request. One piece is outstanding at a time, which keeps the order and leaves unread input with the client. The runtime splits the pieces into lines itself, so a piece can be any size up to the message limit. A read that is given up on keeps what arrives for the next one. Without `input` the script's standard input is empty. `exec.input` with nothing running does nothing, which lets a client learn before `exec` whether the runtime takes input. A runtime that has finished a program and stays quiet for two seconds collects its garbage, since nothing else would while it waits.

`eval` without an instance and `call` with a file have no script of their own, so the gateway writes a small generated module into an `eval` folder under the state folder, starts it as a throwaway instance with a permission ceiling equal to what was allowed, runs the code and stops and deletes it. Going through a real instance keeps one execution path, so trust, permissions and logging behave as for any script. The price is that this generated module is itself subject to trust, and `test` likewise starts a headless instance per test so tests cannot affect each other.

`inspect` and `input` return text rendered from the live scene. `input` renders the window before and after the action and returns only the lines that changed, so the effect of a click is visible without a second call. A screenshot is written `0600` into a private folder under the cache folder unless a path is given.

## Daemon startup and locking

A client finds the socket path, connects, and sends `hello` with its protocol version; a mismatch is an error naming both versions. When nothing answers it takes an exclusive lock on the runtime's lock file, connects again (another client may have won), and only then launches the runtime and polls for the socket for up to 30 seconds. The lock serializes starters, and the socket bind is the final arbiter, since a second runtime on the same name fails to bind and exits.

The launcher runs the same executable as `daemon --foreground`, detached with `setsid` when it exists, with its standard streams detached from the client and an allow-list environment (home, user, paths, locale, the XDG folders, display and session bus variables, and .NET and library paths). Nothing else from the first client leaks into a long-lived process shared by every later client.

## Shutdown

`shutdown`, SIGINT, SIGTERM and SIGHUP all complete one stop signal. The daemon waits briefly so the reply to `shutdown` is flushed, stops the server (which closes connections, waits for them and removes the socket file), and then disposes the host, which stops every instance and closes the store. The client waits up to 15 seconds for its connection to close and reports `stopping` when the runtime is still winding down.
