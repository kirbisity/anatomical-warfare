// The reviewed decisions the census cannot make (unity/ENGINE-DESIGN.md 5.1), read by gen-shape.mjs. Labels are the census'
// paths: `world.fighters[].weapon` (`[]` an array's elements, `{}` a Set's, `<key>` and `<>` a Map's keys and values).
// A label names the class of the objects seen there; one class may have many labels (the same objects seen at several places).

/** Classes written by hand (not generated): the probe root's frame and Foundation's Rng. Their fields are not declared from here. */
export const HAND_WRITTEN = {
  '': 'ProbeRecord',
  engine: 'EngineState',
  'engine.physics': 'PhysicsState',
  'engine.crowdgrid': 'CrowdGridState',
  'engine.ai': 'AiState',
  'engine.audiolog': 'AudioLogState',
  memo: 'MemoTables',
  'world.rng': 'Rng',
};

/** Class names, where the rule (the key, PascalCase; a collection's element singular) is not the name the port uses. */
export const NAMES = {
  world: 'World',
  'world.fighters[]': 'Fighter',
  'world.events[]': 'SimEvent',
  // FX1 (84c30a2f) declares `partial class Debris : IJsKeyLogged` (Engine/JsKeyLog.cs), so the census class of world.debris[] (and
  // world.fighters[].lying, the same) is named here, as SimEvent is: else gen-shape reserves the name and calls it WorldDebris.
  'world.debris[]': 'Debris',
  // A4f (94a37bee) declares `partial class Stance : IJsKeyLogged` (Engine/Stance.cs, Engine/JsKeyLog.cs): named here, else IntentStance.
  'world.fighters[].intent.stance': 'Stance',
  // Body/Maiming.cs (IMaimFighter, OpenArtery) and AI/AiFns.Mind.Rout.cs use FighterVessel: named here, else Vessel (A8b-1b deleted Maiming's).
  'world.fighters[].vessels[]': 'FighterVessel',
  // A8b-1b (d05d632c) declares `partial class Wading : IJumpWading` (Engine/Fighter.Jump.cs:49): named here, else FighterWading.
  'world.fighters[].wading': 'Wading',
  // C8f (c6343b1a) declares `partial class Finisher` (Engine/Finisher.cs, SpareCall): named here, else FighterFinisher (A11c: the base's
  // `--census --check` was out of date by this one name).
  'world.fighters[].finisher': 'Finisher',
  // A5a-null declares `partial class Pod : IJsKeyLogged` (Engine/JsKeyLog.cs; AI/DoctrineFns.Move.cs PodOrNew): named here, else FighterPod
  // (CENSUS-3: the base's `--census a11c/census.json --check` was out of date by this one name, FIX-M16's finding 6).
  'world.fighters[].pod': 'Pod',
  // B1b-2 declares `partial class Place : IJsKeyLogged` (Engine/JsKeyLog.cs; AI/FinisherFns.Start.cs AlongPlace, NoPlace): named here, else
  // FinisherPlace.
  'world.fighters[].finisher.place': 'Place',
  // AUD-b (6d139a35) declares `partial class Sound : IJsKeyLogged` (Engine/JsKeyLog.cs; Physics/SoundLog.Writers.cs): named here, else the
  // generator reserves the name for the hand-written partial and gives world.sounds[] another (CENSUS-3: the base's check, World.Fields.g.cs).
  'world.sounds[]': 'Sound',
  // B2-3 (15c259e4) declares `partial class Command : IOrderView` (Engine/Views.cs): named here, else the generator reserves the name and calls
  // world.commands<> WorldCommand (CORE-FIX-1: the base's `--census census-3/census.json` was out of date by this one name).
  'world.commands<>': 'Command',
  // B5s (the review of B5r, N1) declares `partial class GroupCommand : IJsKeyLogged` (Engine/JsKeyLog.cs: a side's arms in the order they were
  // given orders, command.js:995 `Object.values(arms)`): named here, else the generator reserves the name and calls it WorldGroupCommand.
  'world.groupCommands<>': 'GroupCommand',
  // B1b-2 r2 (fe503efe) declares `partial class Clinch : IJsKeyLogged` (Engine/JsKeyLog.cs:149): named here, else the generator reserves the
  // name and calls world.fighters[].clinch FighterClinch (SRC-MOVE-4: the first gen-shape run since; the lead's ruling, as Command and Debris).
  'world.fighters[].clinch': 'Clinch',
  // B3-S (fcfd4152) declares `partial class Stage` (Engine/Stage.Hooks.cs, the IStage seam): named here, else the generator reserves the name
  // and calls world.stage WorldStage (B-CEN: the first gen-shape run since).
  'world.stage': 'Stage',
  // FieldWorks.cs's stand-in `Hurdle` reserved the name when CENSUS-3's census generated, and the committed readers say HorseHurdle.
  'world.horses[].hurdle': 'HorseHurdle',
  'world.fighters[].body': 'BodyModel',
  // gearTraits' result (outfits.js:4442): the state's (C6b.2 ports gearTraits to make one); the table objects it holds are OWNED_ELSEWHERE.
  'world.fighters[].body.gear': 'GearTraits',
  'world.fighters[].body.segments<>': 'Segment',
  'world.fighters[].weapon': 'Weapon',
  'world.fighters[].shield': 'Shield',
  'world.fighters[].punch': 'Punch',
  // B10b: the cut across a man's trunk (physics.js:10077 severTrunk); never seen by the census (UNSEEN), its keys the source's literal (ADDED).
  'world.fighters[].trunkCut': 'TrunkCut',
  // B-CEN: a big battle's detail load (detailload.js:79 newDetailLoad), never seen (UNSEEN), its keys the source's literal (ADDED). Named so
  // (not WorldDetailLoad): Content/Detail/DetailLoad.cs's own stand-in of that name is gone, the census' class in its place.
  'world.detailLoad': 'DetailLoadState',
  // B-CEN: a couched charge's backing off (ai.js:3054 couchedCharge `fighter.couched ??= { backUntil }`), never seen (UNSEEN): the object the
  // `couched` JsValue holds beside the strings 'striking' and 'done' (PLACE_TYPES).
  'world.fighters[].couched': 'Couching',
  'world.fighters[].constraints[]': 'Constraint',
  'world.fighters[].atLimits[]': 'JointAtLimit',
  'world.fighters[].feet<>': 'Foot',
  'world.fighters[].arena': 'Arena',
  'world.pendingImpulses[]': 'Impulse',
  'world.groundFields<>.plan': 'GroundPlan',
  'engine.crowdgrid.crowdGrids': 'CrowdGrids',
  'engine.crowdgrid.crowdGrids.step': 'CrowdGrid',
  'engine.ai.nearGrid': 'FloorGrid',
  'engine.ai.headcount': 'Headcount',
  'world.fearMap.map': 'FearMap',
  'world.fighters[].mount': 'Horse',
  // E4b: the classes Engine/JsKeyLog.cs gives a key log (a partial of each in Core/Engine), named as the rule names them. A hand-written
  // partial reserves a name the generator would otherwise take; a NAMES name is one Core/Engine may declare beside it.
  'world.fighters[].intent': 'Intent',
  'world.arena.works.soft[]': 'Soft',
  'world.walkFields<>.grid.works.soft[]': 'GridWorksSoft',
  // C7.1 (TA6): formUp's drill spread `{ ...drillOf(leader), ...sideDrill }` (formation.js:195) keeps the spread's key order (a partial in
  // Engine/WorldOptions.cs gives it a key log).
  'world.formations<>.drill': 'Drill',
  // E4a: names a wider corpus would move (a class first met at another place now), kept as the port knows them.
  'world.fighters[].body.gear.cover': 'Cover',
  'world.fighters[].armourWear.pieces<>': 'Piece',
  'world.siegeLadders[].piece': 'Wall', // fieldworks.js compileWorks' wall piece: fighters[].alongWall.wall, worksState.closed[], a ladder's `piece`
  'world.arena.works.walls[]': 'WorksWall', // the works spec's wall (story/ground/walls.js)
  'world.siegeLadders[].piece.cover': 'WallCover',
  'world.fighters[].capsuleCache.list[]': 'CapsuleCacheList', // (with capsuleCache.shoulders, MERGE)
  // E4a: the names the physics slices gave their stand-ins for these kinds (C7.3a, C7.5a, C7.5c, C7.5d, C7.5e), so a merge drops the stand-in.
  'world.fighters[].jump': 'JumpState',
  // jump.js jumpOf's and jumpLanding's results: C3b's Physics/Jump.cs JumpModel and JumpLandingResult are of these kinds, but are not
  // codec-shaped (no [JsKeys], not partial; JumpModel lacks `blocked`): generated here until C3b's are, then OWNED_ELSEWHERE by Jump.cs.
  'world.fighters[].jump.model': 'JumpTry',
  'world.fighters[].jump.landing': 'JumpLanding',
  'world.fighters[].diveRoll': 'DiveRollState',
  'world.fighters[].diveRoll.model': 'DiveRollModel',
  'world.fighters[].diveRoll.model.capacity': 'DiveRollCapacity',
  'world.fighters[].nausea': 'NauseaState',
  'world.nets[]': 'NetInFlight',
  'world.siegeLadders[]': 'SiegeLadder',
  'world.fighters[].climbing': 'LadderClimb',
  'world.fighters[].caught': 'BrushHold',
  'world.arena.works.ladders[]': 'WorksLadder',
  'world.horses[].legs<>': 'HorseLeg',
  'world.flame': 'FlameState',
  'world.flame.blobs[]': 'FlameBlob',
  'world.flame.patches[]': 'FirePatch',
  'world.flame.valves<>': 'FlameValve',
  'world.fighters[].burning': 'ManBurning',
  'world.fighters[].carriesLight': 'CarriedLight',
  'world.artillery': 'ArtilleryState',
  'world.artillery.pieces[]': 'GunPiece',
  'world.artillery.balls[]': 'GunBall',
  'world.artillery.pieces[].spec': 'GunPieceSpec', // ARTILLERY.pieces[kind] (artillery.js), the table object: no table generator types it yet
  'world.artillery.pieces[].spec.canister': 'GunCanisterSpec',
  // E4c: the names C7.5e's Flame.cs gave its stand-ins for these kinds (flame.js:453 a seared part, :494 a burning mount), so they go.
  'world.fighters[].seared<>': 'SearedPart',
  'world.horses[].burning': 'HorseBurning',
  // E4c: a man's states C7.3b read through stand-ins of these names (Intent.Poses.cs; physics.js:3861 onKnees, :3869 stoopPose, :3722
  // rallyPose, :3795 tendingPose), so they go; `KneelState` also keeps world.stage.aware.minds[].kneel's own name, Kneel.
  'world.fighters[].kneel': 'KneelState',
  'world.fighters[].lowStrike': 'LowStrikeState',
  'world.fighters[].rally': 'RallyState',
  'world.fighters[].tending': 'TendingState',
  // E4c: names E4a's census gave by place, kept where an E4c fight's new class met first would take them (the Last Gate's `arena.ride`
  // would rename the rider's Ride and RidePlan, which AI/RidingFns reads), and the level's bandage action, which would be named `Action`
  // beside System.Action.
  'world.fighters[].ride': 'Ride',
  'world.fighters[].ride.plan': 'RidePlan',
  'world.stage.level.action': 'LevelAction',
};

