#!/usr/bin/env bash
# The live bridge's client (see unity/Docs~/lead/live-bridge.md): one Unity editor kept open, every Unity job sent to it as a command file.
#   bridge.sh start [-p PROJECT] [-w SECONDS]   open the editor (not batch, minimized, muted) and wait until its bridge answers
#   bridge.sh send OP [JSON] [-t SECONDS]       queue a command and wait for its answer; one line out, non-zero exit on error
#   bridge.sh ping                              is the editor there, and idle or busy
#   bridge.sh stop [--force]                    quit the editor cleanly (--force: kill it if it does not go)
# OP is exec | refresh | play | look | build | ping | quit. JSON is the command's other fields ('{"method":"A.B.C","args":["-x","y"]}'; for look: the look.json itself).
# Use forward slashes in paths inside JSON. Exit codes: 0 ok, 1 the command failed, 2 usage or no editor, 3 no answer in time.
set -u

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT="$(cd "$HERE/../.." && pwd)"
LIVE=""

die() { echo "bridge: $*" >&2; exit 2; }

setdirs() { LIVE="$PROJECT/Live"; mkdir -p "$LIVE/cmd" "$LIVE/res"; }

unity_pids() { tasklist //FI "IMAGENAME eq Unity.exe" //NH 2>/dev/null | grep -i "Unity.exe" | awk '{print $2}'; }

beat_age() { # seconds since the editor's heartbeat, or 99999
  local f="$LIVE/bridge.json"
  [ -f "$f" ] || { echo 99999; return; }
  echo $(( $(date +%s) - $(date -r "$f" +%s) ))
}

unity_exe() {
  if [ -n "${UNITY_EXE:-}" ]; then echo "$UNITY_EXE"; return; fi
  local v
  v="$(sed -n 's/^m_EditorVersion: *//p' "$PROJECT/ProjectSettings/ProjectVersion.txt" | tr -d '\r')"
  echo "/c/Program Files/Unity/Hub/Editor/$v/Editor/Unity.exe"
}

cmd_start() {
  local wait=1500
  while [ $# -gt 0 ]; do
    case "$1" in
      -p) PROJECT="$(cd "$2" && pwd)"; shift 2 ;;
      -w) wait="$2"; shift 2 ;;
      *) die "start: unknown argument $1" ;;
    esac
  done
  setdirs
  if [ "$(beat_age)" -lt 8 ]; then echo "bridge: already up (heartbeat $(beat_age) s old)"; return 0; fi
  if [ -n "$(unity_pids)" ]; then die "a Unity process is already running and its bridge is silent (one Unity at a time on this machine); bridge.sh stop --force, or close it"; fi
  local exe; exe="$(unity_exe)"
  [ -f "$exe" ] || die "no Unity at $exe (set UNITY_EXE; the Unity Hub must be running for the licence)"
  rm -f "$LIVE/bridge.json" "$LIVE/state.json" "$LIVE/exit.txt"
  # (a new editor: the waiters of the last one give up (cmd_send), their commands cleared so the new editor does not run them)
  date +%s%N > "$LIVE/epoch"; rm -f "$LIVE/cmd"/*.json
  local winproj winexe winlog
  winproj="$(cygpath -w "$PROJECT")"; winexe="$(cygpath -w "$exe")"; winlog="$(cygpath -w "$LIVE/editor.log")"
  # (started straight from bash and detached: cmd.exe "start" from Git Bash launched nothing.
  #  -batchmode with no -quit: the editor keeps ticking and needs no Hub sign-in token; a windowed editor quit at once with "Access token is unavailable")
  #  (final: one import worker at most and none kept standing by: each worker is another Unity.exe of 1 GB or more, and a recompile with two standing by
  #   sat at the memory watchdog's 5 GB line; HACS_WORKERS=0 for none, when memory is shorter still. Command-line only, so the owner's own editor keeps its settings)
  nohup "$exe" -batchmode -hacsLive -projectPath "$winproj" -mute -job-worker-count 2 -desiredWorkerCount ${HACS_WORKERS:-1} -standbyWorkerCount 0 -logFile "$winlog" >/dev/null 2>&1 &
  disown 2>/dev/null || true
  echo "bridge: starting the editor on $winproj (log $LIVE/editor.log); waiting up to $wait s for the first import"
  local t=0
  while [ "$t" -lt "$wait" ]; do
    if [ "$(beat_age)" -lt 8 ]; then echo "bridge: up after $t s"; return 0; fi
    if [ "$t" -ge 15 ] && [ -z "$(unity_pids)" ]; then echo "bridge: the editor exited after $t s (compile errors? see $LIVE/editor.log)" >&2; grep "error CS" "$LIVE/editor.log" | sort -u | head -5 >&2; return 1; fi
    sleep 3; t=$((t + 3))
  done
  echo "bridge: the editor did not answer in $wait s (see $LIVE/editor.log)" >&2
  return 3
}

newid() { echo "$(date +%Y%m%d-%H%M%S)-$$-$RANDOM"; }

# body OP ID JSON -> the command file's text
body() {
  local op="$1" id="$2" json="${3:-}" rest
  if [ "$op" = "look" ]; then
    [ -n "$json" ] || json="{}"
    printf '{"id":"%s","op":"look","look":%s}' "$id" "$json"
    return
  fi
  if [ -z "$json" ]; then printf '{"id":"%s","op":"%s"}' "$id" "$op"; return; fi
  rest="${json#*\{}"
  rest="$(printf '%s' "$rest" | sed -e 's/^[[:space:]]*//')"
  case "$rest" in
    "}"*) printf '{"id":"%s","op":"%s"}' "$id" "$op" ;;
    *) printf '{"id":"%s","op":"%s",%s' "$id" "$op" "$rest" ;;
  esac
}

