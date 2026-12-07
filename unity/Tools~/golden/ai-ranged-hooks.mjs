// Module load hook for the ranged block's golden (ai-ranged.mjs, slice C8m, A10): nothing is written to src/. As Node loads src/ai.js and
// src/physics/display.js, each file's content hash (sha256 of the text on disk with LF line ends) is checked against the frozen source's,
// the text Node is handed must begin with that file (a hook registered before this one, probe/hooks.mjs, may only have appended to it), and
// one statement is appended: each function the golden covers is rebound, in the module's own scope, to a wrapper that hands each call to
// `globalThis.__hacsRanged(name, fn, args)` (which calls through) or, with none set, calls through alone. A function declaration's name is a
// mutable binding of its module, so the source's own calls to it (and an export's readers: ai.js's import of displayMoves) go through the
// wrapper; nothing of the source's text is changed.
// (ai-fns-hooks.mjs's loader, copied, not imported: no other lane's edit can move this golden.)

import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';

const textHash = (text) => createHash('sha256').update(text.replace(/\r\n/g, '\n')).digest('hex');

/** The files hooked: each one's frozen sha256, and the functions wrapped in it (the line of each head in the frozen source). */
export const FILES = {
  'src/ai.js': {
    sha256: '5d143a1994e2bf02218a2263a4b9f7a0d44394e047a6b6ecf85411d54c9d07a8',
    wrapped: {
      switchArms: 4120, castAside: 4133, shotFouled: 4150, effectiveRange: 4182, laneFouled: 4191, clearLane: 4197, leanForLane: 4215,
      clearMark: 4226, findClearMark: 4248, heldTooLong: 4270, gunfight: 4282, spareTheBurning: 4399,
    },
  },
  'src/physics/display.js': {
    sha256: 'd729911e6466f6c80049496c16860bd333744c574ec66f656234f06e1f773bf3',
    wrapped: { displayMoves: 46 },
  },
};

let repoRoot = null;

export async function initialize(data) {
  repoRoot = data.repoRoot.replace(/\\/g, '/').replace(/\/$/, '');
}

export async function load(url, context, nextLoad) {
  const result = await nextLoad(url, context);
  if (!url.startsWith('file:')) return result;
  const path = decodeURIComponent(new URL(url).pathname).replace(/^\/([A-Za-z]:)/, '$1');
  const relative = Object.keys(FILES).find((file) => path.toLowerCase() === `${repoRoot.toLowerCase()}/${file}`);
  if (!relative) return result;
  const { sha256, wrapped } = FILES[relative];
  const file = readFileSync(path, 'utf8').replace(/\r\n/g, '\n');
  const hash = textHash(file);
  if (hash !== sha256) throw new Error(`ai-ranged hooks: ${relative} has sha256 ${hash}, written for ${sha256} (the frozen source's)`);
  const source = (typeof result.source === 'string' ? result.source : Buffer.from(result.source).toString('utf8')).replace(/\r\n/g, '\n');
  if (!source.startsWith(file)) throw new Error(`ai-ranged hooks: ${relative} was changed by another hook, not only appended to`);
  for (const [name, line] of Object.entries(wrapped)) {
    const head = file.split('\n')[line - 1];
    if (!new RegExp(`^(export )?function ${name}\\(`).test(head)) throw new Error(`ai-ranged hooks: ${relative}:${line} is not the head of ${name}: ${head}`);
  }
  const rebind = Object.keys(wrapped).map((name) => `{ const __src = ${name}; ${name} = function ${name}(...args) { const hook = globalThis.__hacsRanged; return hook ? hook(${JSON.stringify(name)}, __src, args) : __src(...args); }; }`);
  return { ...result, source: `${source}\n;${rebind.join('\n')}\n`, shortCircuit: true };
}
