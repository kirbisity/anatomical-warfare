# The content pack (C-CUT, PARITY D57)

The owner, 2026-12-12: battles, armies, units, kits, factions and themes become data the port owns, edited by hand or saved from
the custom battle screen; the content generators retire; engine tuning stays C# and stops being regenerated; the web is a
reference (D54). This note is the design; the lane's report and `needs/c-cut.md` hold the proof.

## 1. Content against engine

Every `Tools~/gen-*.mjs` (59, with the library) and what becomes of its output.

**Content, moved to data (7 generators, 11 tables).** Each table's data leaves its C# file for a data file; the class that reads it
stays, hand-owned, with the same readers and the same API (`XTables.Load()`).

| Generator | Table class | Data file (`Content/tables/`) |
|---|---|---|
| gen-scenarios | ScenariosTables | `scenarios.json` (SCENARIOS' levels, ARMIES, SPREAD, the levels' own tables) |
| gen-roster | RosterTables, RosterCardsTables | `roster.json` (UNIT_NAMES), `roster-cards.json` (WARRIORS, TEST_WARRIORS, CARDS) |
| gen-factions | FactionsTables | `factions.json` |
| gen-armythemes | ArmyThemesTables | `armythemes.json` |
| gen-cast | CastTables | `cast.json` |
| gen-setups | RandomArmyTables, MusterTables, CustomBattleTables, UnitEditTables | `randomarmy.json`, `muster.json`, `custombattle.json`, `unitedit.json` |
| gen-matchups | MatchupsTables | `matchups.json` |

**Places, hand-written data (P-WIRE, 2026-12-13; no generator):** `bakedfloors.json` (a level's baked floor: level, place, floor; read by BakedFloors) and `softground.json` (the soft-ground presets mud, ploughed-mud, ford, copied from their levels; read by SoftPresets). Likewise `armyflags.json` (12-25: the armies' own flags, whose each is and its source; read by ArmyFlags).

**Engine, hand-owned C# from now on (33 generators).** The `.g.cs` is renamed `.cs`, its body unchanged, its header "hand-owned
since D57"; the generator retires. Physics and tuning: ballistics, bodyconsts, config, downup, fieldtables, fireguns,
handlingtables, intenttables, mounted, physicsconsts, shottables, soundlog, surface. AI and control: ai, control. Moves, body,
pose and the state's shape: moves, body, leafbody, pose, shape (the census fields), tablealiases, baseshape, facecast, words,
armycost, detailload. The engine's item tables: weapons, loadout, outfits, outfitsets, peoples, horses, robotdogs.

The item tables are the engine's spec types (WeaponSpec, OutfitSpec, PeopleSpec, HorseSpec) with the game's items inside; the
engine's own `Tables.Load` reads them before any pack exists. Their items moved to the pack with K-PACK (section 6): the data
files are the pack's, read before any world through the DataFolder Tables.Load is given. What a unit carries (its outfit, weapon and makes keys,
its body) is already data: the roster cards, the armies' ranks and a battle file's men.

**Places, unchanged for now (7):** arenasize, land, land-data, placelie, place-looks, pyongyang, stages. P-BAKE and the family
lanes own them.

**Story and Last Gate, on hold (3):** story, levelmode, lastgate. Left as they are.

**The viewer's (8):** armourtex, basebody, faces, loftdata, finishtables, horsebase, plants, envconfig. They write viewer files
and textures (GV-UNITS and L0 hold `Viewer/`); they stay until those lanes free them.

**Library (1):** gen-tables-lib.mjs, with contentlive.mjs and genfile.mjs: the kept generators import them.

## 2. The data format

The format of `Sim/Data` already, which the C# parser reads (`Foundation/Data.cs`):

