# Engine architecture: RACE, the C# core as a reusable engine

Engine director, 2026-12-06, on pilot `77151f2e`. The user: after HACS a new game is built on this core, so it must be
"as reusable and modular as possible". This document decides the split; `Assets/Hacs/Sim/Tests/EngineArchitectureTests.cs`
enforces it. It replaces the "Assemblies" table of `CORE-SEAMS.md`; everything else there, in `ENGINE-DESIGN.md` and in
`PARITY.md` stands. Behaviour is the source's, exactly (D30): nothing here changes a number.

**The engine is RACE** (Realistic Anatomical Combat Engine; the owner, 2026-12-06:
`ai-toolkit-kb/knowledge/projects/race-face-engines/intent.md`). A second core, FACE (Fast Anatomical Combat Engine: no
gore, the same skeleton, weight and momentum), comes later and is not built now. A game moves to FACE with its content by
swapping only the solver and the harm part of the mechanisms; the skiing simulator takes RACE's foundation, rig and
solver without combat. Section 9 holds what that asks of RACE. Sections 1 to 8 are the port's plan and stand.

**The five decisions**

1. **Three levels, one direction: game -> content -> engine.** The engine is mechanisms and the types they read. Content
   is one game's data: its roster, kits, peoples, battles. The game is its modes and its boundary (`sim.js`).
2. **The engine stays one assembly through parity** (slice K3 of section 9 splits it afterwards, at a stated cost). Its state is one object graph that every mechanism shares (ENGINE-DESIGN decision
   1, the census), so mechanisms are not separately linkable and the map does not pretend they are. Modularity inside
   the engine is folders, the step table and narrow public surfaces. The hard boundaries are below it (Foundation) and
   above it (content, game).
3. **Content reaches the engine three ways only:** spec types, registries and roles, all read from a data pack.
4. **Mechanisms select on capability, never on a key.** `spec.Shot != null`, `spec.Robot == true`, `style.Net != null`:
   yes. `key == "matchlock"`: no. The source already works this way almost everywhere; the exceptions are listed below.
5. **Parity first, then the seam.** Where the source mixes engine and content, the port copies it exactly and the spot
   goes on the test's baseline; a seam slice then moves the same lookup behind a role or into data, goldens byte-equal.

## 1. Module map

Target assemblies (an asmdef each, and a project of the same name in `unity/dotnet-sim`):

| Assembly | Folder (target) | References | Owns |
|---|---|---|---|
| `Hacs.Sim.Foundation` | `Sim/Foundation/` | nothing | JS number and collection semantics (`Js`, `JsMath`, `OrderedMap`, `OrderedSet`), `Rng`, `Fnv`, the JSON reader (`Data`), `JsValue`, the table records (`TableRecord`, `TableMap`, `TableRead`, `TableLinks`). Knows nothing of combat. |
| `Hacs.Sim` (the engine) | `Sim/Core/` | Foundation | State, step and codec; body; gear and armour mechanics with their spec types; mounts; the physics; the AI and command machinery. |
| `Hacs.Content` | `Sim/Content/` | engine, Foundation | HACS's pack: the data files, the peoples, the cast, the scenarios, ratings and matchups, and `HacsPack` that hands them to `Tables.Load`. |
| `Hacs.Game` | `Sim/Game/` | content, engine, Foundation | The `sim.js` boundary (createSim, stepSim, recorder, replay) and the modes: level mode, the Last Gate, the custom battle, story staging. |

The viewer and the menu sit above and are not this document's. Until slice R5 all four live in the one assembly
`Hacs.Sim` as folders of `Sim/Core/`, and the tests hold the same lines by folder and namespace.

The engine's modules (folders of `Sim/Core/`; namespace in brackets):