/**
 * Values the source leaves undefined where the census only ever saw a value (a path no corpus fight takes): the field is nullable and a
 * null writes `{u:1}` (Undefined), so a C#-made object says what the JS one does.
 */
export const UNDEFINED = {
  'world.fighters[].jump.over': 'physics.js:4703 startJump `over: leap ? leap.over : undefined` (the corpus saw leaps only)',
  'world.fighters[].weapon.handling': 'weapons.js:2721 createWeapon sets `handling: undefined` (armFighter then sets it)',
  'world.debris[].wear.build.shaftRadius': 'weapons.js:1744 buildOf: `own.shaftRadius ?? spec.radius`, undefined for a spec with neither',
  'world.fighters[].goTo': 'tableduel.js:228 keepTable writes `fighter.goTo = undefined` (a man held at the table; artillery.js:221 serveGun writes null)',
  // (A map: its field's Undefined is its values' (SnapshotCodec ElementUndefined), so a C#-made map's null entry writes undefined.)
  'world.quarter': 'physics.js:2489 createWorld `quarter: { red: formation.red?.quarter, blue: formation.blue?.quarter }`, undefined for a side with none (needs/c7-1.md)',
  // (A list: its field's Undefined is its elements' (SnapshotCodec ElementUndefined), as a map's: a C#-made ring's empty slots then write
  // undefined, as the source's record does. CENSUS-3, AUD-b's finding 1.)
  'world.sounds': 'audio/log.js:44 `world.sounds ??= new Array(SOUND_RING)`: its holes, the slots no event has filled yet, are undefined',
};

/**
 * Classes whose objects the source writes in an order picked by a key's value ([JsKeyOrders], E1): an event's keys follow its kind's
 * object literal, of which a kind may have several (`shot`: ranged.js:1218 a miss, its `...fields` last; :1270 a man hit;
 * physics/artillery.js:517 a gun's ball), and a key it writes holding undefined or null is written so.
 */
export const KEY_ORDERS = {
  'world.events[]': 'kind',
};

/**
 * E4a: the key orders of event kinds no corpus fight makes, from the source's literal (`[order, where]`; a key marked `:u` the literal can
 * write undefined, `:n` null), after the census' own orders of the class ([JsKeyOrders]): a C#-made event of the kind then writes the
 * source's order, not the declaration's. COMPILE-ONLY: no recorded event checks them (shape.json review.addedKeyOrders). The generator
 * fails once the census sees one (drop it then).
 */