- A file is `{ "version": 1, "source": ..., "tables": { NAME: value, ... }, ... }`. A table file keeps the keys the generated
  class read beside its tables (`functions`, `getters`, `undefined`, `skipped`, `foreign`: where the module held code, which
  the C# ports by name). An object's keys keep their order; the readers read them in that order.
- Numbers are written as JS writes them (`Js.NumberToString`, the shortest text that reads back to the same double) and read by
  `Js.ParseNumber`, exactly. A value JSON cannot hold is `{ "$number": "NaN" | "Infinity" | "-Infinity" | "-0" }`; a Set is
  `{ "$set": [...] }`.
- One file per table, pretty-printed (two spaces; an array of plain values on one line), so a hand edit is a one-line diff. A
  table is one file, not one per battle or card, because the tables share values: SCENARIOS' levels hold the same objects as
  LEGION, SARHU and the rest, and a level's cast (C#, Scenarios.Casts.cs) reads the named table, so a file per level would
  hold copies a hand edit could set apart. The exception is a battle file (section 4): one per battle, data only.
- The schema is the existing reader types: `DataNode` read by the content classes (Scenarios, FactionBook, CastMakers,
  RosterCards, ArmyThemes, Muster, RandomArmy, CustomBattles, UnitEditor) and the typed classes' `Read` methods. A key a reader
  does not know is left alone; a key it needs and does not find fails the load naming its path.

`Foundation/DataWrite.cs` writes a `DataNode` in this layout; it is the writer of the custom battle screen and of the round-trip
proof. Its text is the exporter's text (the round trip is text-equal as well as data-equal).

## 3. Where the files live and how they are read

- `unity/Assets/StreamingAssets/Content/`: `tables/*.json` (section 1) and `battles/*.json` (section 4). Unity copies
  StreamingAssets into every player as it is (`<Product>_Data/StreamingAssets` on Windows, `Data/Raw` on iOS: plain files,
  read with System.IO); the editor and `unity/dotnet-sim` read the same folder in the repository. Every file has its `.meta`.
- `Foundation/DataFolder.cs` (System only, no reflection, no static state): `Read(path)`, `Has(path)`, `List(folder)` (the
  folder's `*.json`, sorted ordinal by name: the one load order on every machine and file system), `Parse(path)`.
  `DataFolder.Content()` finds the pack: `HACS_CONTENT` if set (the player's hook,
  `Assets/Hacs/Player/ContentFolderHook.cs`, sets it to `Application.streamingAssetsPath/Content` at start-up), else the first
  `Assets/StreamingAssets/Content` above the working directory or the assembly's (the editor's project, dotnet-sim's output).
  `DataFolder.OfTexts(...)` serves texts held in memory (a test's or a save's).
- The pack seam: `HacsPack(DataFolder)` hands the pack to `Tables.Load` (the identity modules: SCENARIOS, ARMY_THEMES) and each
  content class reads its table with `XTables.Load(DataFolder)`; `XTables.Load()` is `Load(DataFolder.Content())`, so every
  caller keeps its line.
- The phone build compiles ahead of time: the readers are the hand-written `DataNode` and `Read` code, never reflection or
  `System.Text.Json` binding.

## 4. A battle file is a saved setup

A battle file (`Content/battles/<key>.json`, the key its file name: small letters, digits, `-`, `_`; no capitals, as NTFS folds case) is a custom battle as the custom battle screen keeps it
(custombattle.js `writeCustomBattle`, ported as `CustomBattles.WriteCustomBattle`):

```
{ "version": 1, "kind": "battle",
  "battle": { "map": "field", "weather"?, "factions": { "red": f, "blue": f }, "allies"?: { corner: [f] },
              "sides": { "red": side, "blue": side }, "lead"?: { "corner", "index" }, "tier"?, "budgetScale"? } }
```

Each side is savedsetups.js's setup: `{ "men": [{ "unit", "inputs"?, "at": [back, across], "leads"? }], "edits"?, "formation"?,
"generated"? }`. A man is a unit's id (made again from its unit) or his full inputs as `BodyInputsJson` writes them (the saved
setup's form: he plays the same after the units change). Loading is `SettleBattle` over the file's `battle`; fighting it is
`CustomSetup` and the world any custom battle makes.

- `Content/Battles/BattleFiles.cs`: `Keys()` (the folder's files, sorted), `Read(key)`, and `Write(folder, key, battle)`,
  which the custom battle screen (U-CB) calls through `WriteCustomBattle(battle, BattleFiles.Storage(folder, key))`: the
  screen's "save as battle" is the store's own text, written in the pack's layout.
- `BattleFiles.List(scenarios)`: the battles the game offers, SCENARIOS' levels in the module's order and then the battle
  files in theirs. A key a level already has is refused at load. A new battle is one file and no code.
- In the player a saved battle goes to the player's own folder (`Application.persistentDataPath/battles`, a second
  `DataFolder`), StreamingAssets being read-only there; the list reads both. U-CB wires that.

## 5. Retiring a generator

- Content: the data file is exported once from the generator's last output (the `.g.cs` that gate-lite's `--check` held equal
  to it at 9c2285ca), with the number texts kept as written; the class becomes hand-owned `.cs` reading the file; the embedded
  JSON is deleted after proof (a).
- Engine: the `.g.cs` becomes `.cs` with the header "hand-owned since D57"; no other change (where the `.cs` name is a
  hand-written partial's already, `.Data.cs`: OutfitsTables, ShotTables). Code that told generated files by
  their `.g.cs` name (the architecture tests' "generated" exemption, keylog-scan) tells them by that header too.
- The generator moves to `unity/Tools~/retired/` (its imports pointed back at `Tools~/`), out of gate-lite's `gen-*.mjs
  --check` loop. It still runs as the one-time exporter it was, against the frozen source; its output is no longer how a table
  changes.
- Kept generators (places, story, viewer) keep `--check` until their lanes retire them.

## 6. The item tables (K-PACK)

The engine's seven item tables (weapons, loadout, outfits, outfit sets, peoples, horses, robot dogs) read all their data from the
pack: `tables/weapons.json`, `loadout.json`, `outfits.json`, `outfitsets.json`, `peoples.json`, `horses.json`,
`robotdogs.json`, one file per module. Each file holds what the class once embedded as a C# string and, for weapons, outfits and
horses, what Sim/Data's file of the same name held (WEAPONS, SHIELDS, MATERIALS, BLADES, PUNCTURE, GUN, ARROW, THROWABLES, NET; OUTFITS,
FACTIONS, HEADGEAR; HORSES, BARDING, HORSE_LOAD). Those three Sim/Data files are gone, so an item has one source: a new weapon, outfit,
people or horse is an edit of one file.

- **Load order.** The engine takes the pack as an argument: `Tables.Load(readData, DataFolder items)` (and with a pack,
  `Tables.Load(readData, items, pack)`); each class `Load(readData, items)` reads its `File`. `Tables.Load(readData)` and every
  old caller read `DataFolder.Content()`, which needs no world: HACS_CONTENT (set by the player's hook at SubsystemRegistration,
  before any scene) or the project above the working directory. The engine names its spec types' files, never a content type or item.
- **Node paths.** A file's node paths start with its class's name (`X.Root`, e.g. `WeaponsTables.tables.WEAPONS.whip.mass`), and its
  `links` (TableLinks: one object reached by two paths, keys holding undefined) name those paths. A link's later path copies its
  canonical object: editing the copy at a later path does nothing (WEAPONS.whip.rope is WHIP); edit the canonical one.
- **A1 is a migration proof.** ItemPackProofTests' A1 held the files to the old tables (Tests/Fixtures~/k-pack-old) while the move was
  proved. Since the move landed, `PinnedToOldTables` is false and A1 holds each file to its own round trip: a data edit changes the
  data only, never a fixture. The pinned check stays runnable by name (`ProofA1_PinnedToTheOldTables`), as do A2 and A4 against the
  old tables' recorded lists; after a deliberate data edit those three go red by design and are not gates.

## Proof

(a) For every scenario, roster card, custom setup and random-army seed 1-4, world 0 built from the data files hashes equal to
world 0 built from the old embedded tables (one process, two kits), run once before the embedded JSON is deleted; the hash
list goes to `needs/c-cut.md`. (b) Every pack file: load, write, load gives equal data (and equal text). (c) A battle added as
one file is listed and runs to its end. (d) The existing Content, Scenarios, Setups, Roster, SnapshotTables, Architecture,
BattleWhole and AiOrdersGolden tests stay green. (e) Breaking the number parse or the sort order turns a test red.
