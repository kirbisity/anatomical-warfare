#!/usr/bin/env bash
# lightsheet.sh OUT.jpg [ROWS]: the check sheet every change to how men are lit is judged on before a build: plate, light and dark cloth, skin, wood and blades, in sun, shade and night.
# Each row is a battle, an hour, a weather (- : its own) and the outfits looked at, each man from before (25 degrees), behind him (190) and his face. The kept editor must be up (bridge.sh start).
# ROWS: the numbers of the rows to take ("1 3"); all of them otherwise. The full stills stay beside the sheet, in OUT-stills/.
set -u
HERE="$(cd "$(dirname "$0")" && pwd)"; OUT="$1"; ROWS="${2:-1 2 3 4 5 6}"; DIR="${OUT%.jpg}-stills"; mkdir -p "$DIR"; W="$(cygpath -m "$DIR")"
LINES=(""
  "level-agincourt - - knight/* archer/* footman/*"
  "level-qiJiguang - - mingEliteInfantry/* wokou/* ronin/*"
  "level-tumu - - mingGarrison/* mingElite/*"
  "level-pyongyang - - mingBrigandine/* samuraiTosei/* ashigaru/*"
  "level-pyongyang night - mingBrigandine/* samuraiTosei/*"
  "level-agincourt night - knight/* archer/*")
K=Hacs.Viewer.Showcase.KitCheck
one() { timeout 120 bash "$HERE/tune.sh" do "$1" 2>&1 | cut -c1-120; }
for n in $ROWS; do
  read -r place hour weather outfits <<< "$(set -f; echo ${LINES[$n]})"
  args=(); [ "$hour" != - ] && args+=(-hour "$hour"); [ "$weather" != - ] && args+=(-weather "$weather")
  timeout 60 bash "$HERE/tune.sh" end >/dev/null 2>&1; sleep 3
  HACS_WORKERS=0 timeout 260 bash "$HERE/tune.sh" hold "$place" -t 250 ${args[@]+"${args[@]}"} | cut -c1-60
  # (the reflection probe takes some drawn frames to see the place: before that every plate mirrors a white sky)
  one "{\"settle\":60}" | grep -v "^ok"
  k=0; set -f
  for o in $outfits; do
    k=$((k + 1)); f="$W/$n-$k"
    one "{\"knobs\":\"KitCheck.Want=$o\",\"call\":\"$K.Take\",\"settle\":4}" | grep -v "^ok"
    one "{\"settle\":4,\"width\":1920,\"height\":1080,\"shot\":\"$f-a.png\"}" | grep -v "^ok"
    one "{\"call\":\"$K.Back\",\"settle\":4,\"width\":1920,\"height\":1080,\"shot\":\"$f-b.png\"}" | grep -v "^ok"
    one "{\"call\":\"$K.Portrait\",\"settle\":4,\"width\":1920,\"height\":1080,\"shot\":\"$f-c.png\"}" | grep -v "^ok"
  done
  set +f
done
timeout 60 bash "$HERE/tune.sh" end >/dev/null 2>&1
python - "$W" "$(cygpath -m "$OUT")" <<'P'
import glob, os, sys
from PIL import Image
files = sorted(glob.glob(sys.argv[1] + "/*.png")); rows = sorted({os.path.basename(f)[:3] for f in files})
sheet = Image.new("RGB", (1920, 360 * len(rows)))
for f in files:
    b = os.path.basename(f); sheet.paste(Image.open(f).convert("RGB").resize((640, 360), Image.LANCZOS), ("abc".index(b[4]) * 640, rows.index(b[:3]) * 360))
sheet.save(sys.argv[2], quality=92)
P
