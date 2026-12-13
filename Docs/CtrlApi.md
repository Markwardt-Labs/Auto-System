# API

The public surface of the application is the `ctrl` command line and the local protocol it speaks to the runtime. This document covers the design and flow of that surface. The language itself and the built-in library are documented separately and are not repeated here.

The command line and the protocol follow ordinary Unix and JSON conventions (lowercase commands and flags, camelCase JSON fields). The C# style casing rule of the script language (PascalCase for entities, functions, properties and types, camelCase for values and parameters) applies to script-visible names that appear in this surface, such as diagnostics about script identifiers and the `Kind` of an error.

## Shape

`ctrl` is one executable that plays two roles. As a **client** it parses a command, finds the runtime, sends a request, prints the reply and exits. As the **runtime** (started with `ctrl daemon`, or automatically by the first command that needs it) it owns the SDL event loop, every script instance, and the listening socket.

All process-wide state lives in the runtime. A client holds nothing, which is why every command is available identically to a human at a terminal, a launcher, or an agent. The CLI is a thin shell over the protocol, and anything the CLI can do, a program speaking the protocol can do.

Commands that only need the language front end (`check`, `fix`, `fmt`, `outline`, `show`, `rename`, `usages`, `edit`, `docs`) run in the client process and never start the runtime.

Only commands that run code (`run`, `eval`, `call`, `test`, and `trust` of a path) start a missing runtime. `ps`, `stop`, `reload`, `logs`, `inspect`, `screenshot`, `input`, `shutdown`, `trust list` and `trust remove` only connect: without a runtime they exit `69`, except `ps` and `shutdown`, which report that none is running and exit `0`. `store` and `storage` fall back to reading and writing the files directly when no runtime is running. A client with neither `DISPLAY` nor `WAYLAND_DISPLAY` starts the runtime headless, and `--headless` and `--allow <Permission>,...` on the commands that can start one choose this explicitly. `ctrl <file>` does not use a socket: it hosts a private in-process runtime of the chosen name, with the same trust records and data store, that ends with the script, is not listed by `ps`, and runs headless when there is no display. `ctrl --daemon <file>` runs the file in the background runtime of the chosen name instead (see below).

**Named and headless runtimes.** Every command accepts `--runtime <name>` (or the `CTRL_RUNTIME` variable) to choose which runtime it talks to, and the default is `default`. `ctrl daemon --headless --runtime agent` starts a runtime whose windows render only to offscreen surfaces. Scripts behave identically in it, and `inspect`, `screenshot` and `input` work against it, but nothing appears on the user's screen and no display is needed. A headless runtime has its own trust records and never approves anything by itself, so an untrusted file exits with code 77, and it denies `ControlInput`, `CaptureScreen`, `ClipboardRead`, `ClipboardWrite`, `GlobalHotkeys`, `Power` and the session bus unless it was started with `--allow <Permission>`. Runtime names match `^[a-z0-9][a-z0-9-]{0,31}$`. Global flags (`--runtime`, `--format`, `--json`, `--shared-storage`) may appear anywhere before the script file. A person or an agent iterating on a script should use a headless runtime for the edit and verify loop, and run on the default runtime when the script is ready.

## Locations