export const ADDED_KEY_ORDERS = {
  'world.events[]': {
    throwFailed: [['time,kind,attacker,defender,effects', 'physics/grappling.js:357']],
    takedownFailed: [['time,kind,attacker,defender,effects', 'physics/grappling.js:439']],
    // (quiverEmpty and resupplied: the census' since CENSUS-3's train:resupply.)
    // (sprawl: the census' since SRC-MOVE-4's at 515af919, the fights there being other fights from their first rise on.)
    hangfire: [['time,kind,fighter,effects', 'physics/ranged.js:1118']],
    fragment: [['time,kind,attacker:u,defender,weapon,from,to,target,point,normal,harm,effects', 'physics/throwable.js:289 (`attacker: owner?.id`)']],
    smothered: [['time,kind,fighter,attacker,point,effects', 'physics/fieldworks.js:903']],
    cannonHit: [['time,kind,piece,target,point,effects', 'physics/artillery.js:411']],
    alight: [['time,kind,fighter,attacker,effects', 'physics/flame.js:460']],
    // SRC-MOVE-4 (the second): a low kick blocked by a checked shin, no guard on its line (no `covered`: physics.js:9491 writes it only with a
    // guard), the kick's rebound on the kicker's shin (:9325 kickRebound, :9407-9408 strikerDeltaV, strikerShare) before :9757 transferred. No
    // corpus fight checks a low kick; the JS records it so in ORC's cover fights styles-lowkick-checked step 9 and -breaks step 10.
    blocked: [
      ['time,kind,attacker,defender,weapon,target,speed,impulse,transferred,force,headDeltaV,point,normal,effects', 'physics/whip.js:183 (the lash on a shield)'],
      ['time,kind,attacker,defender,punch,target,speed,impulse,force,headDeltaV,effects,point,normal,harm,through,strikerDeltaV,strikerShare,transferred', 'physics.js:9489 through, :9325 kickRebound (:9407-9408), :9757 transferred; no guard, no covered (:9491)'],
    ],
    // B10b: a man cut through the trunk (severTrunk's literal, physics.js:10083); the part's own `severed` has debris, no trunk.
    severed: [['time,kind,fighter,attacker,joint,side,trunk,along,normal,travel,point,effects', 'physics.js:10083 severTrunk']],
    armourFell: [['time,kind,fighter,piece,construction,debris,point:u,effects', 'physics/armourwear.js:314 dropArmourPiece (`point: place?.point`)']],
  },
};

/**
 * B10b: a key of an event kind the source can write undefined where the census saw it hold a value only (a path no corpus fight takes), by
 * the path of the keyed class and the kind: `[JsKeyOrders]` then marks it `:u`, so a C#-made event of the kind with no value there writes
 * undefined (as the JS's `leap: undefined`, a key with no value, which no JSON line holds) and not null. The generator fails once the census
 * sees the key undefined there (drop it then).
 */
export const KIND_UNDEFINED = {
  'world.events[]': {
    jump: { leap: 'physics.js:4707 startJump `leap: leap ? leap.over : undefined` (the corpus saw a leap over a man only: no standing jump, the 32 x1 jumps)' },
  },
};

/** The C# files each table generator writes (read back by owned.mjs for OWNED_ELSEWHERE's types and its subset check). */
export const OWNER_FILES = {
  'gen-weapons.mjs': ['Gear/WeaponsTables.g.cs'],
  'gen-outfits.mjs': ['Gear/OutfitsTables.g.cs'],
  'gen-loadout.mjs': ['Gear/LoadoutTables.g.cs'],
  // BodyInputs is a partial: C4a's hand-written members (Body/BodyInputs.cs) and gen-body's.
  'gen-body.mjs': ['Body/BodyTables.g.cs', 'Body/BodyInputs.cs'],
  'gen-pose.mjs': ['Body/PoseTables.g.cs'],
  'gen-moves.mjs': ['MovesTypes.g.cs'],
  'gen-horses.mjs': ['Horses/HorsesTables.g.cs'],
  'gen-robotdogs.mjs': ['Horses/RobotDogsTables.g.cs'],
  // Not a generator: C3a's hand-written terrain (TerrainData, Solid, the SolidShape enum held as its JS string).
  'Physics/Terrain.cs (C3a)': ['Physics/Terrain.cs'],
};

/**
 * JS kinds another generator owns (ONE TYPE PER JS KIND): a table's objects, and objects made from them (a spread of one, as madeSpec's
 * `{ ...spec, ...own }`), are the owner's class wherever the state holds them. A place listed here is typed as the owner's class (`type`) or
 * as the owner's field (`like`: its type and [JsAny] hints); every place below it takes its type from the owner's fields. gen-shape fails
 * when the census saw a key there, at any depth, that the owner's class lacks (the subset check): the owner's generator must declare it.
 */
export const OWNED_ELSEWHERE = {
  'world.fighters[].weapon.spec': { type: 'WeaponSpec', generator: 'gen-weapons.mjs', why: 'WEAPONS[kind], madeSpec (physics.js:405), poleGripSpec (polegrip.js:53)' },
  'world.fighters[].shield.spec': { type: 'ShieldSpec', generator: 'gen-weapons.mjs', why: 'SHIELDS[kind] and its makes' },
  'memo.setSpecs<>': { type: 'OutfitSpec', generator: 'gen-outfits.mjs', why: 'outfits.js:3786 setSpec: OUTFITS[kind] or `{ ...spec, ...patch }`' },
  'world.fighters[].punch.spec': { type: 'MoveSpec', generator: 'gen-moves.mjs', why: 'MOVES[name] and the moves made from one' },
  'world.fighters[].body.inputs': { type: 'BodyInputs', generator: 'gen-body.mjs', why: 'body.js normaliseInputs: DEFAULT_INPUTS spread with the cast\'s' },
  // outfits.js:4442-4540 gearTraits: the table objects its traits hold, or objects made from them.
  'world.fighters[].body.gear.protection': { type: 'OutfitProtection', generator: 'gen-outfits.mjs', why: 'outfits.js:4455 layeredProtection over `{ ...NO_PROTECTION, ...spec.protection }`' },
  'world.fighters[].body.gear.under': { type: 'UnderArmourSpec', generator: 'gen-outfits.mjs', why: 'outfits.js:4441, :4462 underArmourOf: UNDER_ARMOUR[key]' },
  'world.fighters[].body.gear.handCover': { type: 'HandCover', generator: 'gen-outfits.mjs', why: 'outfits.js:4465 HAND_COVERS[...] or the arm piece\'s' },
  'world.fighters[].body.gear.footCover': { type: 'FootCover', generator: 'gen-outfits.mjs', why: 'outfits.js:4467 footCoverOf: FOOT_COVERS[kind]' },
  'world.fighters[].body.gear.cover.also': { like: 'OutfitSpec.coverAlso', generator: 'gen-outfits.mjs', why: 'outfits.js:4470 `spec.coverAlso ?? null`' },
  'world.fighters[].body.gear.gaps': { type: 'OutfitGaps', generator: 'gen-outfits.mjs', why: 'outfits.js:4499 spec.gaps or gapsWithArms/gapsWithHelm of it' },
  'world.fighters[].body.gear.helmet': { type: 'HelmetSpec', generator: 'gen-outfits.mjs', why: 'outfits.js:4503 HELMETS[kind], NO_HELMET or the kit\'s own' },
  'world.fighters[].body.gear.damageDealt': { type: 'OutfitDamageDealt', generator: 'gen-outfits.mjs', why: 'outfits.js:4532 `{ hand: 1, foot: 1, ...spec.damageDealt }`' },
  'world.fighters[].body.gear.drill': { like: 'OutfitSpec.drill', generator: 'gen-outfits.mjs', why: 'outfits.js:4490 `spec.drill ?? null`' },
  'world.fighters[].body.gear.fireproof': { like: 'OutfitSpec.fireproof', generator: 'gen-outfits.mjs', why: 'outfits.js:4494 `spec.fireproof ?? null`' },
  'world.fighters[].body.gear.mounted': { like: 'OutfitSpec.mounted', generator: 'gen-outfits.mjs', why: 'outfits.js:4521 `spec.mounted ?? null`' },
  'world.fighters[].body.gear.quiver': { like: 'OutfitSpec.quiver', generator: 'gen-outfits.mjs', why: 'outfits.js:4528 `spec.quiver ?? null`' },
  'world.fighters[].body.gear.assist': { like: 'OutfitSpec.assist', generator: 'gen-outfits.mjs', why: 'outfits.js:4535 `spec.assist ?? null`' },
  // CORE-FIX-1: a helmet knocked off carries the look of it, a copy of the worn look's head (one JS kind with OUTFITS' design heads: the
  // table's class, its keys in the look's order; needs/a8b1.md, ruling 6).
  'world.props[].head': { type: 'OutfitDesignHead', generator: 'gen-outfits.mjs', why: 'physics.js:7833 knockHelmetOff `head: { ...head }`, :7826 `outfitOf(inputs).look.head`' },
  // E2: one type for the terrain kind, C3a's, which memo.groundPlans is keyed by (EngineState.cs); world.groundFields<>.plan.terrain is the same object.
  'world.arena.terrain': { type: 'TerrainData', generator: 'Physics/Terrain.cs (C3a)', why: 'physics/terrain.js:184 createTerrain; groundplan.js:73 keys its plans by it' },
  // E4a: a horse's breed is the table's own object (mounted.js:121, :136 createHorse `spec: breed`, horses.js breedOf): a HORSES row or a
  // ROBOT_DOGS row, two tables of one kind ("a breed"), so two generated classes behind one face (Horses/HorsesTypes.cs IBreed). `of`: the
  // classes, in [JsAny] order (the codec makes a row as the first that binds every key: a HORSES row's keys are all a RobotDog's).
  'world.horses[].spec': { type: 'IBreed', of: ['HorseBreed', 'RobotDog'], generator: 'gen-horses.mjs, gen-robotdogs.mjs', why: 'mounted.js:121, :136 createHorse `spec: breed` (HORSES[key] or ROBOT_DOGS[key])' },
  // mounted.js:136 `gaits: breed.gaits ?? GAITS`: a robot dog's are its breed's own array (RobotDog.gaits), so the kind is gen-robotdogs';
  // mounted.js's GAITS is of it (every key a DogGait's; no generator reads mounted.js's tables yet: E4b records their identity).
  // mounted.js:136 `shape: breed.shape ?? HORSE_SHAPE`: a robot dog's shape is its breed's own (RobotDog.shape), a horse's mounted.js's
  // HORSE_SHAPE: one class holds both (the E4a merge onto the pilot): gen-robotdogs.mjs declares DogShape's `brain` from HORSE_SHAPE's
  // (samples), and gen-mounted.mjs reads HORSE_SHAPE and GAITS into those classes (Engine/MountedTables.g.cs).
  'world.horses[].shape': { like: 'RobotDog.shape', generator: 'gen-robotdogs.mjs', why: 'mounted.js:136 `breed.shape ?? HORSE_SHAPE` (a DogShape, or HORSE_SHAPE read as one: gen-mounted.mjs)' },
  'world.horses[].gaits': { like: 'RobotDog.gaits', generator: 'gen-robotdogs.mjs', why: 'mounted.js:136 `breed.gaits ?? GAITS`' },
};

