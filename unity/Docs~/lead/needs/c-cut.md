# C-CUT needs and evidence (PARITY D57; design: unity/Docs~/lead/CONTENT-PACK.md)

## For the lead

1. **gate-lite**: nothing to change. Its loop is `unity/Tools~/gen-*.mjs`; the forty retired generators are in
   `unity/Tools~/retired/` and drop out. Nineteen stay in the loop: the places' 7, the story's and Last Gate's 3, the
   viewer's 8, and gen-tables-lib (skipped by the loop already). keylog-scan now skips a file headed "Hand-owned since D57"
   the way it skips a `.g.cs`. It was not run here (no gate); the change is one condition in Program.cs and Fix.cs.
2. **Other lanes' merges.** Fifty-seven engine `.g.cs` became `.cs` (`Gear/OutfitsTables.Data.cs` and
   `Physics/ShotTables.Data.cs`, because `OutfitsTables.cs` and `ShotTables.cs` are already the hand-written partials), and
   eleven content `.g.cs` became `.cs`. A lane that edits one of them merges by git's rename detection. A lane that
   *regenerates* one has to edit it by hand instead (B-CEN's census through gen-shape, any `gen-*.mjs --check` of its own).
   X1's files, Viewer, Showcase and B-CEN's test files are untouched.
3. **PARITY**: D57's row could say "done, C-CUT <head>" with the counts in the report. That is the lead's file.
4. **U-CB / Battle Mode** (owners of the screens): the game's battle list is `BattleFiles.List(scenarios)`: SCENARIOS'
   levels, then the battle files. "Save as battle" is `BattleFiles.Write(folder, key, battle, custom)`, the custom battle
   store's own text. In a player the save folder is `Application.persistentDataPath/battles`, given as a second
   `DataFolder` (`new BattleFiles(DataFolder.Content(), DataFolder.At(saved))`). That wiring is UI work and is not done here.
5. **The player**: `Assets/Hacs/Player/ContentFolderHook.cs` sets `HACS_CONTENT` to `StreamingAssets/Content` at start-up.
   It has not been run in a player; the first Unity sitting should check that a built player finds the pack. The editor
   needs no hook, because its working directory is the project.

## What is left (not this lane)

- **The engine's item tables** (weapons, loadout, outfits, outfitsets, peoples, horses, robotdogs) are hand-owned C# with
  their items still embedded. ENGINE-ARCHITECTURE S3/S4 moves those items to the pack.
- **Sim/Data's exported files** (weapons.json, outfits.json, horses.json, body.json, ...; `export-sim-data.mjs`) stay the
  engine's parameter files, read through `readData`. Three of them (scenarios.json, cast.json, custombattle.json) look
  unread by the sim now that the pack holds those tables. They were not audited here.
- **gen-shape's census tools** (shape.json, shape-overrides.mjs, probe-fields.json) are in place but no longer drive the
  Fields files.
- The test `ABattleAddedAsOneDataFileIsListedAndRunsToItsEnd` runs the whole createSim, Battle Mode's generals included. A
  custom battle's guards come from `RandomArmy.GuardRetainer` because `SimGenerals.Of` throws for custom battles
  ("guardRetainer: B6b's"). `SimGenerals.Of` could take the retainer now that RandomArmy ports it. That change is for the
  game's host (U-CB), and is not made here.

## Proof (a): world 0 from the pack against world 0 from the old tables

Run once on 4c01d185 + c7666c60, before the embedded JSON was deleted (`ContentPackProofTests`, deleted after; in git history).
One process held two kits: the old tables (each class's generator text, `EmbeddedText`) and the pack's files. First, all
eleven tables were compared as data: every key, in order, and every number bit for bit. Then world 0 was built for every
SCENARIOS level (seed 1), every roster card (the card's man against himself on the field), the four custom setups of
CustomWorld0Tests (first, set, allies, storage), and a random army for each of the 33 factions against the next faction at
seeds 1-4 (FreshSide). Result: **312 worlds, 312 equal, 312 made** (33 scenario, 143 card, 4 setup, 132 random).
`worldHash` (sim.js:347), the pack's world first; any world that differed would be marked OLD (none are):

```
scenario legion fb1c9a24
scenario mobei 1e31f6ab
scenario carrhae bf080c6c
scenario catalaunian d315943d
scenario rebellion 42ed5011
scenario hattin b7474429
scenario thirty a2f979d8
scenario agincourt f30a953d
scenario cerignola bb85db0a
scenario pavia e94004bc
scenario otumba a8ba2e7b
scenario canton 883debdd
scenario sanyuanli e5510730
scenario sekigahara 1756a7c7
scenario nagashino c5625cbe
scenario pyongyang b36ec7f0
scenario byeokjegwan d053e0d1
scenario ronin47 10fc2a54
scenario shiroyama 75c329dc
scenario sarhu 1b4b3cd4
scenario cajamarca 19be9ef1
scenario zeelandia 6881bb24
scenario nanjing 1510bb48
scenario mohi f748d60a
scenario ainJalut 1152fb9e
scenario tumu db40d7e4
scenario rhodes 673998a9
scenario malta 9899db15
scenario wokou b224eafc
scenario qiJiguang ea098450
scenario port 1251fa48
scenario pride b6d969c8
scenario subway 554dcecc
card england/plate@england 49b0f624
card england/footSpear 49b0f624
card england/footBow 49b0f624
card england/peasant 49b0f624
card england/unskilled 49b0f624
card england/starved 49b0f624
card france/plate@france 49b0f624
card france/joan 49b0f624
card france/footSpear@france 49b0f624
card empire/maximilian 49b0f624
card empire/hammer 49b0f624
card empire/plate@empire 49b0f624
card empire/arquebus 49b0f624
card empire/halberdier 49b0f624
card empire/doppelsoeldner 49b0f624
card swiss/halberdier@swiss 49b0f624
card genoa/plate@genoa 49b0f624
card genoa/crossbowman 49b0f624
card spain/hidalgo 49b0f624
card spain/arquebusier 49b0f624
card spain/rodelero 49b0f624
card dutch/vocPikeman 49b0f624
card dutch/vocMusketeer 49b0f624
card orders/plate@orders 49b0f624
card orders/templar 49b0f624
card romans/centurion 49b0f624
card romans/legionary 49b0f624
card gladiators/scissor 49b0f624
card gladiators/secutor 49b0f624
card gladiators/murmillo 49b0f624
card gladiators/hoplomachus 49b0f624
card gladiators/thraex 49b0f624
card gladiators/maximus 49b0f624
card gladiators/commodus 49b0f624
card gladiators/retiarius 49b0f624
card gladiators/lorarius 49b0f624
card britain/lineInfantry 49b0f624
card frenchEmpire/cuirassier 49b0f624
card frenchEmpire/lineInfantry@frenchEmpire 49b0f624
card russia/cuirassier@russia 49b0f624
card russia/lineInfantry@russia 49b0f624
card japanese/nanban 49b0f624
card japanese/kanabo 49b0f624
card japanese/odachi 49b0f624
card japanese/tosei 49b0f624
card japanese/tametomo 49b0f624
card japanese/naginata 49b0f624
card japanese/oyoroi 49b0f624
card japanese/archer 49b0f624
card japanese/sohei 49b0f624
card japanese/teppo 49b0f624
card japanese/ashigaruBow 49b0f624
card japanese/ashigaruSpear 49b0f624
card japanese/ronin 49b0f624
card japanese/swordSaint 49b0f624
card japanese/wokou 49b0f624
card ming/ironManBlade 49b0f624
card ming/ironManShield 49b0f624
card ming/mingThreeEyed 49b0f624
card ming/mingGuandao 49b0f624
card ming/mingEliteGun 49b0f624
card ming/mingEliteInfantry 49b0f624
card ming/mingDangpa 49b0f624
card ming/mingEliteSpear 49b0f624
card ming/mingGun 49b0f624
card ming/mingBrigSpear 49b0f624
card ming/mingShield 49b0f624
card ming/mingSpear 49b0f624
card ming/mingDao 49b0f624
card ming/mingCrossbow 49b0f624
card jurchen/ironPagoda 49b0f624
card jurchen/bannerGuandao 49b0f624
card jurchen/bannerSpear 49b0f624
card jurchen/bannerArcher 49b0f624
card jurchen/bayara 49b0f624
card jurchen/greenStandard 49b0f624
card jurchen/guangxiBrave 49b0f624
card han/guanYu 49b0f624
card han/hanShield 49b0f624
card han/hanLancer 49b0f624
card han/hanCrossbow 49b0f624
card mongols/steppeShield 49b0f624
card mongols/mandukhai 49b0f624
card mongols/kheshig 49b0f624
card mongols/esen 49b0f624
card mongols/steppeArcher 49b0f624
card cumans/cuman 49b0f624
card ayyubids/saladin 49b0f624
card ottomans/sipahi 49b0f624
card ottomans/gaziAlp 49b0f624
card ottomans/janissaryGun 49b0f624
card ottomans/azapArcher 49b0f624
card ottomans/azapSpear 49b0f624
card ottomans/janissary 49b0f624
card mexica/jaguar 49b0f624
card mexica/eagle 49b0f624
card mexica/mexica 49b0f624
card street/wuxia 49b0f624
card street/ladyAshford 49b0f624
card street/martialArtist 49b0f624
card street/lordAshford 49b0f624
card street/shaolin 49b0f624
card street/bat 49b0f624
card street/taichi 49b0f624
card street/knife 49b0f624
card street/street 49b0f624
card ring/judo 49b0f624
card ring/taekwondo 49b0f624
card ring/sumo 49b0f624
card ring/mix 49b0f624
card ring/kickboxer 49b0f624
card ring/boxer 49b0f624
card ring/brawler 49b0f624
card ring/muayThai 49b0f624
card law/specialForces 49b0f624
card law/flamer 49b0f624
card law/infantry 49b0f624
card law/firefighter 49b0f624
card law/swatShotgun 49b0f624
card law/pistol 49b0f624
card law/baton 49b0f624
card law/riot 49b0f624
card law/police 49b0f624
card law/policeBaton 49b0f624
card machines/exoArmoured 49b0f624
card machines/combatBot 49b0f624
card machines/dogVision60 49b0f624
card machines/humanoid 49b0f624
card machines/miniHumanoid 49b0f624
card machines/dogSpot 49b0f624
card machines/dogGo2 49b0f624
card optimal/kirbis 49b0f624
card optimal/orderBeta 49b0f624
card optimal/orderAlpha 49b0f624
card optimal/orderGamma 49b0f624
card optimal/orderPike 49b0f624
card optimal/orderShot 49b0f624
card optimal/orderEpsilon 49b0f624
card primates/gorilla 49b0f624
card primates/hunter 49b0f624
card primates/chimp 49b0f624
card primates/baboon 49b0f624
card primates/macaque 49b0f624
setup first ee16d014
setup set 7b0b820d
setup allies 21bdbce2
setup storage d5697154
random 1 england v france d3fae4fc
random 1 france v empire 2db0c620
random 1 empire v swiss 71839b64
random 1 swiss v genoa 9cf3fa34
random 1 genoa v spain d08eec15
random 1 spain v dutch 847fe2e9
random 1 dutch v orders d4018298
random 1 orders v romans e0bde6d3
random 1 romans v gladiators d44c11ef
random 1 gladiators v goths a9610498
random 1 goths v britain 3148d824
random 1 britain v frenchEmpire 8aadefac
random 1 frenchEmpire v russia f01f4a58
random 1 russia v japanese 5aa279f8
random 1 japanese v ming 21ffe590
random 1 ming v jurchen d2e885bc
random 1 jurchen v han 5361210e
random 1 han v mongols c987643e
random 1 mongols v cumans 445354b4
random 1 cumans v xiongnu 4bb01644
random 1 xiongnu v huns 3cfef2c0
random 1 huns v parthians 777bedb8
random 1 parthians v ayyubids a0a77fd1
random 1 ayyubids v ottomans b6f62d0d
random 1 ottomans v mexica 4bf57388
random 1 mexica v inca f940f264
random 1 inca v street a9dad008
random 1 street v ring b884c5a2
random 1 ring v law a0e87b7e
random 1 law v machines 3e429c8e
random 1 machines v optimal e417f2f8
random 1 optimal v primates 20bed8ee
random 1 primates v england b3b724b0
random 2 england v france 81277a6d
random 2 france v empire 986ec465
random 2 empire v swiss 5eedf809
random 2 swiss v genoa 093addc5
random 2 genoa v spain dea5a555
random 2 spain v dutch a76caaad
random 2 dutch v orders eb5af611
random 2 orders v romans 1b785852
random 2 romans v gladiators 075b3ed6
random 2 gladiators v goths f468282d
random 2 goths v britain 6e268009
random 2 britain v frenchEmpire c2ccab85
random 2 frenchEmpire v russia ea435505
random 2 russia v japanese 044d0f3d
random 2 japanese v ming aff0aa99
random 2 ming v jurchen 5a6c60c1
random 2 jurchen v han 7255fd7f
random 2 han v mongols 65527f43
random 2 mongols v cumans bed21d45
random 2 cumans v xiongnu d41d49f1
random 2 xiongnu v huns 8ddc07dd
random 2 huns v parthians 1f4035fd
random 2 parthians v ayyubids 9385c008
random 2 ayyubids v ottomans b53e0ce0
random 2 ottomans v mexica b9af9fc1
random 2 mexica v inca dcbcb96d
random 2 inca v street 420f1281
random 2 street v ring b0c2e453
random 2 ring v law 68c9adbb
random 2 law v machines a21f1c82
random 2 machines v optimal ed52e640
random 2 optimal v primates c48f75bb
random 2 primates v england 7073c259
random 3 england v france 103d8fd6
random 3 france v empire 57b5dba6
random 3 empire v swiss 4e60b1f6
random 3 swiss v genoa adafeb26
random 3 genoa v spain 43564956
random 3 spain v dutch 7273d16e
random 3 dutch v orders 9e55d912
random 3 orders v romans b45a7b87
random 3 romans v gladiators aee84a9b
random 3 gladiators v goths abd288c6
random 3 goths v britain 8f21cf4e
random 3 britain v frenchEmpire 5b8b3a82
random 3 frenchEmpire v russia 1d6999f2
random 3 russia v japanese ee8df6ce
random 3 japanese v ming 57d6b7f2
random 3 ming v jurchen 113a5062
random 3 jurchen v han 0fb03144
random 3 han v mongols 41facd68
random 3 mongols v cumans 2c6c37aa
random 3 cumans v xiongnu c063d0da
random 3 xiongnu v huns e66a7256
random 3 huns v parthians 0e263e8a
random 3 parthians v ayyubids 3b71d6f3
random 3 ayyubids v ottomans 95bf5b07
random 3 ottomans v mexica 8331356e
random 3 mexica v inca e614912a
random 3 inca v street 8ce0f876
random 3 street v ring e79d2faf
random 3 ring v law 20111257
random 3 law v machines e4ccd937
random 3 machines v optimal d5692075
random 3 optimal v primates 6b023058
random 3 primates v england c1ea5016
random 4 england v france 6eba906b
random 4 france v empire e90c4497
random 4 empire v swiss 9e00272b
random 4 swiss v genoa 8ac5f40b
random 4 genoa v spain 7eebef3b
random 4 spain v dutch 3400f6bf
random 4 dutch v orders c86d91af
random 4 orders v romans acba4e27
random 4 romans v gladiators 359b95e3
random 4 gladiators v goths 1958a643
random 4 goths v britain 5a339947
random 4 britain v frenchEmpire 6eb44b6f
random 4 frenchEmpire v russia 07d67ff3
random 4 russia v japanese d74780d3
random 4 japanese v ming 6266a28f
random 4 ming v jurchen d2c07f87
random 4 jurchen v han 1d65f4e1
random 4 han v mongols e8cc9aad
random 4 mongols v cumans c7e7f27f
random 4 cumans v xiongnu e3e94297
random 4 xiongnu v huns d0ad26db
random 4 huns v parthians 308d23e3
random 4 parthians v ayyubids 610b565e
random 4 ayyubids v ottomans d0f3ef4e
random 4 ottomans v mexica b49f58cb
random 4 mexica v inca 57c9dae3
random 4 inca v street bdd71d5b
random 4 street v ring bc5889d4
random 4 ring v law 19a206b8
random 4 law v machines f63ad7b4
random 4 machines v optimal 080d2aea
random 4 optimal v primates 309d1185
random 4 primates v england f2f376a7
```

## Proofs (b)-(e)

- (b) ContentPackTests.EveryPackFileLoadsWritesAndLoadsAgainToTheSameDataAndText: all 12 files (11 tables and the skirmish)
  come back the same as data and as text.
- (c) ABattleAddedAsOneDataFileIsListedAndRunsToItsEnd: battles/field-skirmish.json is listed after SCENARIOS' 33 levels.
  Run through the whole createSim, it ended in 16,714 steps (278.6 s) and red won. On the first run, world 0 came from
  createWorld only and had no Battle Mode generals; that battle did not end in 600 s. Arming the generals is the mechanism
  that made the difference, so the test now goes through the whole createSim.
- (d) One filtered job (Content, Custom, Factions, LevelWorld0, Muster, PackModules, RandomArmy, RankMakes, Roster, Setups,
  UnitEdit, Scenario, SnapshotTables, Architecture, BattleWhole's TheRowsHold and exact rows, AiOrdersGolden): 441 tests,
  429 passed, 0 failed, 12 skipped. The skipped tests were already ignored or inconclusive.
- (e) One mutation job. With the number parse broken (Data.cs, times 1 + 2^-52), 4 ContentPackTests go red, (b) among them.
  With the sort broken (DataFolder, OrdinalIgnoreCase), AFolderListsItsJsonFilesSortedOrdinal goes red. Both files were
  restored, and git showed them equal to the commit.
