# Usage

## Using the machine

The system starts in the control screen. Tabs along the top, stretched evenly, switch with F1 (Agent), F2 (Terminal) and F3 (Configuration). There is no general settings screen: change things in the terminal or ask the agent (Wi-Fi with `nmcli`, monitors and wallpapers with `auto-monitors` and `auto-wallpaper`, power with `systemctl`). On the Agent tab the sidebar lists conversations that can be created, renamed, deleted and marked complete (the tick); the round tick button at the top switches it between Active Sessions and Complete Sessions. Type what you want done and the agent does it. Click the selected conversation or press Esc to deselect it: what you type next starts a new one, which is also what happens when none exists. Ctrl+Enter marks the selected conversation complete and deselects it; a conversation that becomes complete (also when the agent completes it after a one-off action such as changing the resolution or opening an application) is deselected. Complete conversations can be moved back (or by writing in them) and are deleted two days after they were completed. Messages are full-width bubbles, the agent's replies are shown as Markdown, and every run of tool calls is folded into one thin bar (animated while the agent works) that expands into a short scrolling box. The agent is told not to send status updates, only the result or something extremely important. The sidebars of the Agent and Terminal tabs can be resized by dragging their edge. If the agent needs a decision it asks in a box at the bottom of the screen with the answer field already focused. When there is more than one agent a picker beside the input shows the agent of the conversation (the default agent for a new one): choose another before the first message to start the conversation with it, or while a conversation is selected to use it for the rest of that chat. An agent of the same provider continues the conversation. An agent of another provider cannot, since a conversation lives in its tool: it starts a new conversation with the same name in the place of the old one, and when there is a history the chat first asks you to confirm that the history will be wiped. The Terminal tab is a root terminal; its sidebar lists the terminals to create, select, rename and delete, and they survive a shell restart. The Configuration tab lists the agents of the machine (each a name that maps to a provider, a model and that model's settings). Add, edit and delete them there, and make one the default, which is the agent a new session starts with (the last agent cannot be deleted). Adding an agent shows the same pages as the first run: choose the provider, install it, sign in, then name the agent and choose its model and settings. Editing shows the last page only: the name, the model and the settings can be changed, the provider cannot.

Tap Super and a box opens over whatever is showing: type what you want and press Enter to start a new agent session on the control screen, Shift+Enter to run it in the background, or Escape to cancel. Tap Super again while the box is open (twice in all) to see every open window as a thumbnail on the monitor it is on, with the date and time at the top centre and, on the primary monitor, the Control, Programs, Clipboard and Notifications buttons at the top left (Notifications lists the ones that were missed, newest first, with a Clear button) (Clipboard lists what was copied lately, each with a button that copies it again) (Programs swaps the thumbnails for a searchable list of every installed program to click and start, or Enter to start the first match, with buttons for Documents, Downloads, Pictures, Music, Videos and Desktop and the files that changed in the last week below to click and open), the network, sound and battery state at the top right, and in a sidebar the processor and memory use and the processes that use the most memory. Click a thumbnail to go to that window; the buttons under the processor and memory use change the volume, brightness, night light and do not disturb, switch Wi-Fi, Bluetooth and the microphone, keep the screen awake or turn it off, take a screenshot or start and stop a screen recording, change the power profile, lock, sleep, restart or shut down the computer; Escape goes back to the window you left. Tap Super once more (three times in all), or press the Control button there, to reach the control screen. Windows open maximized and can be unmaximized, moved by their title bar and resized by their edges. Alt+Tab shows a switcher while Alt is held (Super+Tab only for the windows of the monitor you are on), Alt+F4 asks and then kills the window that has focus immediately (it does nothing on the control screen), Super+D minimizes everything so that only the wallpapers are shown (press it again to come back), Super+arrows snap the focused window (left and right halves, up maximizes, down restores) and dragging a window to a screen edge snaps it too. Super+L locks the computer: wallpapers only, and a password if you set one (any key otherwise; set, change or remove it in a card on the Configuration page, typed there so that nobody else sees it). Toasts appear at the top centre when the agent finishes or asks something while you are in another window, and when a program sends a desktop notification (`notify-send "Title" "Text"` works from any terminal as the apps user). Each monitor can have several wallpapers that take turns; ask the agent, or use `auto-wallpaper add <output> <picture>` (JPEG and WebP are converted).

When the control screen first appears after the setup, a few slides explain how to use the system (once). During the first boot the same screen shows the setup wizard instead of the tabs, and Super, Alt+Tab, Alt+F4, Super+D and Super+L do nothing until it is finished; the Terminal button in its header opens a single root terminal at any time. Everything uses dark colors: the title bars, and GTK, libadwaita and Firefox through the environment of programs the shell starts and the files in `/etc/gtk-3.0` and `/etc/gtk-4.0`.

The agent keeps a `context` folder (in the data directory, `/var/lib/auto-system/context`) that describes the computer, its programs, your preferences, your rules (`rules.md`: ask the agent to add, remove or list rules and it edits that file) and quick recipes for common requests. Every agent session is told to read it before large work (the rules and preferences go along with every message), and the agent's global instruction file (`~/.claude/CLAUDE.md` for Claude) carries the same operating rules.

