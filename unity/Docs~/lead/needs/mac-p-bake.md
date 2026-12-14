# For the MacBook: the place baker's contract (P-BAKE-R, PARITY D57)

The format is `unity/Docs~/lead/BAKED-PLACE.md`; section 8 is addressed to you. The sim's reader is
`unity/Assets/Hacs/Sim/Core/Content/Places/BakedPlace*.cs` (Hacs.Content): it is the authority where the note and the code differ.

## What to build

An editor baker that turns an authored place scene (L0's `PlaceAuthored` root: `Land` = `PlaceAuthoredLand`, `Placed` = the dropped
prefabs) into `unity/Assets/StreamingAssets/Content/places/<key>.json` (and, for a large land, chunk files `places/<key>/*.json`), each
with a `.meta` of a fresh guid. `<key>` = `BakedPlace.KeyOf(placeName)` (capitals become `-` and the small letter).

## Done when

1. `BakedPlace.Read(DataFolder.Content(), key)` loads the file and `ArenaOf(floor, tables.Config)` makes every floor (the reader is
   strict: an unknown key, a wrong corner count, a broken chunk edge fail by name).
2. Baking the same scene twice writes the same bytes (build a `BakedPlace` and call `Write(folder)`: the C# writer is the canonical text).
3. Read, write, read is the same text (`Tests/Places/BakedPlaceTests.cs` runs this on every file in `places/`;
   a new file is picked up by itself).

## The rules (BAKED-PLACE.md section 8, short)

- Write: the floors as authored (`at`, `halfX`, `halfZ`), the land as height fields in metres from the Terrain tiles (chunks past about
  513 x 513 corners), solids from colliders (slab, wall; ramp, stairs, field from marker components), `style` from the prefab's tag,
  soft ground and `surface` from the designer's markers, values copied as written.
- Frame: sim (x, y, z) = Unity (x, y, z); a transform's Euler y in degrees x pi / 180 is the solid's `yaw`; place-level parts in the
  scene's frame, each floor's `at` its middle there.
- Never decide: a gameplay or tuning number (softness, footing, friction, damage, speed, spawns), a floor from the scene's bounds, a look
  value (materials, light, plants, weather stay in the viewer's data), a key the format does not name, the terrain grid's cell or margin.

## Not yet (ask the lead, do not work round)

Walls, stakes, ditches, breaches, ladders and gatehouses as place data; spawn and start areas; a per-cell ground-kind map; the game
reading a baked place in place of its hand tables (the family lanes wire each place). BAKED-PLACE.md section 9.

---

# The Mac's report (lane 3, P-BAKE, branch mac/p-bake, 2026-12-13)

## Done

- **Markers** (`unity/Assets/Hacs/Viewer/Place/Bake/`, runtime, namespace `Hacs.Viewer`): `BakePlace` (root: the place's name, `surface`,
  `sea`), `BakeFloor` (a fought floor: name, half sizes, the six flags, `drop`, `ride`; its middle is its position), `BakeHeightField` (an
  exact height field, for land that must keep its doubles, e.g. an imported lie), `BakeSoft` (mud and water, every number typed by the
  designer), `BakeSolid` (what a BoxCollider is: kind, a ramp's ends, a stair's steps, a field's heights, `id`, `style`, and optional
  source numbers), `BakeLookOnly` (a subtree the sim never meets).
- **The baker** (`unity/Assets/Hacs/Viewer/Showcase/Places/Editor/PlaceBaker.cs`): menu `Hacs/Places/Bake the open place scene`, batch
  `-executeMethod Hacs.Viewer.Showcase.Places.Editor.PlaceBaker.BakeFromArgs -placeScenes a.unity,b.unity [-placeOut dir]`. It reads a scene's
  one root (BakePlace or PlaceAuthored), walks the hierarchy in order, writes a JSON tree, reads it with the sim's own `BakedPlace.Parse`,
  makes every floor with `ArenaOf` (createTerrain's checks), and writes with `BakedPlace.Write` (the canonical text). Files under Assets are
  imported, so each new one gets a `.meta` with a fresh guid; chunk files of an earlier bake it no longer has are removed.
  - Terrains: one place-level field each, at the heightmap's own resolution; `GetHeights` read as `[z, x]`; the position is the corner;
    heights = sample x size.y + the Terrain's y. A field past 513 x 513 corners is written in 256-cell chunk files.
  - BoxColliders: centre = `TransformPoint(center)`, length and width = `size` x `lossyScale`, bottom and top from the world box; a box
    with no BakeSolid is a wall. Upright only. A non-box collider is refused by name (mark it BakeLookOnly if bodies pass through it).
    Triggers and TerrainColliders are skipped.
  - PlaceAuthored roots: no BakeFloor means one floor `main` at the root's middle with the land's `HalfX`, `HalfZ`; the far Terrain is the
    backdrop and is not baked.
- **Proof scenes** (`unity/Assets/Hacs/Viewer/Showcase/Places/BakeScenes/{field,sarhu,pyongyangtown}.unity`, made by
  `PlaceBakeScenes`, menu `Hacs/Places/Stand the proof bake scenes`): the field's floor with the viewer's lie as a BakeHeightField; Sarhu's
  floor with the level's mud as a BakeSoft; Pyongyang's town as 931 boxes under `Placed` (drawn as the viewer draws the sim), the floor at
  PY_TOWN_FIGHT.at. Data only: the look is mac/flagship's.
- **Tests** (`unity/Assets/Hacs/Viewer/Showcase/Places/Tests/PlaceBakerTests.cs`): see Proof.

## Proof

Viewer EditMode, batch, -nographics, Unity 6000.6.12f1, `-testFilter '^Hacs\.Viewer'`: 0 error CS. Full run after the last change: 649 tests, 648 passed, 1 failed: LivePlayTests.The_key_session_through_the_Unity_path (748 steps of 752: it drives the Node sim in real time, and the Mac had three Unitys running); it passed in the first full run and alone after (5 of 5). The 14 PlaceBakerTests pass.

| Place (level) | Scene | What the scene holds | Bake | Against the hand-built floor |
|---|---|---|---|---|
| field (thirty) | `BakeScenes/field.unity` | floor `main` 22.25 x 9, camps false; the viewer's lie (Land/EnvLie, 49 x 22 cells) as the floor's own BakeHeightField | `places/field.json` byte for byte | the committed file's floor by value (SameFloor), which the hub's BakedPlaceTests prove is world 0's floor of `thirty` (worldHash a2f979d8, 60 steps 45257375) |
| sarhu (byeokjegwan) | `BakeScenes/sarhu.unity` | floor 24 x 14 and its mud (BakeSoft) from the level's arena in scenarios.json | `places/sarhu.json` byte for byte | the same, by the hub's proof (d053e0d1, 06302dd3) |
| pyongyangtown (pyongyang) | `BakeScenes/pyongyangtown.unity` | floor 26 x 15 at PY_TOWN_FIGHT.at [60, 0]; 931 BoxColliders under Placed, drawn with z turned over | `places/pyongyangtown.json` byte for byte; 931 of 931 boxes within float rounding of their source numbers | SameFloor null against the committed file, and against the hand-built town directly (`new Arena { HalfX 26, HalfZ 15, Terrain = PyongyangTown.TownTerrain(config) }`): every compiled solid and the grid by their bits |

- The batch bake (`PlaceBaker.BakeFromArgs` over the three scenes) rewrote the three pack files with no change (git shows none).
- The town from its boxes alone (source numbers off): every at, size, bottom and top within 1e-4 m + 1e-6 of the number of the
  source's (worst 1.3e-4 m: a 507.6 m wall turned a quarter, whose lossyScale is a few float steps off), every yaw within 1e-5 rad.
  So the boxes are the town; the source numbers only restore the doubles a float transform cannot hold.
- Unity's slips, each a test: a Terrain read `[z, x]` from its corner with z turned over (a 33 x 33 tile, the root moved); a 65 x 65 tile
  in 16-cell chunk files read back by the reader; chunks of an earlier bake removed from a disk folder; a box's world centre and
  size x lossyScale under a scaled parent; an Euler y of 90 degrees meeting the sim along +z; a sphere collider refused unless look-only;
  a moved box baked from the box; a floor's own soft ground relative to the floor; a place with no floor refused.

## How to bake a place

1. Open or make the place's scene. Its root holds `BakePlace` (set `Place` to the game's name, e.g. `coastFort`, and `Surface`), or is
   the `PlaceAuthored` root PlaceAuthoring stood.
2. Add a child with `BakeFloor` for each fought floor (name, half sizes, flags), placed at the floor's middle. Floors are typed, never
   taken from the scene's bounds. The first in the hierarchy is the default.
3. Land: paint the Terrain(s) under the root (outside the floors). A backdrop Terrain the sim should not read gets `BakeLookOnly`.
4. Solids: give walls, roofs, platforms BoxColliders (upright). Add `BakeSolid` to say slab, ramp (`From`, `To`), stairs (`From`, `Steps`,
   `Rise`), field or ceiling, and `Style` (`flags`, `cobble`, `boards`, `grass`, `fence` ...). Dressing whose colliders are not walls: put
   it under a `BakeLookOnly` object.
5. Soft ground: a `BakeSoft` (under a floor for that floor only) with the numbers from the level or the sim's preset. Never invent them.
6. Bake: `Hacs/Places/Bake the open place scene`, or the batch line above. Check the log line (floors, fields, solids) and run the
   Viewer EditMode tests and the hub's `BakedPlaceTests` (every file in `places/` is read, written, read).

## The frame: a correction to BAKED-PLACE.md section 3 (please fix the note)

Section 3 says "the sim's (x, y, z) is Unity's (x, y, z) as the viewer draws it (no flip)". The viewer draws the sim's (x, y, z) at
Unity's **(x, y, -z)**: LandMeshes, PlaceView (`-(float)p.Pz`), the bodies, horses and weapons all turn z over once (the source's axes are
right handed). A baker that took the scene's z as the sim's would put every wall on the other side of the floor from where the player
sees it. So the baker turns the scene back into the sim's frame, and the file stays exactly the format:

- the sim's z = minus the scene's z (relative to the root); a floor's `at` and its own parts likewise;
- a solid's yaw = `atan2(right.z, right.x)` of its transform: an Euler y of θ degrees is a yaw of **-θ π / 180** (not +θ as section 8 says);
- a Terrain's sim row j is its heightmap's row `nv - j` (still `[z, x]`), its middle's sim z = -(corner.z + size.z / 2).

The proof proves it: the town drawn as the viewer draws the sim bakes to the hand-built town by value. No format change; only the note's
sentence and the yaw line in section 8 are wrong.

## Hub needs

| Need | From | Why |
|---|---|---|
| Fix BAKED-PLACE.md section 3 ("no flip") and section 8's yaw line | the lead | The viewer turns z over; see above. The baker follows the viewer. |
| A floor's fought size in the place's data, or a rule the editor can read | the lead, the modes | The field's proof floor is 22.25 x 9 because createSim widens `thirty`'s 16 x 9 for its armies; a person authoring a floor cannot know that number. Today it is typed from needs/p-bake-r.md. |
| A sim-owned soft-ground preset table (mud, ford, paddy) | the sim lane | So a designer picks "mud" and the baker copies the preset, instead of retyping a level's numbers. |
| Non-box solids (capsule, mesh) | the lead | v1 solids are boxes, ramps, stairs, fields; asset-store prefabs bring other colliders. The baker refuses them by name today. |
| The wiring (a level reading its baked floor) | the family lanes | Nothing in the game reads `places/` yet (BAKED-PLACE.md section 9). |

## Which places next

1. **coastFort / hospitallerFort / sengoku** (forts and towns with walls): rebuilt in the editor with ProBuilder or kit prefabs and
   BoxColliders; they need the lead's answer on walls-as-place-data (section 9) for the battle walls.
2. **agincourt**: its `.hland` field as a Terrain or a BakeHeightField (place-level ground).
3. **plain, meadow, mobei, catalaunian, carrhae, cajamarca**: open fields; a floor plus the authored near Terrain (PlaceAuthoring) is a
   whole bake. Their floor sizes need the row above.
4. **canaltown, jiangnan, pearlRiver**: water as soft ground (preset row above) and boardwalk slabs.

## Batch 2 (2026-12-13): 24 places as their duel floors

**What a duel floor is.** The floor a custom duel at the place fights on: sim.js createSim hands `PLACE_ARENAS[place]` (PlaceArenas.Of) to
createWorld, which lays the place's lie under it (arenaOnItsGround). The T0 land file seam (WorldOptions.PlaceLand) is not asked: the game
does not ask it, and the hub keeps `.hland` land outside the format (agincourt's land is waiting). A first cut baked agincourt on its land
file (5.3 MB); it was re-baked on the game's own path (its lie lays nothing under 50 x 11.5: a floor only). `PlaceBakeScenes.HandBuilt(place)` makes exactly that (`Sim.CreateWorld` with no men: the floor is made before a man
is placed) and is the reference of every parity check.

**How each was made.** `PlaceBakeScenes.BuildAndBakeFromArgs -placeKeys ...` stands each scene from the hand-built floor (a BakeFloor typed
with its half sizes, flags and drop; its ground as an exact BakeHeightField: the lie as the floor's own, made for that floor's size;
) and bakes it into `Content/places/`. Scenes: `Viewer/Showcase/Places/BakeScenes/<place>.unity`.

**New pack files (24, each with a fresh .meta):** agincourt, meadow, plain, mobei, catalaunian, carrhae, cajamarca, cerignola, lastgate,
edo-mansion, coast-village, town, colosseum, stage, dunnottar, ring, stadium, subway, jiangnan, pearl-river, port, coast-fort,
hospitaller-fort, sengoku (`places/<key>.json`). Six hold land: meadow, mobei, catalaunian, carrhae, pearl-river, sengoku (their lie). The other eighteen are a floor
only: their lie lays nothing (no near rolls), or the floor is the ring (stadium too) or has no lie (subway's drop, stage, dunnottar, port).

**Parity (PlaceBakerTests, batch, -nographics): 62 tests, 44 passed, 0 failed, 18 skipped.**
- `ADuelPlaceBakesToItsHandBuiltFloor` x 24: the scene bakes to the committed file byte for byte, and both the committed file's floor and
  the bake's are the hand-built duel floor by value (SameFloor: every number by its bits). All 24 pass.
- `TheViewersLieIsTheSimsGround` x 24: where the viewer has the place's land (Land/LandPlaces), its own lie is the sim's ground to the bit
  (at, size, cells, heights, base). Passes for meadow, mobei, catalaunian, carrhae, pearlRiver, sengoku; the 18 others are skipped
  (no ground, or no viewer land).
- The first batch's 14 tests still pass.

**Skipped, with the reason:**
- canaltown, pyongyang: PLACE_ARENAS gives them `own`, and PlaceArenas.Of refuses it (NotPorted), so there is no hand-built duel floor to
  reproduce. pyongyang's level floor is the town's (pyongyangtown, baked); canaltown needs the `own` question settled first.
- field, sarhu, pyongyangtown: kept as the hub's level-floor files (thirty, byeokjegwan, pyongyang). Their duel floor (field's 45 x 30,
  sarhu's 30 x 20) would be a second floor in the same file, which changes the bytes the hub's BakedPlaceTests check against its exporter;
  add it when the hub's test allows a place with more than its proof floor.

**The forts (coastFort, hospitallerFort, sengoku): walls.** Baked here as their duel floors, which hold no walls: the sim's duel path at
these places has no solids and no works. Their walls in the sim are the levels' fieldworks (`works.walls`: rhodes and malta at
hospitallerFort with placeDraws and breach, nagashino at sengoku with soft ground; also pavia at the field and agincourt's walls and
stakes); coastFort has none at all. The v1 format holds no `works.walls` (BakedPlaceExport refuses it), and baking those walls as
solids would give a different floor from the hand-built one (walls are not createTerrain solids), so no parity proof is possible that
way. To bake the fort walls with the same proof, the hub needs one of:
1. a v2 key for fieldworks walls (and placeDraws, breach, stakes, ditches) on a floor, copied as the level holds them; or
2. the engine reading fort walls as solids, so that the hand-built floor is solids too (the walls' owner's change).
Until then the walls stay level data and the baked fort is its open duel floor.

| Need | From | Why |
|---|---|---|
| A v2 key for `works.walls` (and placeDraws, breach, stakes, ditches), or walls as solids in the engine | the hub (walls-as-place-data, D57) | The fort walls are levels' works today; v1 cannot hold them, and as solids they are not the hand-built floor. |
| A place file with more than its proof floor (field's and sarhu's duel floors) | the hub's BakedPlaceTests | The test holds each proof file equal to its exporter's one-floor text. |
| `own` places (canaltown) | the hub | No duel floor to reproduce. |

**Test totals (batch 2).** Full Viewer EditMode run plus the hub's BakedPlaceTests (`-testFilter '^Hacs\.Viewer|BakedPlaceTests'`): 733 tests,
714 passed, 18 skipped (the lie cross-checks with nothing to check), 1 failed: PlaceLandTests.TwoPlacesWithOtherNumbersHaveOtherHeights
ColoursAndLayers by its 180 s timeout (191 s; it took 167 s and 160 s in the two earlier full runs, so it sits on the line under load; not
touched here). The hub's BakedPlaceTests: 36 of 36, including read-write-read on all 27 pack files. After agincourt's re-bake:
PlaceBakerTests + PlaceLandTests + BakedPlaceTests, 100 tests, 81 passed, 18 skipped, the same timeout failure (188 s).

## Batch 3 (2026-12-13): P-WIRE merged (w3h-candidate @b51fd205), levels wired

Merged `origin/unity-port/w3h-candidate` (merge, no rebase). Done:

- PlaceBaker reads its text with `Data.ParseJson` and the pack folder (a preset reads tables/softground.json there).
- Floors sized by `Scenarios.FoughtSize(level)`: the field (`thirty`, 22.25 x 9) and Sarhu (`byeokjegwan`) scenes take their size from it; both
  bake to the same bytes as before.
- The two v2 tests run (no Ignore): a preset writes `{"preset", "x", "z"}` as version 2 and reads back as the sim's own numbers; an upright
  CapsuleCollider writes a capsule.
- PlaceLandTests: one case per place pair, each place's land made once (18-37 s a case under load, was 160-191 s for the five).
- **Levels wired** (tables/bakedfloors.json, 20 lines added after the hub's three): each place's scene holds `main` (the duel floor) and one
  floor per level fought there at its fought size, named by the first level of that floor; a level whose floor equals one already there by
  value shares it. legion, otumba (plain); mobei, ainJalut, tumu (mobei, one floor); catalaunian; carrhae, hattin (carrhae, one floor);
  cajamarca (main); ronin47 (edoMansion); rebellion (town); pride (stadium); subway (main); wokou (jiangnan); canton, sanyuanli
  (pearlRiver); port; zeelandia (coastFort); sekigahara, shiroyama (sengoku). Twelve place files gained floors; the rest kept their bytes.
- Proof (PlaceBakerTests, Viewer side; the hub's BakedWiringTests hard-codes its three levels): for each of the 20, the floor is the fought
  size, the game's Scenarios with `BakedFloors.Load()` answers the baked floor's own object, it is the hand-built floor by value
  (SameFloor), and the level's men on it have the hand-built world's worldHash at world 0 and after each of 10 think-then-step steps.
  `EveryLevelFoughtAtABakedDuelPlaceIsWired` holds the table to the scenes. BakedWiringTests 14/14 with the new lines (its fought-size
  test walks every named level).

Not done, and why (each needs a hub call; nothing worked round):

- **Walled levels: rhodes, malta (hospitallerFort), nagashino (sengoku), pavia (field), agincourt.** Their works are fieldworks walls
  (polylines with height, kind, gaps, cover, screen), and rhodes/malta also `placeDraws` and `breach`, agincourt `stakes`. FieldWorks makes
  those into its own wall pieces (Physics/FieldWorks.cs), which bodies meet in their own way; a box solid in the terrain is another object, so
  a wall baked as solids cannot give the hand-built world's hashes, and `Scenarios.ArenaOf` hands a baked floor over whole, dropping the
  level's works. And BakedWiringTests.ALevelNotNamedKeepsItsTables asserts agincourt is not named. Two ways on, the hub's call: (a) a v3
  key `walls` (and `stakes`, `breach`, `placeDraws`) holding the fieldworks lines as they are, read into `Arena.Works`; or (b) the seam
  keeps the level's own works and lays them on the baked floor (ground and soft from the place, walls from the level). The Mac bakes
  either the day it lands.
- **cerignola, qiJiguang**: ditches (not in any format version).
- **pavia, nanjing, mohi (field) and the sarhu level (sarhu)**: adding a floor changes field.json and sarhu.json, which BakedPlaceTests
  holds to the exporter's text of `main` alone. A hub change to that test (compare floor `main`, or export every floor) frees them.
- **canaltown**: its ground (CUSTOM_BATTLE.maps.canaltown, places/canaltown.js CANAL_TOWN.court) is not ported in the sim (CustomBattle
  throws NotPorted); no level is fought there. **pyongyang** (the custom battle's Walls of Pyongyang): walls, ditches and ladders; the
  `pyongyang` level itself fights at pyongyangtown, already wired.
- A hub test note: BakedPlaceTests.ReadWriteReadIsTheSameTextAndData parses the written text with `Data.Parse` (v1 only); a v2 place
  file in the pack would fail there. None is committed yet.

How to redo: `-executeMethod Hacs.Viewer.Showcase.Places.Editor.PlaceBakeScenes.BuildAndBakeFromArgs -placeKeys <keys> -placeForce
-placeWire` stands the scenes, bakes them, rewrites bakedfloors.json (the lines already there kept first) and logs the levels waiting.

## Batch 4 (2026-12-13): walled and ditched levels, field and Sarhu levels (on w3j)

Merged w3j-candidate @97183fb8 (P-WORKS) and pilot-next @7b3711af (merges only). Baked at `Scenarios.FoughtSize`, ground and soft only (the
level's own works are laid over by P-WORKS), and wired in tables/bakedfloors.json (pack writer's layout):

- field: pavia (30 x 14), nanjing (35.5 x 15), mohi (60 x 38); sarhu: the `sarhu` level (34.25 x 15).
- agincourt (50 x 11.5, its soft ground as `ploughed-mud`; FoughtSize is 50 x 11.5, not the ~103.75 estimated); hospitallerFort: rhodes
  (25 x 10), malta sharing it; sengoku: nagashino (34 x 12, its ford as `ford`); jiangnan: qiJiguang sharing wokou's floor (18 x 9).
- cerignola: its floor is `main` (32 x 11), baked but held unwired (`PlaceBakeScenes.Unwired`), as BakedWiringTests pins it unnamed.
- A soft area is written by its preset's name where a SoftPresets preset over the same extent equals it by value (agincourt.json and
  sengoku.json are now version 2); Sarhu's `main` keeps its numbers (the hub's export of it).
- PlaceBakerTests.AWiredLevelFightsAsOnItsHandBuiltFloor covers all 29 levels wired beyond the hub's three: the floor is the fought size; the
  game's arena (`Scenarios.ArenaOf`, the level's works laid over) is the hand-built floor by value (one object where the level has no works);
  worldHash equal at world 0 and after 10 think-then-step steps.

Tests (filter `Hacs\.Viewer|BakedPlaceTests|BakedWiringTests|ContentPackTests`, before the pilot-next merge): 872, 853 passed, 18 skipped,
1 failed: **BakedPlaceTests.AFieldInChunkFilesReadsBackTheSame** (hub's test). It cuts field.json's `main` ground into chunks and asserts the
written file holds no `"heights"`; with pavia, nanjing and mohi named at the field (as asked), their own ground is still inline. Field's
floors cannot be chunked in the pack without breaking TheBakedFloorFightsAsTheHandBuilt (the exporter writes them inline), so the fix is the
hub's: chunk every floor's ground in that test, or check `main`'s text only.
