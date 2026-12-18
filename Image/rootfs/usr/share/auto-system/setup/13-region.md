# Region

Estimate: 45

Goal: the clock, the keyboard and the language fit where the user is. The clock is already right (it syncs over the network) but it shows UTC until you set the time zone.

Ask once with ask_user, in one question: which city or region they are in and which keyboard they use (for example "Chicago, US keyboard"). Do not look up their location on the network. If you cannot tell what a short answer means, pick the closest time zone from `timedatectl list-timezones`.

- Time zone: `sudo timedatectl set-timezone <Area/City>`.
- Keyboard: put the matching `xkb_layout` (and `xkb_variant` if needed) in /etc/auto-system/compositor.conf; the compositor reads it at its next start, and `auto-windows` still works after you restart the shell.
- Language: the system speaks English (`LANG=C.UTF-8`). Only when the user wants another language, install its `locales` entry, hunspell dictionary and LibreOffice language pack when LibreOffice is there, and set LANG in /etc/default/locale and /etc/auto-system/compositor.env.

Report in one sentence what you set. Set rebootRequired to false.