## Pointing, speaking and keeping an eye on it

Hold Super and speak to fill the query box, then correct it and press Enter (the first time downloads the speech model). The buttons of the query box and the chat attach a picture of the window in front, a region you drag, the marked text or a file. While an agent works elsewhere a small box in the corner says what it is doing, with Stop and a reply field.

## Everyday things

Documents, pictures, video, text and archives open in a viewer made for them (PDFs in Evince, pictures in Loupe, video and audio in mpv, text in Mousepad, archives in File Roller; ask the agent for an office suite). USB drives of any common format mount by themselves, network printers appear by themselves and the agent can add others, and programs that Debian lacks come from Flathub. The first run asks once where you are (time zone) and which keyboard you use, and what you mostly use the computer for, and installs the matching software (an office suite, Steam, programming tools, photo and video programs). Your own files are saved every day as well as before the agent starts large work, so ask the agent to bring back a file you deleted or overwrote: it appears next to the current one. Type what you want in the query box (tap Super) in your own words and press Enter: there are no phrases to learn, the agent does it, from small things such as volume, brightness, timers, the radios, screenshots, scanning or a zip of a folder to large jobs. Typing two letters of a program lists it as a button that opens it at once. Super+N shows the notifications you missed.

## Later, undo and phone

Ask for something "every morning" or "when a drive is plugged in" and the agent arranges it; the Configuration page lists and removes these. The system is saved before large work: the Configuration page shows what changed since and goes back, as do `/undo` in Rescue and the undo entry of the boot menu when the computer no longer starts. Your files are never rolled back. Phone access is turned on there too: pair with the shown code at the shown address on the same network.

## Installing and updating

`sudo auto-system-install` lists the disks and `sudo auto-system-install /dev/<disk> --erase` installs the running system, with your files, on one of them. `sudo auto-system-update <package or https address>` readies another version of it, which is installed at the next start. You can ask the agent to do either. The system's packages and new Auto System releases update by themselves in the background; a new release and a new kernel take effect when you next restart, and that one start takes longer while a release installs.

## When something is broken

Press Super+Escape (or Ctrl+Alt+F3 when the screen no longer works) for Auto System Rescue. It says what looks wrong, you pick an agent (Enter for the default) and say what happened. Escape stops the agent while it works. `/network` gets you online, `/undo` goes back to an earlier state of the system, `/reset` restores the shipped shell scripts and leaves your own, `/agents` switches or adds an agent. Signing in to Claude from the text console means copying a long address to another device by hand, so an API key may be easier there. Earlier versions of every shell script are in `/var/lib/auto-system/script-history`.

Your agents do not run in the shell: they keep working while it restarts or when it is broken, and go on after the computer restarts. Their questions wait until you answer, on the control screen, in Rescue (`/questions`, and `/chats` for the conversations) or in a terminal with `sudo -u agent auto-agent questions` (`--help` lists the rest).

## Choosing the agent

