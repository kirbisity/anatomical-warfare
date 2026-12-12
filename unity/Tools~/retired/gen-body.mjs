// The tables of src/body.js as typed C# (slice C6a): node unity/Tools~/gen-body.mjs [--check] -> Core/Body/BodyTables.g.cs and Core/Body/P.g.cs.
// The rules are gen-tables-lib.mjs's. A preset (PRESETS[key]) and DEFAULT_INPUTS are a body's inputs: one class, BodyInputs, the class aging.js
// and physiology.js already read (Core/Body/BodyInputs.cs declares sex, heightCm, age, exercise, calories, frame and HasBuild; this declares the
// rest). Body inputs are also made and changed in code (normaliseInputs), so BodyInputs is mutable. `build.shoulder` is in no table but
// joints.js:173 reads it (a build's own shoulder range), so it is declared from a sample. P (body.js:14, PARTICLES' indices) is constants.

import { generateModule, writeGenerated } from '../gen-tables-lib.mjs';
import { load } from '../golden/run.mjs';

// The keys Core/Body/BodyInputs.cs declares, by their C# types there (JsWith casts to them; an absent age is null, an absent heightCm NaN).
const C4A_DECLARED = { sex: 'string', heightCm: 'double', age: 'double?', exercise: 'double?', calories: 'double?', frame: 'string' };

