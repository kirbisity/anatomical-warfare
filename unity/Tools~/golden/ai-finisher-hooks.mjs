// Module load hook for the finisher's golden (ai-finisher.mjs, slice C8f, A10): nothing is written to src/. As Node loads src/finisher.js, the
// file's content hash (sha256 of the text on disk with LF line ends) is checked against the frozen source's, the text Node is handed must begin
// with that file (a hook registered before this one, probe/hooks.mjs, may only have appended to it), and one statement is appended: each
// function the golden covers is rebound, in the module's own scope, to a wrapper that hands each call to `globalThis.__hacsFinisher(name, fn,
// args)` (which calls through) or, with none set, calls through alone. A function declaration's name is a mutable binding of its module,
// so the source's own calls to it (and an export's readers: ai.js, control.js, lowstrike.js) go through the wrapper; nothing of the source's
// text is changed, so the source's offsets (the coverage ai-finisher.mjs reads) are the file's.
// (ai-feet-hooks.mjs's loader, copied, not imported: no other lane's edit can move this golden.)

import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';

const textHash = (text) => createHash('sha256').update(text.replace(/\r\n/g, '\n')).digest('hex');

export const FINISHER_SHA256 = '004e5638f1cfa813cdb61832cd1655b35f56ecd28f915e462370c67d5fc39dd9';

/** The functions wrapped (finisher.js; the line of each head in the frozen source): C8f's, the module's unported rest. */
export const WRAPPED = {
  regionPoint: 131, stops: 150, stopsIn: 158, firstMet: 170, lineIn: 218, lineFrom: 228, planFinisher: 245, nearerShoulder: 276,
  bodyFrame: 282, leastProtected: 290, executable: 332, executionOffered: 340, executionThrough: 385, executionBlow: 410,
  startExecution: 446, engaged: 482, finishTarget: 495, claimedNear: 522, kneelingPlace: 533, standingPlace: 546, executeSteps: 565,
  startFinisher: 581, settleAim: 608, lineClear: 636, endFinisher: 663, updateFinisher: 694, stepTowards: 797, turned: 813,
};

let repoRoot = null;

export async function initialize(data) {
  repoRoot = data.repoRoot.replace(/\\/g, '/').replace(/\/$/, '');
}

export async function load(url, context, nextLoad) {
  const result = await nextLoad(url, context);
  if (!url.startsWith('file:')) return result;
  const path = decodeURIComponent(new URL(url).pathname).replace(/^\/([A-Za-z]:)/, '$1');
  if (path.toLowerCase() !== `${repoRoot.toLowerCase()}/src/finisher.js`) return result;
  const file = readFileSync(path, 'utf8').replace(/\r\n/g, '\n');
  const hash = textHash(file);
  if (hash !== FINISHER_SHA256) throw new Error(`ai-finisher hooks: src/finisher.js has sha256 ${hash}, written for ${FINISHER_SHA256} (the frozen source's)`);
  const source = (typeof result.source === 'string' ? result.source : Buffer.from(result.source).toString('utf8')).replace(/\r\n/g, '\n');
  if (!source.startsWith(file)) throw new Error('ai-finisher hooks: src/finisher.js was changed by another hook, not only appended to');
  for (const [name, line] of Object.entries(WRAPPED)) {
    const head = file.split('\n')[line - 1];
    if (!new RegExp(`^(export )?function ${name}\\(`).test(head)) throw new Error(`ai-finisher hooks: finisher.js:${line} is not the head of ${name}: ${head}`);
  }
  const rebind = Object.keys(WRAPPED).map((name) => `{ const __src = ${name}; ${name} = function ${name}(...args) { const hook = globalThis.__hacsFinisher; return hook ? hook(${JSON.stringify(name)}, __src, args) : __src(...args); }; }`);
  return { ...result, source: `${source}\n;${rebind.join('\n')}\n`, shortCircuit: true };
}