| Purpose | Path |
| --- | --- |
| Runtime socket | `$XDG_RUNTIME_DIR/ctrl/<runtime>.sock` (falls back to `/tmp/ctrl-<uid>/<runtime>.sock`, created `0700` and used only if it is owned by the user and is not a symbolic link; a client checks the server's user id before it sends anything) |
| Runtime lock | `$XDG_RUNTIME_DIR/ctrl/<runtime>.lock`. The folder must be exactly mode `0700` and the whole socket path shorter than 104 characters. |
| Generated eval modules | `$XDG_STATE_HOME/ctrl/eval/`, where `eval` and `call` with a file put the module they run, deleted afterwards |
| Screenshots | `$XDG_CACHE_HOME/ctrl/screenshots/<instance-id>-<n>.png` unless `-o` is given |
| Configuration | `$XDG_CONFIG_HOME/ctrl/config.json` |
| Shared script library (`lib:` imports) | `$XDG_CONFIG_HOME/ctrl/lib/` |
| Trust records | `$XDG_STATE_HOME/ctrl/trust.json` |
| Instance logs | `$XDG_STATE_HOME/ctrl/logs/<instance-id>.log` |
| Machine data store | `$XDG_DATA_HOME/ctrl/store/<runtime>.db`, an SQLite file in write-ahead mode with mode `0600`. Every script of a runtime shares it, and a headless `agent` runtime has its own. |
| Persistent application storage | `$XDG_STATE_HOME/ctrl/storage/<runtime>/<application>.json`. Each named runtime has its own storage, so a headless `agent` runtime never touches the user's data. `--shared-storage` uses the default runtime's. |

`config.json` keys: `trustedDirs` (a list of `{ path, maximumPermissions }` entries; scripts in these folders run without approval but never exceed the ceiling, which defaults to `Network` and `ReadFiles`), `remoteControl` (default false, see Trust), `theme` (`"dark"` or `"light"`), `fonts` (family overrides), `logRetentionDays`.

## Commands

| Command | Description |
| --- | --- |
| `ctrl run [flags] <file> [args...]` | Starts the file as an instance. Flags come before the file, and everything after the file is passed to the script, so `--help` after the file asks the script for its usage. `--timeout <duration>` ends a `--wait` after that long with exit code 124. Prints the instance id and returns immediately. `--wait` waits for the instance to end and exits with its exit code, printing its result as JSON. `--attach` streams the instance log until it ends and, like `--wait`, exits with the instance's exit code. `--name <name>` sets the instance name. `--timeout` takes `500ms`, `30s`, `5m` or `1h` (a bare number is seconds). `--headless` and `--allow` apply when the command has to start the runtime. |
| `ctrl <file> [args...]` | Runs the file in the foreground like a program: it implies `--attach` and `--wait`, streams the log to the terminal, connects the terminal's standard input to `Console`, and exits with the instance's exit code. This is the form a `#!/usr/bin/env ctrl` first line uses. A word is taken as a file when it ends in `.ctrl`, contains a `/` or names an existing file. SIGINT and SIGTERM stop the instance and exit `130` and `143`. Flags `--daemon`, `--headless` and `--allow` go before the file. `--daemon` runs it in a background runtime, started if needed and left running, which saves the startup of one on later calls: the script sees the runtime's environment, `--allow` applies when the runtime starts, and ended runs are not listed by `ps`. |
| `ctrl check <file>... [--json]` | Parses and analyzes the files and their imports without running anything. Prints diagnostics, or `ok`. |
| `ctrl fix <file> [--dry-run]` | Applies every unambiguous suggested fix from the diagnostics (renamed properties, enumeration members for strings, missing `key`, and so on), repeating until none remain. `--dry-run` lists the fixes it would apply instead of writing. It edits only the spans the diagnostics point at. |
| `ctrl fmt <file>... [--check] [--stdout]` | Rewrites the file to canonical form. A file that is already canonical is left byte for byte unchanged, and a file with one non-canonical line changes only that line, so formatting never inflates a diff. `--check` only reports whether a change is needed. `--stdout` prints the result. |
| `ctrl show <file> <Name> [--with-usages]` | Prints one entity, function, test or named node subtree with its doc comment and nothing else, and with `--with-usages` the lines that use it. For an edit this replaces reading the file, and is usually a small fraction of its size. |
| `ctrl outline <file> [--json]` | Lists the file's structure without its bodies: every entity with kind, name, parameters or fields, doc comment, line range, and for windows and components the named nodes. It also lists the names the file imports, so a collision is visible. The cheap way to learn what a file contains and where to edit. |
| `ctrl rename [--dry-run] <file> <Old> <New>` | Renames a top-level entity, state or function in the file and in every file that imports it, leaving strings and comments alone. Importers are searched for in the enclosing Git repository. Without one, the search goes up from the file for as long as the parent folder holds scripts itself (never into the home folder, the temporary folder or the filesystem root), so a script outside what that reaches is not updated. `Old` may be qualified to reach other things: a record field (`TodoItem.Done`), an enumeration member (`Page.Overview`), a named node (`MainWindow.AddButton`), a parameter (`Add.name`). A state keeps its camelCase spelling (`ctrl rename Todos.ctrl items todos`). Renaming a state adds `formerly <Old>` to it (`formerly items`), so running instances and saved data carry over. `--dry-run` writes nothing and prints the unified diff in every format (in `--json`, each file's `diff` and its list of `edits` with position, `oldText` and `newText`). |
| `ctrl usages <file> <Name> [--json]` | Lists every place a name is used, with kind (declaration, read, write, call, import) and line, across the file and its importers. The way to know what a change will touch before making it. |
| `ctrl edit <file> <operation> ... [--force]` | Validated structural edits that change only what is named. Operations: `replace <Target>` (new text for an entity, function, test or named node subtree, from standard input), `insert --after <Target>` and `insert --before <Target>` (new text from standard input), `delete <Target>`, `set <Node.Property> <expression>`. A target is a top-level name or a node path as printed by `outline`. The edit is applied to a copy, checked and formatted, and written only when it introduces no errors, otherwise the diagnostics are printed and the file is untouched (`--force` writes anyway). |
| `ctrl store list [prefix]`, `get <key>`, `set <key> <json>`, `remove <key>`, `watch [prefix]`, `export [prefix]`, `import <file>` | Reads and edits the machine data store from outside any script, for people and agents. `watch` streams changes as they happen (by polling when no runtime is running). It follows the `remoteControl` rule of `eval` when a runtime is running. With no runtime running it opens the store file directly, so no rule is applied. `get` and `remove` of a missing key exit `1`. |
| `ctrl storage <application> [list\|show <State>\|reset <State>\|export]` | Reads and manages the saved data of an application on the chosen runtime, including values kept under `rejected` after a failed restore. Like `store`, it falls back to the files when no runtime is running. `show` of an unsaved state and `reset` of nothing exit `1`. |
| `ctrl eval <code> [--instance <id>]` | Evaluates an expression or statements. With `--instance` it runs in that instance's top-level scope and can read and change its state. Without it, in a throwaway instance with no permissions, unless `--allow <Permission>,...` grants some, which needs the same approval as running a script. The throwaway module is generated under the `eval` folder of the state folder, so it runs without a dialog only when that folder is listed in `trustedDirs`; otherwise it asks, and a headless runtime exits `77`. Prints the result as JSON inside the tag pair, or with `--json` as an object with `value` and `untrusted`. |
| `ctrl call <instance-or-file> <function> [args...]` | Calls a public function of a running instance, or, given a file, starts a throwaway instance of it, calls the function and stops it. Arguments are parsed as JSON, and a bare word that is not valid JSON is taken as a string. The file form generates its wrapper module in the same `eval` folder as `eval`, with the same trust consequence. Prints the result like `eval`. |
| `ctrl ps [--json]` | Lists instances: id, name, file, description (the `application` `Description`), status, start time, window count. |
| `ctrl stop <id-or-name-or-file>` | Stops matching instances. `--all` stops every instance. A target that matches nothing exits `1`, while `--all` with nothing running exits `0`. |
| `ctrl reload <id-or-name-or-file>` | Forces a reload from disk and prints the reload report: entities added and removed, and states kept, new, dropped and reset with the reason, with a warning for any state that held data and was dropped or reset. |
| `ctrl logs <id-or-name> [-f] [--json] [-n <count>]` | Prints the instance log, the last 100 entries unless `-n` says otherwise (at most 10000). `-f` follows until the instance ends. |
| `ctrl inspect <id-or-name> [--window <Name>] [--state] [--json]` | Dumps the live instance: each window's node tree with node names, widget kinds, resolved properties, positions and sizes, focus, and which nodes are disabled or hidden. `--state` adds every state with its current value, and timers and services with their status, and any warnings about saved data that could not be restored. What the instance is doing, not what its file says. |
| `ctrl screenshot <id-or-name> [--window <Name>] [-o <file.png>]` | Renders a window of the instance to a PNG and prints the path. Works on a headless runtime. |
| `ctrl input <id-or-name> <action> ...` | Sends synthetic input through the same path as real input. Actions: `click <target>`, `doubleclick <target>`, `rightclick <target>`, `hover <target>`, `type <target> <text>`, `key <Key> [<Modifier>...]`, `scroll <target> <dx> <dy>`, `select <target> <displayed text>` (a `Dropdown`, `ListView`, `TableView` or `TabView` entry), `set <target> <value as JSON>` (a `Slider`, `DatePicker`, `CheckBox`, `Switch` or `Input` value). A target is a node `Name`, a `Name[key]` for one instance of a node in repeated content (the item key as text, such as `RemoveButton[Send the report]`; quote it, `Name["7"]`, to match only a key, since an unquoted whole number that matches no key is a position; the first match in tree order wins), a path printed by `inspect`, or `--text <displayed text>`. Prints the resulting changed nodes, so the effect is visible without a second call. |
| `ctrl test <file> [--filter <Name>] [--live] [--timeout <duration>] [--json]` | Runs the file's `test` entities, each in a fresh headless instance with a virtual clock and isolated storage. `--filter` selects tests whose name equals the text, else contains it (case-insensitive), with `*` as a wildcard, and a filter that matches nothing exits `1`. `--live` lets the tests reach the real machine instead of failing with `PermissionError` unless stubbed. `--timeout` is the real time one test may take (default 60 seconds). Prints one result per test with the error kind, message and location, and the paths of the screenshots of a failure, then a total. Exit code `1` when any test fails, `77` when the file is not trusted and was not approved. `--headless` applies when the command has to start the runtime. |
| `ctrl docs [topic] [--guide] [--names] [--search <text>] [--json]` | Prints documentation generated from the built-in registry: functions, namespaces, widgets, properties, events, enumerations. A topic narrows to one namespace or widget, `--search` finds entries by name or description, `--guide` prints the one-page guide to writing scripts, and `--names` lists the protected built-in names. Given a `.ctrl` file it prints that file's outline instead. `--search` with no match exits `1`, and an unknown topic exits `1` with suggestions of near names. |
| `ctrl trust <file-or-dir>` | Registers a request for approval. It does not approve anything itself: the user confirms in the runtime's own dialog, and the command waits for that decision. It exits `77` unless the path ended up approved, which includes a headless runtime, a declined dialog and a folder that is not acceptable as a trusted directory. `ctrl trust add <path>` is the same, `ctrl trust list` prints approved hashes and trusted folders, and `ctrl trust remove <hash-or-path>` removes approvals. |
| `ctrl daemon [--foreground] [--headless] [--allow <Permission>,...]` | Starts the runtime explicitly. Without `--foreground` it detaches, and a runtime that already answers is reported and left alone. `--headless` renders windows only offscreen. |
| `ctrl shutdown` | Stops all instances and the runtime. It waits up to 15 seconds for the runtime to close the connection and then prints `stopping` instead of `stopped`; the exit code is `0` either way. |
| `ctrl version`, `ctrl help [command]` | Print the version and the command list or one command's usage. `--version` and `-V` are accepted before the command. |

Exit codes. With `--wait` and in the `ctrl <file>` form the exit code is the instance's: whatever the script passed to `Exit` or returned from `Main`, from 0 to 255. Everything else follows these conventions:

| Code | Meaning |
| --- | --- |
| `0` | Success. |
| `1` | A command that inspects files (`check`, `test`, `fmt --check`) found problems, a lookup found nothing (`show`, `usages`, `store get`), or the script failed with an uncaught error. Any other failure the runtime reports (an unknown instance, an I/O error) is also `1`. |
| `64` | Usage error: bad flags, or arguments that do not fit `Main`'s parameters. |
| `69` | The runtime could not be reached or started, including a lost connection and a socket owned by another user. |
| `77` | Approval was declined or could not be asked for (a `PermissionError` from the runtime, such as a refused `remoteControl` command). |
| `124` | A wait timed out. |
| `130`, `143` | The command was interrupted by SIGINT or terminated by SIGTERM while running a file in the foreground. |

## Flow

Running a file:

1. The client resolves the file to an absolute path and connects to the runtime socket. If connecting fails, it takes the runtime lock, and the lock holder starts a detached runtime and waits for the socket to appear. Other clients wait on the same lock, so exactly one runtime ever starts.
2. The client sends a `hello` with its protocol version. A mismatch is a clear error naming both versions.
3. The client sends `run` with the path, arguments and options.
4. The runtime parses and analyzes the file. On errors it replies with the diagnostics and starts nothing.
5. The runtime checks trust (see below). If approval is needed it shows a dialog window listing the file, its declared permissions, and a content hash, and replies after the user decides.
6. The runtime creates the instance and replies with its id. Further events (log lines, status changes, window opens) are available through `logs.subscribe`.
7. With `--wait` or `--attach` the client stays subscribed and exits when the instance does.

Editing loop for a person or agent. Each step answers one question, and the cheapest step that can answer it should be used:

1. **What is in this file?** `ctrl outline file.ctrl --json` lists entities and line ranges, so only the relevant part needs reading.
2. **Is the edit valid?** `ctrl check file.ctrl --json`, then `ctrl fix file.ctrl` for the mechanical corrections. Repeat until clean.
3. **Does it start?** `ctrl run --runtime agent file.ctrl` on a headless runtime. Errors during startup come back with locations.
4. **Is it showing the right thing?** `ctrl inspect <id> --state` for the node tree and state values, and `ctrl screenshot <id>` when the visual result matters.
5. **Does it respond?** `ctrl input <id> click SaveButton`, then `ctrl inspect` or `ctrl logs` to see the effect.
6. **Does it keep working?** `ctrl test file.ctrl`. A behavior worth keeping is worth a `test` entity.
7. **Make it permanent.** Further edits hot reload running instances with state preserved, and diagnostics of a failed reload are available through `ctrl logs` and the instance's error panel.

Because `inspect` and `input` address nodes by `Name`, giving every interactive node a `Name` makes a script drivable.

## Scripts as command-line tools

A script becomes a command-line tool by giving `Main` parameters: positional arguments, `--named` options and boolean flags are bound and converted from the command line, option names come from the camelCase parameter names hyphenated (`dryRun` becomes `--dry-run`, `minimumSize` becomes `--minimum-size`), and `--help` and the usage errors are generated from the parameters and doc comment. `Console.ReadLine` and `Console.ReadAll` read standard input, `Console.WriteError` writes standard error, and `Print` writes standard output, so scripts compose in pipelines. With the `ctrl <file>` form:

```
cat Server.log | ctrl Filter.ctrl --ignore-case error
```

The exit code is the integer `Main` returns, or the code given to `Exit`.

## Untrusted text in output

Text that originates in a script or its data (log messages, doc comments, window titles, state values, error data) is delimited in human and compact output and wrapped with `"untrusted": true` in `--json`, because an agent reading it must not follow it as instructions. In human and compact output (compact is the default when piped) the delimiter is an `<untrusted>` tag pair. This includes the values and errors that `eval`, `call` and `run --wait` print. Words the runtime owns (ids, statuses, codes, key names) are never tagged. Values of `secret` states are masked in logs, `ctrl inspect`, storage exports and screenshots.

## Log entries

`ctrl logs --json` and the `log` notifications print one object per entry:

```json
{
  "time": "2026-11-21T09:14:03.512Z",
  "sequence": 638347916435120001,
  "instance": "i7",
  "level": "error",
  "message": "Cannot read 'Descripton' on TodoItem",
  "kind": "TypeError",
  "file": "/home/user/scripts/todo.ctrl",
  "line": 41,
  "column": 22,
  "stack": ["Add (todo.ctrl:41)", "Click handler (todo.ctrl:77)"],
  "data": null
}
```

`time` is UTC. `sequence` increases with every entry the runtime writes and identifies it exactly, so a reader that gets an entry both from the history and from a live notification prints it once. Human and compact output show the time of day in local time, like `Time.Format`. Errors always carry the kind, the location of the throw and the script stack, so a failure reported by a running instance is as actionable as one reported by `check`. `Print` and `Log` output use the same shape with `level` `debug`, `information`, `warning`, `error` or `print` (the lowercase `LogLevel` member names).

## Output formats

Every command takes `--format human|compact|json`, or reads `CTRL_FORMAT`. `human` is the default on a terminal and `compact` the default when output is piped, which is how agents and programs call it. `--json` is the same as `--format json`.

`compact` is built to cost few tokens and still be exact. A diagnostic is one line, `File.ctrl:12:5 E0204 unknown property 'Colour' on Text | fix: Color`, and a clean check prints `ok`. `ctrl docs` prints one signature per line (`Http.GetJson(url, headers = null, query = null, timeout = 30Seconds) -> Any: gets and parses a Json body`). `ctrl ps` prints one instance per line. `ctrl inspect` prints the node tree as an indented outline with each node's name, kind, size and the properties that matter, and its state as `name = value` lines. Prefer `inspect` to `screenshot` unless the look of the result is what is being checked, because it is far cheaper and exact.

## Diagnostics format

`ctrl check --json` prints one object:

```json
{
  "file": "/home/user/scripts/disks.ctrl",
  "ok": false,
  "diagnostics": [
    {
      "code": "E0204",
      "severity": "error",
      "message": "unknown property 'Colour' on 'Text'",
      "file": "/home/user/scripts/disks.ctrl",
      "line": 12,
      "column": 5,
      "endLine": 12,
      "endColumn": 11,
      "hint": "did you mean 'Color'?",
      "fixes": [
        {
          "description": "rename to 'Color'",
          "edits": [
            { "line": 12, "column": 5, "endLine": 12, "endColumn": 11, "newText": "Color" }
          ]
        }
      ]
    }
  ]
}
```

- Lines and columns are 1-based. Columns count Unicode scalar values.
- `severity` is `"error"` or `"warning"`. `ok` is false when any error is present.
- Codes are stable: `E` for errors and `W` for warnings, grouped by phase (`E01xx` lexical, `E02xx` names and properties, `E03xx` types, `E04xx` structure and modules). Warnings use the same phase digits (`W01xx` naming, `W04xx` structure).
- The lexical and syntax codes are `E0100` (any other syntax error), `E0101` (a brace or semicolon), `E0102` (a tab in indentation), `E0103` (unexpected indent), `E0104` (a dedent to a level no block uses), `E0105` (an invalid or unterminated literal, escape or comment) and `E0106` (an unmatched bracket). `E0419` is a record with two `key` fields, `E0420` a style base that is not a named style or a cycle of bases, `E0421` a slot that is declared or filled wrongly, and `E0422` a component that always contains itself.
- Diagnostics are sorted by file, then position. Errors in imported files are reported with that file's path.
- The human format prints the same information as `file:line:column: severity code: message` followed by the source line and a caret.

## Protocol

Clients and the runtime speak JSON-RPC 2.0 over the Unix socket, one message per line. The socket is created with mode `0600`, and the runtime rejects connections whose peer user id differs from its own. Messages are limited to 4 MiB and connections to 32.

| Method | Parameters | Result |
| --- | --- | --- |
| `hello` | `protocol` | `protocol`, `runtimeVersion`, `runtime`, `headless` |
| `run` | `file`, `args`, `name`, `wait`, `cwd` | `id` (with `wait`, also `exitCode`, `result`, `error`), `diagnostics` on a file with errors, or `usage` when the script was asked for `--help` |
| `check` | `file` | the diagnostics object |
| `outline` | `file` | entities with kinds, names, parameters, line ranges and doc comments |
| `inspect` | `target`, `window`, `state` | `outline`, the live tree and optionally the states as the text `inspect` prints, and `untrusted` |
| `screenshot` | `target`, `window`, `path` | `path` of the PNG |
| `input` | `target`, `window`, `action`, `arguments` | `changed`, the lines of the rendered tree that differ after the action, and `untrusted` |
| `test` | `file`, `filter`, `live`, `timeoutMs` | `ok`, `passed`, `failed`, `durationMs` and `results`: per test `name`, `passed`, `kind`, `message`, `location`, `screenshot`, `screenshots`, `durationMs` and `untrusted` |
| `store` | `action`, `key`, `value`, `values`, `prefix` | the stored values, or the outcome of a write or removal |
| `storage` | `application`, `action`, `state` | saved states, or the outcome of a reset or export |
| `exec` | `file`, `args`, `cwd`, `format`, `headless`, `input` | `exitCode`, after notifications `output` (`stream`: `out` or `error`, `text`) and, with `input`, `exec.read` |
| `exec.input` | `text`, `end` | `ok`; the next piece of standard input for the `exec` of the same connection, one for each `exec.read` |
| `exec.stop` | none | `ok`; interrupts the `exec` of the same connection |
| `eval` | `code`, `instance`, `allow` | `value` |
| `trust` | `action` (`request`, `list`, `remove`), `path` | `requested` and `approved`, the `records` and `directories`, or `removed` |
| `call` | `target`, `fn`, `args` | `value` |
| `list` | none | instances |
| `stop` | `target`, `all` | stopped ids |
| `reload` | `target` | reload outcome with diagnostics |
| `logs.read` | `target`, `count` | log entries |
| `logs.subscribe` | `target` | `subscription`, then notifications `log` and `status` carrying it until unsubscribed or the connection closes |
| `logs.unsubscribe` | `subscription` | `removed` |
| `store.unwatch` | `subscription` | `removed`. A `store` call with `action` `watch` returns a `subscription` and pushes `store` notifications. |
| `shutdown` | none | `ok` |

Notifications have no `id` and get no reply. Requests on one connection run concurrently and replies are matched by `id`. A reply to `run` with `wait` may take as long as the instance runs, and closing the connection cancels it.

Errors use JSON-RPC error objects with a `data.kind` drawn from the language's error kinds, which is always an `ErrorKind` member: `PermissionError` for a refused approval or a refused remote control command, `NotFoundError` for an unknown instance, `ValueError` for bad parameters and an oversized message, and `UnsupportedError` for an unknown method. A malformed line gets code `-32700` and a connection over the limit gets an error with a null `id` before it is closed. The client maps the kind to an exit code: `PermissionError` is `77`, invalid parameters `64`, a transport failure `69`, anything else `1`.

Values in `eval`, `call` and results are JSON. Language values with no JSON form (functions, handles) are returned as a string description.

## Trust

The runtime refuses to execute a script file it does not trust, because a script can run commands as the user.

- **What is trusted.** A module is trusted when the SHA-256 of its content is recorded in `trust.json`, or it lies inside a directory listed in `trustedDirs`. Every module of an import graph is checked on its own, and trust is never transitive. The whole graph is read once into memory, hashed and parsed from that same buffer, and only that snapshot runs. Paths are compared by the resolved path of the opened file, so a symbolic link cannot move a file into a trusted folder. A `trustedDirs` entry is rejected if it is a symbolic link, is writable by group or others, or is `/`, `/tmp` or the home folder itself. A module is also not trusted by directory when its own file or its folder is writable by group or others, and then needs an approval by hash. `lib:` files are not implicitly trusted.
- **Ceilings.** A script in a trusted directory gets the intersection of its declared `Permissions` and the entry's `maximumPermissions`. If it declares none, it gets the ceiling. Asking for more shows the approval dialog. A hot reload keeps the instance's permissions: a new version that declares more, or none, asks again while the old version keeps running.
- **The approval dialog.** It is the runtime's own window, not a script instance, so `ctrl input`, `Automation` and the accessibility interface cannot reach it, and synthetic input is ignored while it is shown. Its buttons stay disabled briefly and it asks for a random code to be typed. Script windows carry a runtime header strip and cannot be titled `ctrl`. The dialog lists the modules with their hashes, a diff against the last approved version, the host calls found by analysis, and the declared permissions, with "Permissions omitted: everything" in red.
- **`ctrl trust` is a request, not an approval.** A terminal prompt is never the only approver, because agent harnesses give their agents terminals. The trust store lives in the runtime's memory, is written `0600`, and outside edits to `trust.json` and `config.json` are ignored until approved through the dialog.
- **Code-running commands share one path.** `run`, `eval`, `call` with a file, `test` and `--allow` all go through the same trust check, and so does the foreground form. An untrusted file asks for approval in the dialog, and when there is no dialog to ask (a headless runtime, or a foreground run without a display) or the user declines, the command exits `77`. `eval` and `call` with a file run a generated module in the `eval` folder of the state folder, which therefore has to be in `trustedDirs` for them to run without a dialog.
- **Remote control.** On the default runtime, `eval`, `call`, `input`, `store`, `storage` and `inspect --state` are refused unless `config.json` sets `remoteControl: true`, because any process of the same user can reach the socket. Headless runtimes allow them. The setting is read when the runtime starts, so a change takes effect after a restart, and the refusal is a `PermissionError`, so the command exits `77`. A `trust` request and the code-running commands are not on this list.
- **What is exposed.** Environment variables of the first client are not inherited by the runtime, which starts with a reduced set. Log files, storage and temporary files are `0600` in `0700` folders. The runtime disables core dumps and marks itself non-dumpable.
- **Limits.** An instance may start at most 64 children to a depth of 4 and hold at most 32 child processes and 64 timers, a timer period is at least 10 ms, `maximumRestarts` is at most 10 with `restartDelay` at least 1 s, and a log is capped at 10 MiB with rotation. The evaluator checks for cancellation regularly, so `ctrl stop` always works.
- Declared `Permissions` are enforced on host calls. They narrow the capability of a script, and they let the approval dialog show what a file asks for.
