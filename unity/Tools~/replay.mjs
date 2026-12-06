// The recorder of slice G1 (the Unity battle viewer): fights a JS battle with its AI and writes a replay the Unity viewer plays
// (unity/Assets/Hacs/Viewer/Replays/<fight>.bytes). Node 22, no change to src/: the source is loaded as stepdump.mjs loads it
// (probe/corpus.mjs), unhooked.
//
//   node unity/Tools~/replay.mjs                      every pilot fight, into unity/Assets/Hacs/Viewer/Replays
//   node unity/Tools~/replay.mjs --fight duel         one of them
//   node unity/Tools~/replay.mjs --fight sarhu --men 600 --steps 240 --out <dir>   a bigger one (not a pilot: the viewer's stress case)
//   node unity/Tools~/replay.mjs --check              every pilot fight rerun in a fresh process and compared byte for byte
//                                                     with the file on disk, and its world at the end hashed (sim.js worldHash)
//                                                     against the same fight run unrecorded in another (the recorder changes
//                                                     nothing); exit 1 if one differs or is missing
//   node unity/Tools~/replay.mjs --fight duel --hash recorded|plain   that hash alone, of a recorded or an unrecorded run
//   node unity/Tools~/replay.mjs --list               the fights
//
// ---- HRPL format, version 12 (v11 to v1 below it) ----------------------------------------------------------------------------
// Version 12 (slice FX-A, the clash and the ground) is version 11 with an IMPACT block after the string table: for each event above, in its order,
// what the page reads of it for its sparks and its hit feel (impactrecord.mjs says what: impulse, edge energy, harm, normal, slide, flags).
// Files of versions 1 to 11 are still read; their events have none (the viewer then takes a middling strength and the blades' nearest point).
//
// Version 11 (slice G9a, the crowd's base body) is version 10 with, for every fighter, a CROWD block after his TACK block, the last of his
// header (below: his crowd colouring, and for the first man of each crowdKey drawn in a crowd, his base record on the crowd mesh). Files of
// versions 1 to 10 are still read; they have no CROWD block (their crowd men are drawn on the loft's crowd skin).
//
// ---- version 10 ---------------------------------------------------------------------------------------------------------------
// Version 10 (slice G7b, the horse's tack) is version 9 with, for a fighter who rides, a TACK block after his FACE block, the last of his header
// (OUTFIT v7, FACE v9, TACK v10; horsetackrecord.mjs says what: horse.corner, which colours the saddle cloth, and horse.finish, the bard's finish).
// Files of versions 1 to 9 are still read; they have no TACK block, and their horses are drawn without tack by a reader that finds no baked model
// for them (the C# builds none: hacs-horsetack.bytes holds them).
//
// ---- version 9 ---------------------------------------------------------------------------------------------------------------
// Version 9 (slice G5a, heads and photo faces) is version 8 with each fighter's FACE block after his OUTFIT block (the last of his
// header): facerecord.mjs says what each field is. str helm kind ('' none), u8 helm flags (1 closed, 2 hides the
// hair, 4 shows the beard, 8 open face), f64 morph[6] (facemorph.js faceMorphWeights' inputs: bmi, smi, bodyFat, exercise, frame, age),
// u8 cast (0: no photo face, nothing follows; else) u16 face (the index in assets/faces/manifest.json's faces), u32 skin, u32 hair, u32
// paint (the scalp's colour: the look's hairColor else the hair) ARGB, f64 jitter[3] (width, eyeRow, mouthRow), f64 detail[6] (seed,
// stubble, freckles, moles, redness, wrinkles), f64 age, str hairStyle, str facialHair, str hairLength, str hairScalp, f64 hairStubble
// (-1 none). The cast is photoFaceFor's, dealt in the page's own order (main.js rebuildViews: the leads first), never recomputed.
// A v8 or older file has none: its men are drawn as G1 drew them, with the look's skin. v9 carries the EXPR block as v8 does.
//
// ---- version 8 ---------------------------------------------------------------------------------------------------------------
// Version 8 (slice G5c, the face's life) is version 7 with an EXPR block at the end of each frame, after the last fighter's channels: for each
// fighter drawn in full (BASE present), in order, exprrecord.mjs EXPR_BYTES (15) bytes: the ten expression weights of faceexpr.js, the face rig's
// lid, mouth, brow and flush targets and the head's damage (exprrecord.mjs says what each is, and what is not recorded). v8 carries OUTFIT as v7 does.
//
// Version 7 (slice G4-W0, the dress) is version 6 with each fighter's OUTFIT block after his HORSE block (dressrecord.mjs says what and
// why: his faction, his second weapon, and his inputs as a typed value tree in the JS's key order: what the dress code reads) and the
// events 'accessory' and 'severed' kept (a prop or helmet knocked off, a limb cut: a is the man it happened to, b is -1, text the piece,
// dressrecord.mjs dressEventText). Files of versions 1 to 6 are still read; they have no OUTFIT block and none of those events.
// Version 6 (slice G6, weapons and shields) is version 5 with a SHIELDS table after WEAPONS and, in each frame after the horse, the ARMS
// channels (below): where src/weaponview.js updateArms puts each weapon and the shield. Files of versions 1 to 5 are still read; their
// weapons and shields are drawn as G1 drew them. A fighter's channel count is 45 + 6 + 6 + 3 + horse (horse: 16 more in v4+) (+ 22 in v6).
// Version 5 is version 4 with one string after the ARENA's features: `str place`, the place the page draws the fight in ('ring', 'field',
// 'sarhu': the places the viewer draws as render.js does, from its own tables; '' for any other, drawn from the features as before). For a
// drawn place the features are not recorded (0). A v1 to v4 file has no such string (drawn from the features). (G8)
// Version 4 (G7):
// Version 4 is version 3 with, for a fighter who rides, a HORSE block after his BASE block (u16 id, str breed, str barding, str coat,
// u8 caparison, u8 robot, f32 gallop) and 16 more channels of his horse's pose at the end of his horse's channels (at, heading, speed,
// stride, roll, fall, bank, bob, pitch, rock, sunk, lame leg, dead, up: what the horse view (slice G7) poses a horse from;
// unity/Tools~/horserecord.mjs says what each is and in what unit). A v3 file's horses are drawn as G1's capsules.
// Version 2 is version 1 with each fighter's BODY block (below, after his horse): what the Unity port's lofted body builds his skin
// from (slice G2: unity/Tools~/bodyrecord.mjs says what each number is and where the source reads it). Version 1 files carry
// none; a reader of both draws a v1 fighter as G1 did. Set-piece events (those before frame 0, the staff's throw) are kept, at
// frame 0 (v1 dropped them). Version 3 adds the BASE block after BODY (slice G3: the base body, bodyrecord.mjs baseRecord); a v2
// file has none and its men are drawn on the lofted skin.
// The file is ONE gzip stream (Unity reads it with System.IO.Compression.GZipStream, no tool needed). Inside it, little-endian,
// no padding:
//
//   "HRPL" u16 version(=12; 11: no IMPACT block; 10: no CROWD blocks; 9: no TACK blocks; 8: no FACE blocks; 7: no EXPR blocks; 6: no OUTFIT blocks; 5: no SHIELDS table, no ARMS channels; 4: no place string; 3: no HORSE blocks, 2: no BASE blocks; 1: no BODY blocks) u16 0
//   f32 stepHz            the source's step rate (60: tools run think + step at 1/60 s)
//   u16 stride            source steps per recorded frame (1: every step); one frame lasts stride / stepHz seconds
//   u32 frames            frame 0 is the world as made (after any set piece), frame k the world after k * stride steps
//   f32 quantum           metres per integer unit of every position below (0.001)
//   str title, str key    (str: u8 length, UTF-8)
//   ARENA   f32 halfX, f32 halfZ, u8 ring (the boxing ring of the duel levels), f32 groundY (the floor's height: the ring's floor is
//           1.5 m under its canvas), u32 ground ARGB, u32 sky ARGB, u16 features, then each: u8 kind
//           (0 dome: centre p0, p1.y its height, radius; 1 bar: a cylinder from p0 to p1; 2 box: centre p0, half sizes p1),
//           f32 p0[3], f32 p1[3], f32 radius, u32 ARGB. Coordinates are the JS world's: x forward, y up, z to the left of a man facing +x
//           (three.js, right handed); the viewer mirrors z. Then (v5) str place.
//   WEAPONS u8 count, each: str kind, f32 radius (m), f32 length (m), u32 ARGB colour (alpha 0: the steel's own)
//   SHIELDS (v6) u8 count, each: str kind (a key of weapons.js SHIELDS), u32 paint ARGB (the colour a painted shield (the late Roman oval,
//           the Germanic round: weaponview.js PAINTED_SHIELDS) takes from its wearer's cloth; 0: none, the shield's own)
//   FIGHTERS u16 count, each: str name, str style, u8 corner (0 red, 1 blue), u32 ARGB corner colour (render.js CORNER_COLORS),
//           u32 skin, u32 cloth (the outfit's top), u32 legs (its bottom), u32 armour, u32 helm (each ARGB, alpha 0: none),
//           f32 radii[9]: head, trunk, upperArm, forearm, thigh, shank, hand, foot, neck (m, the body's skin radii),
//           u8 horse (0: none; else) u32 coat ARGB, f32 withers, u8 capsules, u8 legs, f32 capsuleRadius[capsules]
//           BODY (v2): u8 flags (bodyrecord.mjs FLAGS: 1 female, 2 gloved fists, 4 corset, 8 armoured, 16 a rigid breastplate,
//           32 the plain loft's painted ribs wanted), u16 template (the fighter whose body a crowd man is drawn with: his own index
//           where he is not a crowd man), f64 breastplate[2] (t from, to; 0 0: none), f64 heightM, f64 neckIndex,
//           f64 lengths[10] (bodyrecord.mjs LENGTHS: ankle shank thigh trunk neckToHead hipSpan shoulderSpan upperArm forearmToFist
//           headRadius), f64 segments[9][4] (bodyrecord.mjs SEGMENTS: trunk lUpperArm rUpperArm lForearm rForearm lThigh rThigh
//           lShank rShank; each skinRadius muscleRadius tissue.muscle tissue.fat). Doubles: the loft is built from them exactly.
//           OUTFIT (v7, written after the HORSE block below): str faction, str second, then his inputs as a value tree (dressrecord.mjs)
//           TACK (v10, after FACE, a fighter who rides): str corner, u8 finished, then (finished) str style and four tagged values (horsetackrecord.mjs)
//           CROWD (v11, after TACK, every fighter, the last of his header): u16 colouring (the fighter whose crowd BASE block his colouring is
//           cut from: the first with his crowdKey, crowdview.js; his own index for a lead, or in a fight of 8 or fewer), u8 present (1 for the first
//           man of a crowdKey who is drawn in a crowd), then f64 scalars[28] and f64 rings[1950] as the BASE block's, of the crowd mesh and
//           baseLoftOptions(true) (bodyrecord.mjs baseRecord(B, body, true), writeCrowd). `template` (BODY) is still the first of his crowdShapeKey.
//           BASE (v3): u8 present (1: a man drawn in full, so on the base body; 0: a crowd man, drawn on the loft's crowd skin, and
//           nothing follows), then f64 scalars[28] (apart across wristToFist starve waste neckGirth shoulderKeep, family[7], relief[10],
//           armForms[4]: bodyrecord.mjs baseScalars; bodyrecord.mjs baseRecord says what each is and where the source reads it) and
//           f64 rings[1950] (the 10 skin parts in basebody.js' order, each [depth, width, offset] at the 65 stops of its span).
//   FRAMES  for each frame, for each fighter, in this order:
//           u8 flags      bits 0-1 state (0 up, 1 down, 2 out: dead or out of the fight), bit 2 main weapon held, bit 3 off-hand weapon
//                         held, bit 4 shield on the arm, bit 5 shield is a rectangle (else a disc), bit 6 on his horse, bit 7 his horse is
//                         not up (down or dead)
//           u8 mainKind, u8 offKind   index in WEAPONS (255: none)
//           i8 shieldNormal[3], i8 shieldUp[3] (a unit vector times 127), u8 shieldHalfWidth, u8 shieldHalfHeight (cm)
//           then the channels, in quantum units: frame 0 as i32 absolute, every later frame as i16 DELTAS from the frame before:
//             particles[45]  the 15 body particles of body.js P (Head Neck LShoulder RShoulder LElbow RElbow LHand RHand Pelvis LHip RHip
//                            LKnee RKnee LFoot RFoot; Hacs.Sim.P), x y z each
//             main[6], off[6]  a held weapon's tail and tip (x y z, x y z); both at the right hand while it is not held
//             shield[3]      the shield's centre (at the left hand while none)
//             horse[capsules * 6 + legs * 9]   the horse's body capsules (a, b) and its legs (root, knee, hoof), as the physics poses them
//             ARMS[22] (v6): from the matrix weaponview.js updateArms (run here, on the fighter as the page runs it) gives the weapon in
//                            his hand: main[9] and off[9], each origin xyz (the grip), the weapon's +y xyz (along it) and its +z xyz (the
//                            edge's way), in quantum units (zeros while none is held); its +x is y cross z. Then shield[4]: the shield's
//                            +z xyz (the way it faces: its x and y are made from it and the up, as updateArms makes them), in quantum
//                            units, and its index in SHIELDS + 1 (a plain integer; 0: none)
//           then (v8) the EXPR block of the frame, above: EXPR_BYTES for each fighter drawn in full
//   EVENTS  u32 count, each: u32 frame (the frame that first shows it), u8 kind (index in the kind table), i16 a, i16 b (fighter ids;
//           -1: none), u16 text (index in the string table), i32 point[3] (quantum units; all 0 with no point)
//           u8 kinds, each str; u16 strings, each str (u8 length)
//
// Only these events are kept (the ticker's: the blows and what they did): landed blocked parry deflect glance clash bladeBlock killed
// disarmed unhorsed horseDown crash trod staggered shieldBroke weaponBroke legSevered, and (v7, the dress) accessory severed.

