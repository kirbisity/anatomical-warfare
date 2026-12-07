// Module load hook for the mind's golden (ai-mind.mjs, slice C8c): nothing is written to src/. As Node loads src/ai.js, the file's content
// hash (sha256 of the text on disk with LF line ends) is checked against the frozen source's, and the text Node is handed must begin with
// that file (the probe hooks, probe/hooks.mjs, registered before this one, only append to it). Then the head of each function the golden
// covers is wrapped, in memory: `function NAME(` (exported or not) becomes the source's own function under another name (NAME__src) behind a
// wrapper that hands each call to `globalThis.__hacsMind(name, fn, args)` (which calls through) or, with none set, calls through alone; a
// `const NAME = (` arrow the same way. Each head must occur exactly once. (ai-fns-hooks.mjs's loader, copied and not imported, so no other
// lane's edit can move this golden: THINK-COMMON rule 2.)

import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';

const textHash = (text) => createHash('sha256').update(text.replace(/\r\n/g, '\n')).digest('hex');

const AI_SHA256 = '5d143a1994e2bf02218a2263a4b9f7a0d44394e047a6b6ecf85411d54c9d07a8';

/** The functions wrapped (src/ai.js; the line of each head in the frozen source). */
export const WRAPPED = {
  confidence: 2321, numbersNerve: 2345, routFear: 3211, sideBeaten: 3225, pastFighting: 3245, companyFear: 3254, exchangeFear: 3298,
  standingFear: 3316, standingFearNear: 3390, standingFearMapped: 3446, knotEnemy: 3462, nearestFoeAt: 3725, rallyChanceNow: 3756,
  crawlShare: 3777, rout: 3790, trappedShare: 3822, givesUp: 3848, yieldTo: 3860, fearTarget: 3905, fieldFelt: 3933, feelFear: 3958,
};

/** The heads that are `const NAME = (` arrows, not function declarations. */
const ARROWS = new Set(['pastFighting']);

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
  if (hash !== AI_SHA256) throw new Error(`ai-mind hooks: src/ai.js has sha256 ${hash}, written for ${AI_SHA256} (the frozen source's)`);
  let source = (typeof result.source === 'string' ? result.source : Buffer.from(result.source).toString('utf8')).replace(/\r\n/g, '\n');
  if (!source.startsWith(file)) throw new Error('ai-mind hooks: src/ai.js was changed by another hook, not only appended to');
  for (const name of Object.keys(WRAPPED)) {
    const call = (fn) => `{ const hook = globalThis.__hacsMind; return hook ? hook(${JSON.stringify(name)}, ${fn}, args) : ${fn}(...args); }`;
    if (ARROWS.has(name)) {
      const pattern = new RegExp(`\\n(export )?const ${name} = \\(`, 'g');
      const found = source.match(pattern) ?? [];
      if (found.length !== 1) throw new Error(`ai-mind hooks: the head of ${name} found ${found.length} times in src/ai.js, expected once`);
      const exported = found[0].includes('export ');
      source = source.replace(pattern, `\n${exported ? 'export ' : ''}const ${name} = (...args) => ${call(`${name}__src`)};\nconst ${name}__src = (`);
      continue;
    }
    const pattern = new RegExp(`\\n(export )?function ${name}\\(`, 'g');
    const found = source.match(pattern) ?? [];
    if (found.length !== 1) throw new Error(`ai-mind hooks: the head of ${name} found ${found.length} times in src/ai.js, expected once`);
    const exported = found[0].includes('export ');
    source = source.replace(pattern, `\n${exported ? 'export ' : ''}function ${name}(...args) ${call(`${name}__src`)}\nfunction ${name}__src(`);
  }
  return { ...result, source, shortCircuit: true };
}
