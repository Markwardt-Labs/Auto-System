# Agents

The agent machinery of `Core` (sessions, providers, credentials, models, the agent store, questions, the agent creation flow, the first run, sign-in, the tour and the boot log) is exposed to Control Script so that the shell's agent pages are `.ctrl` scripts that an agent can change on the fly. C# stays at the machine edge; everything the pages decide is script.

## Library layer

`AgentsLibrary` registers the namespaces behind the `Agents` permission. It mirrors `Compositor`: equivalent to `Shell` (a session's agent runs commands as the user), denied to headless runtimes and to tests, and subject to trust and the ceiling. Every function checks it before touching `Core`.

The Core graph is reached through a `Lazy<IAutoSystemServices>`, so a script that never touches an agent does not construct providers or stores. The tour and boot services are not in that graph and are built on first use from its paths and process runner.

Functions are thin and return plain `Map`s with camelCase keys. Typed records, the transcript logic and every decision live in `System/Lib/Agents.ctrl`, which keeps the C# free of presentation.

## Sessions

A session hub keeps opened sessions alive in the runtime, independent of any script, which is what lets the user look at one conversation while another agent keeps working. Each session's output is observed once and fanned out to every `Sessions.Events` stream, with the LiveAi event types mapped to a small set of kinds. Sending to a session that was completed reopens it. A message can carry a note the agent is told but the transcript never shows. When a turn ends after the agent asked for more thinking (`large_task`), the hub keeps the session working, emits `escalated` and sends the continuation itself, which the history hides too. Once a script has called `Sessions.Prepare`, the hub prepares another spare session after every turn. Failures of a session or its tool become `ProcessError`, unknown identifiers `NotFoundError`, so scripts handle them with `try`.

## Change streams

Core reports changes as events with no payload. An event feed turns one into a `Stream`: events go into a channel, optionally coalesced so a burst reads as one change, and the stream ends and detaches its handler when the instance stops. State streams (`Setup.Events`, `FirstRun.Events`, `Questions.Changes`) deliver the current state first, so a page needs one loop instead of a read and a subscription.

## Creation flows

Core's agent creation flow is a state machine reused by the first run and by the configuration page. Scripts address a flow by a string identifier: `Setup.Create` makes one, and `FirstRun.AgentFlow()` names the one inside the first run, so the same `AgentSetupPage` component drives both. Closing a flow resets it, which stops installs and sign-ins it started.

## Markdown

`Markdown.Parse` is pure C#, a CommonMark subset sized for agent replies (headings, emphasis, code, links, lists, quotes, tables, rules). It does no I/O and has no permission, so any script can use it. `System/Lib/MarkdownView.ctrl` renders the blocks as widgets; plain paragraphs are one text, and a paragraph with styling is a wrapping row of words.

## Pages

`System/Pages/` holds `AgentChatPage`, `ConfigurationPage`, `FirstRunPage` and `QuestionsPage`, and `System/Lib/` the shared pieces (`Kit`, `Theme`, `MarkdownView`, `Agents`, `AgentSetup`). Pages are components with parameters rather than windows, so the shell script decides where they are shown. Colours come from the Avalonia shell's theme. The first run's network step is a slot the caller fills, because that namespace is outside this layer.
