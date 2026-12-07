#!/bin/bash
# P1d: the player built from P1d's worktree into scratchpad/p1/build and proved, run INSIDE one heavy.sh slot (sh heavy.sh sh sit-build.sh [proofs...]).
# A proof here FAILS when its player.log holds any exception line (the lead's decision 2), and says how many; check-proof (shared, not edited) checks the anchor.
# Proofs: words of "name:duel[:extra args joined by +]"; default: the 74, the 510 three times, the two duels.
S=/c/Users/zyn_z/AppData/Local/Temp/claude/s/949629695169/scratchpad
SW=C:/Users/zyn_z/AppData/Local/Temp/claude/s/949629695169/scratchpad
W=C:/Users/zyn_z/workspace/historically-accurate-combat-simulator/.claude/worktrees/agent-a6371ea9a25c37c1a
U="C:/Program Files/Unity/Hub/Editor/6000.6.12f1/Editor/Unity.exe"
N="/c/Program Files/nodejs/node.exe"
R=$S/p1d/build-report.txt
build() {
  "$U" -batchmode -quit -projectPath "$W/unity" -executeMethod Hacs.Viewer.Showcase.Editor.PlayerBuild.BuildWindows -hacsOut "$SW/p1/build" -logFile "$SW/p1d/build.log" -job-worker-count 8
  echo "build exit $? at $(date +%T): player built $(grep -c 'player built' $S/p1d/build.log), missing-script lines $(grep -c 'is missing or no valid script' $S/p1d/build.log), error CS $(grep -c 'error CS' $S/p1d/build.log), shader errors $(grep -c -i 'shader error' $S/p1d/build.log)" >> $R
}
if [ "$SKIP_BUILD" != 1 ]; then
  echo "build starts $(date +%T)" > $R
  build
  if [ "$(grep -c 'is missing or no valid script' $S/p1d/build.log)" -ne 0 ]; then
    cp $S/p1d/build.log $S/p1d/build-first.log
    "$U" -batchmode -quit -projectPath "$W/unity" -executeMethod Hacs.Viewer.Showcase.Editor.PlayerBuild.MendCopiedLibrary -logFile "$SW/p1d/mend.log" -job-worker-count 8
    echo "mend exit $? at $(date +%T): $(grep -c '^\[mend\]' $S/p1d/mend.log) lines, NO OBJECT $(grep -c 'NO OBJECT' $S/p1d/mend.log)" >> $R
    build
  fi
  grep 'error CS' $S/p1d/build.log | sort -u | head -10 >> $R
  if [ "$(grep -c 'player built' $S/p1d/build.log)" -eq 0 ] || [ "$(grep -c 'is missing or no valid script' $S/p1d/build.log)" -ne 0 ]; then echo "NO BUILD THAT COUNTS" >> $R; exit 1; fi
fi
proofs="$*"; [ -z "$proofs" ] && proofs="k74:battle-pyongyang:-hacsStills+8 wallsA:battle-pyongyang-walls:-hacsStills+20 wallsB:battle-pyongyang-walls wallsC:battle-pyongyang-walls sengoku:duel-sengoku colosseum:duel-colosseum"
for p in $proofs; do
  name=${p%%:*}; rest=${p#*:}; duel=${rest%%:*}; extra=""; case "$rest" in *:*) extra=$(echo "${rest#*:}" | tr '+' ' ');; esac
  D=$S/p1d/$name; rm -rf "$D"; mkdir -p "$D"
  "$S/p1/build/HACS.exe" -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -hacsProof "$SW/p1d/$name" -hacsDuel $duel -logFile "$SW/p1d/$name/player.log" $extra > /dev/null 2>&1
  rc=$?
  ex=$(grep -c 'Exception' "$D/player.log" 2>/dev/null); ex=${ex:-0}
  check=$("$N" "$W/unity/Tools~/build/check-proof.mjs" "$SW/p1d/$name" $duel 2>&1 | tail -1)
  verdict=PASS; [ "$ex" -ne 0 ] && verdict="FAIL ($ex exception lines)"; [ -f "$D/proof.ok" ] || verdict="FAIL (no proof.ok; $ex exception lines)"
  {
    echo "== proof $name ($duel) exit $rc at $(date +%T): $verdict; exception lines $ex"
    echo "   check-proof: $check"
    grep -h "the men's kit" "$D/proof.txt" | cut -c1-260
    grep -h "frame times while it ran\|the fight's pace\|^script time\|^banner" "$D/proof.txt" | cut -c1-330
    grep 'Exception' "$D/player.log" | sort | uniq -c | sort -rn | head -4
  } >> $R
  sleep 3
done
tasklist | grep -i -E "HACS.exe" >> $R || echo "no player left" >> $R
echo "done $(date +%T)" >> $R