The first run asks which provider runs your first agent: Claude, Codex or a local model. The provider is installed, and you sign in (in a small browser window that closes by itself, or by pasting an API key; a local model needs no account). Then you name the agent and choose its model: the models are the ones the provider offers once it is installed, one is already selected (Gemma 4 in the largest size that suits the computer's memory for the local provider: 12B from 16 GB, 26B from 32 GB, 31B from 40 GB, which leaves room for other programs), and so are the default values of that model's settings, so nothing has to be changed. Pick another model to change it and its settings, which start at their defaults again. A local model is downloaded after you choose it (between 2.5 and 21 GB; it runs on the computer with no account and nothing leaves it, but it is slower and less capable than the cloud providers, especially without a strong graphics card). A failed install can be retried or another provider chosen, and the sign-in page has a button for choosing another provider too. The first agent is the default one. More agents, for instance the same provider with another model, are added in the Configuration tab. How hard the model thinks is not a setting: quick requests are answered at low effort, and for large or complex work (changing scripts, installing software, finding a fault) the agent switches to high effort, says what it is going to do, shows a "Working on it" notification and carries on by itself.

## The boot and its log

The machine starts with a splash (the logo) instead of text. If the display cannot start, the log appears by itself on a text console. To look at it on purpose, press F4 on the control screen for the Boot log (warnings and errors, with switches for everything and for the previous boot), press Ctrl+Alt+F2 for the log console (Ctrl+Alt+F1 returns), or ask the agent. To see the full boot text once, press Esc while the machine starts and choose "Auto System (show the boot log)", or put an empty file named `auto-system-verbose` in the top folder of the boot partition. `sudo /usr/libexec/auto-system/boot-verbose on` shows it at every start and `off` goes back to the quiet boot. When the display had to fall back to software drawing, or restarted unexpectedly, the control screen says so with a Show log button.

## Commands

The `auto-*` commands control the desktop from a terminal, and are how the agent inspects and drives windows. Each is a script in `System/Commands/` run by `ctrl`, and lists its forms with `--help`.

```sh
auto-windows                              # id, role, monitor, geometry, application, title, flags
auto-windows focus 3
auto-windows maximize 3 off
auto-windows move 3 100 100
auto-windows resize 3 800 600
auto-monitors
auto-monitors modes HDMI-1                # resolutions and refresh rates, * marks the current one
auto-monitors resolution HDMI-1 1920x1080@60  # applied at once and kept after a restart
auto-monitors scale HDMI-1 1.5
auto-monitors rotate HDMI-1 90             # the picture turned counter-clockwise: 0, 90, 180 or 270
auto-monitors arrange HDMI-2 right-of HDMI-1
auto-wallpaper add HDMI-1 ~/photo.jpg
auto-screenshot /tmp/look.png HDMI-1
auto-capture screenshot 5                 # into Pictures after five seconds; also area, window <id>, record, photo (camera), audio (microphone), stop
auto-media next                           # play-pause, play, pause, next, previous, stop, now
auto-info battery                         # memory, cpu, slow, temperature, storage, weather [place], time [place] ...
auto-files find tax 2025                 # by name; contains <text>, recent [days]; newest first
auto-files usage                          # what takes the room in a folder, biggest first; trash <path...> is a delete that can be undone
auto-default pdf okular                   # which program opens a kind of file; browser for the web
auto-files zip documents                  # into Downloads; unpack <archive>, newest downloads, cleanup, note <text>
auto-windows switch firefox               # find, quit, kill, snap <id> left, monitor <id> next ...
auto-power suspend in 30                  # or at 23:00; cancel; profile power-saver; idle-suspend 15 [always]
auto-quiet 3600                           # do not disturb for an hour; presentation on
auto-radio bluetooth off
auto-processes memory                     # top by cpu or memory; end <name or number>, kill <name or number>
auto-apps search vlc                      # install <name>, remove <name>, list; Debian first, then Flathub
auto-vpn on work                          # off, import <file.conf|file.ovpn>, list
auto-bluetooth scan                       # then pair <address>, connect, disconnect, remove
auto-audio output hdmi                    # which sound output plays; auto-audio lists them, next goes to the next one
auto-network check                        # reconnect, password, hotspot [on|off]
auto-scan text                            # document, screen-text, screen-qr
auto-clipboard history
auto-notifications                        # what the user missed; clear forgets it
auto-lookup currency 100 USD EUR          # or define <word>
auto-speak "Dinner is ready"              # reads aloud; stop ends it
auto-mic toggle                           # mute, unmute
auto-qr --wifi                           # or a QR code of any text
auto-timezone tokyo                       # without a place it shows the zone
auto-updates                              # check, or install in the background
auto-backup last                          # run, snapshot
auto-mode overview
auto-lock
auto-notify "Done" "The build finished"   # --urgent; --group copy replaces the earlier toast of that group (progress)
auto-volume up | auto-volume 40 | auto-volume mute
auto-brightness up | auto-brightness 60   # a laptop screen
auto-keyboard de nodeadkeys              # the layout, at once and kept
auto-hostname living-room-pc              # (also a card on the Configuration page) the name of the computer on the network; without a name it shows the current one
auto-language fr                         # the language of the system and of programs started from now on; generates it when missing; list shows the generated ones
auto-night 2800                          # a warmer screen colour (6500 is normal)
auto-awake on 30                         # keep the screen on for 30 minutes (off, blank)
auto-pointer natural_scroll true         # touchpad and mouse: tap_to_click, natural_scroll, left_handed, pointer_speed (-1 to 1)
auto-open ~/Documents/report.pdf          # a file, folder or web address in the program for it
auto-wifi | auto-wifi connect <ssid> [password]
auto-print | auto-print file <path> [printer] | auto-print default <printer> | auto-print add <name> <address> | auto-print cancel
auto-power suspend                        # or poweroff, reboot
auto-status                               # network, volume and battery
auto-accessibility list                   # programs; tree, click and type operate their controls
auto-input key Return | auto-input type "hello" | auto-input scroll 0 -3
```

The first call starts a `ctrl` runtime named `auto-tools` that stays running and takes the later ones; after replacing `/usr/bin/ctrl`, end it with `ctrl --runtime auto-tools shutdown`.

## Configuration

`/etc/auto-system/compositor.conf` (`key = value`) sets the idle timeout (`idle_timeout`, seconds, 900 by default: the monitors turn off and the screen locks when a password is set), when it then suspends (`suspend_timeout` seconds after that, `suspend_always`, `auto-power idle-suspend` sets both), the shell and rescue commands, the primary output, per-output mode, position and scale, the keyboard layout, the background colour, the title bar height whether new windows open maximized and which other user (`x11_allow_user`) may use XWayland. `/etc/auto-system/compositor.env` can set wlroots variables such as `WLR_DRM_DEVICES` for a machine with two GPUs. Both are written by the agent during setup and editable by hand.
