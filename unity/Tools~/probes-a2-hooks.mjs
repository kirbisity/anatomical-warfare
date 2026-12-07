// Slice A2's load hook (probes-a2.mjs): the physics.js functions of the weapon's intent, the hands and the rider's reach (slice A2, C7.1d)
// wrapped, in memory as Node loads physics.js, so each call is handed to `globalThis.__a2Call(name, made, args)` (which calls `made` with
// the arguments and returns what it returns), and nothing else changes. With no listener a wrapper only calls through (the source's own
// function, under another name). Nothing is written to src/.
//
// Checks (C8a's method, golden/ai-fns-hooks.mjs): the file on disk must be the frozen source (sha256 of its text with LF line ends); this
// hook is registered after the probe hooks (probe/register.mjs), so it patches their output, and each function's head must occur exactly
// once in that output, on a line of its own (`function name(params) {` or `export function name(params) {`).

import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';

/** src/physics.js at the port's base (probe/hooks.mjs pins the same hash). */
const PHYSICS_SHA256 = 'f3a76f48515a1ec7987479e030ecc027cfc6545e3f1d70a062c37c08bb2b7ced';

/** The wrapped functions (physics.js, slice A2), in source order. */
export const A2_FUNCTIONS = [
  'goToGrips', 'regrip', 'fitToSaddle', 'shareAgain', 'changeHands', 'releaseWeapon', 'quatFromBasis', 'useMounted', 'styleForWeapon',
  'unloadBlade', 'reloadBlade', 'drawForFinisher', 'restoreAfterFinisher', 'sidearmKindOf', 'sidearmSwapReady', 'swapSidearm', 'startPickup',
  'putAway', 'blowComing', 'guardReading', 'blowRead', 'coverArms', 'interceptBlock', 'longPoint', 'shieldOnLine', 'carryKind',
  'carriedTargets', 'runGait', 'runTrunk', 'runHand', 'blendStance', 'halfGripped', 'halfGuard', 'weaponIntent', 'heldOut', 'strokeTargets',
  'pitchedSwing', 'closeCut', 'withinSwing', 'offBladeIntent', 'pairedGun', 'refreshProps', 'reclothe', 'reviveFighter', 'joinWorld',
  'shedStandard', 'layWeapon', 'nearestOpponent', 'couchedGap', 'couchedNear', 'inRiderArc',
];

const textHash = (text) => createHash('sha256').update(text.replace(/\r\n/g, '\n')).digest('hex');

let repoRoot = null;

export async function initialize(data) {
  repoRoot = data.repoRoot.replace(/\\/g, '/').replace(/\/$/, '');
}

/** The source with each listed function's head replaced by a wrapper and the head renamed `<name>__a2`. */
export function wrapA2(source) {
  const lines = source.split('\n');
  for (const name of A2_FUNCTIONS) {
    const head = new RegExp(`^(export )?function ${name}\\((.*)\\) \\{$`);
    const at = [];
    lines.forEach((line, index) => {
      if (head.test(line)) at.push(index);
    });
    if (at.length !== 1) throw new Error(`probes-a2 hooks: ${name}'s head found ${at.length} times in src/physics.js, expected once`);
    const [, exported = '', params] = lines[at[0]].match(head);
    lines[at[0]] = [
      `${exported}function ${name}(...__a2args) { const __a2 = globalThis.__a2Call; return __a2 ? __a2('${name}', ${name}__a2, __a2args) : ${name}__a2(...__a2args); }`,
      `function ${name}__a2(${params}) {`,
    ].join('\n');
  }
  return lines.join('\n');
}

export async function load(url, context, nextLoad) {
  const result = await nextLoad(url, context);
  if (!url.startsWith('file:')) return result;
  const path = decodeURIComponent(new URL(url).pathname).replace(/^\/([A-Za-z]:)/, '$1');
  if (path.toLowerCase() !== `${repoRoot.toLowerCase()}/src/physics.js`) return result;
  const hash = textHash(readFileSync(path, 'utf8'));
  if (hash !== PHYSICS_SHA256) throw new Error(`probes-a2 hooks: src/physics.js has sha256 ${hash}, written for ${PHYSICS_SHA256} (the frozen source's)`);
  const source = (typeof result.source === 'string' ? result.source : Buffer.from(result.source).toString('utf8')).replace(/\r\n/g, '\n');
  return { ...result, source: wrapA2(source), shortCircuit: true };
}
