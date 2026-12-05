// What the Unity port's face (slice G5c, unity/Assets/Hacs/Viewer/FaceLife) needs of a man's face each frame: the battle expression's ten
// channels, and the deterministic targets of the face rig. One module, used by the recorder (replay.mjs, HRPL's EXPR block) and the
// golden tool (golden/faceexpr.mjs), so the two can never disagree. Node 22, no change to src/.
//
// EXPR, per frame, one record of EXPR_BYTES for each man drawn in full (bodyrecord.mjs drawnInFull; a crowd's painted heads have none),
// in fighter order, after the last fighter's channels:
//   u8 x10   the weights of faceexpr.js EXPRESSION_CHANNELS (fury fear shout pain calm frown press smirk jawLeft jawRight), round(w * 255)
//   u8       lid       the rig's lid target (face.js update :720, 0 open to 1 shut), round(v * 255); a blink is the viewer's own, seeded
//   u8       mouth     the rig's mouth-open target (:721), round(v * 255)
//   i8       brow      the rig's brow target (:722, -1 raised to 1 down), round(v * 127)
//   u8       flush     the rig's flush target (:725), round(v * 255)
//   u8       damage    the head's damage, 0..1 (:723), round(v * 255): the bruise's colour is `damage * 0.6` of the way to 0x9c3b48 (:782)
// `fearParts` (does his fear part his mouth) is his seed's (faceexpr.js createExpression: expressionHash(id, draw 21)); the viewer derives it.
//
// How it is run, against the page. main.js:2315 steps `stepExpression((view.expressionState ??= createExpression(fighter.id)), fighter,
// world, posedDt)` for a man within FACE_EXPRESSION.near (12 m) of the camera, at his pose beat; the recorder has no camera and the viewer's
// is free, so EVERY full man is stepped, every recorded frame (dt = 1 / stepHz x stride, the page's fastest beat, a man at 80 px or more).
// A far man in the page shows a neutral face (render.js:4739). Frame 0 is the state as created (all channels 0, not stepped). Not recorded:
// voices (audio/engine.js noteVoice runs in the page's sound engine only: a cry or a fire call shouted in time with the audio is missing;
// orders given (world.commands) and a flight's scream (fighter.screaming) are in the world and are there), the page's blink, gaze wander
// and hair kick (Math.random: face.js :685, :703, :731), and a man whose head is off (`headDetached`).
//
// The rig targets are face.js update's :707-:725 with `offsets` all zero: a head that moves its own skin (a photo head on the head model,
// `moulded`: every man drawn in full on the default look) takes the weights there, none on the rig (`stockOffsets(out || moulded ? null : ...)`).
// They are transcribed, not run: the page's `update` is a closure inside buildHead, which wants a whole three.js head.

import { P } from '../../src/body.js';

/** Bytes of a man's EXPR record. */
export const EXPR_BYTES = 15;

/** face.js :153-163 FACE (the part update reads). */
export const FACE = { winceSeconds: 0.45, bruiseShare: 0.6, lidWidest: -0.25 };

/** The modules the record reads (loaded once by the caller). */
export async function exprRecordSource(load) {
  const expr = await load('src/faceexpr.js');
  const physics = await load('src/physics.js');
  const config = await load('src/physics/config.js');
  const overdraft = await load('src/physics/overdraft.js');
  return { ...expr, concussionCapacity: physics.concussionCapacity, WORLD: config.WORLD, overdraftDepth: overdraft.overdraftDepth };
}

/** A man's face state, as main.js makes it. */
export const newExpression = (E, fighter) => E.createExpression(fighter.id);

/** The rig's targets for a man at world time `time` (face.js update :705-:725, offsets zero): { lid, mouth, brow, flush, damage }. Blink and gaze are left out. */
export function rigTargets(E, fighter, time) {
  const sinceHit = time - fighter.hitAt[P.head];
  const wince = sinceHit >= 0 && sinceHit < FACE.winceSeconds ? 1 - sinceHit / FACE.winceSeconds : 0;
  const out = fighter.state === 'down' || fighter.state === 'out';
  const stunned = fighter.stun > 0 ? 1 : 0;
  const punching = fighter.punch ? 1 : 0;
  const panting = Math.max(0, 0.45 - fighter.stamina) * 2 * (0.6 + 0.4 * Math.sin(time * Math.PI * 1.7 * (1 + E.WORLD.overdraft.breath.quicken * E.overdraftDepth(fighter.stamina))));
  let lid = 0.1 * punching + 0.75 * wince + 0.45 * stunned + 0;
  if (out) lid = 1;
  const mouth = out ? 0.6 : Math.max(0, Math.min(1, Math.min(1, 0.9 * wince + panting + 0.3 * stunned) * (punching ? 0.2 : 1) + 0));
  const brow = Math.max(-1, Math.min(1, Math.min(1, 0.8 * wince + 0.5 * punching) - 0.6 * stunned + 0));
  const capacity = E.concussionCapacity(fighter);
  const damage = Math.min(1, Math.max(fighter.concussion / capacity + fighter.knockdowns * 0.25, fighter.damage.head ?? 0, fighter.broken.has('neck') ? 1 : 0));
  const flush = Math.min(1, (1 - fighter.stamina) * 0.7 + damage * 0.5 + 0);
  return { lid: Math.max(FACE.lidWidest, Math.min(1, lid)), mouth, brow, flush, damage };
}

/**
 * One frame of a man's face: the state stepped by `dt` (none at frame 0: dt 0), then read. Returns { weights: [10 doubles], rig: { lid, mouth,
 * brow, flush, damage } } (the doubles the JS had, before the format's rounding).
 */
export function exprFrame(E, state, fighter, world, dt) {
  if (dt > 0) E.stepExpression(state, fighter, world, dt);
  return { weights: E.EXPRESSION_CHANNELS.map((channel) => state.weights[channel]), rig: rigTargets(E, fighter, world.time ?? 0) };
}

const unit8 = (v) => Math.round(Math.min(1, Math.max(0, v)) * 255);
const signed8 = (v) => Math.round(Math.min(1, Math.max(-1, v)) * 127);

/** The record's bytes for a frame of a man (see the top): an array of EXPR_BYTES integers (the brow's signed). */
export function exprBytes({ weights, rig }) {
  return [...weights.map(unit8), unit8(rig.lid), unit8(rig.mouth), signed8(rig.brow), unit8(rig.flush), unit8(rig.damage)];
}

/** Write a man's record to a recorder's Writer. */
export function writeExpr(writer, frame) {
  const bytes = exprBytes(frame);
  for (let index = 0; index < bytes.length; index += 1) {
    if (index === 12) writer.i8(bytes[index]);
    else writer.u8(bytes[index]);
  }
}
