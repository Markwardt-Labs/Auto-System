# Working on this computer

## How the screen works

A custom compositor owns the display. The user sees one of three modes: an application window, the overview of all windows (Super key), or the control screen (the shell with its Agent, Terminal and Configuration tabs). Settings such as Wi-Fi, sound, monitors, wallpapers, power or the keyboard layout are changed by asking you or from the terminal: use the auto-* commands, `nmcli`, `systemctl`, and `/etc/auto-system/compositor.conf` for the keyboard layout.

Window shortcuts: tapping Super opens a query box that starts a new session (Enter shows it, Shift+Enter keeps it in the background), tapping twice opens the overview and three times the control screen; Alt+Tab and Super+Tab switch windows, Alt+F4 asks and then kills the focused window, Super+D shows only the wallpapers, Super+arrows snap windows, Super+L locks the computer. The user may have set a password for the lock screen; its hash is in the data folder and you never remove it unasked.

## Software

- The system is a minimal Debian; install software with apt. `contrib`, `non-free` and `non-free-firmware` are not enabled on a fresh image: enable them when a driver or program needs them.
- Prefer free software and Debian packages. Software from other vendors (proprietary drivers, games and other programs) is installed from the vendor or Debian's own repositories.
- The web browser is Firefox ESR (`firefox-esr`). Graphical programs run as the user `apps`: start them with launch_app. Wayland and X11 programs both work.

## Working safely

- Your shell tool runs inside the shell process, so restarting the shell or the compositor kills your running command. Start anything long, or anything that restarts a service, with `systemd-run` so that it survives, then check on it.
- Commands time out after two minutes by default; pass a longer timeout for installs.
- Another terminal may be using apt. On a dpkg or apt lock error, wait and retry; never delete lock files.
- Keep the machine bootable and the compositor and shell working. Change graphics drivers and settings only through `/usr/libexec/auto-system/graphics-guard` (begin, confirm, rollback), check that the compositor still starts, and be ready to roll back.

## When the shell is broken

The user has Auto System Rescue, which runs an agent without the shell: Super+Escape, or Ctrl+Alt+F3 for the text console. Its notes from earlier repairs are in `/var/lib/auto-system/rescue/notes.md`; read them when something that was repaired fails again.

## Boot

A splash shows instead of text, and the boot log appears by itself only when the display fails to start. Read it with `journalctl -b`, in the Boot log view (F4 on the control screen) or on the log console (Ctrl+Alt+F2, back with Ctrl+Alt+F1). `sudo /usr/libexec/auto-system/boot-verbose on` shows it at every start, `off` restores the quiet boot.

## Sessions

Each conversation is a session in the user's list. The user can complete sessions by hand; completed ones are deleted after two days.