/**
 * E4a: places whose C# type no owner gives one class for (two tables of one kind that no generator reads together): the type, and why.
 * The place's census class is still checked against its owners where they reach it.
 */
export const PLACE_TYPES = {
  // The E4a merge onto the pilot: the census saw numbers only; the source starts them null or leaves them out (C7.5d's reads):
  'world.fighters[].ladderQueue.ladder': { type: 'double?', why: 'physics/ladders.js:825 `fighter.ladderQueue ??= { ladder: null, lane: null, ... }` (ladderJoin sets it)' },
  'world.arena.works.ladders[].base': { type: 'double?', why: 'physics/ladders.js:222-223 `ladder.base ?? 0` (a works spec may leave it out)' },
  'world.arena.works.ladders[].run': { type: 'double?', why: 'physics/ladders.js:221 `ladder.run ?? 0.3` (a works spec may leave it out)' },
  // The census saw these only empty or undefined; the source says what they hold (C7.5d, C7.3a):
  'world.worksState.broken': { type: 'OrderedSet<double>', why: 'fieldworks.js:302-331 a Set of the stake ids broken (numbers)' },
  'world.fighters[].landBruise': { type: 'Sided<double>', why: 'physics.js:5001 `fighter.landBruise ??= { l: 0, r: 0 }`, :4770-4778 `= undefined` when healed' },
  // B10b: the census saw both undefined only (no corpus fight cuts a man through the trunk): physics.js:10077 severTrunk writes the cut, and
  // :10165 `defender.halves = [trunkHalf(...), trunkHalf(...)]`, each part one of him (`Object.create(defender)`: a man of his own arrays, the
  // rest his), so a Fighter in C#; simsnapshot.js throws on such a man, so no JS record holds one.
  'world.fighters[].trunkCut': { type: 'TrunkCut', why: 'physics.js:10077 severTrunk `defender.trunkCut = { joint, along, cos, normal, upper, time }`; :9933 trunkSection reads it as a truth' },
  'world.fighters[].halves': { type: 'List<Fighter>', why: 'physics.js:10165 severTrunk `defender.halves = [trunkHalf(defender, sides, false), trunkHalf(defender, sides, true)]`: the lower part, then the upper' },
  // The census saw a man's id only; a blow at no man holds null (C7.5c: whip.js:93 and physics.js:2898 test `punch.target === null`):
  'world.fighters[].punch.target': { type: 'double?', why: 'physics.js:3012 throwPunch `target: target?.id ?? null`' },
  // The census saw a man's id or undefined; the readers test `!== undefined`, so a null held there counts as holding (tableduel.js:160;
  // FireGunsGoldenTests' case `{ holding: null }`): undefined, null and a number told apart.
  'world.fighters[].holding': { type: 'JsValue', why: 'tableduel.js:160 `fighter.holding !== undefined` (null counts); brush.js:96, :156 write an id or undefined' },
  // A by-identity place (probe/census.mjs IDENTITY_PLACES: the census holds, never unions nor walks, what is there). ai.js:5190-5192 keeps
  // there the blow or the jump of his man: a Punch (a whiff, a committed blow) or a JumpState (his man in the air over a body on the floor,
  // physics/stepover.js; scenario:wokou step 1715). The type is the face of both (Engine/Fighter.Punished.cs IPunished, an interface as
  // IBreed is), with [JsAny] naming the two classes the codec makes it as (B10b: it was typed Punch, and AiFns.Decide.cs threw on a jump).
  'world.fighters[].aiPunished': { type: 'IPunished', any: ['Punch', 'JumpState'], why: 'ai.js:5191-5192 `fighter.aiPunished !== opened` then `= opened` (a whiff\'s punch or the other man\'s jump; held, compared by identity, never read through); physics.js:224 starts it undefined' },
  // The census saw men's ids only; a ball through a horse adds `h<id>` (C7.5e): one Set of both kinds, keyed as JS does (JsValue: SameValueZero).
  // The census saw a rank only; the volley starts with none (C8b's VolleyDue and volleyCalled read `=== volley.rank`):
  'world.formations<>.volley.rank': { type: 'double?', why: 'formation.js:349 volleyDue `formation.volley ??= { opened: -Infinity, rank: null, ranks: null }` (needs/c8b.md)' },
  'world.artillery.balls[].passed': { type: 'OrderedSet<JsValue>', why: 'physics/artillery.js:497 `ball.passed.add(victim.id)`, :527 `ball.passed.add(`h${hit.horse.id}`)`' },
  // E4c: the census types these two now (a LowStrikeState, a TendingState: A6's lowstrike:kneeling and level:bandage). Each stays the JsValue
  // E4a gave it, its object made as the class (`any`, [JsAny]), because ported lines of other slices read it as a JsValue: retyped with them.
  'world.fighters[].lowStrike': { type: 'JsValue', any: ['LowStrikeState'], why: 'lowstrike.js:206 `fighter.lowStrike = { target, move, ... }`, :212 and finisher.js:461 `= null`; WeaponIntent.cs:647 strokeTargets (B1b: its stoop through IntentFns.StoopShift) and Intent.Poses.cs LowStrikeOf read the JsValue' },
  // E4c: a low blow's stroke (lowstrike.js:274 `fighter.punch.low = true`): the census sees a bool now; Roots.cs:139 (A8b-1's) reads the JsValue.
  'world.fighters[].punch.low': { type: 'JsValue', why: 'lowstrike.js:274 `fighter.punch.low = true` (else undefined); Roots.cs:139 `JsValueRead.Truthy(punch.Low)` reads the JsValue E4a gave it' },
  'world.fighters[].tending': { type: 'JsValue', any: ['TendingState'], why: 'levelmode/items.js:42 `me.tending = { t: 0, seconds }`, :64, :75, :84 `= undefined`; Quadruped.cs:133 quadWanted and A8b-1\'s IJumpFighter seam read the JsValue' },
  // B1b-2 round 2: an event's `from` is mixed since the evade fights: a shot's or a fragment's point (ranged.js:1218/:1270, artillery.js,
  // throwable.js:289), an evade's striker id or null (physics.js:4757). Its arrays are points: the codec makes them double[] as the C# writes them.
  'world.events[].from': { type: 'JsValue', any: ['double[]'], why: 'physics.js:4757 an evade\'s `from: striker?.id ?? null` beside the shots\' muzzle point; ai.js:3580 keepShock reads `event.from[0]`, `[2]`' },
  // B1b-2: a tap's order (control:tap) holds no combination (`chosen.combo` null for a quick blow); the source says what a combo holds. No
  // source test asks one (strength 'combo'), so the census saw null only:
  'world.fighters[].orderCombo': { type: 'List<string>', why: 'control.js:1017, :1062, :1121 the rest of a combination: comboAfter\'s move names (:770), or null; :1149 shifted as each is thrown' },
  // B-CEN: the census saw `couched` a string only ('striking', 'done'); before the lance is couched he may back off for room, a while at most,
  // under an object of his own (the census never held one: no corpus lancer came on inside his point).
  'world.fighters[].couched': { type: 'JsValue', any: ['Couching'], why: 'ai.js:3054 couchedCharge `fighter.couched ??= { backUntil: world.time + charge.backFor }`, :3056 reads `fighter.couched.backUntil`; :3041 and :3043 `=== \'done\'`, `=== \'striking\'`, :3049 and :3066 write the strings' },
  // B-CEN (the lead: corpus-scenario-wokou step 1235 on X1's trajectories): the finisher's blade drawn by a man whose second weapon is gone
  // (`offWeapon` null: physics.js:486 goToGrips, :548 a second weapon let fall, :650 changeHands) keeps null, not undefined, and gives it
  // back so; the census saw a Weapon or undefined only.
  'world.fighters[].finisher.keep.offWeapon': { type: 'JsValue', any: ['Weapon'], why: 'physics.js:820 drawForFinisher `keep = { ..., offWeapon: fighter.offWeapon, ... }`: his second weapon, null where it is gone, undefined where he never had one; :835 restoreAfterFinisher `fighter.offWeapon = keep.offWeapon`' },
  // B-CEN: a pods' volley made fresh holds no rank yet (the census saw volleys opened only).
  'world.doctrineVolley<>.rank': { type: 'double?', why: 'doctrine.js:713 doctrineHoldsFire `??= { opened: -Infinity, rank: null }`; :719 `volley.rank = rank`; :715 reads `rank !== volley.rank`' },
};

