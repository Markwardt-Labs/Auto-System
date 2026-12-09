#!/bin/bash
# Support script of the compositor tests and Scripts/Compositor.cs, not run by hand.
# Runs a command inside the Debian trixie build root (.build/trixie) with the repository at /work and
# $AUTOSYS_RUN (default /tmp/autosys-run) at /run/autosys. Needs passwordless sudo.
# Usage: chroot-run.sh [--user UID:GID] command [args...]
REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
ROOT="$REPO/.build/trixie"
RUN="${AUTOSYS_RUN:-/tmp/autosys-run}"
USERSPEC=""
if [ "$1" = "--user" ]; then
  USERSPEC="$2"
  shift 2
fi
mkdir -p "$RUN" "$RUN/tmp"
chmod 1777 "$RUN/tmp"
sudo -n mkdir -p "$ROOT/work" "$ROOT/run/autosys"
exec sudo -n unshare --mount --pid --fork --mount-proc="$ROOT/proc" bash -c '
  set -e
  R="$1"; ROOTDIR="$2"; RUNDIR="$3"; SPEC="$4"; shift 4
  mount --bind "$R" "$ROOTDIR/work"
  mount --bind "$RUNDIR" "$ROOTDIR/run/autosys"
  mount --rbind /dev "$ROOTDIR/dev"
  mount --bind "$RUNDIR/tmp" "$ROOTDIR/tmp"
  if [ -n "$SPEC" ]; then
    # Access control of XWayland looks the user up by name, so the numeric user needs a passwd entry.
    SPEC_UID="${SPEC%%:*}"
    grep -q "^[^:]*:[^:]*:$SPEC_UID:" "$ROOTDIR/etc/passwd" || echo "autosys-test-$SPEC_UID:x:$SPEC_UID:${SPEC##*:}::/run/autosys/home:/bin/bash" >> "$ROOTDIR/etc/passwd"
    exec chroot --userspec="$SPEC" "$ROOTDIR" /usr/bin/env -i HOME=/run/autosys/home PATH=/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin TERM=xterm "$@"
  fi
  exec chroot "$ROOTDIR" /usr/bin/env -i HOME=/root PATH=/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin TERM=xterm "$@"
' _ "$REPO" "$ROOT" "$RUN" "$USERSPEC" "$@"
