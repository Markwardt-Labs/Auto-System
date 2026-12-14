#!/bin/bash
# The web browser
# Estimate: 40
set -euo pipefail
export DEBIAN_FRONTEND=noninteractive
echo "@progress 5 Waiting for Firefox"
# The program is there before its package is set up, so ask the package manager.
installed() { dpkg-query -W -f='${db:Status-Status}' firefox-esr 2>/dev/null | grep -qx installed; }
for _ in $(seq 1 150); do
  installed && break
  sleep 2
done
if ! installed; then
  echo "@progress 10 Installing Firefox"
  apt-get -o DPkg::Lock::Timeout=600 install -y --no-install-recommends firefox-esr
fi
echo "@progress 40 Making Firefox the default browser"
update-alternatives --set x-www-browser /usr/bin/firefox-esr
update-alternatives --set gnome-www-browser /usr/bin/firefox-esr
echo "@progress 60 Installing video codecs"
apt-get -o DPkg::Lock::Timeout=600 install -y --no-install-recommends libavcodec-extra
echo "Firefox is ready."
