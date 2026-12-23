#!/usr/bin/env bash
# The player build through the one kept editor (live-bridge.md), retried when the memory watchdog kills the editor mid-build.
#   build.sh OUT [TRIES] [mono]   build the player into OUT (a Windows or POSIX path); BUILT on the last line and exit 0 when it is made
#                                 mono: a Mono player (-hacsMono) though IL2CPP is installed: pictures only, never frame times
# Why: `bridge.sh send build` waits on its answer file for up to its timeout, and an editor the watchdog has killed never answers, so a plain loop hung
# there for the whole timeout (live7). Here the send runs in the background and the editor is watched: when it is gone (twice, 20 s apart) the try is
# abandoned, the editor started again and the build sent again. Unity Hub must be running (the licence). The send's own output is in Live/build-send.out.
# (for an IL2CPP player see build-il2cpp.sh: this one, in the kept editor, is for Mono.)
set -u
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT="$(cd "$HERE/../.." && pwd)"
B="$HERE/bridge.sh"
[ $# -ge 1 ] || { echo "usage: build.sh OUT [TRIES]" >&2; exit 2; }
OUT="$(echo "$1" | sed 's#\\#/#g')"
case "$OUT" in /[a-zA-Z]/*) OUT="$(cygpath -m "$OUT")" ;; esac
TRIES="${2:-5}"
MONO=""; [ "${3:-}" = "mono" ] && MONO=",\"-hacsMono\""
SEND="$PROJECT/Live/build-send.out"
mkdir -p "$PROJECT/Live"
alive() { tasklist //FI "IMAGENAME eq Unity.exe" //NH 2>/dev/null | grep -qi unity.exe; }

for try in $(seq 1 "$TRIES"); do
  echo "build: try $try $(date +%T)"
  alive || { rm -f "$PROJECT/Live/state.json"; timeout 900 bash "$B" start | tail -1; }
  timeout 3000 bash "$B" send build "{\"args\":[\"-hacsOut\",\"$OUT\"$MONO]}" -t 2900 > "$SEND" 2>&1 &
  pid=$!
  while kill -0 "$pid" 2>/dev/null; do
    sleep 15
    alive || { sleep 20; alive || { echo "build: the editor died $(date +%T)"; kill "$pid" 2>/dev/null; break; }; }
  done
  wait "$pid" 2>/dev/null
  tail -2 "$SEND" | cut -c1-300
  grep -q "^ok" "$SEND" && { echo BUILT; exit 0; }
  sleep 20
done
echo "build: no build after $TRIES tries" >&2
exit 1
