#!/bin/bash
# Sound and the keys that control a player
# Estimate: 45
set -euo pipefail
export DEBIAN_FRONTEND=noninteractive
echo "@progress 5 Installing PipeWire"
apt-get -o DPkg::Lock::Timeout=600 install -y --no-install-recommends pipewire pipewire-pulse pipewire-alsa wireplumber libspa-0.2-bluetooth playerctl
echo "@progress 65 Starting sound for the apps user"
systemctl --global enable pipewire.socket pipewire-pulse.socket wireplumber.service
loginctl enable-linger apps
systemctl start "user@$(id -u apps).service" || true
echo "Sound is set up."
