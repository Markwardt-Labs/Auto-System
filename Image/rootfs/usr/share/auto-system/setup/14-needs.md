# What the computer is for

Estimate: 120

Goal: the programs the user will actually use are there on the first day, without installing a pile of things they will never open.

Ask once with ask_user, in one question in plain words, what they mostly want to use the computer for, listing these and saying they can pick several or none: writing and office documents, games, programming, photos, drawing and video, music, or just the web and everyday things. Take "just the web" or no answer as nothing more to install.

Install only what they picked, from Debian first (`sudo apt-get install -y --no-install-recommends ...`), calling report_progress after each group:
- Office documents: `libreoffice-writer libreoffice-calc libreoffice-impress libreoffice-gtk3 hunspell-en-us` (about 600 MB: say so in the report).
- Games: enable the 32-bit architecture (`sudo dpkg --add-architecture i386` and `sudo apt-get update`), then `steam-installer` (accept its license question with debconf selections instead of waiting for input), `gamemode` and `mesa-vulkan-drivers:i386` when the graphics are Mesa; Steam itself is proprietary and comes from Debian's non-free section, which is enabled.
- Programming: `git build-essential python3-venv python3-pip curl jq`; for an editor, Flatpak `com.vscodium.codium` (`flatpak install -y flathub ...`) unless they named another.
- Photos, drawing and video: `gimp inkscape kdenlive audacity` (only the ones that fit what they said).
- Music: `rhythmbox` for a library, or note that mpv plays any file (`auto-open <file>`).

Record in the context folder's `applications.md` what you installed and how to start each (launch_app with the command; Flatpak programs with `flatpak run <id>`), and in `preferences.md` what the user said they use the computer for, so that later sessions know them.

Report in one or two sentences what you installed and tell the user they can ask for anything else at any time. Set rebootRequired to false.
