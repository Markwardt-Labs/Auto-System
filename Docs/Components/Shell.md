# Shell

The shell is `System/Shell.ctrl`, one Control Script application run by the `ctrl` runtime as the compositor's shell command (`ctrl /usr/share/auto-system/System/Shell.ctrl`, restarted by the compositor when it exits). It has a window per purpose, all without decorations because the compositor sizes and places them: the control window (title `auto-system.control`), and per output one overview window (`auto-system.overview.<output>`) and one query window (`auto-system.query.<output>`). The compositor recognises them by title and by the owning user.

The scripts of `System/` and the libraries below are the only code of the shell, so an agent changes the interface by editing them (they belong to `agent`) and the runtime reloads them in place.

Layout of `System/`. `Shell.ctrl` owns the state and the windows. `Pages/` has one component per screen (`Overview`, `AgentChat`, `Configuration`, `FirstRun`, `Network`, `Questions`, `Tour`). `Lib/` has the typed wrappers over the `Compositor` namespace (`Auto`), the machine helpers (`Machine`: volume, Wi-Fi, power and status through `wpctl`, `nmcli` and `systemctl`, and running programs as the `apps` user), what the agent is told about the computer (`Computer`), `Wallpapers`, the theme and shared widgets (`Theme`, `Kit`), `MarkdownView`, `TerminalView` and `Tmux`. `Commands/` has one script per command line tool over the same wrappers (`Windows`, `Monitors`, `Wallpaper`, `Mode`, `Lock`, `Notify`, `Screenshot`, `Input`, `Volume`, `Wifi`, `Power`, `Status`, `Accessibility`); `Lib/Command` is what they share.

Commands. The image links `Commands/Volume.ctrl` as `/usr/bin/auto-volume`, and likewise for the others. Each starts with the same `#!` line, which runs it in one background `ctrl` runtime named `auto-tools`, so only the first call pays for starting a runtime.

Connection. The shell reads `Compositor.Events()` in a restarting service: any event reloads the windows, monitors and mode, a mode change to the overview also refreshes thumbnails. Overview and query windows are opened and closed as monitors come and go. The shell may start before the compositor socket exists, because the link retries until it does.

Overview. Each overview shows the windows whose output is its monitor as tiles with their thumbnails (`Compositor.Thumbnail` returns a PNG made from the compositor's thumbnail file), refreshed every two seconds while the overview is the mode. Clicking a tile focuses the window. Only the primary monitor shows the Control button, the network, sound and battery line, and the process sidebar sampled from `System.Processes()`.

Control screen. A tab view with the Agent, Terminal and Configuration pages (F1, F2, F3); Escape returns to the application. The pages that create or edit an agent are one component, `AgentSetupPage`, used by the first run and by the Configuration page. The Terminal tab attaches a `TerminalView` to a root tmux session (the first one that exists, else a new one) so the terminal survives a restart of the shell. Questions from the agent come through `Questions` and the page `Questions.ctrl` shows the oldest one under the tabs.

First run. Until `FirstRun.State()` reports `Done` the control window shows the wizard instead of the tabs: network (`Network.ctrl` lists Wi-Fi networks and connects), an optional password, the agent's own setup flow and the agent's setup of the computer. While it shows, the shell has the compositor lock the window shortcuts (`lock_shortcuts`).

Agent tab. Each session keeps its own transcript built from the events of the agent (deltas become one line replaced by the final message, neighbouring tool calls fold into one item that lists the commands and results when opened, replies are rendered as Markdown). The query box starts a session from the text and shows the control screen, or with Shift+Enter keeps the user where they are. Every message goes with a note about the computer as it is now (`Lib/Computer`), the page asks for a spare session when it loads, and a notification says when a request turned out to be large.

Pointing. The query box and the chat can take attachments (`Lib/Attach`): a picture of the window that was in front or of a dragged region, the marked text, or a file, which is copied where the agent can read it if it cannot. The note of the message names them. Holding Super writes what is said into the query box (`Lib/Speech`).

Activity. While an agent works and the control screen is not showing, a small window (`Pages/Activity`) says which session does what, with Stop, a reply field and Hide.

Upkeep. The Configuration page lists the standing requests (add, turn off, remove), the saved states of the system (see what changed, go back) and phone access (`Pages/Upkeep`). A failed answer says why and offers to try again or with another agent.

Boot notice and introduction. `Boot.Notice()` gives the text of a notice bar shown above the tabs after an unusual start, dismissed for good with Dismiss. `Tour.Seen()` decides whether the five slides of `Tour.ctrl` show the first time the control screen is usable after the setup; Enter or Right goes on, Left goes back, Escape closes.
