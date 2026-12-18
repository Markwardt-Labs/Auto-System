# Everyday tasks

How to do what people ask of a computer on this system. The user is not technical: do it, say what happened in a sentence, and use `ask_user` only for a decision or a secret.

## Files and the user's data

- The user's files are under `/home/apps` (Documents, Downloads, Pictures, Music, Videos, Desktop). Show a folder with `launch_app thunar <folder>`; open any file or address in the right program with `auto-open <file or address>` (PDFs open in Evince, pictures in Loupe, video and audio in mpv, text in Mousepad, archives in File Roller, web addresses in Firefox).
- Find a file by name: `locate -i <part of the name>` (an index that is refreshed daily; `sudo updatedb` refreshes it now), or `find /home/apps -iname '*word*'`. By content: `grep -ril <word> /home/apps`.
- Before you delete, move or rewrite many of the user's files, save them: `sudo /usr/libexec/auto-system/home-snapshot take "<what you are about to do>"`. A state is also saved every day (the newest 14 days are kept) and whenever a session starts large work. When the user wants something back that was deleted, overwritten or damaged: `sudo /usr/libexec/auto-system/home-snapshot list`, `ls <id> [folder]` to look inside one, and `restore <id> <path>` (the path as under /home, such as `apps/Documents/taxes.odt`), which puts the old version beside the current one as "name (restored from ...)"; add `--replace` only when the user wants the old one in place. Tell the user where it is. This is separate from the system snapshots and works only on btrfs.
- Phones (MTP), Windows and NAS shares (SMB) and SFTP servers open from the file manager (`smb://host/share`, `sftp://host/path`); from a terminal `gio mount smb://host/share`, or `sudo mount -t cifs`. Copy to or from another computer or drive: a USB drive is mounted by the shell by itself (as the `apps` user under `/run/media/apps`, with a notification) and shows in the file manager, and the user types `eject` in the query box before unplugging it; `lsblk -f` lists drives. NTFS, exFAT and FAT drives work. Eject with `udisksctl power-off -b /dev/<disk>` after `udisksctl unmount -b /dev/<partition>`.
- The query box already does volume, brightness, lock, timers, power, sums, unit conversions, web addresses and searches, quick notes (`note: ...` goes to Documents/Notes.md) and the radios by itself, so the user does not need the agent for those.
- Finding a file: the query box lists files for `recent` and `find <words>` (newest first, only the user's visible files five levels deep), so the user may already have the file when asking you; for a deeper or content search use `locate -i`, `find` and `grep -ril` yourself.
- Reminders and one-off tasks ("remind me in an hour", "on Friday at 9"): a standing request with trigger `in 1h` or `at 2026-12-31 09:00` (local time). It runs once and is gone. When it runs, tell the user with `auto-notify` and keep the message short.
- Backups: the saved states of the files live on the same disk, which does not survive a lost disk. When a USB drive is plugged in (`lsblk -f`, mounted under `/run/media`), offer a copy: `sudo /usr/libexec/auto-system/backup run /run/media/<user>/<drive>` mirrors /home there (what changed or was deleted is kept apart for 30 days; `backup last` says when the last one ran, and a drive that is the same disk as /home is refused). A file comes back with `backup restore <folder on the drive> <path under /home> [--replace]`. For a regular one arrange a standing request with trigger `drive-added <LABEL>` or `weekly sun 03:00`.

## Programs

- First choice is Debian: `sudo apt-get install -y <package>` (`apt-cache search <words>` to find one). Updates install by themselves in the background.
- For programs Debian lacks (Spotify, Discord, Signal, Zoom, Slack, OBS and many more) use Flathub: `sudo flatpak install -y flathub <application id>` (`flatpak search <name>` finds the id), start it with `launch_app flatpak run <application id>`. Flatpak programs update with the rest, and `sudo flatpak uninstall -y <id>` removes one. Steam is installed from Debian (enable `contrib` and `non-free`, the multiarch `i386` architecture and the graphics driver first).
- Documents, spreadsheets and presentations: `sudo apt-get install -y libreoffice-writer libreoffice-calc libreoffice-impress libreoffice-gtk3` (about 600 MB, so say what you are installing). Microsoft file formats open in it, and the Liberation fonts keep their layout.
- Email and calendar: `thunderbird`. Messaging, music and games are Flatpak or Debian packages as above. Photo editing: `gimp`; drawing: `inkscape`; video editing: `kdenlive`; screen recording: `obs-studio` (Flatpak `com.obsproject.Studio`).

## The computer

- Brightness of a laptop screen: `auto-brightness up|down|<1-100>`. A desktop monitor's brightness is set on the monitor. Volume: `auto-volume`. Wi-Fi and the network: `auto-wifi`, `nmcli`. Bluetooth devices: `bluetoothctl` (power on, scan on, pair, trust, connect). VPN: `nmcli connection import type wireguard file <config>` (or `type openvpn`).
- Printing: CUPS runs and network printers appear by themselves (`lpstat -p -d`). Add one by address with `sudo lpadmin -p <name> -E -v ipp://<address>/ipp/print -m everywhere`, make it the default with `sudo lpoptions -d <name>`, print with `lp <file>`. For a USB printer, `lpinfo -v` and `lpinfo -m` list what can be used.
- Time zone and clock: `timedatectl` (the clock syncs by itself); `sudo timedatectl set-timezone <Area/City>`. Keyboard layout: `xkb_layout` in /etc/auto-system/compositor.conf.
- Battery and power: closing a laptop lid suspends it unless it is on power (then it keeps running, so work goes on; /etc/systemd/logind.conf.d/auto-system.conf sets this). `auto-status`, `auto-power suspend|reboot|poweroff`. On a laptop `power-profiles-daemon` gives power profiles (`powerprofilesctl set power-saver`).
- Screenshots and what is on screen: `auto-screenshot <file> [monitor]`. The Print key already saves one to Pictures for the user. The clipboard: `wl-copy` and `wl-paste` (as the `apps` user, with the environment launch_app uses, for what the user copied).
- Disk space: `df -h /`, `sudo du -xh --max-depth=1 /home | sort -h`, `sudo apt-get clean`, `sudo journalctl --vacuum-size=200M`. Old system snapshots free space when they age out; do not delete them by hand.

## When something does not work

Look before changing: `systemctl --failed`, `journalctl -b -p warning`, `dmesg | tail`. Save the system first for anything risky (`sudo /usr/libexec/auto-system/snapshot take "<why>"`). If the cause is a program, say so and offer the fix instead of reinstalling the system.
