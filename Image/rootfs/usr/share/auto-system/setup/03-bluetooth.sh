#!/bin/bash
# Bluetooth support
# Estimate: 25
set -euo pipefail
export DEBIAN_FRONTEND=noninteractive
echo "@progress 10 Installing the Bluetooth stack"
apt-get install -y --no-install-recommends bluez
echo "@progress 80 Enabling the services"
systemctl enable NetworkManager bluetooth
echo "Bluetooth and the network manager are enabled."
