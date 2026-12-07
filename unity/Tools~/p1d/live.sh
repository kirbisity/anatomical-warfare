#!/bin/bash
# P1d: one live editor session on P1d's worktree (a batch-mode editor WITH graphics kept open by -hacsLive), run through heavy.sh by the caller.
# Usage: live.sh <outdir> <asks-file>. The asks file: a line an ask, "ID SECONDS-TO-WAIT JSON-BODY-WITHOUT-ID". Each ask is written to unity/Live/look.json,
# its done.txt copied to <outdir>/ID.txt and its stills (Live/out/*.png) moved to <outdir>/ID-*.png. The editor is stopped at the end, always.
OUT="$1"; ASKS="$2"; PROJ=/c/Users/zyn_z/workspace/historically-accurate-combat-simulator/.claude/worktrees/agent-a6371ea9a25c37c1a
mkdir -p "$OUT"; L="$PROJ/unity/Live"; mkdir -p "$L"; rm -f "$L/compile.txt" "$L/done.txt" "$L/look.json"; rm -rf "$L/out"
W=$(cygpath -w "$OUT"); TAG=$(basename "$OUT")
cd "$PROJ"
"/c/Program Files/Unity/Hub/Editor/6000.6.12f1/Editor/Unity.exe" -batchmode -job-worker-count 8 -projectPath unity -hacsLive -logFile "$W\\editor.log" &
UP=$!
stop() {
  powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Unity.exe'\" | Where-Object { \$_.CommandLine -like '*$TAG*' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }"
  sleep 3
  tasklist | grep -i "node.exe" > "$OUT/node-after.txt"
}
trap stop EXIT
# the editor up and compiled: Live/compile.txt says ok (or failed)
i=0; ok=0
while [ $i -lt 360 ] && kill -0 $UP 2>/dev/null; do
  if grep -q "^ok" "$L/compile.txt" 2>/dev/null; then ok=1; break; fi
  if grep -q "failed" "$L/compile.txt" 2>/dev/null; then break; fi
  sleep 5; i=$((i+1))
done
echo "editor: ok=$ok after $((i*5)) s; compile.txt: $(tail -1 "$L/compile.txt" 2>/dev/null)" > "$OUT/summary.txt"
grep 'error CS' "$OUT/editor.log" | sort -u | head -30 >> "$OUT/summary.txt"
if [ $ok = 1 ]; then
  while read -r id wait body; do
    [ -z "$id" ] && continue
    rm -f "$L/done.txt"; rm -rf "$L/out"
    printf '{"id":"%s",%s}\n' "$id" "$body" > "$L/look.json"
    j=0
    while [ $j -lt "$wait" ] && kill -0 $UP 2>/dev/null; do
      if head -1 "$L/done.txt" 2>/dev/null | grep -q "^$id "; then break; fi
      sleep 1; j=$((j+1))
    done
    if [ -f "$L/done.txt" ]; then cp "$L/done.txt" "$OUT/$id.txt"; else echo "TIMEOUT after $j s" > "$OUT/$id.txt"; fi
    for f in "$L"/out/*.png; do [ -e "$f" ] && mv "$f" "$OUT/$id-$(basename "$f")"; done
    echo "ask $id: $(head -c 300 "$OUT/$id.txt" | tr '\n' ' ')" >> "$OUT/summary.txt"
    sleep 5
  done < "$ASKS"
fi
echo "exceptions in editor.log: $(grep -c 'Exception' "$OUT/editor.log")" >> "$OUT/summary.txt"
grep 'Exception' "$OUT/editor.log" | sort | uniq -c | sort -rn | head -8 >> "$OUT/summary.txt"
echo "shader errors: $(grep -c -i 'shader error' "$OUT/editor.log")" >> "$OUT/summary.txt"
grep -i 'shader error' "$OUT/editor.log" | sort -u | head -8 >> "$OUT/summary.txt"
date +%T >> "$OUT/summary.txt"
