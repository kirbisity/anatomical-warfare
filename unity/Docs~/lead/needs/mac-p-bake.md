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
