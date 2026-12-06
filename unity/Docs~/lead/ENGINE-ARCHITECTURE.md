# Engine architecture: the C# core as a reusable engine

Engine director, 2026-12-06, on pilot `77151f2e`. The user: after HACS a new game is built on this core, so it must be
"as reusable and modular as possible". This document decides the split; `Assets/Hacs/Sim/Tests/EngineArchitectureTests.cs`
enforces it. It replaces the "Assemblies" table of `CORE-SEAMS.md`; everything else there, in `ENGINE-DESIGN.md` and in
`PARITY.md` stands. Behaviour is the source's, exactly (D30): nothing here changes a number.

**The five decisions**

1. **Three levels, one direction: game -> content -> engine.** The engine is mechanisms and the types they read. Content
   is one game's data: its roster, kits, peoples, battles. The game is its modes and its boundary (`sim.js`).
2. **The engine stays one assembly.** Its state is one object graph that every mechanism shares (ENGINE-DESIGN decision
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
| R6 | Names | one namespace per folder; `RobotDog` and its kin named by capability; the engine's own name | the port declared done; the user's call | compile and gates only |

**Ignored tests** (all in `EngineArchitectureTests.cs`): `Strict_EveryFolderDeclaresOneNamespaceAndCoreHasNoRootFiles`
(R1, R6), `Strict_RecordsRestOnFoundationAlone` (R1), `Strict_EngineCodeHoldsNoContentKey` (S1, S2),
`Strict_EngineTablesHaveNoNamedItems` (S1, S3), `Strict_GeneratedEngineCodeEmbedsNoData` (S3).

**Ratchets that pass today on a baseline:** `Ratchet_EngineCodeHoldsNoNewContentKey` (16 files),
`Ratchet_EngineCodeReachesForNoNewNamedItem` (3 files), `Ratchet_NoNewEngineFileNamesAPeoplesType` (2 files).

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

## 9. Not the director's to decide alone

- The engine's name. `Hacs.Sim` reads as the game's; the rename is slice R6 and is the user's choice.

**Decided 2026-12-06 by the user:** moves and defences are "as much as the data each game defines, unless they
introduce some performance overhead". They are a game's data (section 1); slice S5 makes them so, byte-equal, behind a
2% performance gate, with a generated compiled dispatch where data alone would cost more.
