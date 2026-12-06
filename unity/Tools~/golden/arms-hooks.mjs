// Module load hook for the arms golden (arms.mjs, slice C7.1 part 3): nothing is written to src/. As Node loads src/physics.js, the file's
// content hash (sha256 of the text on disk with LF line ends) is checked against the frozen source's, and the head of each function the
// golden covers is wrapped, in memory: `function NAME(` (exported or not) becomes the source's own function under another name
// (NAME__src) behind a wrapper that hands each call to `globalThis.__hacsArms(name, fn, args)` (which calls through) or, with none set,
// calls through alone. Registered after the probe hooks (probe/register.mjs), so it patches their output; each head must occur exactly once.

import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';

const textHash = (text) => createHash('sha256').update(text.replace(/\r\n/g, '\n')).digest('hex');

const PHYSICS_SHA256 = 'f3a76f48515a1ec7987479e030ecc027cfc6545e3f1d70a062c37c08bb2b7ced';

/** The functions wrapped (physics.js; the line of each head in the frozen source). */
export const WRAPPED = {
  heldBlades: 444, bladeFor: 452, strokeOf: 462, afoot: 500, dropWeapon: 519, dropOffWeapon: 544, fitToHands: 618, rearm: 698,
  shakenLoose: 728, dropShield: 760, updatePickup: 919, protectionAt: 969, armourPieceAt: 1016, wornProtection: 1086, alongPart: 1124,
  chip: 1134, breakWeapon: 1150, breakShield: 1176, strainGrip: 1213, fistsOf: 2288, opponentFor: 2828, aimPoint: 2856,
};

let repoRoot = null;

export async function initialize(data) {
  repoRoot = data.repoRoot.replace(/\\/g, '/').replace(/\/$/, '');
}

export async function load(url, context, nextLoad) {
  const result = await nextLoad(url, context);
  if (!url.startsWith('file:')) return result;
  const path = decodeURIComponent(new URL(url).pathname).replace(/^\/([A-Za-z]:)/, '$1');
  if (path.toLowerCase() !== `${repoRoot.toLowerCase()}/src/physics.js`) return result;
  const hash = textHash(readFileSync(path, 'utf8'));
  if (hash !== PHYSICS_SHA256) throw new Error(`arms hooks: src/physics.js has sha256 ${hash}, written for ${PHYSICS_SHA256} (the frozen source's)`);
  let source = (typeof result.source === 'string' ? result.source : Buffer.from(result.source).toString('utf8')).replace(/\r\n/g, '\n');
  for (const name of Object.keys(WRAPPED)) {
    const pattern = new RegExp(`\\n(export )?function ${name}\\(`, 'g');
    const found = source.match(pattern) ?? [];
    if (found.length !== 1) throw new Error(`arms hooks: the head of ${name} found ${found.length} times in src/physics.js, expected once`);
    const exported = found[0].includes('export ');
    const wrapper = `\n${exported ? 'export ' : ''}function ${name}(...args) { const hook = globalThis.__hacsArms; return hook ? hook(${JSON.stringify(name)}, ${name}__src, args) : ${name}__src(...args); }`;
    source = source.replace(pattern, `${wrapper}\nfunction ${name}__src(`);
  }
  return { ...result, source, shortCircuit: true };
}
