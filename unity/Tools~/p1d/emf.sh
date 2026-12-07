#!/bin/bash
# P1d: EditMode in a batch Unity on P1d's worktree, through heavy.sh by the caller. Usage: emf.sh <outdir> [testFilter]. As p1c/emf.sh.
OUT="$1"; FILTER="$2"; PROJ=/c/Users/zyn_z/workspace/historically-accurate-combat-simulator/.claude/worktrees/agent-a6371ea9a25c37c1a; mkdir -p "$OUT"; cd "$PROJ"
W=$(cygpath -w "$OUT")
rm -f "$OUT/editmode.xml" "$OUT/summary.txt"
if [ -n "$FILTER" ]; then
  "/c/Program Files/Unity/Hub/Editor/6000.6.12f1/Editor/Unity.exe" -batchmode -nographics -job-worker-count 8 -projectPath unity -runTests -testPlatform EditMode -testFilter "$FILTER" -testResults "$W\editmode.xml" -logFile "$W\editmode.log" &
else
  "/c/Program Files/Unity/Hub/Editor/6000.6.12f1/Editor/Unity.exe" -batchmode -nographics -job-worker-count 8 -projectPath unity -runTests -testPlatform EditMode -testResults "$W\editmode.xml" -logFile "$W\editmode.log" &
fi
UP=$!
while kill -0 $UP 2>/dev/null; do
  sleep 20
  if [ -f "$OUT/editmode.xml" ] && [ $(( $(date +%s) - $(stat -c %Y "$OUT/editmode.xml") )) -gt 90 ]; then
    echo "results written 90 s ago and Unity still up: stopping it" >> "$OUT/summary.txt"
    powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Unity.exe'\" | Where-Object { \$_.CommandLine -like '*$(basename "$OUT")*' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }"
    sleep 5
  fi
done
echo "unity: $(head -c 1000 "$OUT/editmode.xml" 2>/dev/null | grep -o '<test-run[^>]*>' | grep -o -E '(total|passed|failed|inconclusive|skipped)="[0-9]+"' | tr '\n' ' ') errCS=$(grep -c 'error CS' "$OUT/editmode.log")" >> "$OUT/summary.txt"
grep -o '<test-case [^>]*result="Failed"[^>]*>' "$OUT/editmode.xml" 2>/dev/null | grep -o 'fullname="[^"]*"' | head -40 >> "$OUT/summary.txt"
grep 'error CS' "$OUT/editmode.log" | sort -u | head -20 >> "$OUT/summary.txt"
grep -c 'Shader error\|shader error' "$OUT/editmode.log" | sed 's/^/shader errors: /' >> "$OUT/summary.txt"
echo "tree after: $(git status --short | wc -l)" >> "$OUT/summary.txt"
date +%T >> "$OUT/summary.txt"
