#!/bin/bash
# The file manager
# Estimate: 35
set -euo pipefail
export DEBIAN_FRONTEND=noninteractive
echo "@progress 5 Installing the file manager"
apt-get -o DPkg::Lock::Timeout=600 install -y --no-install-recommends thunar gvfs
echo "@progress 75 Making it the program that opens folders"
mkdir -p /etc/xdg
if [ ! -f /etc/xdg/mimeapps.list ]; then
  printf '[Default Applications]\ninode/directory=thunar.desktop\n' > /etc/xdg/mimeapps.list
elif ! grep -q '^inode/directory=' /etc/xdg/mimeapps.list; then
  sed -i '0,/^\[Default Applications\]/s//[Default Applications]\ninode\/directory=thunar.desktop/' /etc/xdg/mimeapps.list
fi
thunar --version
echo "The file manager is Thunar: open a folder with launch_app and the command thunar <folder>."