| Module | Owns | Source |
|---|---|---|
| `Foundation/`, `Records/` | as above (`Hacs.Sim.Foundation`; Records is in `Hacs.Sim` until R6) | physics.js:121 RNG, exportdata encoding |
| `Engine/` (`Hacs.Sim.Engine`) | `World`, `Fighter`, `SimEvent` (generated from the census), `Tables`, `EngineState`, `MemoTables`, `Stepping` (the step table), the snapshot codec and diff, `Sim` (the entry points) | physics.js createWorld, step, advance; simsnapshot.js |
| `Body/` (`Hacs.Sim.Body`) | the body model, pose, joints, physiology, aging, maiming | body.js, pose.js, joints.js, physiology.js, aging.js, maiming.js |
| `Armour/`, `Gear/` | coverage and armour kinds; weapons, outfits and loadout: their functions and spec types (`WeaponSpec`, `WeaponShot`, `ShieldSpec`, `OutfitSpec`) | coverage.js, armourkinds.js, weapons.js, outfits.js, loadout.js |
| `Moves/` (root files today) | `MoveSpec`, `StyleSpec`, the move functions | moves.js |
| `Horses/` | mounts: breeds, barding, the legged machine mount | horses.js, robotdogs.js |
| `Physics/` (`Hacs.Sim.Physics`) | config; solver (motors, constraints, ground, roots, feet, gait, balance); contacts and wounds; down and up (rising, grappling, dive roll); missiles (ranged, ballistics, thrown, net, whip, artillery, suppression, cover); field (terrain, works, ladders, ground plan, walk field, brush, flame); mounted | physics.js, physics/*.js, crowdgrid.js, tableduel.js |
| `AI/` (`Hacs.Sim.AI`) | the think, fear map, move fit, finisher, parry; command, formation, doctrine, generals, riding | ai.js, movefit.js, fearmap.js, command.js, formation.js, doctrine.js, battlegeneral.js, riding.js |
| `Content/` (`Hacs.Content`) | content, until R5 moves the folder out | peoples.js, cast.js, scenarios.js, ratings.js, matchups.js, roster.js |
| `Game/` (`Hacs.Game`) | the game, until R5 moves the folder out | sim.js, lastgate.js, levelmode/, custombattle.js, muster.js |

A table of a mechanism's own numbers (`WORLD`, `GUN`, `ARROW`, `AI`, `DOCTRINE`, `BLADES`) is the engine's: its class is
the engine's and its values are the engine's defaults. Materials, body parts and armour kinds are the mechanisms'
vocabulary. `MOVES`, `DEFENCES` (the user, 2026-12-06: as much as each game's data defines, unless that costs
performance; slice S5), `WEAPONS`, `SHIELDS`, `THROWABLES`, `OUTFITS`, `HEADGEAR`, `FACTIONS`, `STYLES`, `HORSES`,
`PEOPLES`, presets, the roster, the scenarios and the places are a game's.

## 2. Dependency rules

1. References point down: `Hacs.Game` -> `Hacs.Content` -> `Hacs.Sim` -> `Hacs.Sim.Foundation`. Never up, never to the
   viewer, the menu or Unity (`noEngineReferences: true`).
2. No engine file names the `Hacs.Content` or `Hacs.Game` namespace or a type declared there. Content does not name the
   game.
3. No engine code holds a content key: not as a string, not as a named member (`t.Weapons.Matchlock`).
4. No static holds state. In the engine: the existing rule (const, or readonly holding an immutable value). In content
   and game code: const, or a readonly number or string. Tables are built by `Load` and live on `Tables`; a fight's
   state lives on `World`; a mode's state lives on `World` too (as `world.stage`, `world.lastGate` do in the source).
5. Foundation names no other module.
6. `internal` by default. A module's public surface is what another module or the game calls.
7. Inside the engine the modules form the source's cycle (state, body, gear, physics) and no rule forbids it. What is
   forbidden is a new folder outside the map and a new file at `Core/`'s root.

## 3. The content seam

**Spec types.** A spec type is the engine's statement of what a mechanism reads of an item: `WeaponSpec`, `WeaponShot`,
`OutfitSpec`, `StyleSpec`, `HorseBreed`, `PeopleSpec`, `BodyInputs`, `GunPieceSpec`. They are the generated `TableRecord`
classes; a key the class does not bind is a load error. A new game's item fills the same fields. A new field means a
mechanism reads something new, which is an engine change and is meant to be.

**Registries.** A game's items come as `TableMap<TSpec>` on `Tables` (`Tables.Weapons.Weapons`, `.Shields`,
`.Outfits.Outfits`, `.Moves.Styles`, `.Horses.Horses`). The engine looks an item up only by a key that data gave it: a
fighter's inputs, a field of another spec, an order.

**Roles.** Where a mechanism needs one particular item or a set of them, the engine declares a role and the pack binds
it: `Roles.ReferenceShot`, `Roles.FallbackStyle`, `Roles.FallbackBreed`, `Roles.Horseless`. A role is a typed, readonly
member of `Tables.Roles`, read from the pack's `roles.json` as a path into its registries. A number keyed by a game's
items (cold kept by an outfit, a climate by a place) is a `TableMap` in the pack, never a `switch` in code.

**The data source.** `Tables.Load(Func<string, string> readData)` is the one entry: it asks for files by name and the
caller decides where they come from. A pack is a folder with a `manifest.json` (as `Sim/Data/` is today), the engine's
parameter files (`physics-config.json`, a game may ship its own copy) and the game's registries and roles. Today part of
the data is compiled into the engine as C# strings (`const string Json` in nine `.g.cs`); slice S3 moves it to the pack.

**A new mechanism** is an engine slice: its spec fields (absent on items that lack it), its state on `Fighter` or
`World` in a partial file of its own, its phase in `Stepping` (one enum member, one method), its parameter table on
`Tables`, its events. By the intent it must serve more than one item or era, or be proved first.

**A new weapon kind that reuses mechanisms** is a row of the pack's `weapons.json`: the fields it fills choose the
mechanisms (`shot`, `rope`, `thrown`, `ranged`, `reach`). No code.

**A new game's roster** is a new pack: its registries, peoples, styles, roles, scenarios, and a content assembly of its
own if it has builders (as cast.js). It references the engine; the engine is not rebuilt. The proof, owed by slice S4:
`Tests/Packs/Minimal/`, a second pack that shares no key with HACS (one people, one style, two weapons, one outfit, one
breed), loads, makes a world and fights 600 steps to the same hash twice.

**A mode's hooks.** The source lets level mode steer the engine through `world.stage` (62 sites: ai.js:3794
`world.stage?.rout?.()`, :4420 `escape`, physics/ranged.js:891 `damp`, physics.js:5852). The engine declares that as
an interface of its own (`IStage`: `Rout`, `Escape`, `Damp`), `World.Stage` holds it, and `Hacs.Game` implements it.
Today the port has no stage (`CensusGap.Stage`, `RootsFeetPlaceholders.Stage`); the interface comes with the slice that
ports levelmode.

## 4. Parity with structure: the pattern

The rule: **the same lookup, the same object, the same number; only the owner of the name changes.** Three cases.

**A mechanism reaches for one named item.** `physics/artillery.js:150, :516, :537, :543` scale a cannon ball's wound
from `MATCHLOCK`, a named weapon's shot table. Ported exactly: `Physics/Artillery.cs:265, :812, :860` read
`t.Weapons.Matchlock`. Seam (S1): `t.Roles.ReferenceShot`, bound by HACS's `roles.json` to `WEAPONS.matchlock.shot`,
which is that same object (`WEAPONS.adams.shot === ADAMS`, gen-weapons.mjs). The whip is the same case:
`physics/whip.js:11, :100, :120` read `WHIP`, `Physics/Whip.cs:136, :146, :183, :269, :329` read `t.Weapons.Whip`.

**A mechanism's number is keyed by a game's items.** `physics/afflictions.js:73-76` keeps the cold off a man by his
outfit: `dress: { sumo: 0.05, ... maximus: 0.4, silverback: 1.1 }`. Ported exactly as a `switch` on sixteen outfit keys,
`Physics/Afflictions.cs:79-93`. Seam (S2): the same table as a `TableMap<double>` read from the pack; the code keeps the
source's lookup and its fallback (`dress[outfit] ?? clothes`). The climates are the same case with a class per place:
`physics/config.js:455` `colosseum: { air: 30, humidity: 0.5 }` became `CfgWorldHeatClimatesHunriver1621` and 30 more
classes in `Physics/ConfigTypes.g.cs`.

**A mechanism branches on a named group or falls back to a named item.** `horses.js:190` `HORSELESS_FACTIONS = new
Set(['primates', 'machines'])`, `:209` `?? 'warhorse'`; ported at `Horses/HorsesFns.cs:84, :120`. `physics.js:319`
`STYLES[styleKey] ?? STYLES.boxing`; `ai.js:4140` `?? STYLES.mix`; `ai.js:2418` `STYLES.handgun.ranged.flee`;
`physics/net.js:25` `fighter.style = 'tridentTwo'`. Seam (S1): roles `Horseless`, `FallbackBreed`, `FallbackStyle`,
`AiFallbackStyle`, `GunShyStyle`, `NetlessStyle`, each bound to the key the source names.

A seam slice never regenerates a golden, a probe or a fixture. If one would change, the seam is wrong.

## 5. Survey of the merged code (77151f2e)

**Fits already**
- `Foundation/` uses no other module; `Hacs.Sim.asmdef` has no references and no Unity.
- No mutable static state (ArchitectureTests). State is on `World` (`Engine`, `Memo`), tables on `Tables`, immutable.
- `Tables.Load(readData)` already takes its data source as an argument; the registries are already `TableMap<TSpec>`.
- The step is one table (`Engine/Stepping.cs`); a mechanism is a phase.
- `Physics/TableDuel.cs:63` `TableStrengths` reads `ratings.json` as data: a seam in all but name.
- The source selects on capability nearly everywhere (`horse.spec?.robot`, `shot.bolt`, `spec.kind === 'rush'`).

**Does not fit** (each on a baseline of the test, with its slice)
- One assembly holds engine and content. Content inside it: `Peoples/`, named by `Engine/Tables.cs:21, :52` and
  `Engine/Tables.Peoples.cs`.
- Named items on the engine's tables: `WeaponsTables.Crossbow` to `.TurretRifle` and `.Whip` (22 members,
  `Gear/WeaponsTables.g.cs`), used at `Physics/Artillery.cs:265, :812, :860` and `Physics/Whip.cs` (five lines).
- A game's data compiled into the engine: `private const string Json` in `Body/BodyTables.g.cs`, `Body/PoseTables.g.cs`,
  `Gear/WeaponsTables.g.cs`, `Gear/OutfitsTables.g.cs`, `Gear/LoadoutTables.g.cs`, `Gear/OutfitSetsTables.g.cs`,
  `Horses/HorsesTables.g.cs`, `Horses/RobotDogsTables.g.cs`, `Peoples/PeoplesTables.g.cs`.
- Content keys in mechanism code: `Physics/Afflictions.cs:79-93` (16 outfits), `Gear/Loadout.cs:56-65` (weapons and
  kits), `Engine/Tables.Wounds.cs:202-213` (armour makes), `Horses/HorsesFns.cs:84, :120`, `Gear/Outfits.cs`,
  `Gear/Outfits.Slots.cs`, `Moves.cs` (`boxing`, `ring`, `headset`), `Physics/Flame.cs` (`handgun`), `Physics/Props.cs`.
- Content typed by hand in a mechanism: `Physics/Artillery.cs:20` `MingJin`, `:45-52` the guns `folangji` and
  `dajiangjun`.
- A class per place: 31 `CfgWorldHeatClimates*` classes in `Physics/ConfigTypes.g.cs`; `Physics/Heat.cs:148`
  `.Climates.Temperate`.
- A mechanism named after its one item: `Horses/RobotDogsTables.g.cs`, `RobotDog`, `DogJump`, `Physics/Mounted.Robot.cs`
  (a legged machine mount). Names only: R6.
- Folders and namespaces: `Moves.cs`, `MovesTap.cs`, `MovesTapData.g.cs`, `MovesTypes.g.cs` at `Core/`'s root; `Gear/`,
  `Horses/`, `Peoples/`, `Records/` all in `Hacs.Sim`; `Body/BodyModel*.cs` and `Physics/CrowdGridEngine.cs` declare into
  `Hacs.Sim.Engine`; `Physics/` is 82 files flat.
- `Records/TableRead.cs:5` uses `Hacs.Sim.Engine` for `JsValue` and `JsKind` (`Engine/JsValue.cs`), a Foundation type
  in the wrong module.
- `Engine/Tables.cs:19-41` takes 17 tables by name in its constructor and `With`; every new table edits three lines of
  one file (the merge conflicts the lead already resolves by hand).

## 6. Refactor plan

Every slice: no golden, probe, fixture or tolerance changes; `dotnet test unity/dotnet-sim` and `unity/dotnet` green;
every `gen-*.mjs --check` up to date; Unity EditMode count unchanged; `replay --check` 0. One writer per file: the
"After" column is when the files are free.

| Slice | What | Files | After | Proof beyond the common gates |
|---|---|---|---|---|
| R0 | The rules as tests | `Tests/EngineArchitectureTests.cs` (new), this document | now (done) | 14 pass, 5 ignored and listed below |
| N1 | The lanes' new code lands in the map | C8a: `Core/AI/Content/` splits (section 8). C9a: `Core/Content/` | now, each lane in its own new files | the module and level tests pass on the lane's branch |
| R1 | Move only | `Moves*.cs` -> `Core/Moves/`; `Physics/` into `Solver/`, `Contacts/`, `Wounds/`, `DownUp/`, `Missiles/`, `Field/`, `Mounted/`, `Config/` (namespace unchanged); `Engine/JsValue.cs` -> `Foundation/` (namespace `Hacs.Sim.Foundation`, `using` lines only); generators' `out:` paths | Track A merged (it holds `Engine/`, `Physics/` and files of `Gear/`, `Armour/`, `Horses/`); one developer, alone on `Core/` except `AI/`, `Content/`, `Game/` | `git diff -M --stat`: renames at 100% but the `using` lines; every `.meta` moved with its file; un-ignore `Strict_RecordsRestOnFoundationAlone` |
| S1 | Roles | new `Engine/Roles.cs`, `Data/roles.json` (+ `export-sim-data.mjs`); the sites of section 4: `Physics/Artillery.cs`, `Whip.cs`, `Flame.cs`, `Net.cs`, `Horses/HorsesFns.cs`, `Gear/Outfits*.cs`, `Moves/Moves.cs`, the AI's fallback styles | R1; C8b merged for the AI sites | baseline rows marked S1 deleted; a test that each role is reference-equal to the item the source names |
| S2 | Content-keyed tables to data | `Physics/Afflictions.cs`, `Physics/Artillery.cs` (pieces), `Engine/Tables.Wounds.cs`, `Gear/Loadout.cs`, `Physics/Props.cs`, `gen-config.mjs` (climates as a map), `Physics/Heat.cs` | S1 (both touch `Artillery.cs`) | baseline rows marked S2 deleted; un-ignore `Strict_EngineCodeHoldsNoContentKey` with the vocabulary list |
| S3 | Generators split schema from data | `Tools~/gen-tables-lib.mjs` and the table generators; every table `.g.cs`; `Sim/Data/*.json`, `manifest.json` | E4b, C8 and C9 merged (they add generators and tables) | no `const string Json`; the named members gone from `WeaponsTables`; un-ignore `Strict_GeneratedEngineCodeEmbedsNoData`, `Strict_EngineTablesHaveNoNamedItems` |
| S4 | Tables from a pack | `Engine/Tables*.cs` (a table registers itself; no 17-argument constructor), `Peoples/` -> `Content/`, `HacsPack` | S3; C7.1 (createWorld) merged | `Tests/Packs/Minimal/` fights 600 steps to one hash twice; `PeoplesBaseline` empty |
| S5 | Moves and defences as data | `MoveSpec` and a `DefenceSpec` describe each by what it does, in fields the solver and the AI read: for a defence its lean, lower, step and drive, its cover, timing and cost, what it needs (a shield, a weapon) and what it falls back to; for a move its kind, limb, path and reach. The name dispatches at physics.js:4085-4104 and :3251-3285 and ai.js:5039-5052 (and their C# ports) read those fields; `MOVES` and `DEFENCES` become registries of the pack. Where reading data in a hot loop would cost more than the gate allows, the dispatch stays compiled: a `switch` generated from the pack's data by a `gen-*.mjs`, and the slice's report says which sites and what they cost | C7.3b and C8b merged (they hold the dispatch sites); S3 | goldens and probes byte-equal; the step bench on duel and sarhu600 within 2% of the run before the slice (same machine, median of N); `MOVES` and `DEFENCES` keys join the content-key ratchet and its rows are empty |
| R5 | The assemblies | `Sim/Foundation/`, `Sim/Content/`, `Sim/Game/` with asmdefs; three projects in `unity/dotnet-sim` | S4; C9 (the `sim.js` boundary) merged | it compiles: the compiler now holds rules 1 and 2; the asmdef test is already live |
| R6 | Names | the engine is RACE. The shared layers become `Ace.*` (`Ace.Foundation`, `Ace.Rig`, `Ace.Contract`), RACE's core `Race.*` (`Race.Solver`, `Race.Mechanisms`), the game's own code stays `Hacs.*` (`Hacs.Content`, `Hacs.Game`, `Hacs.Viewer`, `Hacs.Menu`); one namespace per folder; `RobotDog` and its kin named by capability. `Ace` is a proposal the owner has not confirmed (section 10) | the port declared done; K1 and K3 if they are taken first | compile and gates only; the tests' `Layers` and `Modules` tables renamed in the same commit |
| K1 to K5 | The seams a second core needs | section 9 | after parity, each when a vertical scene needs it | section 9 |

**Ignored tests** (all in `EngineArchitectureTests.cs`): `Strict_EveryFolderDeclaresOneNamespaceAndCoreHasNoRootFiles`
(R1, R6), `Strict_RecordsRestOnFoundationAlone` (R1), `Strict_EngineCodeHoldsNoContentKey` (S1, S2),
`Strict_EngineTablesHaveNoNamedItems` (S1, S3), `Strict_GeneratedEngineCodeEmbedsNoData` (S3),
`Strict_PresentationReachesTheSimulationOnlyThroughTheContract` (K1).

**Ratchets that pass today on a baseline:** `Ratchet_EngineCodeHoldsNoNewContentKey` (16 files),
`Ratchet_EngineCodeReachesForNoNewNamedItem` (3 files), `Ratchet_NoNewEngineFileNamesAPeoplesType` (2 files),
`Ratchet_PresentationNamesNoNewEngineNamespaceAndNoNewFileReachesIntoBodyOrPhysics` (5 namespaces, 3 files),
`Ratchet_TheSolverFilesNameNoNewCombatType` (15 names in 6 files).

## 7. Rules for every new core slice

1. Put the code where section 1 says. A mechanism: its engine folder, namespace of the folder. A game's data, roster or
   battles: `Core/Content/`, `Hacs.Content`. A mode or the boundary: `Core/Game/`, `Hacs.Game`.
2. A generated table class is the engine's if it is a mechanism's parameters or a spec type; its values that are a
   game's items are content, even while S3 has not yet moved them.
3. The engine takes content as an argument typed by a spec type, a registry or a role. It never names a content type.
4. Select on a field of the spec, never on a key. If the source selects on a key, port it exactly, add the line to the
   test's baseline with its seam slice, and list it in the report with the source line.
5. No static state; `internal` by default; no Unity type; one `Tables` argument or `world.Tables`.
6. Run `dotnet test unity/dotnet-sim --filter FullyQualifiedName~ArchitectureTests` before the final commit.

**The review pass "engine/content split"** (the lead adds it to each slice's review; the director reads the slice):
1. Is every new file in a folder of the map, in that folder's namespace?
2. Does any engine file name a game's item: a key in a string, a named table member, a place, a people, a battle? Each
   one is either a role or data, or is on the baseline with the source line that forces it.
3. Does a table mix a mechanism's numbers with a game's items? Name which half is which.
4. Could a second game use this mechanism with its own pack and no edit? If not, what would it edit?
5. Did a baseline grow? Each new row names its seam slice. Did it shrink without the row being deleted?
6. Any new static, any new public type that only one module uses?

## 8. What the running lanes change now

- **Track A:** nothing. At merge the lead adds one baseline row: `Physics/Net.cs | tridentTwo | S1` (net.js:25).
- **C8a:** its `Core/AI/Content/` (`Hacs.Sim.AI.Content`) is not a folder of the map. Doctrine is AI machinery with a
  parameter table (ai.js calls `keepDoctrine`, `doctrineMove` every think): `Core/AI/`, `Hacs.Sim.AI`. The Last Gate is
  a mode (sim.js:35 imports its step, ai.js does not import it): `Core/Game/LastGate/`, `Hacs.Game`. `MatchupsTables` is HACS's
  data: `Core/Content/`, `Hacs.Content`. `AiContentData` splits with them. No AI file may then name a `LastGate` or
  `Matchups` type.
- **C9a:** scenarios, cast, ratings and the roster go in `Core/Content/` (subfolders free), namespace `Hacs.Content`.
  They call the engine freely; no engine file names their types. What the table duel needs of the ratings it already
  reads as data (`TableStrengths`).

## 9. RACE and FACE: the seams a second core needs

None of this is built now. Each is a slice after parity, byte-equal on the goldens and within 2% on the step bench
(duel and sarhu600), taken when a vertical scene needs it. No FACE code is written.

### 9.1 The layers, and today's modules on them

| Layer | Shared with FACE | Today (`Sim/Core/` unless said) | Target name |
|---|---|---|---|
| Foundation | yes | `Foundation/`, `Records/`, `Engine/JsValue.cs`; the snapshot encoding's generic part (`Engine/SnapshotCodec.cs`, `SnapshotDiff.cs`: they bind to RACE's World today) | `Ace.Foundation` |
| Rig | yes | `Body/Body.cs` (buildBody), `BodyModel*.cs`, `BodyInputs*.cs`, `BodyTables.g.cs` (PARTICLES, SEGMENTS, FRAMES, PRESETS), `P.g.cs`, `Joints.cs`, `Pose.cs`'s rest pose, `Physiology.cs` and `Aging.cs` as far as they give mass and proportion; `V3`, `Yaw` | `Ace.Rig` |
| Solver | no: RACE's | `Physics/Solver*.cs`, `Motors.cs`, `Ground.cs`, `Capsules.cs`, `ParticleInfo.cs`, `SupportLimit.cs`, `Terrain.cs`, `Footing.cs`, `Gait.cs`; by purpose also `Roots.cs`, `Feet.cs`, `Balance.cs`, `Jump.cs`, `Press.cs`, `CrowdGrid*.cs`; `Engine/Stepping.cs`; the particle state of `Fighter` and `World`; `Physics/Config*.cs` | `Race.Solver` |
| Mechanisms | harm: no. The rest: the owner's open question | `Gear/`, `Armour/`, `Horses/`, `Moves*.cs`, `AI/`, the rest of `Physics/`. **The harm part**, which FACE replaces: `Physics/Wounds.*.cs`, `WoundsPending.cs`, `Blunt.cs`, `Gaps.cs`, `ArmourWear.cs`, `Wear.cs`, `Lodge.cs`, `Afflictions.cs`, `Body/Maiming.cs`, the damage half of `Contacts.Blows.cs`, the bleeding in `Timers.cs` | `Race.Mechanisms` |
| Contract | yes | not there. Its seeds: `Engine/Sim.cs` (the entry points), `SimEvent`, the spec types, `Game/SimSetup.cs`, and the viewer's recorded format (HRPL) and feel packet, which already are a fighter's visible state | `Ace.Contract` |
| Content | yes: one pack | `Content/`, `Peoples/`, `Sim/Data/` | `Hacs.Content` |
| Game and presentation | mostly; the rating policy differs | `Game/`; `Assets/Hacs/Viewer`, `Menu` | `Hacs.Game`, `Hacs.Viewer`, `Hacs.Menu` |

**The Rig, concretely:** what `buildBody` makes from a body build and nothing else: the bones as particles and segments,
each segment's length, radius and mass, the joints and their limits, the rest pose. It is data: no force, no muscle
drive, no time step. A people's build and a man's inputs (content) go in; a `BodyModel` comes out; RACE's solver drives
every joint of it with muscle, FACE may drive fewer. Strength, endurance and fracture limits, which `BodyModel` also
carries today, are the mechanisms' reading of the same build and leave the Rig at K3.

### 9.2 The engine contract (slice K1)

What content and the game depend on, so a second core can stand behind it. An assembly of interfaces and plain types
that names neither `Fighter` nor `World`:

- **The spec types** content fills (section 3), and the pack's loader.
- **Create and step:** make a fight from a setup (who, the seed, the place), step it by a command, read its time and
  its verdict. Today: `Sim.CreateWorld`, `Step`, `Advance`, `BoutWinner`.
- **The event stream:** section 9.4.
- **Each fighter's visible state:** side and identity; the rig and its joints' positions; what is held and worn; stance
  and state (up, down, out, gone); what he is doing (the move or defence and its phase); stamina as one figure.
- **Optional facts,** which only RACE has and a game copes without: bleeding and its rate, each wound and its place, a
  broken bone, a lost limb, a lodged blade, armour's wear, pain and shock. In the contract each is a member that may be
  absent (`null`, an empty list), and a capability flag on the engine says which it gives.

**Test (K1):** `Strict_PresentationReachesTheSimulationOnlyThroughTheContract`, ignored today: the viewer, the menu and
the sound name only the contract, the game and the content. Live today as a ratchet: the presentation names five of the
engine's namespaces and three of its files reach into the body or the physics; neither list grows. K1 is move and
adapter code only (RACE's `Fighter` implements the contract's view), so the goldens cannot move; its bench gate is the
viewer's frame time, since an interface call per joint per frame is the cost to watch (copy into the contract's arrays
once per step if it shows).

### 9.3 Content describes the real thing, not the solver (slice K5)

The spec rule that follows: **a spec field is a fact you could measure on the object or read in a source** (length,
mass, point of balance, edge, steel, a bow's draw weight, a horse's withers and gallop, a move's shape and timing).
**A number that exists because of how RACE solves** (a spring's frequency, a contact's duration, a multiplier, an AI
weight) belongs to a RACE table keyed by the item or, better, is derived from the physical fields. FACE then reads the
same pack and takes what it needs.

Spec fields today that are solver tuning, from a first reading (K5 confirms each against the source's comment):

| Field | Where | Why it is tuning |
|---|---|---|
| `WeaponSpec.wrist { omega, zeta }` | weapons.js:496 and every weapon | the wrist spring's frequency and damping |
| `WeaponSpec.contactSeconds` | weapons.js:496, :1094 | the impulse model's contact time (it stands for the head's material: derive it) |
| `WeaponSpec.rotation` | weapons.js:496 | a swing's turning share in the strike model |
| `WeaponSpec.threat` | weapons.js:496 | an AI weight |
| `OutfitSpec.damageDealt` | outfits.js:855, :4532 | a multiplier on what his own blows do (the intent has no damage multipliers) |
| `OutfitSpec.skillFactor`, `poise` | outfits.js:1288-1290 | multipliers on skill and on the flinch |
| `OutfitSpec.cutProof` | outfits.js:3517, weapons.js:2943 | a share in the cut model, standing for covered joints (derive from the gaps) |
| `MoveSpec.windup`, `extendUntil`, `duration` | moves.js:231 | not tuning: a move's timing is its shape, and FACE reads it too. Listed so the question is settled |

K5 moves each to a RACE table with the same value per item (`Tables.Tuning.Weapons[key].Wrist`), read at the same sites:
byte-equal. Deriving them from physical fields changes numbers and is on the findings list, not here.

### 9.4 Events: a key, figures and a harm kind (slice K2)

An event carries **a key** (`shot`, `landed`, `severed`, `killed`), **figures** (who, where, speed, energy, the part)
and **a harm kind** from a closed list the contract owns (none, stagger, knockdown, knockout, blunt, cut, pierce, burn,
bleed, break, sever, death). No prose. Today the engine writes English into events: `killedBy: 'cut down by canister'`
(artillery.js:516), `'brought down in the trees'` (fieldworks.js:1062), `'the robot is down'` (mounted.js:1166),
`effects: ['the match drops and nothing happens']` (ranged.js:911); about 18 such lines in `Physics/` so far (a grep, not a census).

The game words an event and its **rating policy** chooses how to show it. The policy is data in the game layer
(`Hacs.Game`, one file per market build): blood shown, recoloured or off; dismemberment shown or not; corpses kept,
faded or removed; the words for death; the voice. **In RACE the policy changes only what is shown and heard, never the
outcome:** it is read by the presentation and the wording, and no engine or content file may name it (the level test
already holds that: the engine cannot name `Hacs.Game`).

K2 keeps the oracle's effect-text contract byte-equal: HACS's wording table gives back the source's exact sentence for
each key, and the oracle compares the worded form. Test: no string literal with a space reaches an event's field in
engine code (a source scan; it joins the suite with the slice).

### 9.5 The solver apart from the mechanisms (slice K3)

**Where the line runs.** Below it: integrate, constraints, joint limits, motors as "drive this joint to this target with
this strength", ground and terrain contact, footing, gait, balance and the press of bodies. Above it: why a joint is
driven (intent, moves, the AI), what a contact does to a body or a blade (blows, wounds, wear), kit, mounts, missiles,
fire. The solver exposes three things the mechanisms fill: the joint targets and tone for the step, a contact hook
("these two shapes met with this impulse"), and phases in the step table.

**How far today's code is from it.** Closer than the file count suggests. `Physics/Solver.cs` and `Terrain.cs` name no
combat type at all. The eleven core solver files name fifteen between them (the ratchet's baseline): the phases call
`Knocks`, `Mounted`, `WeaponPose`; the motors read fatigue, heat and the seat; the ground hands a fall to `Knocks` and
the works. `Roots.cs`, `Feet.cs`, `Balance.cs` and `Timers.cs` are the entangled ones: locomotion and balance by
purpose, with combat state on most pages (the stance of a guard, a rush, a clinch).

**The cost, plainly.** The code line is cheap. The state line is not: `Fighter` is one generated class of 1,705 lines
and a C# class cannot span assemblies. To put the solver in its own assembly, a fighter's state splits into the rig and
particle state the solver owns and a mechanisms' part that hangs from it (`fighter.Combat`); the generator
(`gen-shape.mjs`) emits both and the codec maps the source's flat keys onto them, so snapshots stay byte-equal. Every
access to a combat field changes spelling (thousands of sites, mechanical) and gains a pointer hop, which is what the 2%
bench gate is for. It is the largest slice in this document and comes last; if the skiing simulator arrives first, it
can take the solver by namespace inside one assembly, held by the ratchet, without the state split.

**Test:** `Ratchet_TheSolverFilesNameNoNewCombatType`, live today; K3 empties its baseline and the assembly reference
then holds it.

### 9.6 Rating tags on content (slice K4)

Every item of a pack that a market might refuse (a unit, a weapon, a scenario, a story chapter, a place, a voice line)
may carry `rating`: a list of tags from a list the game owns (`gore`, `horror`, `execution`, `torture`, `minors`,
`religion`, `realWar`; the owner sets the list per the markets' published rules). A build names the tags it leaves out;
the pack's loader drops those items and fails loudly if a kept item refers to a dropped one. The engine reads no tag:
it only never sees the items. Tags are new keys on spec records, absent on every item today, so the goldens cannot
move. Test: a pack loaded with a tag left out holds no item carrying it and no dangling key.

### 9.7 The slices

| Slice | What | After | Proof |
|---|---|---|---|
| K1 | The contract assembly; RACE implements it; the viewer, menu and sound move onto it | R5; the vertical scenes' viewer lanes quiet | goldens byte-equal; viewer frame time within 2%; the strict presentation test un-ignored |
| K2 | Events as key, figures and harm kind; HACS's wording table; the rating policy as game data | K1; C9 (the oracle's effect texts ported) | oracle effect texts byte-equal; no prose literal in engine events; the policy changes no world hash (the same seed under every policy) |
| K4 | Rating tags and the build filter | S4 (the pack loader) | the filtered-pack test; goldens byte-equal with no tag left out |
| K5 | Solver tuning out of the spec types into RACE's tables | S3 (schema apart from data) | goldens byte-equal; step bench within 2% |
| K3 | The solver apart: the Rig as data, the fighter's state split, `Race.Solver` under `Race.Mechanisms` | all of the above; last | goldens and probes byte-equal; step bench on duel and sarhu600 within 2%; the solver ratchet's baseline empty |

## 10. Not the director's to decide alone

- **The name of the shared layers.** The engine is RACE (decided). `Ace.*` for what RACE and FACE share is the intent's
  proposal and **the owner has not confirmed it**; R6 waits for that word and nothing is renamed before it.
- **Where FACE's line in the mechanisms sits** (the intent's open question): only the harm model replaced, or the whole
  middle layer. Section 9.1 marks the harm part so either answer has a line to cut on; K3's shape depends on it.
- **Whether K3's state split is worth its cost before a second core or the skiing simulator exists,** or the solver
  stays a namespace held by the ratchet until then (the director's advice: the second).
- **The rating tags' list and each market's policy:** the owner's, against the published rules.

**Decided 2026-12-06 by the user:** moves and defences are "as much as the data each game defines, unless they
introduce some performance overhead". They are a game's data (section 1); slice S5 makes them so, byte-equal, behind a
2% performance gate, with a generated compiled dispatch where data alone would cost more.
