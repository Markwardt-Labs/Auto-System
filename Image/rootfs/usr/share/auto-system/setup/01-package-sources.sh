#!/bin/bash
# Enable the extra package components
# Estimate: 15
set -euo pipefail
echo "@progress 10 Enabling contrib, non-free and non-free-firmware"
for file in /etc/apt/sources.list.d/*.sources; do
  [ -e "$file" ] || continue
  if grep -q 'debian' "$file"; then
    sed -i -E 's/^Components:.*/Components: main contrib non-free non-free-firmware/' "$file"
  fi
done
if [ -f /etc/apt/sources.list ]; then
  sed -i -E '/debian/ s/^(deb(-src)? +[^ ]+ +[^ ]+) +main.*$/\1 main contrib non-free non-free-firmware/' /etc/apt/sources.list
fi
echo "@progress 40 Reading the package lists"
apt-get update
echo "Package components enabled."
