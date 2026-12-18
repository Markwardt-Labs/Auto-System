#!/bin/bash
# Fonts for every language, emoji and the Microsoft look-alikes that documents use
# Estimate: 60
set -euo pipefail
export DEBIAN_FRONTEND=noninteractive
echo "@progress 5 Installing fonts for the world's languages"
apt-get -o DPkg::Lock::Timeout=600 install -y --no-install-recommends fonts-noto-core fonts-noto-cjk fonts-noto-color-emoji
echo "@progress 80 Installing fonts that match Arial, Times New Roman and Courier New"
apt-get -o DPkg::Lock::Timeout=600 install -y --no-install-recommends fonts-liberation2
fc-cache -f
echo "Fonts installed."