field() { sed -n "s/^\"$1\": \"\\(.*\\)\",\$/\\1/p" "$2" | head -1; }

cmd_send() {
  [ $# -ge 1 ] || die "send: OP needed"
  local op="$1" json="" timeout=600; shift
  while [ $# -gt 0 ]; do
    case "$1" in
      -t) timeout="$2"; shift 2 ;;
      *) json="$1"; shift ;;
    esac
  done
  setdirs
  local id; id="$(newid)"
  body "$op" "$id" "$json" > "$LIVE/cmd/$id.tmp"
  mv "$LIVE/cmd/$id.tmp" "$LIVE/cmd/$id.json"
  local res="$LIVE/res/$id.json" t=0 born
  born="$(cat "$LIVE/epoch" 2>/dev/null)"
  while [ ! -f "$res" ]; do
    sleep 0.5; t=$((t + 1))
    # (final: a waiter whose editor died, or was started anew, gives up: a hold's day-long "send play" outlived each editor the memory watchdog killed)
    if [ $((t % 20)) -eq 0 ]; then
      if [ "$(cat "$LIVE/epoch" 2>/dev/null)" != "$born" ] || { [ -z "$(unity_pids)" ] && [ "$(beat_age)" -gt 30 ]; }; then
        rm -f "$LIVE/cmd/$id.json"
        echo "gone $op $id: the editor it waited on is no longer there" >&2
        return 4
      fi
    fi
    if [ "$t" -ge $((timeout * 2)) ]; then
      rm -f "$LIVE/cmd/$id.json"
      echo "timeout $op $id: no answer in $timeout s (heartbeat $(beat_age) s old; bridge.sh ping)" >&2
      return 3
    fi
  done
  local ms err
  ms="$(sed -n 's/^"ms": \([0-9]*\),$/\1/p' "$res" | head -1)"
  err="$(field error "$res")"
  if grep -q '^"ok": true' "$res"; then
    echo "ok $op $id ${ms:-0} ms"
    [ "$op" = "ping" ] && sed -n '/^"log": \[/,/^\]/p' "$res" | grep -v '^"log"' | grep '^"' | sed -e 's/^"//' -e 's/",\{0,1\}$//'
    return 0
  fi
  echo "error $op $id ${ms:-0} ms: $err (full answer $res)"
  sed -n '/^"log": \[/,/^\]/p' "$res" | grep -v '^"log"' | grep '^"' | tail -15 | sed -e 's/^"/  /' -e 's/",\{0,1\}$//' >&2
  return 1
}

cmd_ping() {
  setdirs
  if cmd_send ping "" -t 20; then return 0; fi
  echo "bridge: no answer; editor processes: [$(unity_pids | tr '\n' ' ')], heartbeat $(beat_age) s old" >&2
  return 3
}

cmd_stop() {
  local force=0; [ "${1:-}" = "--force" ] && force=1
  setdirs
  local pid; pid="$(sed -n 's/.*"pid":\([0-9]*\).*/\1/p' "$LIVE/bridge.json" 2>/dev/null)"
  [ -n "$(unity_pids)" ] || { echo "bridge: no editor running"; return 0; }
  if [ "$(beat_age)" -lt 8 ]; then cmd_send quit "" -t 30 || true; fi
  local t=0
  while [ -n "$(unity_pids)" ] && [ "$t" -lt 60 ]; do sleep 1; t=$((t + 1)); done
  if [ -z "$(unity_pids)" ]; then echo "bridge: editor closed"; return 0; fi
  if [ "$force" = 1 ]; then
    for p in ${pid:-$(unity_pids)}; do taskkill //PID "$p" //F >/dev/null 2>&1; done
    echo "bridge: editor killed"
    return 0
  fi
  echo "bridge: the editor is still running after 60 s (a save dialog? use stop --force)" >&2
  return 3
}

sub="${1:-}"; [ $# -gt 0 ] && shift
case "$sub" in
  start) cmd_start "$@" ;;
  send) cmd_send "$@" ;;
  ping) cmd_ping ;;
  stop) cmd_stop "$@" ;;
  *) sed -n '2,10p' "${BASH_SOURCE[0]}"; exit 2 ;;
esac
