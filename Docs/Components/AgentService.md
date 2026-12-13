# Agent service

`auto-agent` (`Service/`) is a systemd service that owns the agent sessions and the questions their agents ask. The shell, the rescue app and the command line are user interfaces of it, so a broken or restarting shell neither stops the agent nor loses what it asked.

## Protected means protected from breakage

The service is C# built into the image and depends only on `Core`, so no edit of a script or a settings file can stop it. It restricts nothing: the agent runs with the same rights as everywhere else, may stop or replace the service, and extends it through files of its own.

## One interface, two implementations

`IAgentService` in `Core` is implemented by `AgentService`, which runs the sessions in the calling process, and by `RemoteAgentService`, which reaches the one in `auto-agent`. `ctrl` takes the remote one when `AUTOSYS_AGENT_SOCKET` is set or the default socket exists, and otherwise runs the sessions itself (development machines and tests), where nothing outlives the runtime.

## Protocol

A Unix socket that only the `agent` account can open, one JSON object per line. A request has `cmd` and `id`; its response has `id`, `ok` and `result`, or `error` and `kind` (`notFound` or `failed`). Events (`activity`, `session`, `questions`) are pushed to every client. `hello` comes first and compares protocol versions, `cancel` withdraws a request that is still running, and `ask` runs until the question is answered. A client takes up a lost connection while something listens to it, then raises `reconnected` so that pages read again what they missed.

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

`auto-agent` without `serve` is a client: it lists, starts, follows, stops and removes sessions, shows and answers questions, and `ask` puts a question to the user from any script. `--help` lists the forms.
