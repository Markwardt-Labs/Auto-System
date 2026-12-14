# Agent service

`auto-agent` (`Service/`) is a systemd service that owns the agent sessions and the questions their agents ask. The shell, the rescue app and the command line are user interfaces of it, so a broken or restarting shell neither stops the agent nor loses what it asked.

## Protected means protected from breakage

The service is C# built into the image and depends only on `Core`, so no edit of a script or a settings file can stop it. It restricts nothing: the agent runs with the same rights as everywhere else, may stop or replace the service, and extends it through files of its own.

## One interface, two implementations

`IAgentService` in `Core` is implemented by `AgentService`, which runs the sessions in the calling process, and by `RemoteAgentService`, which reaches the one in `auto-agent`. `ctrl` takes the remote one when `AUTOSYS_AGENT_SOCKET` is set or the default socket exists, and otherwise runs the sessions itself (development machines and tests), where nothing outlives the runtime.

## Protocol

A Unix socket that only the `agent` account can open, one JSON object per line. A request has `cmd` and `id`; its response has `id`, `ok` and `result`, or `error` and `kind` (`notFound` or `failed`). Events (`activity`, `session`, `questions`) are pushed to every client. `hello` comes first and compares protocol versions, `cancel` withdraws a request that is still running, and `ask` runs until the question is answered. A client takes up a lost connection while something listens to it, then raises `reconnected` so that pages read again what they missed.

## What goes with a request

The service adds, as notes outside the shown conversation, what the sender said about the computer and what the other sessions at work are doing, since they share it. Attached pictures are given to the agent as pictures; other files are named to it. A `failure` event says why when the user can act on it (`signin`, `limit`, `offline`), sorted from the tool's message, and What was said can be read without the tool calls (`Conversation`), for views that show only that. `Retry` hands the last message to another agent: in the same conversation when it runs on the same provider, else in a new one. Before large work, and before more work of a session that does large work, the system is saved (where it can be), so that the work can be undone.

## Standing requests

`standing.json` holds requests the agent is asked again by itself: at times, at boot, when a service fails, the disk runs low, a drive is plugged in or a file changes. The service looks every few seconds and gives a due one a new session of its own, never a second while the last still works. A run is recorded before it starts, so one that cannot be recorded (a full disk) does not start rather than start again every few seconds. The user, the shell, the command line and the agent (the `standing_requests` tool) all arrange them. None exist by default.

## The agent's browser

The `browser` tool drives a Firefox of the agent's own, run as the applications' user with a profile of its own and visible to the user, over WebDriver BiDi on a local port. It reads a page as text with numbered elements that `click` and `type` name. Each session has a tab of its own, so sessions at work do not take each other's pages. It is signed in to nothing until the user signs in there, and the user's own browser is left alone. Other programs are operated through their accessibility interface with `auto-accessibility`.

Firefox allows one WebDriver session and keeps it when the connection is lost, without a way to take it up again. So a call that is interrupted or takes too long is given up without closing the connection, the service ends the session when it stops, and a browser that still refuses a new session (the service was killed) is closed and started again.

## Restarts

- The sessions at work are recorded in `turns.json`. On start each is told that its turn was cut off and goes on, at most three times in a row, so that a request that itself brings the service down ends.
- Questions of sessions are saved in `questions.json` and never time out. A session with an open question is not resumed; the answer is sent to it as a message that names the question.
- A question asked with `auto-agent ask` belongs to its caller, which asks again when the connection returns.
- The unit kills only the service's own process, so applications the agent opened and long work it started go on.

## The desktop

The service is not started by the compositor, which therefore writes `desktop.env` (the display variables and its control socket) into the shared runtime directory and removes it on quit. The service reads it before it starts an agent, and waits a while for it before resuming work after a boot.

## When nobody is looking

While no user interface is connected, a new question and a finished turn are shown as compositor notifications.

## A build that does not start

`/usr/libexec/auto-system/start-agent` counts starts. A service that has run for a while clears the count and keeps a copy of its program; after three starts without that, the copy is run.

## The agent's extensions

Read for every session from `extensions/` in the data folder: `instructions.md` is added to the instructions, and each `tools/<name>.json` (a description, a command and an input schema) is a tool `custom_<name>` whose program gets the input on standard input and whose output is the result. A file that cannot be read is left out, so a bad one does not stop sessions from starting.

## Command line

`auto-agent` without `serve` is a client. Run by hand (`sudo -u agent`), it and the other programs of this repository use the machine's data folder, `/var/lib/auto-system`, when it exists, unless `AUTOSYS_DATA` names another. It lists, starts, follows, stops and removes sessions, shows and answers questions, arranges standing requests, and `ask` puts a question to the user from any script. `--help` lists the forms.

## Benchmark

`auto-agent bench <tasks.json>` measures how well and how fast an agent does everyday requests, by really doing them: each task prepares the computer, sends the request to a new session, then checks the end state (and the reply) with a shell command and cleans up. A question is answered with "nobody can answer", and a task that asked passes only as `asked`. `--dry-run` uses no agent and finds checks that succeed though nothing was done. The tasks ship in `/usr/share/auto-system/bench/tasks.json`; they change the computer, so run them on a throwaway one (`Scripts/Benchmark.cs` does, in a VM).
