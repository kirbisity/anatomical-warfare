// Module load hooks for the physics-helpers golden (physics-helpers.mjs, slice C3b): nothing is written to src/. As Node loads
// src/physics/{effort,hilt,polegrip,jump}.js, each file's content hash (sha256 of the text with LF line ends) is checked against the
// frozen commit's (37c54d48), and code is appended that hands each exported function to `globalThis.__helpersWrap(name, fn)` and puts
// back what it returns (an exported function declaration is a mutable binding: importers and the module's own calls see the new one).
// polegrip.js's `poleSpecs` WeakMap is exposed as `globalThis.__helpersPoleSpecs` (read only: `get`), to name the grip specs a fight
// holds. With no __helpersWrap set the appended code does nothing.

import { createHash } from 'node:crypto';

const textHash = (text) => createHash('sha256').update(text.replace(/\r\n/g, '\n')).digest('hex');

const PATCHES = {
  'src/physics/effort.js': { sha256: '6e1f2c3993bd9fea739bf80001791e9de728bb7099cf5bd99d4b1da2f00def76', names: ['weaponInertia', 'strokeHeft', 'swingEffort', 'bowShotCost'] },
  'src/physics/hilt.js': { sha256: '231fc07c14d4c1e1ff29254d14997d160b7a23df331fbb98bd0a2bf5c036d3da', names: ['guardPartReach', 'guardBars', 'guardCatch', 'guardShelters', 'gatheredPast'] },
  'src/physics/polegrip.js': {
    sha256: '1f3ed70b23abb70ed0c148ab14c3430fd1e09b1b0e161678c7e2ed18980303d4',
    names: ['poleGripSpec', 'stepPoleGrip', 'slidingHandAlong', 'offHandSide', 'gripDrawing'],
    extra: 'globalThis.__helpersPoleSpecs = poleSpecs;',
  },
  'src/physics/jump.js': { sha256: '073e2820db776c9d244a616135598aab49359e06881390a8dc301ccf26d52c08', names: ['jumpBody', 'jumpBodyOf', 'wadeFactor', 'jumpOf', 'jumpLanding', 'jumpBlocked'] },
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
  if (hash !== patch.sha256) throw new Error(`physics-helpers hooks: ${repoPath} has sha256 ${hash}, written for ${patch.sha256} (the frozen commit's)`);
  const wraps = patch.names.map((name) => `${name} = __wrap(${JSON.stringify(name)}, ${name});`).join(' ');
  const appended = `\n;{ const __wrap = globalThis.__helpersWrap; if (__wrap) { ${wraps} ${patch.extra ?? ''} } }\n`;
  return { ...result, source: source + appended, shortCircuit: true };
}
