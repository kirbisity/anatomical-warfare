// The call counters (slice B8): named functions of the mechanism modules wrapped, in memory as Node loads them, so each call adds one to
// `globalThis.__hacsCalls['<module>:<name>']` (when that object is set) and then runs the source's own function, under another name, with the
// same arguments; nothing else changes. Registered after the probe hooks (register.mjs), so it patches their output: their hash check runs on
// src/ as it is, and each anchor `function <name>(` must occur exactly once in its file. With no counter set a wrapper only calls through.
//
//   import { registerCounts } from './probe/counts.mjs'; await import('./probe/register.mjs'); registerCounts();   then load the source
//
// COUNTED: per mechanism of B8's fights (probe/mechanisms.mjs), the functions that do its work, by source file.

import { register } from 'node:module';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

/** Repo path -> [module label, the functions counted]. */
export const COUNTED = {
  'src/physics/ranged.js': ['ranged', ['fire', 'gunFlight', 'firstHit', 'bulletHit', 'flyArrows', 'arrowHit']],
  'src/physics/artillery.js': ['artillery', ['stepArtillery', 'gunServe', 'serveGun', 'firePiece', 'gunFlyBalls', 'ballBodyOnPath', 'ballInBody', 'tissueLoss']],
  'src/physics/flame.js': ['flame', ['flamePulse', 'stepFlame', 'emitJet', 'flyFuel', 'addFirePatch', 'burnFirePatches', 'igniteMan', 'burnOnMan', 'catchAlight', 'dropAndRoll',
    'carryTorchLight', 'searClothes', 'litTorch', 'torchFire']],
  'src/physics/ladders.js': ['ladders', ['stepLadders', 'raiseLadder', 'standLadder', 'ladderApproach', 'boardLadder', 'climbLadder', 'ladderPose', 'ladderLoad', 'ladderLeave']],
  'src/physics/brush.js': ['brush', ['brushTouch', 'sweepShare', 'tangled', 'holdBrushes', 'heldOffAt', 'brushKeepsOff', 'pinnedByBrush', 'brushScreens']],
  'src/physics.js': ['physics', ['dropWeapon', 'dropOffWeapon', 'releaseWeapon']],
};

/** The wrapper put where `function <name>(` stood: counts, then calls the source's function (renamed) with the same arguments. */
const wrapper = (label, name) => {
  const key = JSON.stringify(`${label}:${name}`);
  return `function ${name}(...args) {\n  const calls = globalThis.__hacsCalls;\n  if (calls) calls[${key}] = (calls[${key}] ?? 0) + 1;\n  return ${name}__counted(...args);\n}\nfunction ${name}__counted(`;
};

/** The module's text with each counted function wrapped; throws if an anchor is not found exactly once. */
export function countModule(repoPath, text) {
  const [label, names] = COUNTED[repoPath];
  let out = text;
  for (const name of names) {
    const anchor = `function ${name}(`;
    const found = out.split(anchor).length - 1;
    if (found !== 1) throw new Error(`probe counts: ${repoPath}: "${anchor}" found ${found} times, expected once`);
    out = out.replace(anchor, wrapper(label, name));
  }
  return out;
}

// ---- the Node hooks (module.register) -----------------------------------------------------------------------------------------

let repoRoot = null;

export async function initialize(data) {
  repoRoot = data.repoRoot.replace(/\\/g, '/').replace(/\/$/, '');
}

export async function load(url, context, nextLoad) {
  const result = await nextLoad(url, context);
  if (!url.startsWith('file:')) return result;
  const path = decodeURIComponent(new URL(url).pathname).replace(/^\/([A-Za-z]:)/, '$1');
  const root = repoRoot.toLowerCase();
  if (!path.toLowerCase().startsWith(`${root}/`)) return result;
  const repoPath = path.slice(root.length + 1);
  if (!COUNTED[repoPath]) return result;
  const source = typeof result.source === 'string' ? result.source : Buffer.from(result.source).toString('utf8');
  return { ...result, source: countModule(repoPath, source), shortCircuit: true };
}

/** Registers the counters (after probe/register.mjs, before the source's first import). */
export function registerCounts() {
  const repoRoot = join(dirname(fileURLToPath(import.meta.url)), '..', '..', '..');
  register('./counts.mjs', import.meta.url, { data: { repoRoot } });
}
