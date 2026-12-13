# Mac lane 1: unit looks (GV-UNITS follow-ups), in progress

The MacBook session's hand-over for lane 1, kept current as pieces land. Branch `mac/units`: the two gv-units commits
(UnitSheets, the helm head ball) and the Mac's work, rebased on `unity-port/pilot-next` 443a23da at each checkpoint so it never
drifts far from the hub.

## Status

| Piece | State | Branch / commits |
|---|---|---|
| N2 tack for every horse | **landed on mac/units** | 38b9504d, 26a7e97a |
| F6 Templar heater shield | **landed on mac/units** | 086183dc |
| N1 headgear for every look | **landed on mac/units** (G1 ellipsoid 463 to 0 of 537 rows) | `GV-UNITS N1` commits |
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
  saddle, cloth, trapper sane), Viewer EditMode 617/617 on the combined branch (pilot-next 443a23da + N2/F6 + F5 + N1).

## F6: heater shield (done)

`Viewer/Render/HeaterShield.cs`: the weapon bake kept only a painting's first fill, so the heater was an uncut grey board. It is
now cut to the heater outline from the baked mesh's size and curve, white with the Temple's red cross, dark rim and nails, oak
back. Applies to every heater (the source paints all heaters with the Temple's cross). Test: `HeaterShieldTests`.

## N1: headgear for every look (done)

- `Viewer/Editor/Bake~/helmlooks.mjs` imports `Tools~/helmetbake.mjs` and the page's builders unchanged, walks every
  `customUnitsOf` unit (40 men each, plain and in every ARMY_THEMES theme: 766k men, 209 looks) and bakes by look, not by man:
  `look=<kind>.<design>` (his own kit's or outfit.helm's head) and `prop=<accessory>@<kind>.<design>` (a head prop). Themes only
  change colours (checked), so colour is a parameter: each colour role (head.<path>, armor.color, armor.gold, top.color, corner)
  is probed at two values and each vertex stores both ends. New files `Resources/hacs-helmlooks.bytes` (17.4 MB),
  `hacs-helmlooks-sheets.bytes` (6.9 MB, the 13 helmet sheets the looks wear that `hacs-helmsheets.bytes` lacks: German
  sallet, cabasset, gladiator helms, close helmet, hounskull, somen, Kipchak mask) and a paint file; `hacs-helmets.bytes` (the
  replays') untouched. Deterministic.
- Viewer: `Viewer/Head/HelmetLooks.cs` derives a man's look keys and colours from his recorded DressInputs; `HelmetDresser` uses
  the look only when neither his replay key nor his crowd template's is baked, scaled to his head; full men get HelmetFit.
  The helm ellipsoid and the closed-helm head ball draw only where no piece exists.
- units.tsv helmet column: G1 ellipsoid 463 to 0, baked look 0 to 476, none 66 to 53 (bare heads), 8 blank (`optimal`, not
  makeable in C#).
- Left: riot visors (helmetbake can't carry translucent materials; a viewer visor later); `ironMan.2`'s finish doesn't follow a
  theme; the nose pokes slightly through the German sallet's bevor; file size could shrink by deduplicating shared geometry.
- Rerun the bake when kits change (`node .../Bake~/helmlooks.mjs`, ~2.5 min); `HelmetLooksTests` fails if a look is missing.
- Tests: `HelmetLooksTests` (5,652 custom men resolve; pieces sane; sheets exist; colours paint; replays unchanged).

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

## Lane 1 final proof (all four pieces together, mac/units a1298d8e)

Full UnitSheets run of every custom-battle unit, front and 3/4, 537 rows, 63 sheets:
`~/Documents/unix_workspace/aw-logs/sheets-lane1/sheets/` (units.tsv beside it).

| units.tsv | before (gv-units d1fa62c7) | after |
|---|---|---|
| armour lofted / bare | 342 / 187 | 511 / 26 |
| helmet: G1 ellipsoid / baked / none | 463 / 0 / 66 | 0 / 484 / 53 |
| horse tack baked / not | 2 / 175 | 174 / 3 (robot dogs) |

The 26 bare rows (13 units, foot and horse): ronin x3, sword saint, judo, taekwondo (wrapped robe collar: the decal port);
Joan (coat over armour), Lady Ashford (corset cinch), Lord Ashford (tailored cut), Maximilian (jousting harness), sohei
(sleeveFlare), sumo and scissor (hanging belly), starved (ragTrousers).

## Proof (sheets, on the Mac)

- Before: `~/Documents/unix_workspace/aw-logs/sheets-before/sheets/` (538 men, front and 3/4).
- N2/F6 after: `~/Documents/unix_workspace/aw-logs/n2/sheets-after3/sheets/` (31 horse groups).
