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

const AI_SHA256 = 'bae8a6bb6e8daf4f743088193a11ccd202f0876ae3fbfc305f56cfc374b7fb05';

/** The functions wrapped (src/ai.js; the line of each head in the frozen source). */
export const WRAPPED = {
  confidence: 2336, numbersNerve: 2360, routFear: 3226, sideBeaten: 3240, pastFighting: 3260, companyFear: 3269, exchangeFear: 3313,
  standingFear: 3331, standingFearNear: 3405, standingFearMapped: 3461, knotEnemy: 3477, nearestFoeAt: 3740, rallyChanceNow: 3771,
  crawlShare: 3792, rout: 3805, trappedShare: 3837, givesUp: 3863, yieldTo: 3875, fearTarget: 3920, fieldFelt: 3948, feelFear: 4042,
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
