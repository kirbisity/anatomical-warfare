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
  'world.fighters[].body.gear': 'GearTraits',
  // Not BodyInputs: C4a's Hacs.Sim.Body.BodyInputs is the leaf modules' view of these inputs (7 hand members, one not a key).
  'world.fighters[].body.inputs': 'BodyInputsRecord',
  'world.fighters[].body.segments<>': 'Segment',
  'world.fighters[].weapon': 'Weapon',
  'world.fighters[].weapon.spec': 'WeaponSpec',
  'world.fighters[].shield': 'Shield',
  'world.fighters[].shield.spec': 'ShieldSpec',
  'world.fighters[].punch': 'Punch',
  // Not MoveSpec: C2's Hacs.Sim.MoveSpec types the same moves.js objects from the tables, but not by key (HiltText/HiltFlag ...).
  'world.fighters[].punch.spec': 'PunchSpec',
  'world.fighters[].constraints[]': 'Constraint',
  'world.fighters[].atLimits[]': 'JointAtLimit',
  'world.fighters[].feet<>': 'Foot',
  'world.fighters[].arena': 'Arena',
  'world.pendingImpulses[]': 'Impulse',
  'memo.setSpecs<>': 'OutfitSpec',
  'world.groundFields<>.plan': 'GroundPlan',
  'engine.crowdgrid.crowdGrids': 'CrowdGrids',
  'engine.crowdgrid.crowdGrids.step': 'CrowdGrid',
  'engine.ai.nearGrid': 'FloorGrid',
  'engine.ai.headcount': 'Headcount',
  'world.fearMap.map': 'FearMap',
  'world.fighters[].mount': 'Horse',
};

/** Generated stand-ins for types other slices own (besides every class in Specs.Fields.g.cs), and their owner: slice E1 rebinds them. */
export const PROVISIONAL = {
  PunchSpec: 'the punch\'s move spec; C2\'s MoveSpec owns it',
  BodyInputsRecord: 'the body\'s inputs; C4a\'s Body.BodyInputs owns it',
};

/**
 * Keys the corpus never shows at a place but the source puts there, with the type their owner declares (listed in shape.json
 * review.added; the generator fails once the census sees one, so it is then typed from the census). COMPILE-ONLY: declared so
 * ported code that reads them compiles; no recorded state holds one, so no round trip has checked them (E1 adds an animal or
 * robot fight to the corpus).
 */
export const ADDED = {
  // body.js:921-997 the robots' and animals' fixed `build` (no corpus fight has one); C6a's type; joints.js:173 shoulderRangeOf reads it.
  'world.fighters[].body.inputs': { build: { type: 'Hacs.Sim.Body.BodyBuild', why: 'body.js:921-997 a fixed build (robots, animals); C6a\'s BodyBuild' } },
};

/**
 * Named classes the corpus never shows one object of, and why. Declared without fields (the hand-written Engine types name them);
 * the codec throws on any key it meets in one. Their fields wait for a corpus that holds them.
 */
export const UNSEEN = {
  // (world.arena.terrain, never seen either, a stage's: C3a's Hacs.Sim.Physics.TerrainData, which memo.groundPlans is keyed by.)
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
