# Region

Estimate: 45

Goal: the clock, the keyboard and the language fit where the user is. The clock is already right (it syncs over the network) but it shows UTC until you set the time zone.

Ask once with ask_user, in one question: which city or region they are in and which keyboard they use (for example "Chicago, US keyboard"). Do not look up their location on the network. If you cannot tell what a short answer means, pick the closest time zone from `timedatectl list-timezones`.

- Time zone: `sudo timedatectl set-timezone <Area/City>`.
- Keyboard: `auto-keyboard <layout> [variant]` (for instance `auto-keyboard de nodeadkeys`, or `auto-keyboard us,de "" grp:alt_shift_toggle` for two layouts switched with Alt+Shift) changes the layout at once and keeps it for the next start; `auto-keyboard` alone shows it.
- Language: the system speaks English (`LANG=C.UTF-8`). Only when the user wants another language, run `auto-language <language>` (it generates the locale and sets LANG for the system and the programs), and install its hunspell dictionary and LibreOffice language pack when LibreOffice is there.

Report in one sentence what you set. Set rebootRequired to false.