/**
 * E4a: what the census saw at an OWNED_ELSEWHERE place that the owner's type does not hold yet (the owner's generator must declare it; not
 * this generator's to type), by the subset check's path, and why. Reviewed, so the check does not fail on them; listed in shape.json
 * review.ownerGaps. The codec throws on such a key in a record (no field binds it), naming the place. A listed path the census no longer
 * shows failing (the owner declared it) fails the run until taken out.
 * (A6b: the ten body.inputs keys the E4a corpus first reached, the levels' presets, story casts and the order's ranks, are gen-body.mjs's
 * BodyInputs and BodyLook keys now, so none is listed.)
 */
export const OWNER_GAPS = {
  // (CENSUS-3's one, world.fighters[].body.inputs.doctrine, the pods fights' rankMan stamp: gen-body.mjs's BodyInputs declares it since B-CEN.)
};

/** Generated stand-ins for types other slices own, and their owner (E0 had PunchSpec, BodyInputsRecord; E1 bound them to their owners). */
export const PROVISIONAL = {};

/**
 * Keys the corpus never shows at a place but the source puts there, with the type their owner declares (listed in shape.json
 * review.added; the generator fails once the census sees one, so it is then typed from the census). COMPILE-ONLY: declared so
 * ported code that reads them compiles; no recorded state holds one, so no round trip has checked them. (E0's one, body.inputs.build,
 * is gone: body.inputs is gen-body's BodyInputs, OWNED_ELSEWHERE, which declares `build` from the tables.) `after`: the key the source
 * writes it after (its place in Object.keys; else last).
 */
