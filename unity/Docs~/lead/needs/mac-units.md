# Mac lane 1: unit looks (GV-UNITS follow-ups), in progress

The MacBook session's hand-over for lane 1, kept current as pieces land. Branch `mac/units`: the two gv-units commits
(UnitSheets, the helm head ball) and the Mac's work, rebased on `unity-port/pilot-next` 443a23da at each checkpoint so it never
drifts far from the hub.

## Status

| Piece | State | Branch / commits |
|---|---|---|
| N2 tack for every horse | **landed on mac/units** | b3eeaee1, 3b71e980 |
| F6 Templar heater shield | **landed on mac/units** | 598c7190 |
| N1 headgear for every look | in progress | `mac/units-n1` (pushed as WIP) |
| F5 unported loft armour features | **landed on mac/units** (19 commits; bare men 187 to 26 of 537 rows) | `F5 armour:` commits |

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
  saddle, cloth, trapper sane), Viewer EditMode 612/612 on the combined branch (pilot-next 443a23da + N2/F6 + F5).

## F6: heater shield (done)

`Viewer/Render/HeaterShield.cs`: the weapon bake kept only a painting's first fill, so the heater was an uncut grey board. It is
now cut to the heater outline from the baked mesh's size and curve, white with the Temple's red cross, dark rim and nails, oak
back. Applies to every heater (the source paints all heaters with the Temple's cross). Test: `HeaterShieldTests`.

## F5: armour features (done, 26 rows left)

- Ported from `src/loftbody.js` into `Viewer/Armour/Loft`, one commit per feature: paintFor's remaining patterns, laced scales,
  skirt steel bands, rigid breastplate (rigid like the harness shell), lamellar (do, kusazuri, sode, kote, haidate, suneate,
  collar), modern kits (riot, carrier, robots), tight fit, top/sleeve patterns and ribbed hems, trunks/mawashi/fall front,
  hoplomachus, straps/plates/discs/belt plaques, heraldry, slashes, hakama worn short, under-robe, fluted harness, joggers/socks.
- units.tsv: lofted armour 342 to 503 rows, bare 187 to 26; no row went from lofted to bare.
- **Armour tiles:** `gen-armourtex.mjs` (the hub's) bakes only the duel's 7 tiles, so lamellae, scale, brigandine, ironScale,
  munitionPlate, bifu and six more fell back to plain steel (Han and steppe lamellar looked like smooth shells). The Mac's
  `Viewer/Editor/Bake~/armourtex-mac.mjs` decodes the twelve (pixel-identical to the Windows decodes on the plate and kozane
  tiles) into `Resources/Armour` and updates tiles.json. Men who drew before (Ming brigandine, Koxinga, Mongol lamellar) now wear
  their proper tiles. The hub may prefer `gen-armourtex.mjs --all` instead; the two don't write the same files.
- Left (26 rows, 9 features): wrapped robe collar (10: ronin, sword saint, judo, taekwondo; needs the decal system port),
  then 2 rows each: hanging-belly apron and baseBelly (sumo), tailored cut, sohei sleeveFlare, jousting harness, corset cinch,
  coat over armour (Joan), ragTrousers.
- **For the hub:** two Unity runs of identical code differ on ~20 men by up to 6 vertices / 0.14% of the point sum, so the armour
  build or the record is not bit-deterministic run to run. Not traced; worth a look on the sim side (the record) if it matters.
- Tests: `ArmourFeatureTests` (each ported feature builds for its units: no NotSupported, faces, finite, sane bounds).
- Sheets: `~/Documents/unix_workspace/aw-logs/f5/sheets-after/sheets/` (63).

## Notes on the brief

- N1 and N2 were written as bakes in `unity/Tools~` (the hub's folder). The Mac's bakes live in `Viewer/Editor/Bake~/` and only
  import the hub's bake code; nothing in `Tools~` was changed.
- `UnitSheets` labels its sheets with a Windows font path, and Homebrew's ffmpeg has no drawtext, so on the Mac the sheets are built
  by a small Python script from the cells (outside the repo). Cells and units.tsv are unaffected.
- `CONTENT-PACK.md` exists only on `unity-port/c-cut`, not on pilot-next or gv-units.

## Proof (sheets, on the Mac)

- Before: `~/Documents/unix_workspace/aw-logs/sheets-before/sheets/` (538 men, front and 3/4).
- N2/F6 after: `~/Documents/unix_workspace/aw-logs/n2/sheets-after3/sheets/` (31 horse groups).