await generateModule({
  generator: 'gen-body.mjs',
  module: 'src/body.js',
  moduleClass: 'BodyTables',
  namespace: 'Hacs.Sim.Body',
  out: 'Body/BodyTables.g.cs',
  dataFile: 'body.json',
  summary: 'The tables of src/body.js (immutable after Load), in the order the module declares them.',
  skip: ['P'],
  names: {
    'BodyTables.SEGMENTS.*': 'SegmentSpec',
    'BodyTables.ARM_LENGTHS.*': 'ArmLengthsSpec',
    'BodyTables.FRAMES.*': 'FrameSpec',
    'BodyTables.DEFAULT_INPUTS': 'BodyInputs',
    'BodyTables.PRESETS.*': 'BodyInputs',
    'BodyInputs.look': 'BodyLook',
    'BodyInputs.outfit': 'BodyOutfit',
    'BodyInputs.build': 'BodyBuild',
    'BodyBuild.shoulder': 'BuildShoulder',
    'BodyOutfit.tear': 'RagsPlain',
    // (One kind: a kit by name and design, `outfit.helm` and `outfit.arms`.)
    'BodyOutfit.helm': 'BodyOutfitKit',
    'BodyOutfit.arms': 'BodyOutfitKit',
  },
  // (`outfit.paint`: a design's parts by name, cast.js.)
  // (A6b: `inputs.makes`, a man's own make by weapon kind: its keys are data (weapon kinds), so a dictionary, as a shield's `makes` is.)
  maps: ['BodyTables.SEGMENTS', 'BodyTables.ARM_LENGTHS', 'BodyTables.FRAMES', 'BodyTables.PRESETS', 'BodyOutfit.paint', 'BodyInputs.makes'],
  // Keys no table holds that the source reads or the cast puts on a body's inputs (the second group: E1, the subset check of gen-shape.mjs
  // against the census of the state; cast.js and normaliseInputs make them).
  samples: {
    BodyBuild: { shoulder: { hanging: 1, level: 1, overhead: 1 } },
    // (The levels' casts, E1's widened corpus: `footStyle` loadout.js:211 a rider's foot weapon; `arms` loadout.js:262 { second, third };
    // an outfit's `sash`, `horse`, `courage`, `frenzy` and a badge's `border`, `tabard`: scenarios.js's sides.)
    // A6b (the world-0 corpus's keys, scratchpad needs/c7-1-world0-body-keys.md; the levels' presets, the order's casts):
    //   `aerobic` a man's own wind (levelmode/presets.js:184 noname 2, :200 vaelen 1.8; body.js:1292 reads it after the build's);
    //   `pistol` his own belt pistol, a weapon key or null for none (cast.js:1149 orderMan `spec.pistol`; outfits.js:4519 gearTraits tests
    //     `!== undefined`, so a key, null and absent are three apart): sampled null, which types it a JsValue (none but null: jskinds.mjs);
    //   `pod` his pod in the order's ranks (roster.js:301-306, cast.js:1149 ORDER_PODS; doctrine.js:136-145 podOf reads it);
    //   `facialHair` beside look.facialHair (roster.js:300 kirbis; nothing reads it, normaliseInputs's spread keeps it);
    //   `relentless` a boss who never gives ground (levelmode/presets.js:184 noname, :200 vaelen; ai.js:3942 relentless reads it);
    //   `helmetOffOnDeath` his helmet off as he dies (presets.js:184 noname; levelmode/level.js:314 dropHelmets reads it);
    //   `temperament` his own rhythm, any of four numbers (presets.js:185 noname `{ work: 1.4, burst: 1.3 }`; levelmode/level.js:297
    //     giveTemper spreads it over `{ work: 1, move: 1, burst: 1, mobility: 1 }`, ai.js cadenceOf's);
    //   `makes` his own make by weapon kind (cast.js:1149 orderMan `makes: { matchlock: 'plumbLine' }`; physics.js:393-394 weaponMakeFor
    //     reads `inputs.makes?.[kind]`): a dictionary (`maps`), a TableMap of make keys, as a table record holds one (ArchitectureTests
    //     TableRecordsHoldArraysNotLists); no code writes into it, and the codec makes one from an object row (D13).
    // SRC-MOVE-4 (night-r2 515af919): `merciless` he takes no one alive (levelmode/presets.js demonOdachi and torchSamurai; ai.js:3967
    //   merciless reads it): held by hand ahead of the census by SRC-MOVE-3 (Core/Body/BodyInputs.Merciless.cs), declared here as `relentless` is.
    // B-CEN: `doctrine` his army's way of fighting, stamped on each man it makes (randomarmy.js:133 rankMan `...(doctrine ? { doctrine } : {})`,
    //   ARMIES.optimal's 'pods'; doctrine.js:140 podOf and :145 doctrineOfInputs read it); `saved` a man loaded from a saved setup
    //   (custombattle.test.js 'a man loaded from a saved setup': `{ ...inputs, saved: true }`; savedsetups.js:161 fighterCode leaves it out).
    BodyInputs: {
      training: 1, bodyFat: 0.1, aptitude: 1, rankUnit: 'unit', polity: 'polity', simple: true, rosterKey: 'key', footStyle: 'style', arms: { second: 'w', third: 'w' },
      aerobic: 1, pistol: null, pod: 'pod', facialHair: 'f', relentless: true, merciless: true, helmetOffOnDeath: true, temperament: { work: 1, move: 1, burst: 1, mobility: 1 },
      makes: { matchlock: 'make' }, doctrine: 'doctrine', saved: true,
    },
    // (A6b: `hairNatural` a man's own hair colour under the grey, levelmode/presets.js:24 the forger; the builder reads it, main.js:3352.
    // `faceId` a photographed face, a facecatalog id, presets.js:239 pyFather, :246 pyDaughter; photoface.js:264 reads it.)
    BodyLook: { hairDealt: true, hairNatural: 'colour', faceId: 'id' },
    BodyOutfit: {
      badge: { field: 'f', mark: 'm', color: 'c', border: 'b', tabard: true }, theme: 't', paint: { part: 'colour' }, colors: { top: 't', bottom: 'b' }, tint: { armor: 'a', lace: 'l' },
      banner: 'b', crest: { mark: 'm', color: 'c' }, under: 'u', bareHead: true, sash: 's', horse: 'h', courage: 1, frenzy: true,
      // E3: what outfits.js reads and writes of it besides (C6b.2): the helmet and arm slots (`helm`, `arms`: `{ kind, design }` of the kit
      // they come from, setHelmSlot/setArmSlot :3913 :4162; `bareArms`), the finish (`steel`, `decor`: withFinish :228), and a man's own
      // figures over the kit's (`balance`, `extraMass`, `carriedShare`, `poise`: gearTraits :4447-4485).
      helm: { kind: 'k', design: 0 }, arms: { kind: 'k', design: 0 }, bareArms: true, steel: 's', decor: 'd', balance: 1, extraMass: 0.1, carriedShare: 0.1, poise: 0.1,
      // (A flamethrower's tanks on his back: physics/flame.js:133 withTanks writes `packKg`; body.js:1291, physics.js:9657 and
      // physics/heat.js:69 read it, `?? 0`.)
      packKg: 0.1,
    },
  },
  // (`design: null` is a design the source reads as 0: outfits.js:3831 `inputs.outfit?.design ?? 0`; so the key holds null as well as a number.)
  widen: { 'BodyOutfit.design': [null] },
  // (E3: a man's outfit is made and changed in place by outfits.js: setHelmSlot and setArmSlot write `outfit.helm`, `outfit.bareHead`, ...)
  mutable: { BodyInputs: { declared: C4A_DECLARED }, BodyOutfit: {} },
  // E3: `outfit.tear` is the kind of RAGS.plain (outfits.js:4604 ragTear, `{ ...RAGS.plain, ...outfit?.tear }`): gen-outfits' RagsPlain.
  external: [{ generator: 'gen-outfits.mjs', file: 'Gear/OutfitsTables.g.cs', namespace: 'Hacs.Sim', classes: ['RagsPlain'] }],
  // (`Field` is TableRecord's own member.)
  renames: { 'BodyOutfitBadge.field': 'FieldColour' },
  afterRead: { 'BodyInputs.build': 'HasBuild = Build != null;' },
});

const { P, PARTICLES } = await load('src/body.js');
PARTICLES.forEach((name, index) => {
  if (P[name] !== index) throw new Error(`P.${name} is not PARTICLES' index`);
});
const lines = [
  '// <auto-generated>',
  '// Generated by unity/Tools~/gen-body.mjs from the live src/body.js (frozen source commit): do not edit; rerun the script.',
  '// </auto-generated>',
  '',
  'namespace Hacs.Sim',
  '{',
  '    /// <summary>',
  '    /// The 15 particles\' indices (body.js:14 P, made from PARTICLES): a leaf of its own, so that pose and joints need not reach body\'s tables.',
  '    /// The names are BodyTables.Particles; P[name] by a runtime name is `Array.IndexOf(t.Body.Particles, name)`.',
  '    /// </summary>',
  '    public static class P',
  '    {',
  ...PARTICLES.map((name, index) => `        public const int ${name[0].toUpperCase()}${name.slice(1)} = ${index};`),
  '',
  '        /// <summary>PARTICLES.length.</summary>',
  `        public const int Count = ${PARTICLES.length};`,
  '    }',
  '}',
  '',
];
writeGenerated('gen-body.mjs', 'Body/P.g.cs', lines.join('\n'), `${PARTICLES.length} particles`);