export const ADDED = {
  'world.fighters[].body.gear.cover': {
    arms: {
      type: 'ArmTable',
      after: 'also',
      why: 'outfits.js:4472 gearTraits `...(arms ? { arms: arms.table } : {})`: the arm slot\'s piece, armPieceOf\'s table (OutfitsTypes.cs ArmTable, the type of the same object at look.armor.arms); no corpus man wears another kit\'s arm guard or none (outfit.arms, outfit.bareArms)',
    },
  },
  // B10b: severTrunk's `trunkCut` (physics.js:10077): the keys of the literal, in its order, each always written.
  'world.fighters[].trunkCut': {
    joint: { type: 'string', present: true, why: 'physics.js:10077 `joint: section.joint` (waist or chest, trunkSection)' },
    along: { type: 'double', present: true, why: 'physics.js:10077 `along: section.along` (the cut height up the trunk, 0 to 1)' },
    cos: { type: 'double', present: true, why: 'physics.js:10077 `cos: section.cos` (the cosine of the lean of the blade)' },
    normal: { type: 'double[]', present: true, why: 'physics.js:10077 `normal: section.normal` ([forward, up, left] of the cut plane)' },
    upper: { type: 'bool[]', present: true, why: 'physics.js:10077 `upper: sides.upper` (trunkSides: by particle, true for the upper part)' },
    time: { type: 'double', present: true, why: 'physics.js:10077 `time: world.time`' },
  },
  // E4a: numbers the physics slices write that no corpus fight reaches (the source's tests set them up by hand or over minutes).
  'world.fighters[]': {
    coldHarm: { type: 'double?', why: 'physics/afflictions.js:322 `fighter.coldHarm = cold.harm` (after minutes of numb hands; test/afflictions.test.js cooled)' },
    supplied: { type: 'double?', why: 'physics/ranged.js:496 `fighter.supplied = (fighter.supplied ?? 0) + 1` (resupplyInLine, a formation\'s archer out of arrows)' },
    heatC: { type: 'double?', why: 'physics/flame.js:583 a machine\'s heat (a robot burning: test/flame.test.js:145-160)' },
    suitSpent: { type: 'double?', why: 'physics/flame.js:519 a fire suit\'s budget spent (test/firesuit.test.js)' },
    aiUnpinned: { type: 'double?', why: 'ai.js:2859 pressOn `fighter.aiUnpinned = world.time` (a relentless man stepping out from a wall: needs/c8d.md; no source test drives one there)' },
    cannotWield: { type: 'string', why: 'physics.js:340 armFighter `fighter.cannotWield = style.weapon` (a weapon too heavy for him to hold out, handling.js canHold; needs/c7-1.md)' },
  },
  // (world.horses[].clearance: the census' since CENSUS-3's dog:hurdle.)
  // CENSUS-3: a blow wound up at a robot dog early enough for it to dodge. No source test reaches robotJumps' dodge, and 36 plain fights of a
  // Go2 or a Spot against six armed presets (seeds 1-3, 900 steps; 2123 steps of a blow wound up at the dog) never set it (findings/census-3.md).
  'world.fighters[].punch': {
    dodgeSeen: { type: 'double?', why: 'riding.js:763 robotJumps `blow.dodgeSeen = fighter.id` (the dog\'s id: once a blow, it dodges)' },
  },
  // The slices' needs whose source line writes a plain value no corpus fight reaches:
  // The E4a merge: a roll's model keys set late in the roll, which no corpus roll reaches (C7.3a's DiveRoll reads them).
  'world.fighters[].diveRoll.model': {
    settle: { type: 'double?', why: 'physics/diveroll.js:645 `model.settle = (model.settle ?? 0) + dt`' },
    carried: { type: 'double?', why: 'physics/diveroll.js:647 `model.carried = Math.max(model.carried ?? 0, model.v[0])`' },
    hurt: { type: 'bool?', why: 'physics/diveroll.js:675 `model.hurt = true`' },
  },
  // (world.fighters[].defence.kind, physics.js:4751 an evade's: the census' since B1b-2's evade:duck and evade:aside.)
  'world.fighters[].intent': {
    // SRC-MOVE-4: the census at 515af919 sees no left elbow strike in a man's intent (37c54d48's did, in a fight that is another fight from
    // its first rise on), so `lElbow` is declared here as `rElbow` is, in its old place (after `check`): the same field, compile-only.
    lElbow: { type: 'double[]', after: 'check', why: 'physics.js:3545 `Object.assign(intent, strikeTargets(...))`, moves.js:2545 "any of lHand, rHand, lElbow, rElbow, ...": a left elbow strike (in the census until 37c54d48; SRC-MOVE-4)' },
    rElbow: { type: 'double[]', after: 'lElbow', why: 'physics.js:3545 `Object.assign(intent, strikeTargets(...))`, moves.js:2545 "any of lHand, rHand, lElbow, rElbow, ...": a right elbow strike (C6b.3)' },
  },
  'world.fighters[].cold': {
    groundUntil: { type: 'double?', why: 'physics/afflictions.js:246 `cold.groundUntil = time + spec.look` (a man down on chilling ground: groundChills)' },
    ground: { type: 'string', why: 'physics/afflictions.js:248 `cold.ground = surfaceAt(...)`, audio/surface.js\'s name (C7.5a)' },
  },
  'world.fighters[].mired': {
    byWater: { type: 'bool?', why: 'levelmode/level.js:270 `fighter.mired = { sunk: 0, footing, byWater: true }` (a level\'s water: C7.3a)' },
  },
  // E4c (SURF): a walk field's copy of the Last Gate's puddles (fieldworks.js:286 `{ surface: 'mud', ..., ...area }`): no corpus fight walks a
  // field of the Last Gate. (A puddle's copy writes `depth` after `water` and these before `edge`: a C#-made one writes them last.)
  'world.walkFields<>.grid.works.soft[]': {
    shape: { type: 'string', why: 'lastgate.js:464 a puddle\'s `shape: \'ellipse\'`, spread by fieldworks.js:286; fieldworks.js:468 softAt reads `area.shape`' },
    murk: { type: 'string', why: 'lastgate.js:464 `murk: \'puddle\'` (the view\'s), spread by fieldworks.js:286' },
    bare: { type: 'bool?', why: 'lastgate.js:464 `bare: true` (the view\'s), spread by fieldworks.js:286' },
  },
  // (world.fighters[].kneel's lean, hands and chained: the census' since CENSUS-3's heard:whipping, its kneeling prisoners.)
  'world.fighters[].beltPistol': {
    restUntil: { type: 'double?', why: 'physics/beltpistol.js:142 `fighter.beltPistol.restUntil = world.time + BELT_PISTOL.rest` (a drawn pistol put back unfired; :60 reads `restUntil ?? 0`)' },
  },
  // E4c: the camera's mark (sim.js:220 `world.view = ... command.view`, whose `at` the page sets: a table duel watched; ai.js:1110 perceptionOf).
  'world.view': {
    at: { type: 'double[]', why: 'sim.js:110 newCommand `view: { eye, ahead, half, at }` (`at`: what the camera looks at, [x, z]); ai.js:1110 `camera.at` (needs/c8b2.md)' },
  },
  world: {
    detailShare: { type: 'double?', why: 'sim.js:204 thinkStep `world.detailShare = ...` (a big battle\'s detail share, or the command\'s: C7.5e tableduel.js:85)' },
    // E4c (A11a): the verdict's one number battle:general (30 s, no side collapsed) does not reach: chaseOver runs only after a verdict.
    chaseQuietSince: { type: 'double?', why: 'battleend.js:308 `world.chaseQuietSince = null`, :311 `world.chaseQuietSince ??= world.time` (chaseOver, each step after the verdict)' },
    // B1b-2: the arm a side's orders go to (no source test chooses one; clearOrders, the Watch/Play switch, writes it empty).
    orderGroups: { type: 'OrderedMap<string, string>', why: 'command.js:236-237 chooseGroup `world.orderGroups ??= {}; world.orderGroups[by.corner] = next` (an arm\'s name by corner), :689 clearOrders `world.orderGroups = {}`; :227 reads `world?.orderGroups?.[by?.corner] ?? \'all\'`' },
    // B5r: giveFireOrder's two side maps (needs/b5r.md).
    fireSerial: { type: 'OrderedMap<string, double>', why: 'command.js:623-624 giveFireOrder `world.fireSerial ??= {}; world.fireSerial[by.corner] = world.orderCount` (audio/firecall.js reads it)' },
    fireBy: { type: 'OrderedMap<string, double>', after: 'fireSerial', why: 'command.js:626-627 giveFireOrder `world.fireBy ??= {}; world.fireBy[by.corner] = by.id` (the giver: audio/firecall.js)' },
    // B-CEN: a big battle's detail load (sim.js:204 thinkStep, each step a table duel is on and the command pins no share).
    detailLoad: { type: 'DetailLoadState', why: 'detailload.js:108 worldDetailShare `const load = (world.detailLoad ??= newDetailLoad())` (sim.js:204 thinkStep: a big battle\'s share, step by step)' },
  },
  // B-CEN: a couched charge's backing off (ai.js:3054): the literal's one key.
  'world.fighters[].couched': {
    backUntil: { type: 'double', present: true, why: 'ai.js:3054 `{ backUntil: world.time + charge.backFor }`; :3056 `world.time < fighter.couched.backUntil`' },
  },
  // B-CEN: the spot a pods' man keeps (doctrine.js:752 fileBehindPikes, :820 and :826 lineMove; :795, :805 written null).
  'world.fighters[].pod': {
    spot: { type: 'double[]', why: 'doctrine.js:752 `state.spot = [x, z]` (behind the pike), :795 and :805 `state.spot = null`, :820 `= docAt(fighter)`, :826 `= state.spot ?? docAt(fighter)`; :758, :832 read it' },
  },
  // B-CEN: detailload.js:79 newDetailLoad's literal `{ share: 1, smoothed: null, slowFor: 0, easyFor: 0 }`, each key always written; :87
  // keepDetailLoad changes them in place.
  'world.detailLoad': {
    share: { type: 'double', present: true, why: 'detailload.js:80 `share: 1`; :94, :97 keepDetailLoad `load.share = round(...)` (the detail share, thousandths)' },
    smoothed: { type: 'double?', present: true, why: 'detailload.js:80 `smoothed: null`; :89 keepDetailLoad `load.smoothed = load.smoothed === null ? cost : ...` (ms)' },
    slowFor: { type: 'double', present: true, why: 'detailload.js:80 `slowFor: 0`; :90 keepDetailLoad (s over the budget)' },
    easyFor: { type: 'double', present: true, why: 'detailload.js:80 `easyFor: 0`; :91 keepDetailLoad (s well under the budget)' },
  },
  // E4c (C8b): a standard's bearer lost (no corpus fight's leader falls with no general to take the standard).
  'world.standards<>': {
    lostAt: { type: 'double?', why: 'ai.js:1174 keepLeaders `standard.lostAt = world.time` (a new leader takes it with no general; :1189 reads `standard.lostAt ?? -Infinity`; needs/c8b2.md)' },
  },
  // E4c (REVIEW-3 G7): ai.js:942 countHeads' literal `{ world, counts, was, thinking: null }`, which lives only inside thinkEach (UNSEEN): a
  // record taken inside a think holds it (probes-a2, C7.3b's stages), so its keys are typed from the literal, each always written.
  'engine.ai.headcount': {
    world: { type: 'World', present: true, why: 'ai.js:942 `world` (the world thought for, by reference)' },
    counts: { type: 'OrderedMap<string, double>', present: true, why: 'ai.js:936, :940 `counts.set(other.corner, ...)`: men in the fight by corner (a Map)' },
    was: { type: 'byte[]', present: true, why: 'ai.js:937 `new Uint8Array(world.fighters.length)`, 1 by id for a man counted' },
    thinking: { type: 'Fighter', present: true, why: 'ai.js:942 `thinking: null`, then the man thinking now (ai.js recountHead)' },
  },
  // C7.4b (wounds): a man cut in two, a hung piece of armour falling, no corpus fight reaches. (A standing execution's finisher.mode, .tries and
  // punch.finisher.zone: the census' since B1b-2's execute:lodged.)
  'world.fighters[].severed[]': {
    trunk: { type: 'bool?', why: 'physics.js:10067 severTrunk `{ joint, side: \'\', trunk: true }`' },
  },
  'world.fighters[].armourWear': {
    fallenRow: { type: 'double?', why: 'physics/armourwear.js:289 `wear.fallenRow = Math.min(wear.fallenRow ?? Infinity, at.row)`' },
  },
  'world.fighters[].armourWear.pieces<>': {
    gone: { type: 'bool?', why: 'physics/armourwear.js:284 `piece.gone = true` (a hung piece whose cords are cut)' },
    debris: { type: 'double?', why: 'physics/armourwear.js:307 dropArmourPiece `piece.debris = world.debris.length`' },
  },
  // B10b: the event severTrunk writes for a man cut through the trunk (physics.js:10083): `trunk: true` and `along` in place of a part's `debris`.
  'world.events[]': {
    trunk: { type: 'bool?', after: 'side', why: 'physics.js:10083 the severed event of severTrunk `{ ..., joint, side, trunk: true, along, normal, travel, point, effects }`' },
  },
  'world.debris[]': {
    piece: { type: 'string', after: 'kind', why: 'physics/armourwear.js:309 dropArmourPiece `{ id, kind: \'armour\', piece, construction, owner, ... }`' },
    construction: { type: 'string', after: 'piece', why: 'physics/armourwear.js:309 (the fallen piece\'s construction)' },
    width: { type: 'double?', after: 'half', why: 'physics/armourwear.js:311 `half: length / 2, width, plate: true, resting: false` (Debris declares plate later: a C#-made armour debris writes plate out of the literal\'s place)' },
  },
  // B5r (a side's orders, end to end): keys the orders write that no census fight reaches (needs/b5r.md).
  'world.commands<>': {
    fromAdvance: { type: 'double?', after: 'group', why: 'command.js:923 becomeCharge `{ kind: \'charge\', by, at, dir, since, serial, group, fromAdvance: command.serial }` (an advance become a charge: its front within COMMAND.march.chargeAt of the enemy)' },
    ref: { type: 'double[]', after: 'anchor', why: 'command.js:784 startMarch `command.ref = ...` (To me keeping the formation: the offset comes to `him now - ref`; marchOn :845 reads it)' },
  },
  'world.wings': {
    ordered: { type: 'bool?', after: 'review', why: 'command.js:373 orderHorse `world.wings ??= { release: 0, by: Infinity, review: 0, ordered: true }` (Hold to the horse of a side with no wing waiting); :380 reads `!world.wings.ordered`' },
  },
};

