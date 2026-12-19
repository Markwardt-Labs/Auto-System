#!/bin/bash
# Programs for documents, pictures, video, text and archives, set as what opens those files, the screen recorder and the camera
# Estimate: 90
set -euo pipefail
export DEBIAN_FRONTEND=noninteractive
echo "@progress 5 Installing the document, picture and video viewers"
apt-get -o DPkg::Lock::Timeout=600 install -y --no-install-recommends evince loupe mpv mousepad file-roller gnome-calculator xdg-utils xdg-user-dirs shared-mime-info
echo "@progress 60 Installing the screen recorder"
apt-get -o DPkg::Lock::Timeout=600 install -y --no-install-recommends wf-recorder
echo "@progress 65 Installing camera support"
apt-get -o DPkg::Lock::Timeout=600 install -y --no-install-recommends fswebcam
id apps >/dev/null 2>&1 && usermod -aG video apps || true
echo "@progress 70 Installing the file search index"
apt-get -o DPkg::Lock::Timeout=600 install -y --no-install-recommends plocate
echo "@progress 80 Making them what opens files"
mkdir -p /etc/xdg
[ -f /etc/xdg/mimeapps.list ] || printf '[Default Applications]\n' > /etc/xdg/mimeapps.list
grep -q '^\[Default Applications\]' /etc/xdg/mimeapps.list || sed -i '1i [Default Applications]' /etc/xdg/mimeapps.list
# set_default <desktop file> <type>...
set_default() {
  local entry=$1
  shift
  [ -e "/usr/share/applications/$entry" ] || return 0
  for type in "$@"; do
    sed -i "\|^$type=|d" /etc/xdg/mimeapps.list
    sed -i "0,/^\[Default Applications\]/s||[Default Applications]\n$type=$entry|" /etc/xdg/mimeapps.list
  done
}
set_default org.gnome.Evince.desktop application/pdf application/postscript image/vnd.djvu application/epub+zip
set_default org.gnome.Loupe.desktop image/png image/jpeg image/gif image/webp image/bmp image/tiff image/svg+xml image/avif
set_default mpv.desktop video/mp4 video/x-matroska video/webm video/x-msvideo video/quicktime video/mpeg audio/mpeg audio/flac audio/ogg audio/x-wav audio/mp4 audio/x-flac audio/opus
set_default org.xfce.mousepad.desktop text/plain text/markdown text/x-log application/json application/xml
set_default org.gnome.FileRoller.desktop application/zip application/x-tar application/gzip application/x-7z-compressed application/x-rar application/x-xz application/x-bzip2 application/x-compressed-tar
echo "@progress 90 Creating the user's folders"
if id apps >/dev/null 2>&1; then
  runuser -u apps -- xdg-user-dirs-update || true
fi
updatedb || true
echo "The viewers are installed: auto-open <file or address> opens something in the right one."
