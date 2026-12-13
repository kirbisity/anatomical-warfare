# K-PACK needs and evidence (PARITY D57; CONTENT-PACK.md section 6, ENGINE-ARCHITECTURE S3/S4)

The engine's seven item tables (weapons, loadout, outfits, outfit sets, peoples, horses, robot dogs) read all their data from
`StreamingAssets/Content/tables/<name>.json`, one file per module. No `const string Json` is left in them, and Sim/Data's
`weapons.json`, `outfits.json` and `horses.json` are gone: their tables were merged into the pack files. Each item now has one
source. `git grep '"mass": 1.45'` (the longsword) finds it once under `unity/`; the web's frozen `data/` copy is outside `unity/`.

## The load order

- The engine takes the pack as an argument: `Tables.Load(readData, DataFolder items)` and `Tables.Load(readData, items, pack)`.
  Each class's `Load(readData, items)` reads its `File`. The engine names only its spec types' files, never `Hacs.Content`.
- Every old caller keeps its line. `Tables.Load(readData)`, `Tables.Load(readData, pack)` and each `X.Load(readData)` read
  `DataFolder.Content()`, which needs no world: it uses HACS_CONTENT (set by the player hook at SubsystemRegistration, before any
  scene), or else the project above the working directory. `HacsPack.LoadTables(readData, content)` reads the items from `content`.
- A file's node paths start with its class's name (`X.Root`). The converter renamed the links' Sim/Data paths to that root.

## For the lead

1. Files outside the lane, edited minimally:
   - `HacsPack.cs`: one line.
   - `PackKit.cs`: new `Of(content, items)`.
   - `ContentPackTests`: file count 12 to 19.
   - `ContentPackProofTests.Worlds`: now internal.
   - `DataTests`, `LeafBodyPortedTests`, `EngineArchitectureTests` (Registries) and `OracleLedger` (perturbation now scales the pack's
     `tables/weapons.json`): they read the pack's file now.
   - `Sim/Data/manifest.json`: three rows dropped.
2. A1 is a migration proof (CONTENT-PACK.md section 6). `PinnedToOldTables = false`, so A1 checks each file against its own round
   trip, and a data edit needs no fixture edit. `ProofA1_PinnedToTheOldTables`, A2 and A4 compare against the old tables. They run
   by name, and they go red by design after a deliberate edit.
3. `Tools~/export-sim-data.mjs`, if rerun, would write the three Sim/Data files again. Nothing would read them. Retiring it is your
   call.
4. A link's later path copies its canonical object, so editing `WEAPONS.whip.rope` does nothing; `WHIP` is the copy that counts.
   This was true before K-PACK too; it is documented in section 6.
5. BodyTables and PoseTables still embed their data, so `Strict_GeneratedEngineCodeEmbedsNoData` stays ignored.

## Proof

