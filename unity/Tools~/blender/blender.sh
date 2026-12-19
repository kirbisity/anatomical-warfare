#!/usr/bin/env bash
# Client for the persistent Blender worker. Usage: blender.sh start|stop|ping|send <op> [json]
# Example: blender.sh send preview '{"asset":"C:/x/gladius.blend"}'
set -u
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
mkdir -p "$HERE/../../Live/blender/cmd" "$HERE/../../Live/blender/res"
Q="${HACS_BLENDER_QUEUE:-$(cd "$HERE/../../Live/blender" && pwd)}"
mkdir -p "$Q/cmd" "$Q/res"
BLENDER="${BLENDER_EXE:-C:/Users/zyn_z/tools/blender-5.3.1-windows-x64/blender.exe}"
PIDF="$Q/pid"
TIMEOUT="${BLENDER_TIMEOUT:-120}"

alive() { [ -f "$PIDF" ] && kill -0 "$(cat "$PIDF")" 2>/dev/null; }

send() {
  local op="$1" extra="${2:-}" id body
  id="$(date +%s%N)-$$"
  if [ -z "$extra" ]; then body="{\"op\":\"$op\"}"; else body="{\"op\":\"$op\",${extra#\{}"; fi
  printf '%s' "$body" > "$Q/cmd/$id.tmp" && mv "$Q/cmd/$id.tmp" "$Q/cmd/$id.json"
  local i=0 max=$((TIMEOUT*20))
  while [ ! -f "$Q/res/$id.json" ]; do
    sleep 0.05; i=$((i+1))
    if [ $i -ge $max ]; then echo "timeout waiting for $op" >&2; return 2; fi
  done
  local r; r="$(cat "$Q/res/$id.json")"; rm -f "$Q/res/$id.json"
  echo "$r"
  case "$r" in *'"ok": true'*) return 0;; *) return 1;; esac
}

case "${1:-}" in
  start)
    if alive; then echo "already running (pid $(cat "$PIDF"))"; exit 0; fi
    rm -f "$Q"/cmd/* "$Q"/res/*
    nohup "$BLENDER" -b --factory-startup -P "$HERE/serve.py" -- "$Q" > "$Q/server.log" 2>&1 &
    echo $! > "$PIDF"
    if BLENDER_TIMEOUT=90 send ping >/dev/null; then echo "started (pid $(cat "$PIDF"))"; else echo "start failed, see $Q/server.log" >&2; exit 1; fi ;;
  stop)
    if alive; then BLENDER_TIMEOUT=10 send quit >/dev/null || true; sleep 0.5
      if alive; then kill "$(cat "$PIDF")" 2>/dev/null; fi; fi
    rm -f "$PIDF"; echo stopped ;;
  ping) send ping ;;
  send) shift; send "$@" ;;
  *) echo "usage: blender.sh start|stop|ping|send <op> [json]" >&2; exit 64 ;;
esac
