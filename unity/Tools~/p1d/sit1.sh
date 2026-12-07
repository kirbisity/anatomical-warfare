#!/bin/bash
# P1d, sitting 1, INSIDE one heavy.sh slot: the kit tests in EditMode (filtered), then a live editor look at battle-pyongyang with the kit on.
S=/c/Users/zyn_z/AppData/Local/Temp/claude/s/949629695169/scratchpad
T=${1:-1}
bash $S/p1d/emf.sh $S/p1d/em$T "${FILTER:-.*(BattleKit|ArmourDraw|ArmourLook|LoftPipeline).*}"
cat $S/p1d/em$T/summary.txt
if [ "$(grep -c 'error CS' $S/p1d/em$T/editmode.log)" -ne 0 ]; then echo "compile errors: no live look"; exit 1; fi
until ! tasklist | grep -qi "^Unity.exe"; do sleep 2; done
bash $S/p1d/live.sh $S/p1d/live$T $S/p1d/asks$T.txt
cat $S/p1d/live$T/summary.txt
