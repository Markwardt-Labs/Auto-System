# Command line

This component turns the `ctrl` arguments into work: it parses and dispatches a command, decides whether the command runs in the client process or against a runtime, prints the result in the requested format and maps every outcome to an exit code. It holds no state between invocations, so each command is one parse, one action and one exit code.

## Parsing and dispatch

A command is a small object with a declarative spec: its name, usage line, summary, flags, how many positional arguments it takes, and whether everything after the first positional belongs to a script. Help, the usage errors and the flag list all come from the specs, so a command cannot be added without documenting itself.

Dispatch skips leading global flags (the flags that take a value are known by name, so `--runtime agent run x.ctrl` finds `run`), answers `--help` and `--version`, and then looks at the first word. A registered command name wins. Otherwise a word that ends in `.ctrl`, contains a slash or names an existing file selects the foreground command, which is how `ctrl Script.ctrl args` and a `#!/usr/bin/env ctrl` first line work. Anything else is a usage error. A command that passes arguments to a script stops flag parsing at the file, so `--help` after the file reaches the script, while `--help` before it describes the command.

The argument parser accepts `--flag value`, `--flag=value`, short flags where a command declares one, and `--` to end flags. A token that looks like a negative number is a positional, not a flag. A repeated value flag keeps its last value unless the flag is declared repeatable, which `--allow` is. Unknown flags and a wrong positional count raise a usage error carrying the usage line.

Global options (`--runtime`, `--format`, `--json`, `--shared-storage`) are resolved once from the parsed command, the `CTRL_RUNTIME` and `CTRL_FORMAT` variables and the defaults, and are validated before the command runs, so a bad runtime name fails the same way everywhere.

## Local and runtime commands

Commands that need only the language front end (`check`, `fix`, `fmt`, `outline`, `show`, `usages`, `rename`, `edit`, `docs`) run in the client with the same analyzer, formatter and query services the runtime uses, and never touch a socket. File changes go through one committer that stages every file beside its target and then replaces them together, restoring the originals if a replacement fails, so a `rename` across several files never leaves a half applied result.

Commands that act on instances talk to a runtime through the client connector. They differ in whether they may start one. `run`, `eval`, `call`, `test` and `trust` of a path start the runtime when none answers, because they need to run code. `ps`, `stop`, `reload`, `logs`, `inspect`, `screenshot`, `input`, `shutdown` and `trust list` and `remove` only connect: starting a runtime to find nothing would be pointless and slow, so they report that no runtime is running (exit 69, or a plain message for `ps` and `shutdown`).

`store` and `storage` try to connect and fall back to opening the machine store or the storage folder directly when no runtime is running, through the same admin object either way. That keeps them usable on a machine where nothing is running and keeps their output identical.

`test` is a thin client of the runtime's test runner. It sends the file, filter, `--live` flag and per-test time limit, waits for the whole report, and prints it: a `FAIL` line for each failed test with its error kind, message, location and screenshot paths, a `pass` line for each passing one in the human format only, and a total. The exit code is 0 when every test passed and 1 otherwise, and an untrusted file that was not approved arrives as a refused approval, exit 77, before any test runs. Messages are script text and are delimited as untrusted.

A client started without `DISPLAY` or `WAYLAND_DISPLAY` starts the runtime headless, so scripts launched from a login shell over ssh never try to open a window. `--headless` and `--allow` on the commands that can start a runtime choose this explicitly.

## Foreground run

`ctrl <file>` does not talk to a runtime. It builds a private in-process runtime for the chosen runtime name, starts the instance with the terminal's standard input as `Console`, and streams the log to the terminal: `print` entries to standard output, errors and warnings to standard error, debug entries dropped. Standard input is read only when the script reads, a pipe or file as it arrives and a terminal a line at a time, so a script that never reads leaves it alone. This keeps the process a real program: pipes work, the script's lifetime is the process's lifetime, and nothing is left running afterwards. The output comes from a subscription, not from the log files, because other processes write instances with the same identifier to them, and it follows the instance from before its first line runs, so a prompt printed by top-level code is seen before the script reads the answer. A final uncaught error that was not already printed goes to standard error. `ctrl run` prints the diagnostics the runtime returned for a file it refused, in the chosen format, and never re-checks the file.

SIGINT and SIGTERM stop the instance cleanly, wait for its shutdown and exit with 130 and 143. Trust, hashes and the data store are the same files the daemon uses, so approvals carry over.

With `--daemon` the same program runs in the background runtime of the chosen name, started when none is listening and left running, so later runs skip starting one: the client sends `exec`, writes the `output` notifications to its own streams and exits with the code in the reply. The script and its imports are read afresh each time, and the ended instance is forgotten so the runtime does not grow. Standard input works the same way, read by the client when the runtime asks for it. What differs from running in process: the script sees the environment of the runtime (a fixed set of variables from whoever started it), `--allow` takes effect only when the runtime starts, and a runtime keeps running the `ctrl` it was started from until `ctrl --runtime <name> shutdown`. When no runtime can be reached, or it is too old to know `exec` or `exec.input`, the program runs in process instead; once sent, it is never run a second time, and a lost connection exits 69.

`run --attach` and `logs -f` use the socket instead: they subscribe first, read the history, flush entries that arrived in between and print each entry once.

## Output

The format is `human` on a terminal, `compact` when piped, or whatever `--format`, `--json` or `CTRL_FORMAT` says. Commands render a structured result in one of the three shapes rather than formatting strings in many places: JSON printing, log lines and diagnostics each have one printer. Human and compact output wrap text that came from a script (log messages, doc comments, source lines, state values, node trees, store values, test messages, and the values and errors that `eval`, `call` and `run --wait` print) in the same `<untrusted>` tag pair, and JSON carries `"untrusted": true`. Words the runtime owns (ids, statuses, codes, key names) stay untagged. Results meant to be consumed (`eval`, `call`, a `--wait` result) print compact JSON on a line inside the tag pair; with `--json`, `eval` and `call` print an indented object with `value` and `untrusted`, and `run --wait` adds `untrusted` to its result object when it carries a result or an error.

## Exit codes

Every failure type has one mapping, applied in one place. A usage error is 64, an unreachable or unstartable runtime and every transport failure 69, a refused approval (a `PermissionError` from the runtime) 77, a timed out wait 124, interruption 130, and any other runtime or script error, I/O failure or invalid state 1. The `ctrl: ` line of a runtime or script error carries script-derived text and is delimited as untrusted like any other output. Commands that inspect (`check`, `fmt --check`, `show`, `usages`, `outline`, `docs --search`, `reload`, `store get`) return 1 when the answer is a problem or not found. An instance's own exit code is clamped to 0 to 255 and returned by `--wait`, `--attach` and the foreground form.

## Docs generation

`ctrl docs` is generated from the built-in registry instead of being written by hand, so it cannot drift from the library. A separate documentation registry is composed with every library, including the interpreter, UI, concurrency, `Runtime` (with the `Instance` type) and `Automation` ones (the latter with a disabled host, since registering only declares functions) that the analysis registry leaves out, and the overview lists every namespace the registry holds, including `Desktop`, `Dbus`, `Accessibility` and `Automation`, and a catalogue supplies widgets with their properties and events. The generator produces flat entries (kind, owner, name, signature, summary) that the three formats print in different densities. Topics are matched by namespace, function, enumeration, record or widget name, a miss suggests near names by edit distance, and `--names` lists the protected names. A topic that is a `.ctrl` file prints that file's outline instead. The guide is the embedded one-page guide, with a fallback that walks up from the executable to a `Docs` folder for development builds.
