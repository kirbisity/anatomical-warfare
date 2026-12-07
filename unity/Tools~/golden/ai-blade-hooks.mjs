// Module load hook for the blade's golden (ai-blade.mjs, slice C8e, A10): nothing is written to src/. As Node loads src/ai.js, the file's content
// hash (sha256 of the text on disk with LF line ends) is checked against the frozen source's, the text Node is handed must begin with that file
// (the probe hooks registered before this one may only have appended to it), and the head of each function the golden covers is wrapped, in
// memory: `function NAME(` (exported or not) becomes the source's own function under another name (NAME__src) behind a wrapper that hands each
// call to `globalThis.__hacsBlade(name, fn, args)` (which calls through) or, with none set, calls through alone. arms-hooks.mjs's pattern,
// copied (not imported), so no other lane's edit can move this golden. Each head must occur exactly once.

import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';

const textHash = (text) => createHash('sha256').update(text.replace(/\r\n/g, '\n')).digest('hex');

const AI_SHA256 = '5d143a1994e2bf02218a2263a4b9f7a0d44394e047a6b6ecf85411d54c9d07a8';

/** The functions wrapped (ai.js; the line of each head in the frozen source). */
export const WRAPPED = {
  chooseDefence: 1740, diveUnder: 1762, grappleUnder: 1775, shotCounter: 1789, heaviness: 1811, foeOf: 1882, chooseFocus: 1891,
  holdWithBrush: 2066, closerAtHand: 2084, strikeFouled: 2143, stopThrust: 5206, keepGuard: 5273, riposte: 5294, harmThrough: 5334,
  goesToGrips: 5403, bestHarmThrough: 5415, guardWill: 5429, byReading: 5435, waitsOut: 5445, guardWorth: 5481, zoneWeights: 5499,
  senseArmour: 5516, aimZone: 5540, halfSwordPays: 5561, halfLineClear: 5580, halfMarkWorth: 5596, halfGuardFor: 5605, clashStrength: 5622,
  keepHalfSword: 5647, aimsForGap: 5683,
};

let repoRoot = null;

export async function initialize(data) {
  repoRoot = data.repoRoot.replace(/\\/g, '/').replace(/\/$/, '');
}

export async function load(url, context, nextLoad) {
  const result = await nextLoad(url, context);
  if (!url.startsWith('file:')) return result;
  const path = decodeURIComponent(new URL(url).pathname).replace(/^\/([A-Za-z]:)/, '$1');
  if (path.toLowerCase() !== `${repoRoot.toLowerCase()}/src/ai.js`) return result;
  const file = readFileSync(path, 'utf8').replace(/\r\n/g, '\n');
  const hash = textHash(file);
  if (hash !== AI_SHA256) throw new Error(`ai-blade hooks: src/ai.js has sha256 ${hash}, written for ${AI_SHA256} (the frozen source's)`);
  let source = (typeof result.source === 'string' ? result.source : Buffer.from(result.source).toString('utf8')).replace(/\r\n/g, '\n');
  if (!source.startsWith(file)) throw new Error('ai-blade hooks: src/ai.js was changed by another hook, not only appended to');
  for (const name of Object.keys(WRAPPED)) {
    const pattern = new RegExp(`\\n(export )?function ${name}\\(`, 'g');
    const found = source.match(pattern) ?? [];
    if (found.length !== 1) throw new Error(`ai-blade hooks: the head of ${name} found ${found.length} times in src/ai.js, expected once`);
    const line = file.slice(0, file.indexOf(found[0]) + 1).split('\n').length;
    if (line !== WRAPPED[name]) throw new Error(`ai-blade hooks: ${name} heads line ${line}, written for ${WRAPPED[name]}`);
    const exported = found[0].includes('export ');
    const wrapper = `\n${exported ? 'export ' : ''}function ${name}(...args) { const hook = globalThis.__hacsBlade; return hook ? hook(${JSON.stringify(name)}, ${name}__src, args) : ${name}__src(...args); }`;
    source = source.replace(pattern, `${wrapper}\nfunction ${name}__src(`);
  }
  return { ...result, source, shortCircuit: true };
}
