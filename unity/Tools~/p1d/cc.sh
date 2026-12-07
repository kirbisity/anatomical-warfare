#!/bin/bash
# P1d: an offline compile check of Hacs.Viewer and Hacs.Viewer.Tests with Unity's own csc and Bee's response files (no Unity process).
# Sources: every .cs under the assembly's folder that no nested asmdef owns. Output: scratchpad/p1d/cc/. Run through heavy.sh as a light job.
U=/c/Users/zyn_z/workspace/historically-accurate-combat-simulator/.claude/worktrees/agent-a6371ea9a25c37c1a/unity
O=/c/Users/zyn_z/AppData/Local/Temp/claude/s/949629695169/scratchpad/p1d/cc; mkdir -p "$O"
OW=$(cygpath -m "$O")
CSC="/c/Program Files/Unity/Hub/Editor/6000.6.12f1/Editor/Data/DotNetSdk/sdk/8.0.318/Roslyn/bincore/csc.dll"
DAG=Library/Bee/artifacts/1900b0aE.dag
cd "$U"
sources() { # $1 folder: .cs files not under a nested asmdef
  root="$1"; nested=$(find "$root" -mindepth 2 -name "*.asmdef" -exec dirname {} \;)
  find "$root" -name "*.cs" | while read -r f; do skip=0; for d in $nested; do case "$f" in "$d"/*) skip=1;; esac; done; [ $skip = 0 ] && echo "\"$f\""; done
}
one() { # $1 assembly, $2 folder, $3 extra refs
  grep -v '^-analyzer:\|^"Assets/\|^-out:\|^-refout:\|^/additionalfile:\|Hacs.Viewer.ref.dll' "$DAG/$1.rsp" > "$O/$1.rsp"
  echo "-out:\"$OW/$1.dll\"" >> "$O/$1.rsp"; [ -n "$3" ] && echo "$3" >> "$O/$1.rsp"
  sources "$2" >> "$O/$1.rsp"
  dotnet "$CSC" "@$OW/$1.rsp" > "$O/$1.log" 2>&1; rc=$?
  echo "$1: rc=$rc errors=$(grep -c 'error CS' "$O/$1.log")"; grep 'error CS' "$O/$1.log" | sort -u | head -40
  return $rc
}
one Hacs.Viewer Assets/Hacs/Viewer "" && one Hacs.Viewer.Tests Assets/Hacs/Viewer/Tests "-r:\"$OW/Hacs.Viewer.dll\""
