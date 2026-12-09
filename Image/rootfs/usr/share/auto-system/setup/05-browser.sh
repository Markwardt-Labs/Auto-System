#!/bin/bash
# The web browser
# Estimate: 40
set -euo pipefail
export DEBIAN_FRONTEND=noninteractive
echo "@progress 5 Waiting for Firefox"
for _ in $(seq 1 150); do
  [ -x /usr/bin/firefox-esr ] && break
  sleep 2
done
if [ ! -x /usr/bin/firefox-esr ]; then
  echo "@progress 10 Installing Firefox"
  apt-get install -y --no-install-recommends firefox-esr
fi
echo "@progress 40 Making Firefox the default browser"
update-alternatives --set x-www-browser /usr/bin/firefox-esr
update-alternatives --set gnome-www-browser /usr/bin/firefox-esr
echo "@progress 60 Installing video codecs"
apt-get install -y --no-install-recommends libavcodec-extra
echo "Firefox is ready."