import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gzipSync } from 'node:zlib';
import { baseRecord, baseRecordSource, baseScalars, bodyRecord, bodyRecordSource, CROWD_DRAWING, crowdColourings, crowdTemplates, drawnInFull, writeCrowd } from './bodyrecord.mjs';
import { DRESS_EVENTS, dressEventText, dressRecord, dressRecordSource, encodeDress } from './dressrecord.mjs';
import { horsePose, horseRecord } from './horserecord.mjs';
import { tackRecord, writeTack } from './horsetackrecord.mjs';
import { faceRecordSource, faceRecords, writeFace } from './facerecord.mjs';
import { exprBytes, exprFrame, exprRecordSource, newExpression, writeExpr } from './exprrecord.mjs';
import { impactOf, writeImpacts } from './impactrecord.mjs';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Viewer', 'Replays');
const GOLDEN = join(ROOT, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden');
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

const VERSION = 12;
/** The channels a fighter has past his particles, weapons, shield centre and horse (v6): main weapon 9, off-hand weapon 9, shield 4. */
const ARMS_CHANNELS = 22;
// G8: the places the viewer draws as the page does (unity/Assets/Hacs/Viewer/Place; placegeom.mjs says where each comes from in render.js).
const PLACES_DRAWN = new Set(['ring', 'field', 'sarhu', 'sengoku']);
const STEP_HZ = 60;
const QUANTUM = 0.001;
const CORNER_COLOURS = { red: 0xc8262c, blue: 0x2457c5 };
const KEPT = new Set(['landed', 'blocked', 'parry', 'deflect', 'glance', 'clash', 'bladeBlock', 'killed', 'disarmed', 'unhorsed', 'horseDown', 'crash', 'trod', 'staggered', 'shieldBroke', 'weaponBroke', 'legSevered', ...DRESS_EVENTS]);
const STATES = { up: 0, rising: 0, down: 1, out: 2 };

// ---- A little-endian writer ---------------------------------------------------------------------------------------------------

class Writer {
  constructor() {
    this.buffer = Buffer.alloc(1 << 20);
    this.at = 0;
  }
  room(bytes) {
    if (this.at + bytes <= this.buffer.length) return;
    const next = Buffer.alloc(Math.max(this.buffer.length * 2, this.at + bytes));
    this.buffer.copy(next, 0, 0, this.at);
    this.buffer = next;
  }
  u8(v) { this.room(1); this.buffer.writeUInt8(v, this.at); this.at += 1; }
  i8(v) { this.room(1); this.buffer.writeInt8(v, this.at); this.at += 1; }
  u16(v) { this.room(2); this.buffer.writeUInt16LE(v, this.at); this.at += 2; }
  i16(v) { this.room(2); this.buffer.writeInt16LE(v, this.at); this.at += 2; }
  bytes(b) { this.room(b.length); b.copy(this.buffer, this.at); this.at += b.length; }
  u32(v) { this.room(4); this.buffer.writeUInt32LE(v >>> 0, this.at); this.at += 4; }
  i32(v) { this.room(4); this.buffer.writeInt32LE(v, this.at); this.at += 4; }
  f32(v) { this.room(4); this.buffer.writeFloatLE(v, this.at); this.at += 4; }
  f64(v) { this.room(8); this.buffer.writeDoubleLE(v, this.at); this.at += 8; }
  str(s) {
    const bytes = Buffer.from(String(s ?? ''), 'utf8').subarray(0, 255);
    this.u8(bytes.length);
    this.room(bytes.length);
    bytes.copy(this.buffer, this.at);
    this.at += bytes.length;
  }
  done() { return this.buffer.subarray(0, this.at); }
}

// ---- The fights -----------------------------------------------------------------------------------------------------------------

/** The pilot set; `steps` is the default length. Each make() returns { world, think, step? }: a world and how it thinks. */
export function fights(S) {
  const plain = (make) => () => {
    const world = make();
    return { world, think: (current, dt) => S.thinkAll(current, dt) };
  };
  const ride = (key) => {
    const inputs = structuredClone(S.cases.WARRIOR.get(key));
    inputs.mounted = true;
    return inputs;
  };
  return {
    duel: { title: 'Duel: plate knight against a Tosei samurai (the ring)', steps: 900, make: plain(() => S.cases.duel('plate', 'tosei', 7)) },
    staff: {
      title: 'The staff smash: the monk against a parrying knight (tools/oracle.js STAFF_SMASH)',
      steps: 300,
      make: () => {
        const world = S.cases.duel(S.oracle.STAFF_SMASH.monk, S.oracle.STAFF_SMASH.knight, 1);
        const [monk] = world.fighters;
        const think = (current, dt) => S.thinkAll(current, dt, new Set([monk.id]));
        // tools/oracle.js:156-165 (gap 1.5, the knight parrying): placed, settled 0.3 s, the smash thrown; recorded from the throw.
        S.placeFighter(world.fighters[0], -0.75, 0);
        S.placeFighter(world.fighters[1], 0.75, 0);
        S.advance(world, 0.3, think);
        monk.cooldown = 9;
        S.throwPunch(world, monk, 'staffSmash', 'head');
        return { world, think };
      },
    },
    '2v2': { title: 'Two against two: plate and foot spear against tosei and ming dao (the ring)', steps: 1500, make: plain(() => S.cases.team(['plate', 'footSpear'], ['tosei', 'mingDao'], 7)) },
    mounted: {
      title: 'A mounted pair: a sipahi against a kheshig, each on his horse',
      steps: 900,
      // The page puts horsemen on the open field (main.js:616) and gives the world its place, so the physics stands the men and the horses on the field's lie (env/lie.js envLieOf; physics.js createWorld) as the land is drawn; the arena stays 40 by 24 m.
      place: 'field',
      make: plain(() => S.createWorld([{ inputs: ride('sipahi'), corner: 'red' }, { inputs: ride('kheshig'), corner: 'blue' }], { seed: 3, arena: { halfX: 40, halfZ: 24 }, place: 'field' })),
    },
    sarhu60: { title: 'The battle of Sarhu, sixty men (tools/oracle.js BATTLES)', steps: 1200, make: plain(() => S.cases.scaledBattle('sarhu', 60, 1)) },
    // The duel's own scenario (same two men, same seed 7) on the open field, as the mounted pilot is: the world's place 'field' stands the men on the field's lie
    // (physics.js createWorld, env/lie.js), and the arena is the field's open 40 by 24 m, not the ring. Not in PILOTS (no golden reads it): in REPLAYS.
    'duel-field': {
      title: 'Duel on the open field: plate knight against a Tosei samurai (the same duel, seed 7, on the field)',
      steps: 900,
      place: 'field',
      make: plain(() => S.createWorld([{ inputs: structuredClone(S.cases.WARRIOR.get('plate')), corner: 'red' }, { inputs: structuredClone(S.cases.WARRIOR.get('tosei')), corner: 'blue' }], { seed: 7, arena: { halfX: 40, halfZ: 24 }, place: 'field' })),
    },
    // The duel again (same two men, seed 7) in Sekigahara's wood in mist, the place 'sengoku': the page stands a duel on PLACE_ARENAS.sengoku, the clearing's 11 by 7 m
    // (props/arenasize.js; main.js:5880 createWorld({ arena: PLACE_ARENAS[place], place })), and the world's place stands the men on the clearing's lie (env/lie.js).
    // Not in PILOTS (no golden reads it): in REPLAYS.
    'duel-sengoku': {
      title: "Duel in Sekigahara's wood in mist: plate knight against a Tosei samurai (the same duel, seed 7, in the sengoku clearing)",
      steps: 900,
      place: 'sengoku',
      make: plain(() => S.createWorld([{ inputs: structuredClone(S.cases.WARRIOR.get('plate')), corner: 'red' }, { inputs: structuredClone(S.cases.WARRIOR.get('tosei')), corner: 'blue' }], { seed: 7, arena: { halfX: 11, halfZ: 7 }, place: 'sengoku' })),
    },
  };
}

export const PILOTS = ['duel', 'staff', '2v2', 'mounted', 'sarhu60'];
/** Every replay the recorder keeps: the pilots (the goldens' set) and the duel on the field. */
export const REPLAYS = [...PILOTS, 'duel-field', 'duel-sengoku'];

// ---- What is drawn --------------------------------------------------------------------------------------------------------------

const argb = (hex) => (typeof hex === 'string' && /^#[0-9a-f]{6}$/i.test(hex) ? (0xff000000 | parseInt(hex.slice(1), 16)) >>> 0 : typeof hex === 'number' ? (0xff000000 | hex) >>> 0 : 0);
const quantise = (v) => Math.round(v / QUANTUM);

/** The seeded random of the scenery's scatter: mulberry32. */
function mulberry(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

/** The arena the viewer shows: the ring of the duel levels (render.js buildRing), or the plain of a battle's scene. */
function arenaOf(world, OPEN_PLAINS, seed) {
  const { halfX, halfZ } = world.arena;
  const features = [];
  const arena = { halfX, halfZ, ring: Boolean(world.arena.ring), groundY: 0, ground: 0xff8a7e52, sky: 0xff9db8d8, features };
  if (arena.ring) {
    // render.js:2380-2430: a canvas box, four corner posts (the corners red, white, blue, white), three ropes a side.
    arena.groundY = -1.5;
    arena.ground = 0xff0e1018;
    arena.sky = 0xff0b0d14;
    const half = halfX;
    features.push({ kind: 2, p0: [0, -0.2, 0], p1: [half + 0.3, 0.2, half + 0.3], radius: 0, colour: 0xff9aa7b8 });
    features.push({ kind: 2, p0: [0, -0.95, 0], p1: [half + 0.35, 0.55, half + 0.35], radius: 0, colour: 0xff171a24 });
    const corners = [[half, half, 0xffd8d8d8], [-half, half, 0xff000000 | CORNER_COLOURS.red], [-half, -half, 0xffd8d8d8], [half, -half, 0xff000000 | CORNER_COLOURS.blue]];
    for (const [x, z, colour] of corners) {
      features.push({ kind: 1, p0: [x, 0, z], p1: [x, 1.45, z], radius: 0.06, colour: 0xff9ea3ad });
      features.push({ kind: 2, p0: [x * 0.985, 0.85, z * 0.985], p1: [0.08, 0.525, 0.08], radius: 0, colour });
    }
    for (const height of [0.42, 0.82, 1.22]) {
      for (let side = 0; side < 4; side += 1) {
        const [ax, az] = corners[side];
        const [bx, bz] = corners[(side + 1) % 4];
        features.push({ kind: 1, p0: [ax, height, az], p1: [bx, height, bz], radius: 0.022, colour: 0xffeeeeee });
      }
    }
    return arena;
  }
  const plain = OPEN_PLAINS[world.place];
  if (plain) {
    // render.js OPEN_PLAINS: the ground's base colour, the far hills (domes on a ring round the floor).
    arena.ground = argb(plain.ground.base);
    const random = mulberry(seed);
    const { count, radius, height, colour, distance } = plain.hills;
    for (let index = 0; index < count; index += 1) {
      const angle = ((index + random() * 0.6) / count) * Math.PI * 2;
      const r = radius[0] + random() * (radius[1] - radius[0]);
      const h = (height[0] + random() * (height[1] - height[0])) * r;
      features.push({ kind: 0, p0: [Math.cos(angle) * (halfX + distance[0]), 0, Math.sin(angle) * (halfZ + distance[1])], p1: [0, h, 0], radius: r, colour: argb(colour) });
    }
  } else arena.ground = 0xff6e7a4a;
  return arena;
}

/** The static record of a fighter and (if he rides) his horse; `template` his crowd template (bodyrecord.mjs). */
function fighterInfo(S, fighter, horse, template, full, colouring, index) {
  const { body } = fighter;
  const inputs = body.inputs;
  const look = S.outfitOf(inputs).look ?? {};
  const seg = body.segments;
  const radii = [body.lengths.headRadius, seg.trunk.skinRadius, seg.lUpperArm.skinRadius, seg.lForearm.skinRadius, seg.lThigh.skinRadius, seg.lShank.skinRadius, fighter.radius[S.P.lHand], fighter.radius[S.P.lFoot], 0.045];
  return {
    name: inputs.name ?? `fighter ${fighter.id}`,
    style: inputs.style ?? '',
    corner: fighter.corner === 'red' ? 0 : 1,
    cornerColour: 0xff000000 | (CORNER_COLOURS[fighter.corner] ?? 0x888888),
    skin: 0xff000000 | S.lookSkinHex(inputs.look),
    cloth: argb(look.top?.color),
    legs: argb(look.bottom?.color),
    armour: argb(look.armor?.color),
    helm: argb(look.head?.color),
    radii,
    horse: horse ? { coat: argb(horse.coat), withers: horse.withers, capsules: horse.shape.parts.length, legs: horse.shape.legs.length, radii: horse.shape.parts.map((part) => part.radius * horse.withers), record: horseRecord(horse), tack: tackRecord(horse) } : null,
    body: bodyRecord(S.bodyRecord, body),
    // (encoded now, as the fight is made: the block is what the man wore at the start, whatever the fight does to his inputs)
    dress: encodeDress(dressRecord(S.dressSource, body)),
    base: full ? baseRecord(S.baseSource, body) : null,
    template,
    // (G9a, v11: a crowd man the first of his crowdKey carries the crowd mesh's record; the rest are cut from his.)
    colouring,
    crowdBase: !full && colouring === index ? baseRecord(S.baseSource, body, true) : null,
  };
}

/** The weapon table: one entry per kind (and colour) any fighter holds, in the order first seen. */
function weaponIndex(table, weapon) {
  const key = `${weapon.kind}:${weapon.colour ?? ''}`;
  let at = table.keys.indexOf(key);
  if (at < 0) {
    at = table.keys.length;
    table.keys.push(key);
    table.entries.push({ kind: weapon.kind, radius: weapon.spec.radius ?? 0.012, length: weapon.spec.length ?? 1, colour: weapon.colour ? argb(weapon.colour) : 0 });
  }
  return at;
}

const unit8 = (v) => Math.max(-127, Math.min(127, Math.round(v * 127)));

// ---- Recording --------------------------------------------------------------------------------------------------------------------

export async function loadSource() {
  const { loadSource: load } = await import('./probe/corpus.mjs');
  const S = await load();
  const outfits = await import('../../src/outfits.js');
  const skin = await import('../../src/skintones.js');
  const body = await import('../../src/body.js');
  const record = await bodyRecordSource((path) => import(new URL(`../../${path}`, import.meta.url).href));
  const dressSource = await dressRecordSource((path) => import(new URL(`../../${path}`, import.meta.url).href));
  const baseSource = await baseRecordSource((path) => import(new URL(`../../${path}`, import.meta.url).href));
  // (G6: weaponview.js updateArms, run for the weapon's and the shield's matrices. It is view code and wants three.js and a page: the part of
  // three it calls is threelite.mjs, and the globals are in place only while it is imported and called, never while the fight steps.)
  const arms = await withPage(async () => {
    const weaponview = await import('../../src/weaponview.js');
    const rig = await import('../../src/rig.js');
    return { updateArms: weaponview.updateArms, boneFrames: rig.boneFrames, coherentFrames: rig.coherentFrames, PARTICLES: body.PARTICLES };
  });
  // (G5a: the photo faces' cast and what the heads need: facerecord.mjs. It wants the page's globals while it imports and while it runs.)
  const faceSource = await withPage(() => faceRecordSource((path) => import(new URL(`../../${path}`, import.meta.url).href)));
  S_outfitOf = outfits.outfitOf;
  const expr = await exprRecordSource((path) => import(new URL(`../../${path}`, import.meta.url).href));
  return { ...S, outfitOf: outfits.outfitOf, lookSkinHex: skin.lookSkinHex, P: body.P, bodyRecord: record, baseSource, dressSource, arms, expr, faceSource };
}

const lite = await import('./threelite.mjs');
const pageGlobals = { THREE: lite.makeThree(), document: lite.makeDocument() };
// (makeThree installs the page's correctly rounded sin and cos, which a mesh build wants and this recorder does not: the simulation steps on
// Node's own, and updateArms' matrices are stored to a quantum far above an ulp. Slow, too.)
lite.restoreNodeMath();

/** Run `run` with THREE and `document` the page's globals (threelite.mjs), and take them away again. */
async function withPage(run) {
  const had = { THREE: globalThis.THREE, document: globalThis.document };
  Object.assign(globalThis, pageGlobals);
  try {
    return await run();
  } finally {
    for (const [name, value] of Object.entries(had)) {
      if (value === undefined) delete globalThis[name];
      else globalThis[name] = value;
    }
  }
}

function withPageSync(run) {
  const had = { THREE: globalThis.THREE, document: globalThis.document };
  Object.assign(globalThis, pageGlobals);
  try {
    return run();
  } finally {
    for (const [name, value] of Object.entries(had)) {
      if (value === undefined) delete globalThis[name];
      else globalThis[name] = value;
    }
  }
}

/** What updateArms reads of the page's view: no steel reflection, no camera light (so no glint of the blade). */
const pageView = { steelEnv: null, camera: { position: { x: 0, y: 0, z: 0 } }, battleFx: null };

/** The shield table's entry for what a fighter holds: its kind and the paint it takes from his cloth (weaponview.js drawMounted), by index + 1. */
function shieldIndex(table, fighter) {
  const { kind, spec } = fighter.shield;
  const painted = spec.look === 'oval' || spec.look === 'germanic';
  const paint = painted ? S_outfitOf(fighter.body.inputs).look.armor?.cloth ?? null : null;
  const key = `${kind}:${paint ?? ''}`;
  let at = table.keys.indexOf(key);
  if (at < 0) {
    at = table.keys.length;
    table.keys.push(key);
    table.entries.push({ kind, paint: paint ? argb(paint) : 0 });
  }
  return at + 1;
}
let S_outfitOf = null;

/**
 * One fighter's drawing state as updateArms keeps it (`fighterView`): no scene, only what updateArms reads (his bones' frames, the layer that
 * shows him, a group to add the weapon to), and what it writes (`arms`: the weapon's matrix, the shield's).
 */
function armsView(fighter) {
  return { fighter, layers: { skin: { visible: true } }, group: { add() {}, remove() {} }, frames: null, stale: true, arms: undefined, baked: false };
}

/** OPEN_PLAINS lives in render.js, which needs three.js in a page: its four ground colours and hills are copied here from render.js:1121-1146. */
const OPEN_PLAINS = {
  mobei: { ground: { base: '#857a5e' }, hills: { count: 12, radius: [14, 24], height: [0.12, 0.26], colour: 0x6e664e, distance: [58, 54] } },
  catalaunian: { ground: { base: '#7c8a44' }, hills: { count: 9, radius: [16, 26], height: [0.14, 0.3], colour: 0x6f8444, distance: [62, 60] } },
  sarhu: { ground: { base: '#8a7e52' }, hills: { count: 10, radius: [16, 26], height: [0.18, 0.36], colour: 0x5e6a44, distance: [62, 58] } },
  carrhae: { ground: { base: '#c2ac84' }, hills: { count: 7, radius: [12, 20], height: [0.1, 0.2], colour: 0xa8906a, distance: [70, 66] } },
};

/** A fight's spec: a pilot, or the big Sarhu of `men`. */
function specOf(S, key, men, steps) {
  const spec = men ? { title: `The battle of Sarhu, ${men} men`, steps, make: () => ({ world: S.cases.scaledBattle('sarhu', men, 1), think: (w, dt) => S.thinkAll(w, dt) }) } : fights(S)[key];
  if (!spec) throw new Error(`replay: no fight ${key} (${Object.keys(fights(S)).join(', ')})`);
  return spec;
}

/** The fight run as record() runs it, with nothing read or written: its world's hash at the end (sim.js worldHash). */
function plainHash(S, key, { steps, men }) {
  const spec = specOf(S, key, men, steps);
  const total = steps ?? spec.steps;
  const { world, think } = spec.make();
  if (men) S.TABLE_DUEL.enabled = false;
  for (let step = 0; step < total; step += 1) {
    think(world, 1 / STEP_HZ);
    S.step(world, 1 / STEP_HZ);
  }
  return S.worldHash(world);
}

function record(S, key, { steps, men }) {
  const spec = specOf(S, key, men, steps);
  const total = steps ?? spec.steps;
  const { world, think } = spec.make();
  if (men) S.TABLE_DUEL.enabled = false;
  const stride = 1;
  const frames = Math.floor(total / stride) + 1;
  const arena = arenaOf(world, OPEN_PLAINS, 1);
  // (G8, v5: the place the page draws, for the places the viewer draws as the page does; their features are not recorded then.)
  arena.place = spec.place ?? world.place ?? (world.arena.ring ? 'ring' : '');
  if (!PLACES_DRAWN.has(arena.place)) arena.place = '';
  else arena.features = [];
  // Who rides (and his horse) is fixed at the start: a rider thrown still has a horse, drawn riderless.
  const horses = world.fighters.map((fighter) => world.horses.find((horse) => horse.rider === fighter.id) ?? null);
  const templates = crowdTemplates(S.bodyRecord, world.fighters);
  const full = drawnInFull(S.bodyRecord, world.fighters);
  const colourings = crowdColourings(S.bodyRecord, world.fighters);
  const infos = world.fighters.map((fighter, index) => fighterInfo(S, fighter, horses[index], templates[index], full[index], colourings[index], index));
  // (G5a, v7: each man's FACE record, cast in the page's order: main.js rebuildViews. facerecord.mjs.)
  const leads = new Set(['red', 'blue'].map((corner) => S.bodyRecord.leadOf(world.fighters, corner, 0)?.id));
  const faces = withPageSync(() => faceRecords(S.faceSource, world.fighters, { crowd: world.fighters.length > CROWD_DRAWING, leads }));
  faces.forEach((face, index) => { infos[index].face = face; });
  const table = { keys: [], entries: [] };
  // the shields held (a kind and the paint it takes: weaponview.js drawMounted), in the order first seen
  const shields = { keys: [], entries: [] };
  const armViews = world.fighters.map((fighter) => armsView(fighter));
  // (v8, G5c: each man drawn in full has his face's state, created as main.js does, from his id: the viewer derives `fearParts` from the id, which is his index.)
  const exprMen = world.fighters.map((_, index) => index).filter((index) => full[index]);
  for (const index of exprMen) if (world.fighters[index].id !== index) throw new Error(`replay: fighter ${index} has id ${world.fighters[index].id}; the EXPR block's seeds are the indices`);
  const exprStates = exprMen.map((index) => newExpression(S.expr, world.fighters[index]));
  const exprBytesLog = [];
  const exprExact = [];

  /** The ARMS channels of a fighter now (the format's): updateArms run on him, its matrices read. */
  const armsChannels = (fighter, view, time) => {
    const points = S.arms.PARTICLES.map((_, index) => S.point(fighter.x, index));
    view.frames = S.arms.coherentFrames(S.arms.boneFrames(points, fighter.body), view.stale ? null : view.frames);
    view.stale = false;
    withPageSync(() => S.arms.updateArms(pageView, view, time));
    const out = [];
    const matrix = (object) => {
      // (none held: its origin at the right hand, as the tail and tip are; a jump across the arena would not fit a delta)
      if (!object) { for (let axis = 0; axis < 3; axis += 1) out.push(quantise(fighter.x[S.P.rHand * 3 + axis])); for (let i = 0; i < 6; i += 1) out.push(0); return; }
      const e = object.matrix.elements;
      for (const at of [12, 13, 14, 4, 5, 6, 8, 9, 10]) out.push(quantise(e[at]));
    };
    matrix(view.arms?.weapon);
    matrix(view.arms?.second?.weapon);
    const shield = view.arms?.shield;
    // (the shield's drawing is kept while he holds it: drawMounted drops it when he has none)
    if (fighter.shield && shield) {
      const e = shield.matrix.elements;
      for (const at of [8, 9, 10]) out.push(quantise(e[at]));
      out.push(shieldIndex(shields, fighter));
    } else out.push(0, 0, 0, 0);
    // (what the JS had, unquantised, for the tests: the golden file lists it with the sampled frames)
    view.exact = { main: view.arms?.weapon ? [...view.arms.weapon.matrix.elements] : null, off: view.arms?.second?.weapon ? [...view.arms.second.weapon.matrix.elements] : null, shield: fighter.shield && shield ? [...shield.matrix.elements] : null };
    return out;
  };

  // Everything per frame goes into one growing buffer, as the deltas the format says.
  const body = new Writer();
  const previous = world.fighters.map((_, index) => new Int32Array(45 + 6 + 6 + 3 + (horses[index] ? horses[index].shape.parts.length * 6 + horses[index].shape.legs.length * 9 + 16 : 0) + ARMS_CHANNELS));
  const events = [];
  const impacts = [];
  const kinds = [];
  const texts = [''];
  const kindOf = (kind) => (kinds.includes(kind) ? kinds.indexOf(kind) : kinds.push(kind) - 1);
  const textOf = (text) => (texts.includes(text) ? texts.indexOf(text) : texts.push(text) - 1);
  let seen = 0;
  // the golden: the exact integers the JS had, at a few frames, for the C# reader's test (a round trip of the encoding)
  const sampleFrames = new Map([0, Math.floor((frames - 1) / 3), frames - 1].map((frame) => [frame, []]));

  const writeFrame = (frame) => {
    world.fighters.forEach((fighter, index) => {
      const horse = horses[index];
      const channel = [];
      for (let i = 0; i < 45; i += 1) channel.push(quantise(fighter.x[i]));
      let flags = STATES[fighter.state] ?? 2;
      const held = (weapon) => weapon?.held && weapon.dir;
      const kindsAt = [255, 255];
      [fighter.weapon, fighter.offWeapon].forEach((weapon, slot) => {
        if (held(weapon)) {
          flags |= slot === 0 ? 4 : 8;
          kindsAt[slot] = weaponIndex(table, weapon);
          const hand = [0, 1, 2].map((axis) => fighter.x[S.P[`${weapon.main}Hand`] * 3 + axis]);
          const handle = typeof weapon.spec.handle === 'number' ? weapon.spec.handle : 0.12;
          const straight = [0, 1, 2].map((axis) => hand[axis] + weapon.dir[axis] * weapon.spec.length);
          // the physics' tip (a flexing staff bends), unless it is stale (a weapon not yet stepped holds the origin)
          const tip = weapon.tip && Math.hypot(weapon.tip[0] - straight[0], weapon.tip[1] - straight[1], weapon.tip[2] - straight[2]) < weapon.spec.length ? weapon.tip : straight;
          for (let axis = 0; axis < 3; axis += 1) channel.push(quantise(hand[axis] - weapon.dir[axis] * handle));
          for (let axis = 0; axis < 3; axis += 1) channel.push(quantise(tip[axis]));
        } else for (let i = 0; i < 6; i += 1) channel.push(quantise(fighter.x[S.P.rHand * 3 + (i % 3)]));
      });
      let shield = null;
      if (fighter.shield) {
        flags |= 16;
        const disc = S.shieldDisc(fighter);
        const sp = fighter.shield.spec;
        shield = { disc, hw: sp.shape ? sp.width / 2 : disc.radius, hh: sp.shape ? sp.height / 2 : disc.radius };
        if (sp.shape) flags |= 32;
        for (let axis = 0; axis < 3; axis += 1) channel.push(quantise(disc.centre[axis]));
      } else for (let i = 0; i < 3; i += 1) channel.push(quantise(fighter.x[S.P.lHand * 3 + i]));
      if (horse) {
        if (fighter.mount === horse) flags |= 64;
        if (horse.state !== 'up') flags |= 128;
        for (const capsule of horse.capsules.slice(0, horse.shape.parts.length)) for (const end of [capsule.a, capsule.b]) for (let axis = 0; axis < 3; axis += 1) channel.push(quantise(end[axis]));
        for (const leg of horse.shape.legs) for (const joint of ['root', 'knee', 'hoof']) for (let axis = 0; axis < 3; axis += 1) channel.push(quantise(horse.legs[leg.key][joint][axis]));
        // (v3: the horse's pose, horserecord.mjs)
        channel.push(...horsePose(horse));
      }
      // (v3: where the weapons and the shield are drawn)
      channel.push(...armsChannels(fighter, armViews[index], world.time));
      sampleFrames.get(frame)?.push({ flags, main: kindsAt[0], off: kindsAt[1], channels: channel.slice(), arms: armViews[index].exact });
      body.u8(flags);
      body.u8(kindsAt[0]);
      body.u8(kindsAt[1]);
      if (shield) {
        for (let axis = 0; axis < 3; axis += 1) body.i8(unit8(shield.disc.normal[axis]));
        for (let axis = 0; axis < 3; axis += 1) body.i8(unit8(shield.disc.up[axis]));
        body.u8(Math.min(255, Math.round(shield.hw * 100)));
        body.u8(Math.min(255, Math.round(shield.hh * 100)));
      } else for (let i = 0; i < 8; i += 1) body.u8(0);
      if (channel.length !== previous[index].length) throw new Error(`replay: fighter ${index} has ${channel.length} channels, expected ${previous[index].length}`);
      channel.forEach((value, i) => {
        if (frame === 0) body.i32(value);
        else {
          const delta = value - previous[index][i];
          if (delta > 32767 || delta < -32768) throw new Error(`replay: frame ${frame} fighter ${index} channel ${i} moved ${delta * QUANTUM} m in one frame`);
          body.i16(delta);
        }
        previous[index][i] = value;
      });
    });
    // (v8: the EXPR block, after the last fighter. Frame 0 is the state as created; each later frame steps the face by the frame's own time.)
    const exact = [];
    exprMen.forEach((index, at) => {
      const frameValues = exprFrame(S.expr, exprStates[at], world.fighters[index], world, frame === 0 ? 0 : stride / STEP_HZ);
      writeExpr(body, frameValues);
      exprBytesLog.push(...exprBytes(frameValues));
      exact.push({ weights: frameValues.weights.slice(), rig: { ...frameValues.rig } });
    });
    if (frame % 10 === 0 || frame === frames - 1) exprExact.push({ frame, men: exact });
  };

  const collect = (frame) => {
    for (; seen < world.events.length; seen += 1) {
      const event = world.events[seen];
      if (!KEPT.has(event.kind)) continue;
      // (v7: a dress event is about the man it happened to, `fighter`; his attacker, if any, is not recorded)
      const dress = DRESS_EVENTS.has(event.kind);
      const a = dress ? event.fighter ?? -1 : event.attacker ?? event.fighter ?? -1;
      const b = dress ? -1 : event.defender ?? event.other ?? -1;
      const effect = dress ? dressEventText(event) : event.effects?.[0] ?? event.target ?? '';
      const point = event.point ?? [0, 0, 0];
      events.push({ frame, kind: kindOf(event.kind), a, b, text: textOf(String(effect)), point: point.map(quantise) });
      impacts.push(impactOf(event));
    }
  };

  // (What happened as the world was made, a set piece's throw, is shown with frame 0.)
  collect(0);
  writeFrame(0);
  for (let frame = 1; frame < frames; frame += 1) {
    for (let step = 0; step < stride; step += 1) {
      think(world, 1 / STEP_HZ);
      S.step(world, 1 / STEP_HZ);
    }
    collect(frame);
    writeFrame(frame);
  }
  if (men) S.TABLE_DUEL.enabled = false;

  const out = new Writer();
  out.buffer.write('HRPL', 0, 'latin1');
  out.at = 4;
  out.u16(VERSION);
  out.u16(0);
  out.f32(STEP_HZ);
  out.u16(stride);
  out.u32(frames);
  out.f32(QUANTUM);
  out.str(spec.title);
  out.str(men ? `sarhu${men}` : key);
  out.f32(arena.halfX);
  out.f32(arena.halfZ);
  out.u8(arena.ring ? 1 : 0);
  out.f32(arena.groundY);
  out.u32(arena.ground);
  out.u32(arena.sky);
  out.u16(arena.features.length);
  for (const feature of arena.features) {
    out.u8(feature.kind);
    for (const v of feature.p0) out.f32(v);
    for (const v of feature.p1) out.f32(v);
    out.f32(feature.radius);
    out.u32(feature.colour);
  }
  out.str(arena.place);
  out.u8(table.entries.length);
  for (const entry of table.entries) {
    out.str(entry.kind);
    out.f32(entry.radius);
    out.f32(entry.length);
    out.u32(entry.colour);
  }
  out.u8(shields.entries.length);
  for (const entry of shields.entries) {
    out.str(entry.kind);
    out.u32(entry.paint);
  }
  out.u16(infos.length);
  for (const info of infos) {
    out.str(info.name);
    out.str(info.style);
    out.u8(info.corner);
    for (const colour of [info.cornerColour, info.skin, info.cloth, info.legs, info.armour, info.helm]) out.u32(colour);
    for (const r of info.radii) out.f32(r);
    if (info.horse) {
      out.u8(1);
      out.u32(info.horse.coat);
      out.f32(info.horse.withers);
      out.u8(info.horse.capsules);
      out.u8(info.horse.legs);
      for (const r of info.horse.radii) out.f32(r);
    } else out.u8(0);
    // BODY (v2)
    const { body: b } = info;
    out.u8(b.flags);
    out.u16(info.template);
    for (const v of [...b.breastplate, b.heightM, b.neckIndex, ...b.lengths, ...b.segments.flat()]) out.f64(v);
    // BASE (v3)
    if (info.base) {
      out.u8(1);
      for (const v of [...baseScalars(info.base), ...info.base.rings]) out.f64(v);
    } else out.u8(0);
    // HORSE (v4, horserecord.mjs)
    if (info.horse) {
      const h = info.horse.record;
      out.u16(h.id);
      out.str(h.breed);
      out.str(h.barding);
      out.str(h.coat);
      out.u8(h.caparison);
      out.u8(h.robot);
      out.f32(h.gallop);
    }
    // OUTFIT (v7, dressrecord.mjs)
    out.bytes(info.dress);
    // FACE (v9, facerecord.mjs)
    writeFace(out, info.face);
    // TACK (v10, horsetackrecord.mjs): after FACE
    if (info.horse) writeTack(out, info.horse.tack);
    // CROWD (v11, bodyrecord.mjs writeCrowd): the last of the header
    writeCrowd(out, info.colouring, info.crowdBase);
  }
  const frameBytes = body.done();
  out.room(frameBytes.length);
  frameBytes.copy(out.buffer, out.at);
  out.at += frameBytes.length;
  out.u32(events.length);
  for (const event of events) {
    out.u32(event.frame);
    out.u8(event.kind);
    out.i16(event.a);
    out.i16(event.b);
    out.u16(event.text);
    for (const v of event.point) out.i32(v);
  }
  out.u8(kinds.length);
  for (const kind of kinds) out.str(kind);
  out.u16(texts.length);
  for (const text of texts) out.str(text);
  // IMPACT (v12, impactrecord.mjs): one record for each event above, in its order
  writeImpacts(out, impacts);
  // mtime 0 and no name: the gzip header holds nothing of the run
  const gz = gzipSync(out.done(), { level: 9 });
  const golden = {
    key: men ? `sarhu${men}` : key, frames, fighters: infos.length, quantum: QUANTUM, stride,
    weapons: table.entries.map((entry) => entry.kind),
    events: events.map((event) => ({ frame: event.frame, kind: kinds[event.kind], a: event.a, b: event.b, text: texts[event.text], point: event.point })),
    samples: [...sampleFrames].map(([frame, list]) => ({ frame, fighters: list })),
  };
  // (what the JS had for the EXPR blocks, for golden/faceexpr.mjs: every frame's bytes, and the exact numbers every tenth frame)
  const expr = { men: exprMen, frames, bytes: Buffer.from(exprBytesLog.map((v) => v & 255)).toString('base64'), exact: exprExact };
  return { bytes: gz, raw: out.at, frames, fighters: infos.length, events: events.length, golden, expr, hash: S.worldHash(world) };
}

// ---- Main -------------------------------------------------------------------------------------------------------------------------

async function main() {
  if (process.argv.includes('--list')) {
    console.log(REPLAYS.join('\n'));
    return;
  }
  const outDir = resolve(argument('--out') ?? OUT);
  if (process.argv.includes('--check')) {
    let bad = 0;
    const run = (args) => execFileSync(process.execPath, [fileURLToPath(import.meta.url), ...args], { maxBuffer: 1 << 28 });
    for (const key of REPLAYS) {
      const file = join(OUT, `${key}.bytes`);
      const again = run(['--fight', key, '--stdout']);
      const same = existsSync(file) && readFileSync(file).equals(again);
      // (Each run in a process of its own: what one run leaves in the modules cannot reach the other.)
      const recorded = String(run(['--fight', key, '--hash', 'recorded'])).trim();
      const plain = String(run(['--fight', key, '--hash', 'plain'])).trim();
      if (!same || recorded !== plain) bad += 1;
      console.log(`${key}: ${again.length} bytes, ${same ? 'same as the file on disk' : 'DIFFERENT or missing'}; world hash at the end ${recorded} recorded, ${plain} unrecorded: ${recorded === plain ? 'the same' : 'DIFFERENT'}`);
    }
    process.exit(bad ? 1 : 0);
  }
  const S = await loadSource();
  const wanted = argument('--fight');
  const men = argument('--men') ? Number(argument('--men')) : 0;
  const steps = argument('--steps') ? Number(argument('--steps')) : undefined;
  const hashOf = argument('--hash');
  if (hashOf) {
    if (!wanted) throw new Error('replay: --hash needs --fight');
    const options = { steps, men: men && wanted.startsWith('sarhu') ? men : 0 };
    console.log(hashOf === 'plain' ? plainHash(S, wanted, options) : record(S, wanted, options).hash);
    return;
  }
  if (process.argv.includes('--expr')) {
    // (G5c: the exact numbers of the fight's EXPR blocks as JSON on stdout, for golden/faceexpr.mjs: it does not write the replay.)
    if (!wanted) throw new Error('replay: --expr needs --fight');
    process.stdout.write(JSON.stringify(record(S, wanted, { steps, men: men && wanted.startsWith('sarhu') ? men : 0 }).expr));
    return;
  }
  const keys = wanted ? [wanted] : REPLAYS;
  if (!process.argv.includes('--stdout')) mkdirSync(outDir, { recursive: true });
  for (const key of keys) {
    const result = record(S, key, { steps, men: men && key.startsWith('sarhu') ? men : 0 });
    if (process.argv.includes('--stdout')) {
      process.stdout.write(result.bytes);
      continue;
    }
    const name = men && key.startsWith('sarhu') ? `sarhu${men}` : key;
    writeFileSync(join(outDir, `${name}.bytes`), result.bytes);
    // (the golden of the small fights, for the reader's tests, only when writing to the project)
    if (outDir === OUT && result.fighters <= 4 && PILOTS.includes(name)) {
      mkdirSync(GOLDEN, { recursive: true });
      writeFileSync(join(GOLDEN, `${name}.json`), JSON.stringify(result.golden));
    }
    console.log(`${name}: ${result.frames} frames, ${result.fighters} fighters, ${result.events} events, ${result.raw} bytes raw, ${result.bytes.length} gzip`);
  }
}

// (Run as a script, not when a golden tool imports `fights`, `PILOTS` and `loadSource` to build the pilots' worlds as the recorder does.)
if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) await main();
