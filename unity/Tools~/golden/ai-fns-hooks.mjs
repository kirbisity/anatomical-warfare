// Module load hooks for the ai-fns golden (ai-fns.mjs, slice C8a): nothing is written to src/. As Node loads one of the AI cluster's
// modules, its content hash (sha256 of the text with LF line ends) is checked against the frozen source's, and one statement is appended
// that hands the module's private functions to `globalThis.__aiFnsExpose(module, { name: fn, ... })` (read only: the functions themselves,
// nothing replaced). With no __aiFnsExpose set the appended code does nothing.

import { createHash } from 'node:crypto';

const textHash = (text) => createHash('sha256').update(text.replace(/\r\n/g, '\n')).digest('hex');

const PATCHES = {
  'src/ai.js': {
    sha256: '5d143a1994e2bf02218a2263a4b9f7a0d44394e047a6b6ecf85411d54c9d07a8',
    names: ['pickWeighted', 'levelGap', 'trait', 'phaseLength', 'strikesWithHead', 'capKnot', 'standingWeighed', 'lungeReach', 'blowThrough', 'sensedWorth', 'ARMOUR_DRAWS'],
  },
  'src/command.js': { sha256: '68ef805d09a1a2ae03c8a02862350eea5cd662395f5f2699f0b3b0e5beaa23c2', names: ['commandApart', 'oneShape', 'crescentShape', 'meanOf', 'turnedToward'] },
  'src/formation.js': { sha256: '1928488aedb7966d50380948767d8a37b2c4929d9f33dcb9874baad4bf418ecc', names: ['dot', 'rankOf'] },
  'src/finisher.js': { sha256: '004e5638f1cfa813cdb61832cd1655b35f56ecd28f915e462370c67d5fc39dd9', names: ['handFrom', 'swingAcross', 'scaleHarm'] },
  'src/riding.js': { sha256: '41d80d9a43fe6e57b453513b665e73e6d3fd524ab0f7626098d21f6e72fd4a71', names: ['aheadOf', 'leftwardOf', 'headingOf', 'weightedPick', 'bearing'] },
  'src/doctrine.js': { sha256: '9ad91390f906b3c84d4b35f3d4d70ba65927143f7a200700bad888e172bb98f8', names: ['docApart', 'docHeading'] },
  'src/lastgate.js': { sha256: '5abc69b3fd77ab44bb42c50c5421b4a72bba24d35e4b51f6f2571fd6da0b9374', names: ['lgMode', 'lgApart'] },
};

let repoRoot = null;

export async function initialize(data) {
  repoRoot = data.repoRoot.replace(/\\/g, '/').replace(/\/$/, '');
}

export async function load(url, context, nextLoad) {
  const result = await nextLoad(url, context);
  if (!url.startsWith('file:')) return result;
  const path = decodeURIComponent(new URL(url).pathname).replace(/^\/([A-Za-z]:)/, '$1');
  const lower = path.toLowerCase();
  const root = repoRoot.toLowerCase();
  if (!lower.startsWith(`${root}/`)) return result;
  const repoPath = path.slice(root.length + 1);
  const patch = PATCHES[repoPath];
  if (!patch) return result;
  const source = (typeof result.source === 'string' ? result.source : Buffer.from(result.source).toString('utf8')).replace(/\r\n/g, '\n');
  const hash = textHash(source);
  if (hash !== patch.sha256) throw new Error(`ai-fns hooks: ${repoPath} has sha256 ${hash}, written for ${patch.sha256} (the frozen source's)`);
  const module = repoPath.replace(/^src\//, '').replace(/\.js$/, '');
  const appended = `\n;{ const __expose = globalThis.__aiFnsExpose; if (__expose) __expose(${JSON.stringify(module)}, { ${patch.names.join(', ')} }); }\n`;
  return { ...result, source: source + appended, shortCircuit: true };
}