- Converter (`ItemPackProofTests.Converter_...`, Explicit): it merges `Tests/Fixtures~/k-pack-old` (`tables/`: each class's embedded
  JSON at 65303d99; `data/`: Sim/Data's three files, all verbatim) and writes the files with `DataWrite.Pretty`.
- A1, pinned: all 7 files are the old data. Every table matches bit for bit and in order, and the links match the old links renamed.
- Round trip: ContentPackTests (b) checks all 19 pack files for equal data and equal text.
- Light job (converter, then ItemPack, ContentPack, Custom, Factions, LevelWorld0, Muster, PackModules, RandomArmy, RankMakes,
  Roster, Setups, UnitEdit, Scenario, SnapshotTables, Architecture, BattleWhole, AiOrdersGolden, Weapons, Outfit, Peoples, Horse,
  RobotDog, Loadout, DataTests, Wounds, LeafBody, ConfigGolden, Oracle): **750 tests, 732 passed, 0 failed, 18 skipped** (all
  skips are existing Ignore attributes).
- How the old lists were made: at ba83c554 the old tables still loaded live beside the pack, as two kits in one process. A2 and A4
  were run there, and both passed (312/312; 12/12). Their old-side lists were then recorded as `k-pack-old/a2-old.txt` and
  `a4-old.txt`. The merge removed the old layout, so on the head the pack is compared against those recorded lists.
- A2 (every scenario, card, custom setup and random army at seeds 1-4): **312 rows, 312 equal, 312 made on both sides; cards: 143
  distinct men (BodyInputsJson sha), 119 distinct worlds.**
- A4 (12 rows, each stepped 60 ticks with think and step, and every step's world hash compared): **12 rows of 61 hashes, 12 equal,
  12 moving.** The rows are 4 scenarios (legion, agincourt, nagashino, mohi), 6 cards (lorarius, retiarius, footBow, sipahi, dogSpot,
  teppo) and 2 setups (first, set).
- Mutation: `WEAPONS.whip.mass` 0.45 to 0.46 in `tables/weapons.json`.
  - A4 went red: 11/12 equal, `card gladiators/lorarius` differs from step 1 on.
  - `ProofA1_PinnedToTheOldTables` went red.
  - A2 stayed 312/312: world 0's hash cannot see a mass.
  - A1 (round trip) stayed green, as designed.
  - The file was restored with `git checkout`, and the tree was clean afterwards.
- Earlier mutations, at 2ccca24d: the WHIP massKg change and a swapped key order in `peoples.json` each turned A1 red.

## A2: both hashes per row (pack, then old as recorded)

```
scenario legion | pack fb1c9a24 | old fb1c9a24
scenario mobei | pack 1e31f6ab | old 1e31f6ab
scenario carrhae | pack bf080c6c | old bf080c6c
scenario catalaunian | pack d315943d | old d315943d
scenario rebellion | pack 42ed5011 | old 42ed5011
scenario hattin | pack b7474429 | old b7474429
scenario thirty | pack a2f979d8 | old a2f979d8
scenario agincourt | pack f30a953d | old f30a953d
scenario cerignola | pack bb85db0a | old bb85db0a
scenario pavia | pack e94004bc | old e94004bc
scenario otumba | pack a8ba2e7b | old a8ba2e7b
scenario canton | pack 883debdd | old 883debdd
scenario sanyuanli | pack e5510730 | old e5510730
scenario sekigahara | pack 1756a7c7 | old 1756a7c7
scenario nagashino | pack c5625cbe | old c5625cbe
scenario pyongyang | pack b36ec7f0 | old b36ec7f0
scenario byeokjegwan | pack d053e0d1 | old d053e0d1
scenario ronin47 | pack 10fc2a54 | old 10fc2a54
scenario shiroyama | pack 75c329dc | old 75c329dc
scenario sarhu | pack 1b4b3cd4 | old 1b4b3cd4
scenario cajamarca | pack 19be9ef1 | old 19be9ef1
scenario zeelandia | pack 6881bb24 | old 6881bb24
scenario nanjing | pack 1510bb48 | old 1510bb48
scenario mohi | pack f748d60a | old f748d60a
scenario ainJalut | pack 1152fb9e | old 1152fb9e
scenario tumu | pack db40d7e4 | old db40d7e4
scenario rhodes | pack 673998a9 | old 673998a9
scenario malta | pack 9899db15 | old 9899db15
scenario wokou | pack b224eafc | old b224eafc
scenario qiJiguang | pack ea098450 | old ea098450
scenario port | pack 1251fa48 | old 1251fa48
scenario pride | pack b6d969c8 | old b6d969c8
scenario subway | pack 554dcecc | old 554dcecc
card england/plate@england | pack man bd2f48a2 world 77051af4 | old man bd2f48a2 world 77051af4
card england/footSpear | pack man f4f6a7f7 world cc4a0450 | old man f4f6a7f7 world cc4a0450
card england/footBow | pack man 64915106 world 09b3f650 | old man 64915106 world 09b3f650
card england/peasant | pack man 64bd7bbe world 88b13960 | old man 64bd7bbe world 88b13960
card england/unskilled | pack man c1fc347b world 66390d24 | old man c1fc347b world 66390d24
card england/starved | pack man 5ced9ac2 world 94e42c28 | old man 5ced9ac2 world 94e42c28
card france/plate@france | pack man da72dbd4 world 77051af4 | old man da72dbd4 world 77051af4
card france/joan | pack man e37676fc world 65f002fc | old man e37676fc world 65f002fc
card france/footSpear@france | pack man 80fd429b world cc4a0450 | old man 80fd429b world cc4a0450
card empire/maximilian | pack man 44f38ad6 world 3902efb4 | old man 44f38ad6 world 3902efb4
card empire/hammer | pack man 0ac66a40 world 78d77230 | old man 0ac66a40 world 78d77230
card empire/plate@empire | pack man daf682b3 world 77051af4 | old man daf682b3 world 77051af4
card empire/arquebus | pack man 2a163055 world 52970260 | old man 2a163055 world 52970260
card empire/halberdier | pack man 1bd14c57 world 66390d24 | old man 1bd14c57 world 66390d24
card empire/doppelsoeldner | pack man f099e498 world 66390d24 | old man f099e498 world 66390d24
card swiss/halberdier@swiss | pack man 6906a388 world 66390d24 | old man 6906a388 world 66390d24
card genoa/plate@genoa | pack man 8cca6009 world 77051af4 | old man 8cca6009 world 77051af4
card genoa/crossbowman | pack man 3c1c5496 world 1d7c4af8 | old man 3c1c5496 world 1d7c4af8
card spain/hidalgo | pack man 559aba32 world 48028164 | old man 559aba32 world 48028164
card spain/arquebusier | pack man c0451546 world e02eff8c | old man c0451546 world e02eff8c
card spain/rodelero | pack man 729a160f world c4390724 | old man 729a160f world c4390724
card dutch/vocPikeman | pack man 4d378c00 world 5979b8e8 | old man 4d378c00 world 5979b8e8
card dutch/vocMusketeer | pack man d6ab9761 world e02eff8c | old man d6ab9761 world e02eff8c
card orders/plate@orders | pack man 9684ba46 world 77051af4 | old man 9684ba46 world 77051af4
card orders/templar | pack man b0ea20db world 77051af4 | old man b0ea20db world 77051af4
card romans/centurion | pack man f623f873 world a0a0ec90 | old man f623f873 world a0a0ec90
card romans/legionary | pack man b8354917 world a1ee09b8 | old man b8354917 world a1ee09b8
card gladiators/scissor | pack man 43c0088f world 4d900ee0 | old man 43c0088f world 4d900ee0
card gladiators/secutor | pack man 916078d5 world 3f1ac9dc | old man 916078d5 world 3f1ac9dc
card gladiators/murmillo | pack man e593f7b2 world 4d900ee0 | old man e593f7b2 world 4d900ee0
card gladiators/hoplomachus | pack man 9a48bfd7 world bdb01fb8 | old man 9a48bfd7 world bdb01fb8
card gladiators/thraex | pack man f7e458cd world 8b9a5e18 | old man f7e458cd world 8b9a5e18
card gladiators/maximus | pack man d248b2ae world 77051af4 | old man d248b2ae world 77051af4
card gladiators/commodus | pack man 56e86f71 world f7531fcc | old man 56e86f71 world f7531fcc
card gladiators/retiarius | pack man 910c7aa8 world ce44bf9c | old man 910c7aa8 world ce44bf9c
card gladiators/lorarius | pack man 2cac8058 world 0e5c2140 | old man 2cac8058 world 0e5c2140
card britain/lineInfantry | pack man 188c8c25 world b90ad428 | old man 188c8c25 world b90ad428
card frenchEmpire/cuirassier | pack man bc04beb1 world 76895c70 | old man bc04beb1 world 76895c70
card frenchEmpire/lineInfantry@frenchEmpire | pack man b2bf92d1 world b90ad428 | old man b2bf92d1 world b90ad428
card russia/cuirassier@russia | pack man 25639cf3 world 76895c70 | old man 25639cf3 world 76895c70
card russia/lineInfantry@russia | pack man f1ce8d05 world b90ad428 | old man f1ce8d05 world b90ad428
card japanese/nanban | pack man 8d0760b2 world 01074264 | old man 8d0760b2 world 01074264
card japanese/kanabo | pack man b373c149 world dc169808 | old man b373c149 world dc169808
card japanese/odachi | pack man 699bfa12 world 4cee47d0 | old man 699bfa12 world 4cee47d0
card japanese/tosei | pack man ef6ed179 world b29e6fcc | old man ef6ed179 world b29e6fcc
card japanese/tametomo | pack man af95bffb world 0e4a0d3c | old man af95bffb world 0e4a0d3c
card japanese/naginata | pack man b7d20a03 world 09772280 | old man b7d20a03 world 09772280
card japanese/oyoroi | pack man df62490c world 49dbfaac | old man df62490c world 49dbfaac
card japanese/archer | pack man 14e5ccfb world fed6f684 | old man 14e5ccfb world fed6f684
card japanese/sohei | pack man 8c388ffd world e7a5a79c | old man 8c388ffd world e7a5a79c
card japanese/teppo | pack man 733b46df world 1b79e200 | old man 733b46df world 1b79e200
card japanese/ashigaruBow | pack man ccee70a3 world c508ab28 | old man ccee70a3 world c508ab28
card japanese/ashigaruSpear | pack man aeeff847 world 8939fcd0 | old man aeeff847 world 8939fcd0
card japanese/ronin | pack man bbdaba33 world eb6ce35c | old man bbdaba33 world eb6ce35c
card japanese/swordSaint | pack man 53e5b018 world 6162b5b8 | old man 53e5b018 world 6162b5b8
card japanese/wokou | pack man b23dedec world b23851b4 | old man b23dedec world b23851b4
card ming/ironManBlade | pack man 39715561 world f85e413c | old man 39715561 world f85e413c
card ming/ironManShield | pack man 9863d228 world f85e413c | old man 9863d228 world f85e413c
card ming/mingThreeEyed | pack man 92ee83ff world f57126cc | old man 92ee83ff world f57126cc
card ming/mingGuandao | pack man efd2ed5f world 2a7df728 | old man efd2ed5f world 2a7df728
card ming/mingEliteGun | pack man 433a34ae world a4c68348 | old man 433a34ae world a4c68348
card ming/mingEliteInfantry | pack man 04f0338a world 1883bf3c | old man 04f0338a world 1883bf3c
card ming/mingDangpa | pack man f5f93641 world cbcec210 | old man f5f93641 world cbcec210
card ming/mingEliteSpear | pack man 9797a95f world 0dc9f2a4 | old man 9797a95f world 0dc9f2a4
card ming/mingGun | pack man ca1651a3 world c1fc6740 | old man ca1651a3 world c1fc6740
card ming/mingBrigSpear | pack man 635ffbae world 98c5ae40 | old man 635ffbae world 98c5ae40
card ming/mingShield | pack man 554ba755 world a16fa8ac | old man 554ba755 world a16fa8ac
card ming/mingSpear | pack man 15852068 world f5469a58 | old man 15852068 world f5469a58
card ming/mingDao | pack man 2d635799 world b23851b4 | old man 2d635799 world b23851b4
card ming/mingCrossbow | pack man 309929c7 world c1fc6740 | old man 309929c7 world c1fc6740
card jurchen/ironPagoda | pack man b9161e0d world 7b6a81c0 | old man b9161e0d world 7b6a81c0
card jurchen/bannerGuandao | pack man 4b1dee8a world 748432c4 | old man 4b1dee8a world 748432c4
card jurchen/bannerSpear | pack man ac8ab4c9 world f3a76548 | old man ac8ab4c9 world f3a76548
card jurchen/bannerArcher | pack man a78e7ca9 world aaeb3df8 | old man a78e7ca9 world aaeb3df8
card jurchen/bayara | pack man 266a793c world d7b7ee98 | old man 266a793c world d7b7ee98
card jurchen/greenStandard | pack man f4e7e4e2 world d43ff05c | old man f4e7e4e2 world d43ff05c
card jurchen/guangxiBrave | pack man 8637f825 world e9256968 | old man 8637f825 world e9256968
card han/guanYu | pack man 51d8affe world 59721c94 | old man 51d8affe world 59721c94
card han/hanShield | pack man c520dce3 world 06931a54 | old man c520dce3 world 06931a54
card han/hanLancer | pack man b3f65e09 world 06931a54 | old man b3f65e09 world 06931a54
card han/hanCrossbow | pack man 9fc9ba79 world fec973f4 | old man 9fc9ba79 world fec973f4
card mongols/steppeShield | pack man b006df3e world 6ebb0ea4 | old man b006df3e world 6ebb0ea4
card mongols/mandukhai | pack man 2905ec9c world 61663464 | old man 2905ec9c world 61663464
card mongols/kheshig | pack man a2290aed world 6ebb0ea4 | old man a2290aed world 6ebb0ea4
card mongols/esen | pack man 3e1f634e world bedcc748 | old man 3e1f634e world bedcc748
card mongols/steppeArcher | pack man 1d68694b world 9a7e0a18 | old man 1d68694b world 9a7e0a18
card cumans/cuman | pack man 64c70f71 world a74d1228 | old man 64c70f71 world a74d1228
card ayyubids/saladin | pack man 4b372ba6 world 6216ac70 | old man 4b372ba6 world 6216ac70
card ottomans/sipahi | pack man d385e809 world 8774872c | old man d385e809 world 8774872c
card ottomans/gaziAlp | pack man 7c78cb7f world bfda3f10 | old man 7c78cb7f world bfda3f10
card ottomans/janissaryGun | pack man 573b9447 world 95ccc204 | old man 573b9447 world 95ccc204
card ottomans/azapArcher | pack man bfb67cd7 world f575ea94 | old man bfb67cd7 world f575ea94
card ottomans/azapSpear | pack man e36ae428 world c896197c | old man e36ae428 world c896197c
card ottomans/janissary | pack man b5eabf52 world e624faa4 | old man b5eabf52 world e624faa4
card mexica/jaguar | pack man 646712fb world 7183eff0 | old man 646712fb world 7183eff0
card mexica/eagle | pack man 851937fe world 373c3c68 | old man 851937fe world 373c3c68
card mexica/mexica | pack man b1ad586f world b100632c | old man b1ad586f world b100632c
card street/wuxia | pack man c3e474f7 world 0c49a210 | old man c3e474f7 world 0c49a210
card street/ladyAshford | pack man 6dd0a0bd world 18895b70 | old man 6dd0a0bd world 18895b70
card street/martialArtist | pack man e04a6c12 world b0aeb200 | old man e04a6c12 world b0aeb200
card street/lordAshford | pack man 1fafa18e world 1a7ef914 | old man 1fafa18e world 1a7ef914
card street/shaolin | pack man 55fd9924 world 9a31b938 | old man 55fd9924 world 9a31b938
card street/bat | pack man d82a4db2 world 1b17e4b8 | old man d82a4db2 world 1b17e4b8
card street/taichi | pack man 85bac709 world b23851b4 | old man 85bac709 world b23851b4
card street/knife | pack man 16c33b20 world 5e772b08 | old man 16c33b20 world 5e772b08
card street/street | pack man d8f9a8d9 world 08addbc0 | old man d8f9a8d9 world 08addbc0
card ring/judo | pack man a9ca4bcd world 7ced2e3c | old man a9ca4bcd world 7ced2e3c
card ring/taekwondo | pack man 1eacec9d world cb509624 | old man 1eacec9d world cb509624
card ring/sumo | pack man 5345df06 world c06060d0 | old man 5345df06 world c06060d0
card ring/mix | pack man df7237a5 world ef0d2552 | old man df7237a5 world ef0d2552
card ring/kickboxer | pack man 57b81c53 world 6113a0a4 | old man 57b81c53 world 6113a0a4
card ring/boxer | pack man e011924f world 4234559c | old man e011924f world 4234559c
card ring/brawler | pack man 9ab2af08 world ed5ffe20 | old man 9ab2af08 world ed5ffe20
card ring/muayThai | pack man 08255ddf world 92d4f528 | old man 08255ddf world 92d4f528
card law/specialForces | pack man b06720fa world d40b1048 | old man b06720fa world d40b1048
card law/flamer | pack man fa7e0f80 world d40b1048 | old man fa7e0f80 world d40b1048
card law/infantry | pack man 0e37e4a7 world d76ce038 | old man 0e37e4a7 world d76ce038
card law/firefighter | pack man 0813aafd world 71fe08e8 | old man 0813aafd world 71fe08e8
card law/swatShotgun | pack man e84f8180 world 4a2b9368 | old man e84f8180 world 4a2b9368
card law/pistol | pack man 5c00f559 world 778caf38 | old man 5c00f559 world 778caf38
card law/baton | pack man 1b6128b0 world 03fb61e0 | old man 1b6128b0 world 03fb61e0
card law/riot | pack man e08dd5ec world 60f7abb8 | old man e08dd5ec world 60f7abb8
card law/police | pack man 90461779 world 1e52d3ec | old man 90461779 world 1e52d3ec
card law/policeBaton | pack man 0e11eae2 world d63a4e88 | old man 0e11eae2 world d63a4e88
card machines/exoArmoured | pack man e32c6f24 world 2a7df728 | old man e32c6f24 world 2a7df728
card machines/combatBot | pack man fffc7edc world 8b7a16a8 | old man fffc7edc world 8b7a16a8
card machines/dogVision60 | pack man 5d1600fb world eb0329ba | old man 5d1600fb world eb0329ba
card machines/humanoid | pack man 1b65a56f world 9f72c7a0 | old man 1b65a56f world 9f72c7a0
card machines/miniHumanoid | pack man b0ae75f1 world ffe1f948 | old man b0ae75f1 world ffe1f948
card machines/dogSpot | pack man e6b61a64 world 36a63bf2 | old man e6b61a64 world 36a63bf2
card machines/dogGo2 | pack man 7134565b world af3b0cb6 | old man 7134565b world af3b0cb6
card optimal/kirbis | pack man 0adc086e world e11598b0 | old man 0adc086e world e11598b0
card optimal/orderBeta | pack man 13f8839a world 0b6cc530 | old man 13f8839a world 0b6cc530
card optimal/orderAlpha | pack man e4036192 world 0b6cc530 | old man e4036192 world 0b6cc530
card optimal/orderGamma | pack man dfb10200 world 539ac8e4 | old man dfb10200 world 539ac8e4
card optimal/orderPike | pack man 1af94658 world 5506c684 | old man 1af94658 world 5506c684
card optimal/orderShot | pack man 8584c19b world 2bb685c0 | old man 8584c19b world 2bb685c0
card optimal/orderEpsilon | pack man b135bacb world e238992c | old man b135bacb world e238992c
card primates/gorilla | pack man 5235727c world 1cdd8604 | old man 5235727c world 1cdd8604
card primates/hunter | pack man 69067567 world 0f323388 | old man 69067567 world 0f323388
card primates/chimp | pack man 0204a7f8 world 69c98fdc | old man 0204a7f8 world 69c98fdc
card primates/baboon | pack man fcbf6133 world 8654fd58 | old man fcbf6133 world 8654fd58
card primates/macaque | pack man 88e2a41f world dff77650 | old man 88e2a41f world dff77650
setup first | pack ee16d014 | old ee16d014
setup set | pack 7b0b820d | old 7b0b820d
setup allies | pack 21bdbce2 | old 21bdbce2
setup storage | pack d5697154 | old d5697154
random 1 england v france | pack d3fae4fc | old d3fae4fc
random 1 france v empire | pack 2db0c620 | old 2db0c620
random 1 empire v swiss | pack 71839b64 | old 71839b64
random 1 swiss v genoa | pack 9cf3fa34 | old 9cf3fa34
random 1 genoa v spain | pack d08eec15 | old d08eec15
random 1 spain v dutch | pack 847fe2e9 | old 847fe2e9
random 1 dutch v orders | pack d4018298 | old d4018298
random 1 orders v romans | pack e0bde6d3 | old e0bde6d3
random 1 romans v gladiators | pack d44c11ef | old d44c11ef
random 1 gladiators v goths | pack a9610498 | old a9610498
random 1 goths v britain | pack 3148d824 | old 3148d824
random 1 britain v frenchEmpire | pack 8aadefac | old 8aadefac
random 1 frenchEmpire v russia | pack f01f4a58 | old f01f4a58
random 1 russia v japanese | pack 5aa279f8 | old 5aa279f8
random 1 japanese v ming | pack 21ffe590 | old 21ffe590
random 1 ming v jurchen | pack d2e885bc | old d2e885bc
random 1 jurchen v han | pack 5361210e | old 5361210e
random 1 han v mongols | pack c987643e | old c987643e
random 1 mongols v cumans | pack 445354b4 | old 445354b4
random 1 cumans v xiongnu | pack 4bb01644 | old 4bb01644
random 1 xiongnu v huns | pack 3cfef2c0 | old 3cfef2c0
random 1 huns v parthians | pack 777bedb8 | old 777bedb8
random 1 parthians v ayyubids | pack a0a77fd1 | old a0a77fd1
random 1 ayyubids v ottomans | pack b6f62d0d | old b6f62d0d
random 1 ottomans v mexica | pack 4bf57388 | old 4bf57388
random 1 mexica v inca | pack f940f264 | old f940f264
random 1 inca v street | pack a9dad008 | old a9dad008
random 1 street v ring | pack b884c5a2 | old b884c5a2
random 1 ring v law | pack a0e87b7e | old a0e87b7e
random 1 law v machines | pack 3e429c8e | old 3e429c8e
random 1 machines v optimal | pack e417f2f8 | old e417f2f8
random 1 optimal v primates | pack 20bed8ee | old 20bed8ee
random 1 primates v england | pack b3b724b0 | old b3b724b0
random 2 england v france | pack 81277a6d | old 81277a6d
random 2 france v empire | pack 986ec465 | old 986ec465
random 2 empire v swiss | pack 5eedf809 | old 5eedf809
random 2 swiss v genoa | pack 093addc5 | old 093addc5
random 2 genoa v spain | pack dea5a555 | old dea5a555
random 2 spain v dutch | pack a76caaad | old a76caaad
random 2 dutch v orders | pack eb5af611 | old eb5af611
random 2 orders v romans | pack 1b785852 | old 1b785852
random 2 romans v gladiators | pack 075b3ed6 | old 075b3ed6
random 2 gladiators v goths | pack f468282d | old f468282d
random 2 goths v britain | pack 6e268009 | old 6e268009
random 2 britain v frenchEmpire | pack c2ccab85 | old c2ccab85
random 2 frenchEmpire v russia | pack ea435505 | old ea435505
random 2 russia v japanese | pack 044d0f3d | old 044d0f3d
random 2 japanese v ming | pack aff0aa99 | old aff0aa99
random 2 ming v jurchen | pack 5a6c60c1 | old 5a6c60c1
random 2 jurchen v han | pack 7255fd7f | old 7255fd7f
random 2 han v mongols | pack 65527f43 | old 65527f43
random 2 mongols v cumans | pack bed21d45 | old bed21d45
random 2 cumans v xiongnu | pack d41d49f1 | old d41d49f1
random 2 xiongnu v huns | pack 8ddc07dd | old 8ddc07dd
random 2 huns v parthians | pack 1f4035fd | old 1f4035fd
random 2 parthians v ayyubids | pack 9385c008 | old 9385c008
random 2 ayyubids v ottomans | pack b53e0ce0 | old b53e0ce0
random 2 ottomans v mexica | pack b9af9fc1 | old b9af9fc1
random 2 mexica v inca | pack dcbcb96d | old dcbcb96d
random 2 inca v street | pack 420f1281 | old 420f1281
random 2 street v ring | pack b0c2e453 | old b0c2e453
random 2 ring v law | pack 68c9adbb | old 68c9adbb
random 2 law v machines | pack a21f1c82 | old a21f1c82
random 2 machines v optimal | pack ed52e640 | old ed52e640
random 2 optimal v primates | pack c48f75bb | old c48f75bb
random 2 primates v england | pack 7073c259 | old 7073c259
random 3 england v france | pack 103d8fd6 | old 103d8fd6
random 3 france v empire | pack 57b5dba6 | old 57b5dba6
random 3 empire v swiss | pack 4e60b1f6 | old 4e60b1f6
random 3 swiss v genoa | pack adafeb26 | old adafeb26
random 3 genoa v spain | pack 43564956 | old 43564956
random 3 spain v dutch | pack 7273d16e | old 7273d16e
random 3 dutch v orders | pack 9e55d912 | old 9e55d912
random 3 orders v romans | pack b45a7b87 | old b45a7b87
random 3 romans v gladiators | pack aee84a9b | old aee84a9b
random 3 gladiators v goths | pack abd288c6 | old abd288c6
random 3 goths v britain | pack 8f21cf4e | old 8f21cf4e
random 3 britain v frenchEmpire | pack 5b8b3a82 | old 5b8b3a82
random 3 frenchEmpire v russia | pack 1d6999f2 | old 1d6999f2
random 3 russia v japanese | pack ee8df6ce | old ee8df6ce
random 3 japanese v ming | pack 57d6b7f2 | old 57d6b7f2
random 3 ming v jurchen | pack 113a5062 | old 113a5062
random 3 jurchen v han | pack 0fb03144 | old 0fb03144
random 3 han v mongols | pack 41facd68 | old 41facd68
random 3 mongols v cumans | pack 2c6c37aa | old 2c6c37aa
random 3 cumans v xiongnu | pack c063d0da | old c063d0da
random 3 xiongnu v huns | pack e66a7256 | old e66a7256
random 3 huns v parthians | pack 0e263e8a | old 0e263e8a
random 3 parthians v ayyubids | pack 3b71d6f3 | old 3b71d6f3
random 3 ayyubids v ottomans | pack 95bf5b07 | old 95bf5b07
random 3 ottomans v mexica | pack 8331356e | old 8331356e
random 3 mexica v inca | pack e614912a | old e614912a
random 3 inca v street | pack 8ce0f876 | old 8ce0f876
random 3 street v ring | pack e79d2faf | old e79d2faf
random 3 ring v law | pack 20111257 | old 20111257
random 3 law v machines | pack e4ccd937 | old e4ccd937
random 3 machines v optimal | pack d5692075 | old d5692075
random 3 optimal v primates | pack 6b023058 | old 6b023058
random 3 primates v england | pack c1ea5016 | old c1ea5016
random 4 england v france | pack 6eba906b | old 6eba906b
random 4 france v empire | pack e90c4497 | old e90c4497
random 4 empire v swiss | pack 9e00272b | old 9e00272b
random 4 swiss v genoa | pack 8ac5f40b | old 8ac5f40b
random 4 genoa v spain | pack 7eebef3b | old 7eebef3b
random 4 spain v dutch | pack 3400f6bf | old 3400f6bf
random 4 dutch v orders | pack c86d91af | old c86d91af
random 4 orders v romans | pack acba4e27 | old acba4e27
random 4 romans v gladiators | pack 359b95e3 | old 359b95e3
random 4 gladiators v goths | pack 1958a643 | old 1958a643
random 4 goths v britain | pack 5a339947 | old 5a339947
random 4 britain v frenchEmpire | pack 6eb44b6f | old 6eb44b6f
random 4 frenchEmpire v russia | pack 07d67ff3 | old 07d67ff3
random 4 russia v japanese | pack d74780d3 | old d74780d3
random 4 japanese v ming | pack 6266a28f | old 6266a28f
random 4 ming v jurchen | pack d2c07f87 | old d2c07f87
random 4 jurchen v han | pack 1d65f4e1 | old 1d65f4e1
random 4 han v mongols | pack e8cc9aad | old e8cc9aad
random 4 mongols v cumans | pack c7e7f27f | old c7e7f27f
random 4 cumans v xiongnu | pack e3e94297 | old e3e94297
random 4 xiongnu v huns | pack d0ad26db | old d0ad26db
random 4 huns v parthians | pack 308d23e3 | old 308d23e3
random 4 parthians v ayyubids | pack 610b565e | old 610b565e
random 4 ayyubids v ottomans | pack d0f3ef4e | old d0f3ef4e
random 4 ottomans v mexica | pack b49f58cb | old b49f58cb
random 4 mexica v inca | pack 57c9dae3 | old 57c9dae3
random 4 inca v street | pack bdd71d5b | old bdd71d5b
random 4 street v ring | pack bc5889d4 | old bc5889d4
random 4 ring v law | pack 19a206b8 | old 19a206b8
random 4 law v machines | pack f63ad7b4 | old f63ad7b4
random 4 machines v optimal | pack 080d2aea | old 080d2aea
random 4 optimal v primates | pack 309d1185 | old 309d1185
random 4 primates v england | pack f2f376a7 | old f2f376a7
```
