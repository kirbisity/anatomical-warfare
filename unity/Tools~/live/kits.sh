#!/usr/bin/env bash
# The armour kits' checks in the one kept editor (bridge.sh start first), the battle held by tune.sh; stills go to OUT. KitCheck.cs has the hooks.
#   kits.sh tests                     the editor tests the kits touch (a few minutes); exit 1 if any fails
#   kits.sh before OUT                before the branch is merged: the stills "same" compares with (Pyongyang and Tumu, held, the walk's fixed pose)
#   kits.sh same OUT                  after it, both switches off: the same stills, and how many pixels differ from "before"
#   kits.sh wearer PLACE OUT KITS     a kit's wearer from four sides, near and from low down, then every pose the fight has given him (KITS: the folder of .kit.bytes)
#   kits.sh skirts PLACE OUT          the six deepest strides, each with the skirts' bones off and on, from two sides
#   kits.sh moving PLACE OUT KITS     a wearer over 40 steps of the fight, a still each second step (springs and wind)
#   kits.sh end                       the held battle let go
# PLACE as tune.sh hold's: level-pyongyang, level-tumu, ground-meadow ...
set -u
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
LIVE="$(cd "$HERE/../.." && pwd)/Live"
T="$HERE/tune.sh"
C="Hacs.Viewer.Showcase.Editor.KitCheck"
H="Hacs.Viewer.Showcase.LiveHold"

call() { bash "$T" do "{\"call\":\"$1\",\"settle\":${2:-0.5}}" -t 600 | cut -c1-160; local s=${PIPESTATUS[0]}; grep -h "\[kits\]" "$(ls -t "$LIVE"/tune/res/*.json | head -1)" | sed 's/^"//; s/",\{0,1\}$//'; return "$s"; }
still() { mkdir -p "$(dirname "$2")"; bash "$T" do "{\"call\":\"$C.$1\",\"settle\":1.0,\"nodof\":true,\"width\":2560,\"height\":1440,\"shot\":\"$(cygpath -m "$2")\"}" -t 300 | cut -c1-40; }
hold() { bash "$T" end >/dev/null 2>&1; sleep 5; bash "$T" hold "$1" | cut -c1-120; }
kits() { cygpath -m "$1" > "$LIVE/kit-folder.txt"; }   # (KitCheck reads it)

case "${1:-}" in
  tests)
    id="kits-$(date +%s)"
    echo "{\"id\":\"$id\",\"filter\":\"Hacs.Viewer.Tests.Kit|Hacs.Viewer.Tests.LoftSkirts|Hacs.Viewer.Tests.CrowdLod|Hacs.Viewer.Tests.BodyTiny|Hacs.Viewer.Tests.Armour|Hacs.Viewer.Tests.Helmet|Hacs.Viewer.Tests.HandsFeet|Hacs.Viewer.Showcase.Tests\"}" > "$LIVE/tests.json"
    for _ in $(seq 1 240); do sleep 5; grep -q "$id" "$LIVE/tests.txt" 2>/dev/null && break; done
    head -40 "$LIVE/tests.txt" | cut -c1-240; grep -q ", 0 failed" "$LIVE/tests.txt" ;;
  before|same)
    for p in level-pyongyang level-tumu; do
      hold "$p"
      [ "$1" = same ] && call "$C.Neither"
      bash "$T" do "{\"pose\":\"fixed\",\"settle\":2,\"nodof\":true,\"width\":2560,\"height\":1440,\"shot\":\"$(cygpath -m "$2/$1-$p.png")\"}" | cut -c1-40
      [ "$1" = same ] && python "$HERE/pixels.py" "$(cygpath -m "$2/before-$p.png")" "$(cygpath -m "$2/same-$p.png")"
    done
    bash "$T" end ;;
  wearer)
    kits "$4"; hold "$2"; call "$C.Both"; call "$C.Wearer" 1; call "$C.Report"
    for v in Front LeftSide Back RightSide; do still "$v" "$3/wearer-$v.png"; done
    for v in Front Back; do call "$C.$v" >/dev/null; still Near "$3/wearer-near-$v.png"; done
    still Whole "$3/wearer-whole.png"; still Low "$3/wearer-low.png"
    # (the same view with the kit hidden: what the covers cut away)
    call "$C.HideKits" >/dev/null; still Whole "$3/wearer-under.png"; call "$C.ShowKits" >/dev/null
    for n in 1 2 3 4 5 6; do call "$H.Step60" 6 >/dev/null; call "$C.Caption"; still LeftSide "$3/wearer-later$n-side.png"; still Front "$3/wearer-later$n-front.png"; done
    call "$C.Far" 1; call "$C.Report"; still Far "$3/wearer-far.png" ;;
  skirts)
    hold "$2"
    for n in 1 2 3 4 5 6; do
      call "$C.Neither" 1; call "$C.Strider" 1; call "$C.Caption"
      still Front "$3/skirt$n-front-off.png"; still LeftSide "$3/skirt$n-side-off.png"
      call "$C.Skirts" 1
      still Front "$3/skirt$n-front-on.png"; still LeftSide "$3/skirt$n-side-on.png"
    done ;;
  moving)
    kits "$4"; hold "$2"; call "$C.Both"; call "$C.Wearer" 1
    for n in $(seq -w 1 20); do bash "$T" do "{\"call\":\"$C.StepTwo\",\"settle\":0.3}" >/dev/null; still LeftSide "$3/move$n.png" >/dev/null; done; echo "20 stills in $3" ;;
  end) bash "$T" end ;;
  *) sed -n '2,10p' "${BASH_SOURCE[0]}"; exit 2 ;;
esac
