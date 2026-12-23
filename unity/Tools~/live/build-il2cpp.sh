#!/usr/bin/env bash
# build-il2cpp.sh OUT: an IL2CPP player when the editor and the linker do not fit in memory together. The editor makes the build's plan (a Player*.dag) and starts it; if the memory
# watchdog kills it, Unity's own bee_backend runs the plan as far as the linked GameAssembly.dll without the editor (not to its end: Burst's step is asked of the editor, and bee would wait for it for ever); then the editor again, which finds it done and finishes the player's folder.
set -u
W="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"; cd "$W"
mkdir -p Live
E="${UNITY_EDITOR:-/c/Program Files/Unity/Hub/Editor/6000.6.12f1/Editor}"; [ $# -ge 1 ] || { echo "usage: build-il2cpp.sh OUT" >&2; exit 2; }
OUT="$(cygpath -m "$1")"; T0=$(date +%s)
since() { echo "$(( $(date +%s) - T0 ))s"; }
for try in 1 2 3 4 5 6; do
  while tasklist | grep -qi "unity.exe\|Anatomical"; do sleep 4; done
  L=Live/il2-$try.log
  BEE_BUILD_THREADS=1 "$E/Unity.exe" -batchmode -nographics -quit -projectPath "$(cygpath -w $W)" -mute -job-worker-count 2 -desiredWorkerCount 1 -standbyWorkerCount 0 -executeMethod Hacs.Viewer.Showcase.Editor.PlayerBuild.BuildWindows -hacsOut $OUT -logFile "$(cygpath -w $W/$L)" >/dev/null 2>&1
  e=$?; echo "editor try $try exit $e $(since) $(date +%T)"
  [ $e = 0 ] && grep -q "\[build\] done" $L && { echo "BUILT $(since)"; exit 0; }
  D=$(grep -o 'dagfile="Library/Bee/Player[0-9a-f]*.dag"' $L | tail -1 | cut -d'"' -f2)
  [ -n "$D" ] || { echo "  no plan yet: $(grep -v '^$' $L | tail -1 | cut -c1-120)"; continue; }
  grep -q GameAssembly $D.json || { echo "  $D is no IL2CPP plan"; continue; }
  while tasklist | grep -qi "unity.exe\|bee_backend"; do sleep 3; done
  # (exit 4: it has written the C++ and wants to be run again on it)
  for run in 1 2 3; do
    "$E/Data/Tools/BuildPipeline/bee_backend.exe" --threads=3 --dagfile="$D" --profile="Library/Bee/alone.traceevents" "$(grep -o 'Library/Bee/artifacts/WinPlayerBuildProgram/[a-z0-9]*/GameAssembly.dll' $D.json | head -1)" < /dev/null > Live/bee-$try.log 2>&1; e=$?
    [ $e = 4 ] || break
  done
  echo "bee alone on $D exit $e $(since): $(grep -v '^$' Live/bee-$try.log | tail -1 | cut -c1-160)"
done
echo "no build after 6 tries" >&2; exit 1
