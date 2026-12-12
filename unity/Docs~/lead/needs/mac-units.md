# Mac lane 1: unit looks (GV-UNITS follow-ups), in progress

The MacBook session's hand-over for lane 1, kept current as pieces land. Branch `mac/units`, from `unity-port/gv-units`
(d1fa62c7); not yet rebased on `unity-port/pilot-next` (which has moved 43 commits since 81e97b6d and does not contain
gv-units). The Mac rebases when the owner says the hub's landing is done.

## Status

| Piece | State | Branch / commits |
|---|---|---|
| N2 tack for every horse | **landed on mac/units** | b3eeaee1, 3b71e980 |
| F6 Templar heater shield | **landed on mac/units** | 598c7190 |
| N1 headgear for every look | in progress | `mac/units-n1` (pushed as WIP) |
| F5 unported loft armour features | in progress (18+ commits, most of the 30 features) | `mac/units-f5`, pushed when its review is done |

## N2: tack (done)

- The tack geometry does not depend on the horse's seed: of 1944 models the source builds (16 roster horse looks x every coat x
  12 seeds x both corners), none differs from a seedless one in tack or bard; seed and coat only change hair, corner only cloth
  colour. So the roster bake (`Viewer/Editor/Bake~/horsetack-roster.mjs`, imports `Tools~/horsetackbake.mjs` unchanged) writes 18
  seedless templates to `Viewer/Resources/hacs-horsetack-roster.bytes` (HHTK v2: per-vertex hair codes and corner colours), and
  `TackFile.Derive` applies a horse's coat, seed and corner. `HorseTackRenderer.ModelOf` still finds a pilot horse's own model first.
- units.tsv: horse cells with tack 2 of 175 before, 171 after (the 3 left are the robot dogs).
- The caparison (trapper) is now drawn for roster horses, at rest (no swing), as solid cloth in the rider's kit colour or the
  corner's, with a level hem.
- **For the hub:** bit rings and stirrup irons now use a dark matt iron instead of the polished armour steel, on every horse,
  so the pilot fights' irons change too, in the classic and official looks (G-COMMON says those captures stay; D54 allows an
  intended change). Revert `HorseTackRenderer`'s iron material for the parity looks if you want them untouched.
- Tests: `HorseTackRosterTests` (1752 roster horses resolve; pilots keep their own model; derived template equals a pilot's model;
  saddle, cloth, trapper sane), Viewer EditMode 476/476 before the last iron value change (re-run pending on merge).

## F6: heater shield (done)

`Viewer/Render/HeaterShield.cs`: the weapon bake kept only a painting's first fill, so the heater was an uncut grey board. It is
now cut to the heater outline from the baked mesh's size and curve, white with the Temple's red cross, dark rim and nails, oak
back. Applies to every heater (the source paints all heaters with the Temple's cross). Test: `HeaterShieldTests`.

## Notes on the brief

- N1 and N2 were written as bakes in `unity/Tools~` (the hub's folder). The Mac's bakes live in `Viewer/Editor/Bake~/` and only
  import the hub's bake code; nothing in `Tools~` was changed.
- `UnitSheets` labels its sheets with a Windows font path, and Homebrew's ffmpeg has no drawtext, so on the Mac the sheets are built
  by a small Python script from the cells (outside the repo). Cells and units.tsv are unaffected.
- `CONTENT-PACK.md` exists only on `unity-port/c-cut`, not on pilot-next or gv-units.

## Proof (sheets, on the Mac)

- Before: `~/Documents/unix_workspace/aw-logs/sheets-before/sheets/` (538 men, front and 3/4).
- N2/F6 after: `~/Documents/unix_workspace/aw-logs/n2/sheets-after3/sheets/` (31 horse groups).
