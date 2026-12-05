# C7.5e fire, guns, table duel: census needs

Root cause: no fight of the census corpus (oracle corpus, every SCENARIOS level at 300 steps, gorilla) and no stepdump fight
(`scenario-*`, `battle-*`, duel, 2v2, staff, sarhu60, animals) has a gun (artillery), a flamethrower or a lit torch. Checked by
building every SCENARIOS level (scenarioWorld(key, 1)): artillery 0, flame false, flamers 0, torches 0 in all 33. So the census
never saw `world.flame` or a non-null `world.artillery`, and the Flame and Artillery phases do real work in no probe.

Proposed corpus additions (each the source's own setup):
- artillery: test/artillery.test.js:25-34 `file(5)` (createWorld with `artillery: [{ kind: 'folangji', ... load: 'ball' }]`)
  and its canister world :63-69; or story/battles/03-pyongyang.js (guns `artillery:` :85, :146-188), 08-hunriver.js :100, :231.
- flame: test/flame.test.js:40-55 `douse('swordShield')` (roster 'flamer' / withTanks rifle vs a swordsman, flamePulse held 0.6 s),
  :145-160 the robot (machine) burning, :99-110 a man burning near two others.
- torch: test/torch.test.js:31-37 `held('pyFather')` (levelmode presets torchSamurai vs pyFather: createWorld makes world.flame.torches).

Fields (the C# state classes are hand-written in Physics/Flame.cs and Physics/Artillery.cs with [JsKeys] in the source literal's
order; proposed: OWNED_ELSEWHERE by those files, as Physics/Terrain.cs (C3a) owns arena.terrain, so the census types these places
as those classes and checks the subset):

- `world.flame` (absent from World): flame.js:122 `world.flame ??= { blobs: [], free: [], patches: [], valves: new Map() }`, then
  `.torches = true` (:388). Class FlameState (Flame.cs). Its parts:
  - `blobs[]`, `free[]`: the same lump objects move between the two lists (a pool: :213, :309-311): FlameBlob
    `{ x: [3], v: [3], fuel, age, owner (fighter id), corner }` (:213).
  - `patches[]`: FirePatch `{ x: [3] (the `at` array), fuel, age, wet (bool), seed }` (:329).
  - `valves`: a Map keyed by fighter id (number) of FlameValve `{ until (-Infinity at first), open, burst, carry, at: [3] }` (:165).
- `world.artillery` (JsValue, seen only null): artillery.js:172 `{ pieces, balls }` (ArtilleryState).
  - `pieces[]` (GunPiece, :165-170): `index, kind, spec, at: [x, z], facing, arc, bearing, elevation, crew: [ids], load, corner,
    ready, spent, seated, swapping, charging, rounds, mark (null | [3]), markId (null | id), pickIn, recoil, shots, hits, kills,
    firedAt (-Infinity), served`, then `ground` added by gunServe :294 (key order: the literal's, then ground).
    `spec` IS the table object ARTILLERY.pieces[kind] (identity): artillery.js needs to be an identity-recorded table module
    (probe/identity.mjs TABLE_MODULES) for E2's binding by path.
  - `balls[]` (GunBall, :362): `x, v, kg, radius, area, projectile, piece (index), gunner (id), kind, passed (a Set of fighter ids,
    numbers, and `h<horse id>` strings: :466, :401, :527), done, age`. `passed` is a Set of mixed kinds (OrderedSet<JsValue>).
  - `balls[].projectile` IS the object of the module memo GUN_PROJECTILES (artillery.js:379-381, by `${piece.kind}:${kind}`):
    shared by every ball of that gun and load, so snapshot rows are shared (SnapshotDiff checks sharing). An IDENTITY memo:
    needs a probe hook exposing GUN_PROJECTILES and a [Memo("artillery")] MemoTables field (probe/hooks.mjs, gen-shape probe
    list). Held for now as a get-only (transparent) MemoTables.GunProjectiles. Its keys `{ kg, area, velocity, curve }` (:379)
    are Physics.Projectile (C3a, ballistics.js's kind), whose declaration order differs (kg, velocity, calibre, area ...): it
    needs a [JsKeys]/key log for this literal's order.
- `fighter.burning` (JsValue, seen undefined): flame.js:483 `{ fuel, clothes, heat, through, part, reacted, rolling, running,
  rollClock, cryClock, side, since, machine }`, then `by` (:488). Tests write it without some keys (test/flame.test.js:106, :150;
  test/firesuit.test.js:41). Class ManBurning.
- `fighter.flameFright` (JsValue, seen undefined): a number (flame.js:686).
- `fighter.gunCrew` (JsValue, seen undefined): a number, the piece's index (artillery.js:163); battlegeneral.js:155 tests
  `=== undefined`.
- `fighter.seared` (absent): flame.js:453 an object by capsule key (a dictionary) of SearedPart `{ rise, areal }`; set undefined
  at :430 and :459; entries deleted at :427.
- `fighter.heatC` (absent): a number (flame.js:583; a machine's heat).
- `fighter.carriesLight` (absent): `{ kind: 'torch', hand: 'lHand' | 'rHand' }` (flame.js:407), set undefined at :403. CarriedLight.
- `fighter.suitSpent` (absent): a number (flame.js:519).
- `fighter.driven` (absent; only punch.driven is declared): lastgate.js:535, :546 (a bool); read by tableduel.js:161, ai.js:1011.
- `horse.burning` (absent on Horse): flame.js:494 `{ fuel, heat, since }` (HorseBurning).
- `horse.heatC` (absent on Horse): a number (flame.js:603).
- `horse.spec.machine`, `horse.spec.harm` (generic Spec): read by flame.js:601, :608, :286 (`fighter.mount.spec.machine`),
  artillery.js:544: E4's item (3), HorseBreed / RobotDog.
- `world.view` (absent): `{ at: [x, z], eye: [x, z], ahead, half, engaged }` read by tableduel.js:148, :166 (main.js:1073 sets it).
- `world.detailShare` (absent): a number (sim.js:204), read by tableduel.js:85.
- `world.ear` (absent): audio/log.js's guard (flame.js:557 soundVoice, artillery.js:370).
- Events (SimEvent): kinds missing from [JsKeyOrders] and keys missing from the class:
  - `cannon` (artillery.js:369): `time, kind, piece, gun, load, attacker, aimedAt, point, dir, effects`: `gun` (string), `load`
    (string), `dir` ([3]) missing.
  - `cannonHit` (artillery.js:411): `time, kind, piece, target, point, effects` (keys exist; the order does not).
  - `shot` by a gun (artillery.js:517): `time, kind, attacker, defender, weapon, gun, load, from, to, target, point, normal, harm,
    energy, deposited, armourTook, path, kept, effects`: `gun` is `true` here and a string in `cannon` (a mixed field: JsValue);
    `deposited`, `armourTook`, `path` missing. (E1's [JsKeyOrders] lists 3 `shot` orders; none is this one.)
  - `alight` (flame.js:460): `time, kind, fighter, attacker, effects` (keys exist; the order does not).
- `SimEvent.piece` (typed string, `[Js(Optional, Undefined)]`): artillery.js writes the gun's index, a number, in `cannon` (:369) and
  `cannonHit` (:411) (the string seen is another module's); a mixed field (JsValue), or a number for these kinds.
- `fighter.goTo` (typed `double[]`, no Undefined flag): tableduel.js:228 keepTable writes `fighter.goTo = undefined` (a man held at
  the table); artillery.js:221 serveGun writes null. Needs `[Js(Undefined = true)]` so the port can write undefined; C# writes null
  now (FireGunsGoldenTests reads the golden's undefined as null there, named at the site).
- `horse.air` (absent on Horse): read by tableduel.js:159 tableEligible (`fighter.mount.air`: a horse in the air, mounted.js).
- RESOLVED: `BodyOutfit.packKg` (flame.js:133 withTanks): E3, merged into this branch from the pilot at 4e883dd9 (with extraMass and
  carriedShare); withTanks is ported (its buildBody and outfitOf calls are placeholders: C6b.3, the D10 seam).
