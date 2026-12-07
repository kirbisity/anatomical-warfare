#!/bin/bash
# waitfor.sh <seconds> <file>...: returns when every file exists (and is not empty), or after the seconds; says which.
t=$1; shift
i=0
while [ $i -lt "$t" ]; do
  all=1; for f in "$@"; do [ -s "$f" ] || all=0; done
  [ $all = 1 ] && { echo "there after $i s"; exit 0; }
  sleep 5; i=$((i+5))
done
echo "not there after $t s: $(date +%T); slot: $(cut -c1-50 /c/Users/zyn_z/AppData/Local/Temp/claude/s/949629695169/scratchpad/locks/slot1/owner 2>/dev/null); light: $(ls /c/Users/zyn_z/AppData/Local/Temp/claude/s/949629695169/scratchpad/locks/light | tr '\n' ' ')"
