#!/bin/bash
# USB drives and memory cards of every format, printers, and network names that end in .local
# Estimate: 90
set -euo pipefail
export DEBIAN_FRONTEND=noninteractive
echo "@progress 5 Installing support for drives and file systems"
apt-get -o DPkg::Lock::Timeout=600 install -y --no-install-recommends udisks2 ntfs-3g exfatprogs
echo "@progress 30 Installing printing"
apt-get -o DPkg::Lock::Timeout=600 install -y --no-install-recommends cups cups-client cups-filters cups-browsed printer-driver-all
echo "@progress 80 Installing network discovery"
apt-get -o DPkg::Lock::Timeout=600 install -y --no-install-recommends avahi-daemon libnss-mdns
for user in agent apps; do
  id "$user" >/dev/null 2>&1 && usermod -aG lpadmin "$user"
done
systemctl enable --now cups avahi-daemon || true
echo "Drives mount from the file manager, printers on the network appear by themselves; lpadmin -p adds others."
