// Module load hook for the orders' golden (ai-orders.mjs, slice C8k): nothing is written to src/. As Node loads src/command.js and
// src/doctrine.js, each file's content hash (sha256 of the text on disk with LF line ends) is checked against the frozen source's, the text
// Node is handed must begin with that file (a hook registered before this one, probe/hooks.mjs, may only have appended to it), and one
// statement is appended: each function the golden covers is rebound, in the module's own scope, to a wrapper that hands each call to
// `globalThis.__hacsOrders(name, fn, args)` (which calls through) or, with none set, calls through alone. A function declaration's name is a
// mutable binding of its module, so the source's own calls to it (and an importer's live binding of an export: ai.js decide) go through the
// wrapper; nothing of the source's text is changed.
// (ai-fns-hooks.mjs's loader, copied, not imported: no other lane's edit can move this golden.)

import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';

const textHash = (text) => createHash('sha256').update(text.replace(/\r\n/g, '\n')).digest('hex');

/** Per module: the frozen source's sha256 and the functions wrapped (the line of each head). */
export const MODULES = {
  'src/command.js': {
    sha256: '68ef805d09a1a2ae03c8a02862350eea5cd662395f5f2699f0b3b0e5beaa23c2',
    wrapped: { orderedFocus: 1034, obeyOrder: 1076, orderKeepsPlace: 1108, placeFor: 1114, goToPlace: 1130, shootFromPlace: 1160 },
  },
  'src/doctrine.js': {
    sha256: '9ad91390f906b3c84d4b35f3d4d70ba65927143f7a200700bad888e172bb98f8',
    wrapped: {
      doctrineFocus: 433, doctrineMove: 685, doctrineHoldsFire: 705, fileBehindPikes: 728, unhorsedMove: 769, lineMove: 783, betaFallsBack: 863,
      doctrineKeepsPlace: 904,
    },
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
  const module = Object.keys(MODULES).find((rel) => path.toLowerCase() === `${repoRoot.toLowerCase()}/${rel}`);
  if (!module) return result;
  const { sha256, wrapped } = MODULES[module];
  const file = readFileSync(path, 'utf8').replace(/\r\n/g, '\n');
  const hash = textHash(file);
  if (hash !== sha256) throw new Error(`ai-orders hooks: ${module} has sha256 ${hash}, written for ${sha256} (the frozen source's)`);
  const source = (typeof result.source === 'string' ? result.source : Buffer.from(result.source).toString('utf8')).replace(/\r\n/g, '\n');
  if (!source.startsWith(file)) throw new Error(`ai-orders hooks: ${module} was changed by another hook, not only appended to`);
  for (const [name, line] of Object.entries(wrapped)) {
    const head = file.split('\n')[line - 1];
    if (!new RegExp(`^(export )?function ${name}\\(`).test(head)) throw new Error(`ai-orders hooks: ${module}:${line} is not the head of ${name}: ${head}`);
  }
  const rebind = Object.keys(wrapped).map((name) => `{ const __src = ${name}; ${name} = function ${name}(...args) { const hook = globalThis.__hacsOrders; return hook ? hook(${JSON.stringify(name)}, __src, args) : __src(...args); }; }`);
  return { ...result, source: `${source}\n;${rebind.join('\n')}\n`, shortCircuit: true };
}