/**
 * Named classes the corpus never shows one object of, and why. Declared without fields (the hand-written Engine types name them);
 * the codec throws on any key it meets in one. Their fields wait for a corpus that holds them.
 */
export const UNSEEN = {
  'world.fighters[].trunkCut': 'physics.js:10077 severTrunk: no corpus fight cuts a man through the trunk, and simsnapshot.js cannot write the man it leaves (his `halves` are Object.create(him))',
  'engine.ai.headcount': 'ai.js:932-942, set and cleared inside thinkEach: null at every step boundary',
  'world.detailLoad': 'detailload.js:108, made at a big battle\'s first think (sim.js:204); no corpus fight steps a world with a table duel on through thinkStep',
  'world.fighters[].couched': 'ai.js:3054 couchedCharge: held only while a lancer backs off inside his point before he couches it (no corpus fight)',
};

/** Class names that must not be used for a generated class (types the generated code refers to, or Foundation's). */
export const RESERVED = ['List', 'OrderedMap', 'OrderedSet', 'JsValue', 'JsFunction', 'Sided', 'Rng', 'Js', 'Data', 'DataNode', 'Lifetime', 'Snapshot',
  'EngineState', 'PhysicsState', 'CrowdGridState', 'AiState', 'MemoTables', 'ProbeRecord', 'Stepping', 'Sim', 'P', 'Object', 'String', 'Type', 'Array', 'Math', 'Random',
  'Tables', 'Config'];

/**
 * A5a-null-2b (DECISION-SETTER-LOG, gen-shape section 5b): the key-logged classes whose optional fields stay plain fields (no storage, no
 * setter-logged property), each with its reason. Every other generated IJsKeyLogged class with optional fields gets them.
 */
export const SETTER_OPT_OUTS = {
  // Its IJsKeyLogged partial and KeyLog setter are in Engine/WorldOptions.cs (another lane's file; the setter's mask needs the attach hook
  // there): a drill is made from its level's literal and spread (formation.js:195), its keys set nowhere after, so no first write is lost.
  Drill: 'its KeyLog setter is Engine/WorldOptions.cs\'s (not this slice\'s file): no first write after its making (formation.js:195)',
};

