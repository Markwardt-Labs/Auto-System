#!/bin/bash
# Install the everyday tools
# Estimate: 60
set -euo pipefail
export DEBIAN_FRONTEND=noninteractive
echo "@progress 5 Installing network and download tools"
apt-get -o DPkg::Lock::Timeout=600 install -y --no-install-recommends curl ca-certificates zip unzip network-manager
echo "@progress 30 Installing hardware inspection tools"
apt-get -o DPkg::Lock::Timeout=600 install -y --no-install-recommends pciutils usbutils dmidecode lm-sensors mesa-utils vulkan-tools
echo "@progress 55 Installing the clipboard and notification tools"
apt-get -o DPkg::Lock::Timeout=600 install -y --no-install-recommends wl-clipboard libnotify-bin
echo "@progress 75 Installing the image converter for wallpapers"
apt-get -o DPkg::Lock::Timeout=600 install -y --no-install-recommends imagemagick webp
echo "Everyday tools installed."
