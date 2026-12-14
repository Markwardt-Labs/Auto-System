# Rescue

`Rescue/` is `auto-rescue`, a text program for asking an agent to repair the computer. The shell and the `auto-*` commands are scripts that the user and the agent change freely, so what repairs them must not be made of them: it is C# in the image, depends only on `Core`, and needs neither `ctrl` nor the shell. It looks and works the same whichever agent is behind it, so it never hands over to a provider's own command line.

## Opening it

- Super+Escape opens it in a `foot` window (or brings that window back). The compositor does this itself, also while the window shortcuts are locked, never while the screen is locked.
- The compositor also opens it, once, when the shell has stopped three times in a row without staying up for ten seconds.
- Ctrl+Alt+F3 shows it on tty3, run by `auto-system-rescue.service`, which needs no working graphics. It waits for Enter and, when a lock password is set, asks for it, again after the terminal was left.

The terminal reads no configuration file (`--config=/dev/null`), and every program the app runs gets an input of its own so that nothing takes keys away from it. Run as root, it starts itself again as `agent`, which owns the agents, their sign-ins and the history.

## A session

The app shows what looks wrong, then the agents with the default marked; Enter starts a conversation with it. With no agent it offers to set one up, going to the network menu first when offline. `/agents`, `/network`, `/reset` and `/undo` work at any time, including when no agent can run. Agents and sign-ins are the shell's own (`agents.json`, `agent.json`), set up through the same providers. Sign-in uses the flow that needs no local browser callback (Codex's device code; Claude's pasted code); in the desktop window the page is opened in the browser.

Besides its own, the app can go on with the shell's conversations (`/chats`) and answer the agents' questions (`/questions`) through the agent service, without the shell; `/new` goes back to repairing. Repairing never needs that service: a conversation of the app's own runs in the app.

Every opening is a new conversation, which is deleted when it ends (leftovers of a killed app are deleted at the next start). Its session files are kept apart from the shell's. Claude Code is run through `/usr/libexec/auto-system/rescue-claude`, which ignores settings, hooks and instruction files, so a bad one cannot break the repair as well; Codex and local models have no such switch. The effort is `high`.

The first message carries a briefing: findings (display restarted or in software, failed services, shell exits, edited shipped scripts, disk, network), where the scripts and their history are, saved versions, recent package changes, the shell's log (marked as untrusted text), the user's rules and the repair notes. Each part is read on its own with a time limit and left out or reported when it fails.

Repair notes (`rescue/notes.md` in the data folder) are written by the agent, and by `/reset`, so a later conversation knows what an earlier one found.

## Scripts, history and reset

The live scripts in `/usr/share/auto-system/System` belong to `agent`, who edits them without sudo. `/usr/share/auto-system/factory` is a root-owned copy of them as shipped.

`auto-system-script-history.service` (`auto-rescue watch`) saves a script when it changes, after a quiet moment, into `script-history/<script>/<UTC time>.ctrl` in the data folder. Only the changed file is copied, so the space grows with editing and not with the number of scripts. Kept per script: the newest 20 versions and the last of each day for 30 days; a deleted script's history for 90 days; 500 MB in total, dropping the oldest but never a script's newest content. Git is not used: it would keep everything forever and add a dependency to the repair path. There is no command that undoes a script edit, since "the last change" has no clear boundary; the agent compares versions and takes back what is broken.

`/reset` is for emergencies: after asking, it saves the present versions, restores every shipped script that was edited or removed, repairs the folder's ownership and modes, and notes what it did. Scripts of the user's own are left alone, also when one of them is what is broken.

`/undo` goes further: it lists the system states saved before large work and updates, shows what changed since the chosen one and, after asking, makes the next start use it. The user's files stay.

## Not covered

Rolling back an agent tool update that breaks it on its own, without taking the rest of the system back with it.
