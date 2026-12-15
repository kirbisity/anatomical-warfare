#!/bin/bash
# Mono harness for the sim (see README.md). Runs in Unity's own 64-bit embedded Mono (the player's mono-2.0-bdwgc.dll, Boehm GC, the editor's
# unityjit-win32 class libraries) through hostout/MonoHost.exe.
#   run.sh build                       builds the harness, the launcher and the host into out/ and hostout/
#   run.sh run [n=510 camera=1 steps=120 warm=10 mode=probe|hash prof=30]
#   OUT=dir run.sh run ...             another build of the harness (a copy of out/, for a base against a change)
#   MONO32=1 run.sh run ...            the editor's 32-bit mono-bdwgc.exe instead (for comparison only)
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../../.." && pwd -W)"
U="${UNITY_EDITOR_DATA:-/c/Program Files/Unity/Hub/Editor/6000.6.12f1/Editor/Data}"
UW="$(cd "$U" && pwd -W | sed 's#/#\\#g')"
M="$U/MonoBleedingEdge"
cmd="$1"; shift
case "$cmd" in
  build)
    cd "$here"
    dotnet build -c Release -o out -v q 2>&1 | grep -E " error |rror\(s\)"
    "$M/bin/mono.exe" "$M/lib/mono/4.5/mcs.exe" -out:out/launcher.exe Launcher.cs
    cp "$M/lib/mono/4.5/Facades/netstandard.dll" out/
    cd host
    dotnet build -c Release -o ../hostout -v q 2>&1 | grep -E " error |rror\(s\)" ;;
  run)
    if [ -n "$MONO32" ]; then
      "$M/bin/mono-bdwgc.exe" "$here/out/launcher.exe" "$repo" "$@"
    else
      "$here/hostout/MonoHost.exe" "$UW\\PlaybackEngines\\windowsstandalonesupport\\Variations\\win64_player_nondevelopment_mono\\MonoBleedingEdge\\EmbedRuntime\\mono-2.0-bdwgc.dll" \
        "$UW\\MonoBleedingEdge" "$UW\\MonoBleedingEdge\\lib\\mono\\unityjit-win32" "$(cd "$here" && pwd -W)/${OUT:-out}/launcher.exe" "$repo" "$@"
    fi ;;
esac
