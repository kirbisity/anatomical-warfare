// Module load hook for the feet's golden (ai-feet.mjs, slice C8d, A10): nothing is written to src/. As Node loads src/ai.js, the file's
// content hash (sha256 of the text on disk with LF line ends) is checked against the frozen source's, the text Node is handed must begin
// with that file (a hook registered before this one, probe/hooks.mjs, may only have appended to it), and one statement is appended: each
// function the golden covers is rebound, in the module's own scope, to a wrapper that hands each call to `globalThis.__hacsFeet(name, fn,
// args)` (which calls through) or, with none set, calls through alone. A function declaration's name is a mutable binding of its module,
// so the source's own calls to it (and an export's readers) go through the wrapper; nothing of the source's text is changed.
// (ai-fns-hooks.mjs's loader, copied, not imported: no other lane's edit can move this golden.)

import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';

const textHash = (text) => createHash('sha256').update(text.replace(/\r\n/g, '\n')).digest('hex');

const AI_SHA256 = 'bae8a6bb6e8daf4f743088193a11ccd202f0876ae3fbfc305f56cfc374b7fb05';

/** The functions wrapped (ai.js; the line of each head in the frozen source). */
export const WRAPPED = {
  holdRank: 1520, keepWithLeader: 1649, keepWithHisMen: 1679, goForWeapon: 2396, hesitancy: 2537, comingAt: 2571, holdShort: 2587,
  cadenceStep: 2618, catchBreath: 2736, holdTheRange: 2766, pointGap: 2807, giveGround: 2833, pressOn: 2855, makeRoom: 2882,
  plantNearPoint: 2936, nextGap: 2947, holdDown: 2966, couchedCharge: 3037, crawlOnBrokenLimb: 3079, keepAway: 4150, runFromFire: 4179,
  escapePoint: 4502, crawlAway: 4530, groundFight: 4586,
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
  if (hash !== AI_SHA256) throw new Error(`ai-feet hooks: src/ai.js has sha256 ${hash}, written for ${AI_SHA256} (the frozen source's)`);
  const source = (typeof result.source === 'string' ? result.source : Buffer.from(result.source).toString('utf8')).replace(/\r\n/g, '\n');
  if (!source.startsWith(file)) throw new Error('ai-feet hooks: src/ai.js was changed by another hook, not only appended to');
  for (const [name, line] of Object.entries(WRAPPED)) {
    const head = file.split('\n')[line - 1];
    if (!new RegExp(`^(export )?function ${name}\\(`).test(head)) throw new Error(`ai-feet hooks: ai.js:${line} is not the head of ${name}: ${head}`);
  }
  const rebind = Object.keys(WRAPPED).map((name) => `{ const __src = ${name}; ${name} = function ${name}(...args) { const hook = globalThis.__hacsFeet; return hook ? hook(${JSON.stringify(name)}, __src, args) : __src(...args); }; }`);
  return { ...result, source: `${source}\n;${rebind.join('\n')}\n`, shortCircuit: true };
}
