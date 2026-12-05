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
  'world.fighters[].body': 'BodyModel',
  // gearTraits' result (outfits.js:4442): the state's (C6b.2 ports gearTraits to make one); the table objects it holds are OWNED_ELSEWHERE.
  'world.fighters[].body.gear': 'GearTraits',
  'world.fighters[].body.segments<>': 'Segment',
  'world.fighters[].weapon': 'Weapon',
  'world.fighters[].shield': 'Shield',
  'world.fighters[].punch': 'Punch',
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
};

/**
 * Values the source leaves undefined where the census only ever saw a value (a path no corpus fight takes): the field is nullable and a
 * null writes `{u:1}` (Undefined), so a C#-made object says what the JS one does.
 */
export const UNDEFINED = {
  'world.fighters[].weapon.handling': 'weapons.js:2721 createWeapon sets `handling: undefined` (armFighter then sets it)',
  'world.debris[].wear.build.shaftRadius': 'weapons.js:1744 buildOf: `own.shaftRadius ?? spec.radius`, undefined for a spec with neither',
};

/**
 * Classes whose objects the source writes in an order picked by a key's value ([JsKeyOrders], E1): an event's keys follow its kind's
 * object literal, of which a kind may have several (`shot`: ranged.js:1218 a miss, its `...fields` last; :1270 a man hit;
 * physics/artillery.js:517 a gun's ball), and a key it writes holding undefined or null is written so.
 */
export const KEY_ORDERS = {
  'world.events[]': 'kind',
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
  // E2: one type for the terrain kind, C3a's, which memo.groundPlans is keyed by (EngineState.cs); world.groundFields<>.plan.terrain is the same object.
  'world.arena.terrain': { type: 'TerrainData', generator: 'Physics/Terrain.cs (C3a)', why: 'physics/terrain.js:184 createTerrain; groundplan.js:73 keys its plans by it' },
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
};

/**
 * Named classes the corpus never shows one object of, and why. Declared without fields (the hand-written Engine types name them);
 * the codec throws on any key it meets in one. Their fields wait for a corpus that holds them.
 */
export const UNSEEN = {
  'world.groundFields<>.plan': 'groundplan.js makeGroundPlan, only on a stage\'s terrain; no corpus fight is on a stage',
  'engine.ai.headcount': 'ai.js:932-942, set and cleared inside thinkEach: null at every step boundary',
};

/** Class names that must not be used for a generated class (types the generated code refers to, or Foundation's). */
export const RESERVED = ['List', 'OrderedMap', 'OrderedSet', 'JsValue', 'JsFunction', 'Sided', 'Rng', 'Js', 'Data', 'DataNode', 'Lifetime', 'Snapshot',
  'EngineState', 'PhysicsState', 'CrowdGridState', 'AiState', 'MemoTables', 'ProbeRecord', 'Stepping', 'Sim', 'P', 'Object', 'String', 'Type', 'Array', 'Math', 'Random',
  'Tables', 'Config'];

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
];

/** Objects that look like dictionaries to the rules but are records. */
export const RECORDS = [];

/** Classes that are one kind though the census never saw one object at both places. */
export const MERGE = [
  ['world.fighters[].weapon', 'world.fighters[].offWeapon'],
  ['engine.crowdgrid.crowdGrids.think', 'engine.crowdgrid.crowdGrids.step'], // crowdgrid.js:25, both newCrowdGrid()
  ['engine.ai.nearGrid', 'engine.ai.sightGrid'], // ai.js:904-905, both floorGrid()
];

/** Number fields that are integers by meaning (ids, indices, counts, steps): int, and the codec throws on a fraction. */
export const INTS = [
  'world.fighters[].id',
  'world.steps',
];
