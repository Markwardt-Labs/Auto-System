#!/bin/bash
# Flatpak with Flathub, for the programs that Debian does not carry
# Estimate: 60
set -euo pipefail
export DEBIAN_FRONTEND=noninteractive
echo "@progress 5 Installing Flatpak"
apt-get -o DPkg::Lock::Timeout=600 install -y --no-install-recommends flatpak xdg-desktop-portal-gtk
echo "@progress 60 Adding Flathub"
flatpak remote-add --system --if-not-exists flathub https://dl.flathub.org/repo/flathub.flatpakrepo
echo "Flathub is added: flatpak install -y flathub <application id>, then launch_app flatpak run <application id>."