/** Field names, where the key PascalCase is not usable: `Random` is banned in Hacs.Sim (ArchitectureTests: no System.Random). */
export const FIELD_NAMES = {
  'world.random': 'RandomFunction',
};

/**
 * Objects used as dictionaries (keys are data: body parts, joints, corners, kinds), beside the ones the rules find (a key that is
 * not an identifier: an integer, `skirt:front`, `trunk|trunk|2|0`; or every key a side's corner). Read with `obj[key]` or walked
 * with Object.keys / entries in the source.
 */
export const DICTS = [
  'world.fighters[].body.segments', // body.js: by segment name
  'world.fighters[].damage', // physics.js:184, by part
  'world.fighters[].trauma',
  'world.fighters[].traumaDue',
  'world.fighters[].strain', // physics.js:6936, by joint
  'world.fighters[].limbCuts',
  'world.fighters[].capsuleCache.byKey',
  'world.fighters[].weapon.spec.makes', // physics.js:408 `spec.makes?.[make]`, by people
  'memo.setSpecs<>.protection.regions',
  'memo.setSpecs<>.gaps.hung',
  'world.groundFields', // groundplan.js:275, by `${corner}:${kind}`
  'world.trains',
  // E4a:
  // (A ridden horse is first met as world.fighters[].mount: both labels.)
  'world.horses[].wounds', // mounted.js:1558 harmHorse `horse.wounds[key] = (horse.wounds[key] ?? 0) + ...`: keys in the order the horse was struck
  'world.fighters[].mount.wounds',
  'world.horses[].legs', // mounted.js poseHorse `horse.legs[key] = { root, knee, hoof }` (:305 with `severed: true`), by leg
  'world.fighters[].mount.legs',
  'world.horses[].severedDebris', // mounted.js:1609-1625 severMountLeg `severedDebris[leg] = debris.id`, by leg
  'world.fighters[].mount.severedDebris',
  'world.fighters[].clinch.locked', // grappling.js:76-78 `locked[side] = true`: `{}`, then the sides in the order the hands take hold
  'world.stage.mechanisms', // levelmode/stage.js:286 `Object.fromEntries(...)`, by mechanism id (interact.js `stage.mechanisms[gate.id]`)
  'world.stage.level.spawns', // levelmode/level.js `level.spawns[fighter.spawn.id]`, by spawn id
  'world.stage.lurk', // levelmode/awareness.js:327 `world.stage.lurk[fighter.spawn.id] ??= {...}`, by spawn id
  // E4c:
  'world.fighters[].seared', // flame.js:453 `(man.seared ??= {})[capsule.key] ??= { rise, areal }`, by capsule key; :427 deletes an entry
  // SRC-MOVE-4 (515af919's tracker, b3's levelmode/awareness.js): the census saw one spawn id, `tracker`, as a key.
  'world.stage.tracks.men', // awareness.js:997 `tracks.men[fighter.spawn.id] ??= { leftAt, released, index, cold, lead }`, by spawn id
  'world.stage.level.checkpoint.tracks.men', // awareness.js:1182 tracksMark `structuredClone(tracks.men)`: the same map, by spawn id
];

/** Objects that look like dictionaries to the rules but are records. */
export const RECORDS = [];

/** Classes that are one kind though the census never saw one object at both places. */
export const MERGE = [
  ['world.fighters[].weapon', 'world.fighters[].offWeapon'],
  // B10b: a two-bladed move's second stroke (physics.js:3045 `fighter.punch.with = { type, spec, zone, t, age, aim, target, landed, load, at, edgeTilt,
  // heavy, beaten }`) is a stroke as the first is: strokeOf (:466) returns either as `the stroke`, and what reads one reads the other.
  ['world.fighters[].punch', 'world.fighters[].punch.with'],
  ['engine.crowdgrid.crowdGrids.think', 'engine.crowdgrid.crowdGrids.step'], // crowdgrid.js:25, both newCrowdGrid()
  ['engine.ai.nearGrid', 'engine.ai.sightGrid'], // ai.js:904-905, both floorGrid()
  // E4a:
  ['world.fighters[].weapon', 'world.fighters[].paired.weapon'], // physics.js:1850 `paired = { weapon: createWeapon(...) }`
  // physics.js:8617 shoulderCapsule's `{ key, a, b, radius }`, read by the code that reads list's entries (:8633-8634): one kind (C7.4a).
  ['world.fighters[].capsuleCache.list[]', 'world.fighters[].capsuleCache.shoulders'],
  // A projectile description (ballistics.js's kind): an arrow's (ranged.js:562) and a gun ball's (artillery.js:379 GUN_PROJECTILES).
  ['world.arrows[].projectile', 'world.artillery.balls[].projectile'],
  // jump.js jumpOf's result: a jump's model (physics.js:4695) and a dive roll's capacity.jump (diveroll.js:297).
  ['world.fighters[].jump.model', 'world.fighters[].diveRoll.model.capacity.jump'],
  // CENSUS-3 (the lead's ruling): an order, command.js:335 giveOrder's one literal, the side's (`world.commands[corner]`) or an arm's
  // (`world.groupCommands[corner][group]`: the foot, the shot, the horse); commandOf (:964) reads either as the order over a man.
  ['world.commands.red', 'world.groupCommands.red.foot'],
  ['world.commands.red', 'world.groupCommands.red.shot'],
  ['world.commands.red', 'world.groupCommands.red.horse'],
  // SRC-MOVE-4 (515af919's tracker, b3's): a mind's track is the config's with the spawn's spec over it, awareness.js:362
  // `trackSettings(aware.config.track, post.track)`, :918 `{ ...base, ...spec, round: { ...base.round, ...spec.round }, unseen: { ... } }`.
  ['world.stage.aware.config.track', 'world.stage.aware.minds[].track'],
];

/**
 * E4a: keys the source adds to an object after it made it (absent until then), where every object the census saw had them already:
 * optional (`[Js(Optional = true)]`), so a C#-made object writes no key the JS one lacks. (B-CEN: and keys another literal of the same
 * object leaves out, which no corpus object was made by.)
 */
export const LATER = {
  'world.fighters[].seated.turn': 'physics/mounted.js:860, :876, :950 make `seated = { y, v, lean, leanV }`; :904 adds `turn`',
  'world.fighters[].seated.reach': 'physics/mounted.js:951 adds `reach` (saddleReach)',
  // B-CEN: keys another literal of the same object leaves out (optional for the same reason: a C#-made object of that literal writes none).
  'world.fighters[].punch.finisher.body': 'finisher.js:632 executionProfile an edge\'s `{ gap, zone, blunt: 1, lean: 0, depth: 0 }` has no body (physics.js:10371 `punch.finisher?.body ?? thrustBodyShare(...)`)',
  'world.fighters[].punch.finisher.drive': 'finisher.js:632 an edge\'s profile has no drive (physics.js:10538 `punch.finisher?.drive ?? 0`)',
  'world.doctrineVolley<>.count': 'doctrine.js:713 a volley made fresh `{ opened: -Infinity, rank: null }` has no count; :720 `volley.count = (volley.count ?? 0) + 1` adds it (:259 keepDoctrine sets 0 on one opened)',
};

/** Number fields that are integers by meaning (ids, indices, counts, steps): int, and the codec throws on a fraction. */
export const INTS = [
  'world.fighters[].id',
  'world.steps',
];
