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
//
// The writing itself is hrpl.mjs (slice LS1: the encoder this recorder and the live sidecar, live/livesim.mjs, share); this file is the
// pilot fights, the run of each (think then step at 1/60 s), the gzip and the command line.

import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gzipSync } from 'node:zlib';
import { createEncoder, loadSource, STEP_HZ, Writer } from './hrpl.mjs';

export { loadSource };

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Viewer', 'Replays');
const GOLDEN = join(ROOT, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden');
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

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
    // Bench only (battle-measure): the biggest battle the game offers, a custom battle of 500 men in all on the open field (custombattle.js caps), made as tools/simcases.js custom makes it.
    custom500: { title: 'A custom battle on the open field, 500 men (the setup screen cap)', steps: 600, make: plain(() => S.cases.custom(500, 1)) },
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
    // The second flagship's duel (slice C1): the roster's murmillo against its retiarius on the Colosseum's sand, the place 'colosseum': the page fights a duel there on
    // PLACE_ARENAS.colosseum, 13 by 8 m within the podium wall's oval (props/arenasize.js). Seed 152, chosen by running seeds 1 to 220 and reading each bout (the sim
    // unchanged): the trident on the scutum from 0.7 s, blades meeting at 7 to 8 s, the trident driven through the arm at 14.9 s, the retiarius dead at 16.3 s and the
    // murmillo standing with his shield. Not in PILOTS (no golden reads it): in REPLAYS.
    'duel-colosseum': {
      title: 'Duel in the Colosseum: a murmillo against a retiarius (seed 152, on the sand)',
      steps: 1140,
      place: 'colosseum',
      make: plain(() => S.createWorld([{ inputs: structuredClone(S.cases.WARRIOR.get('murmillo')), corner: 'red' }, { inputs: structuredClone(S.cases.WARRIOR.get('retiarius')), corner: 'blue' }], { seed: 152, arena: { halfX: 13, halfZ: 8 }, place: 'colosseum' })),
    },
  };
}

export const PILOTS = ['duel', 'staff', '2v2', 'mounted', 'sarhu60'];
/** Every replay the recorder keeps: the pilots (the goldens' set) and the duel on the field. */
export const REPLAYS = [...PILOTS, 'duel-field', 'duel-sengoku', 'duel-colosseum'];

// ---- Recording --------------------------------------------------------------------------------------------------------------------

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
  const encoder = createEncoder(S, world, { title: spec.title, key: men ? `sarhu${men}` : key, place: spec.place, stride, golden: { frames } });
  // Everything per frame goes into one growing buffer, as the deltas the format says.
  const body = new Writer(1 << 20);
  // (What happened as the world was made, a set piece's throw, is shown with frame 0.)
  encoder.collect(0);
  encoder.writeFrame(0, body);
  for (let frame = 1; frame < frames; frame += 1) {
    for (let step = 0; step < stride; step += 1) {
      think(world, 1 / STEP_HZ);
      S.step(world, 1 / STEP_HZ);
    }
    encoder.collect(frame);
    encoder.writeFrame(frame, body);
  }
  if (men) S.TABLE_DUEL.enabled = false;

  const out = new Writer(1 << 20);
  encoder.writeHeader(out, frames);
  out.bytes(body.done());
  encoder.writeTrailer(out);
  // mtime 0 and no name: the gzip header holds nothing of the run
  const gz = gzipSync(out.done(), { level: 9 });
  const golden = encoder.golden(frames);
  const expr = encoder.expr(frames, (bytes) => Buffer.from(bytes).toString('base64'));
  return { bytes: gz, raw: out.at, frames, fighters: encoder.infos.length, events: encoder.events.length, golden, expr, hash: S.worldHash(world) };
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
