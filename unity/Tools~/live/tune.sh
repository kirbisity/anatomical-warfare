#!/usr/bin/env bash
# The live tuner's client (unity/Docs~/lead/live-tune.md): a battle held open in Play in the one kept editor (bridge.sh start first), its look tuned without leaving Play.
#   tune.sh sky HOUR WEATHER [PNG POSE]   the held place stood again at an hour (dawn morning noon late dusk night) under a weather (clear overcast snow mist rain storm,
#                                 or the ground's own); - or null: the battle's own
#   tune.sh hold PLACE [-t S] [-hour H] [-weather W]     Play with the walk hold-PLACE (ground-meadow, level-tumu ...): the battle opened, paused, held at the fixed pose; waits until it is held
#   tune.sh do JSON [-t S]        one tune command (LiveTune.cs: knobs, call, refresh, restage, retune, pose|eye/aim/fov, settle, shot, width, height); prints ok|error and the report
#   tune.sh shot PNG POSE [KNOBS] [restage|retune]   shorthand: knobs set, the place stood again (or only its look), the still at POSE (fixed, wide1, wide2)
#   tune.sh end                   the held battle let go: the walk and Play end, the bridge's queue runs again
set -u
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT="$(cd "$HERE/../.." && pwd)"
LIVE="$PROJECT/Live"; DIR="$LIVE/tune"
mkdir -p "$DIR/res"

send() { # JSON TIMEOUT
  local json="$1" timeout="${2:-300}" id; id="$(date +%H%M%S)-$$-$RANDOM"
  printf '{"id":"%s","timeout":%s,%s' "$id" "$timeout" "${json#*\{}" > "$DIR/$id.tmp"
  mv "$DIR/$id.tmp" "$DIR/$id.json"
  local res="$DIR/res/$id.json" t=0
  while [ ! -f "$res" ]; do
    sleep 0.25; t=$((t + 1))
    [ "$t" -ge $((timeout * 4 + 40)) ] && { rm -f "$DIR/$id.json"; echo "timeout: no answer in $timeout s"; return 3; }
  done
  local report; report="$(sed -n 's/^"report": "\(.*\)",$/\1/p' "$res")"
  if grep -q '^"ok": true' "$res"; then echo "ok ${report}"; return 0; fi
  echo "error $(sed -n 's/^"error": "\(.*\)",$/\1/p' "$res")"; grep -i 'error\|exception' "$res" | head -8 >&2; return 1
}

case "${1:-}" in
  hold)
    place="$2"; timeout=900; shift 2; sky=""
    while [ $# -ge 2 ]; do
      case "$1" in
        -t) timeout="$2" ;;
        -hour) sky="$sky,\"-hacsHour\",\"$2\"" ;;
        -weather) sky="$sky,\"-hacsWeather\",\"$2\"" ;;
      esac
      shift 2
    done
    rm -f "$DIR"/*.json "$DIR"/res/*.json "$DIR/proof/proof.txt"
    mkdir -p "$DIR/proof"; wproof="$(cygpath -m "$DIR/proof")"
    nohup bash "$HERE/bridge.sh" send play "{\"args\":[\"-hacsWalk\",\"hold-$place\",\"-hacsProof\",\"$wproof\"$sky]}" -t 86400 > "$DIR/play.out" 2>&1 &
    t=0; until grep -q "^held: " "$DIR/proof/proof.txt" 2>/dev/null; do
      sleep 2; t=$((t + 2))
      grep -q "FAIL" "$DIR/proof/proof.txt" 2>/dev/null && { echo "error: the walk failed"; tail -5 "$DIR/proof/proof.txt"; exit 1; }
      [ "$t" -ge "$timeout" ] && { echo "timeout: not held in $timeout s"; exit 3; }
    done
    send '{"settle":0}' 120
    ;;
  do) send "$2" "${4:-300}" ;;
  shot)
    png="$2"; pose="$3"; knobs="${4:-}"; how="${5:-}"
    extra=""; [ "$how" = restage ] && extra=',"restage":true'; [ "$how" = retune ] && extra=',"retune":true'
    send "{\"knobs\":\"$knobs\",\"pose\":\"$pose\",\"shot\":\"$(cygpath -m "$png")\"$extra}" 300
    ;;
  sky)
    hour="${2:-null}"; weather="${3:-null}"; [ "$hour" = - ] && hour=null; [ "$weather" = - ] && weather=null
    shot=""; [ -n "${4:-}" ] && shot=",\"pose\":\"${5:-fixed}\",\"shot\":\"$(cygpath -m "$4")\""
    send "{\"knobs\":\"Places.PlaceHours.Hour=$hour,Places.PlaceHours.Weather=$weather\",\"restage\":true$shot}" 300
    ;;
  end) send '{"end":true}' 60 ;;
  *) sed -n '2,7p' "${BASH_SOURCE[0]}"; exit 2 ;;
esac
