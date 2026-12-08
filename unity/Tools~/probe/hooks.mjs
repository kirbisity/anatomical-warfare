// Module load hooks for the engine probes (unity/ENGINE-DESIGN.md 4.4): nothing is written to src/. Each hooked module's text is
// patched in memory as Node loads it, after its content hash (sha256 of the text with LF line ends) is checked against the
// frozen commit's (515af919 since D38; 37c54d48 before): a changed file fails the load loudly, so a patch can never land on lines that moved.
//
// What a patch does:
// - physics.js: a probe call at every phase boundary of stepWorld (the phases of Stepping.cs, physics.js:5078-5239), and its
//   module-level state exposed (`globalThis.__hacsState.physics()`).
// - crowdgrid.js, ai.js, physics/polegrip.js, outfits.js, physics/groundplan.js, audio/log.js: their module-level state (and
//   identity memos) exposed; polegrip's, groundplan's and audio/log's WeakMaps/WeakSet made Maps/Set, so they can be listed
//   (same lookups; entries are kept).
//
// A probe call is `globalThis.__hacsProbe?.(edge, level, phase, world, locals)`: `edge` 'before' | 'after', `level` 'step' |
// 'substep', `phase` the phase's key (StepPhase / SubstepPhase with a small first letter), `locals` a function giving stepWorld's
// locals that the phases share (`h`, `stride`; in a substep `substep` and `time`) once they are declared. With no probe set
// the optional call evaluates nothing: the run is the source's (stepdump.mjs --inert proves it by hash).
//
// Used by register.mjs (`node --import ./unity/Tools~/probe/register.mjs ...`) or `register(hooks)` before the source's first import.

import { createHash } from 'node:crypto';

/** sha256 of the text, line ends normalised to LF. */
export const textHash = (text) => createHash('sha256').update(text.replace(/\r\n/g, '\n')).digest('hex');

const probe = (edge, level, phase, locals) => `globalThis.__hacsProbe?.('${edge}', '${level}', '${phase}', world${locals ? `, () => (${locals})` : ''});`;
const STEP_LOCALS = '{ h, stride }';
const SUB_LOCALS = '{ h, stride, substep, time }';

// stepWorld (physics.js:5078-5239). Each edit: `find` occurs exactly once in the file; `before`/`after` code goes on its own line(s)
// at the same indentation. Between two adjacent phases one edit puts the first's 'after' and the second's 'before'.
const between = (level, previous, next, locals) => [previous && probe('after', level, previous, locals), next && probe('before', level, next, locals)].filter(Boolean);
const STEP_WORLD_EDITS = [
  { find: 'function stepWorld(world, dt) {\n  stepStamp += 1;\n', at: '  stepStamp += 1;\n', code: between('step', null, 'begin') },
  { find: '  // The press of the bodies that touched last step', code: between('step', 'begin', 'press') },
  { find: '  // Fieldworks and soft ground (an arena', code: between('step', 'press', 'mire') },
  { find: '  if (world.arena.works) mireStep(world, dt);\n', after: true, code: between('step', 'mire', 'prelude') },
  { find: '  chooseDetail(world);\n  const h = dt / WORLD.substeps;\n', at: '  chooseDetail(world);\n', code: between('step', 'prelude', 'chooseDetail') },
  { find: '  const h = dt / WORLD.substeps;\n', code: between('step', 'chooseDetail', 'physicalMen') },
  { find: '  for (let substep = 0; substep < WORLD.substeps; substep += 1) {\n', code: between('step', 'physicalMen', 'substeps', STEP_LOCALS) },
  { find: '    const time = world.time + substep * h;\n', after: true, code: between('substep', null, 'horses', SUB_LOCALS) },
  { find: '    moving.length = 0;\n    movingSpan.length = 0;\n', code: between('substep', 'horses', 'select', SUB_LOCALS) },
  { find: '    for (let at = 0; at < moving.length; at += 1) {\n      const fighter = moving[at];\n      const own = movingSpan[at];\n      if (isLimp(fighter))', code: between('substep', 'select', 'integrate', SUB_LOCALS) },
  { find: '    for (let at = 0; at < moving.length; at += 1) {\n      const fighter = moving[at];\n      const own = movingSpan[at];\n      solveConstraints(', code: between('substep', 'integrate', 'constraints', SUB_LOCALS) },
  { find: '    for (let at = 0; at < bodies.length; at += 1) if (bodies[at].clinch)', code: between('substep', 'constraints', 'clinches', SUB_LOCALS) },
  { find: '    for (let at = 0; at < bodies.length; at += 1) if (bodies[at].rush?.shoot', code: between('substep', 'clinches', 'shoots', SUB_LOCALS) },
  { find: '    for (let at = 0; at < bodies.length; at += 1) if (bodies[at].pin)', code: between('substep', 'shoots', 'pins', SUB_LOCALS) },
  { find: '    collideFighters(world, h, time, substep);\n', code: between('substep', 'pins', 'contacts', SUB_LOCALS) },
  { find: '    if (world.horses.length) {\n      strikeHorses(world, time);', code: between('substep', 'contacts', 'horseContacts', SUB_LOCALS) },
  { find: '    stepWhips(world, h);\n', code: between('substep', 'horseContacts', 'whips', SUB_LOCALS) },
  { find: '    for (let at = 0; at < bodies.length; at += 1) {\n      const fighter = bodies[at];\n      if (fighter.halves) {', code: between('substep', 'whips', 'finish', SUB_LOCALS) },
  { find: '    for (const impulse of world.pendingImpulses) deliverImpulse(impulse);\n', code: between('substep', 'finish', 'impulses', SUB_LOCALS) },
  { find: '    if (world.crashQueued) {\n      for (const fighter of world.crashQueued) fighter.crashDv = null;\n', code: between('substep', 'impulses', 'crashQueue', SUB_LOCALS) },
  { find: '      world.crashQueued.length = 0;\n    }\n', after: true, code: between('substep', 'crashQueue', null, SUB_LOCALS) },
  { find: "  for (const fighter of world.fighters) {\n    if (fighter.detail !== 'proxy' || fighter.dormant || fighter.halves) continue;\n", code: between('step', 'substeps', 'proxies', STEP_LOCALS) },
  { find: '  for (const horse of world.horses) {\n    horseTimers(world, horse, dt);\n', code: between('step', 'proxies', 'horseTimers', STEP_LOCALS) },
  { find: '  for (const fighter of world.fighters) {\n    if (fighter.dormant) continue;\n    trackHandSpeed(fighter);\n', code: between('step', 'horseTimers', 'aftermath', STEP_LOCALS) },
  { find: '  moveProps(world, dt);\n  moveDebris(world, dt);\n', at: '  moveProps(world, dt);\n', code: between('step', 'aftermath', 'props', STEP_LOCALS) },
  { find: '  moveDebris(world, dt);\n  if (world.arrows.length)', at: '  moveDebris(world, dt);\n', code: between('step', 'props', 'debris', STEP_LOCALS) },
  { find: '  if (world.arrows.length) flyArrows(world, dt);\n', code: between('step', 'debris', 'arrows', STEP_LOCALS) },
  { find: '  if (world.nets?.length) flyNets(world, dt);\n', code: between('step', 'arrows', 'nets', STEP_LOCALS) },
  { find: '  if (world.thrown?.length) flyThrown(world, dt);\n', code: between('step', 'nets', 'thrown', STEP_LOCALS) },
  { find: '  if (world.artillery) stepArtillery(world, dt);\n', code: between('step', 'thrown', 'artillery', STEP_LOCALS) },
  { find: '  if (world.siegeLadders) stepLadders(world, dt);\n', code: between('step', 'artillery', 'ladders', STEP_LOCALS) },
  { find: '  if (world.flame) stepFlame(world, dt);\n', code: between('step', 'ladders', 'flame', STEP_LOCALS) },
  { find: '  if (world.brushTouches) holdBrushes(world, dt);\n', code: between('step', 'flame', 'brushes', STEP_LOCALS) },
  { find: '  // Weapons left in bodies ride the parts they are in (physics/lodge.js).\n', code: between('step', 'brushes', 'lodged', STEP_LOCALS) },
  { find: '  payForBlocks(world);\n  world.time += dt;\n', at: '  payForBlocks(world);\n', code: between('step', 'lodged', 'blocks', STEP_LOCALS) },
  { find: '  world.time += dt;\n  world.lastDt = dt;\n}\n', at: '  world.time += dt;\n', code: between('step', 'blocks', 'end', STEP_LOCALS) },
  { find: '  world.lastDt = dt;\n}\n', at: '  world.lastDt = dt;\n', after: true, code: between('step', 'end', null, STEP_LOCALS) },
];

// The module-level names each hook exposes (design 1.3 and 1.4: every lifetime, the scratch too; stepdump picks what
// probe-fields.json lists). Exposed as a function returning their current values: `let`s are re-read on each call.
const expose = (module, names) => `\n;(globalThis.__hacsState ??= {})[${JSON.stringify(module)}] = () => ({ ${names.join(', ')} });\n`;

/** Repo path (from the repo root) -> { sha256, edits, exposeAs, names }. */
export const PATCHES = {
  'src/physics.js': {
    sha256: '59bfef18faf257fcfa8250e492f095b073e098be7b08b801f5453af4e2495e23',
    edits: STEP_WORLD_EDITS,
    module: 'physics',
    names: ['stepStamp', 'stepEvery', 'posed', 'bodies', 'bodyIndex', 'crowdNeighbours', 'moving', 'movingSpan', 'seenExchanges', 'watchX', 'watchZ', 'watchFar',
      'detailBefore', 'targetedIds', 'crowdHipX', 'crowdHipZ', 'crowdBeyond', 'madeSpecs'],
  },
  'src/crowdgrid.js': {
    sha256: 'd54e60e404f94de63bc2d69d13dd6ca3991e519a1469bcf1ca8ac341198b6fa1',
    edits: [],
    module: 'crowdgrid',
    names: ['crowdGrids', 'liveCrowdGrid'],
  },
  'src/ai.js': {
    sha256: 'bae8a6bb6e8daf4f743088193a11ccd202f0876ae3fbfc305f56cfc374b7fb05',
    edits: [],
    module: 'ai',
    names: ['nearGrid', 'sightGrid', 'fieldSeen', 'fieldCorners', 'headcount', 'fieldMap'],
  },
  'src/physics/polegrip.js': {
    sha256: '1f3ed70b23abb70ed0c148ab14c3430fd1e09b1b0e161678c7e2ed18980303d4',
    edits: [{ find: 'const poleSpecs = new WeakMap();\n', replace: 'const poleSpecs = new Map();\n' }],
    module: 'polegrip',
    names: ['poleSpecs'],
  },
  'src/outfits.js': {
    sha256: 'd35c6ee2ad0272c50420de9dd35d6f848331d2b0a1737e58c3865beee17926de',
    edits: [],
    module: 'outfits',
    names: ['setSpecs'],
  },
  'src/physics/groundplan.js': {
    sha256: '0b9830a855cd13b0974f2f6e66e6d18fcd60c06766697874a0ff822e0d78a498',
    edits: [{ find: 'const groundPlans = new WeakMap();\n', replace: 'const groundPlans = new Map();\n' }],
    module: 'groundplan',
    names: ['groundPlans'],
  },
  // The sound log's memory (design 1.3, Carried; written only under `world.ear`): Weak collections made plain, so they can be listed.
  'src/audio/log.js': {
    sha256: '91a97430059ba10c7c8c8afbba21940f368fa66bd161f843f99c27d62752db15',
    edits: [
      { find: 'const fellAt = new WeakMap();\n', replace: 'const fellAt = new Map();\n' },
      { find: 'const swings = new WeakMap();\n', replace: 'const swings = new Map();\n' },
      { find: 'const punchesHeard = new WeakSet();\n', replace: 'const punchesHeard = new Set();\n' },
    ],
    module: 'audiolog',
    names: ['fellAt', 'swings', 'punchesHeard'],
  },
};

const count = (text, part) => text.split(part).length - 1;

/** The module's text patched; throws on a hash mismatch or an edit whose anchor is not found exactly once. */
export function patchModule(repoPath, original) {
  const patch = PATCHES[repoPath];
  const text = original.replace(/\r\n/g, '\n');
  const hash = textHash(text);
  if (hash !== patch.sha256) throw new Error(`probe hooks: ${repoPath} has sha256 ${hash}, the hooks were written for ${patch.sha256} (the frozen commit's): a line could land in changed code. Re-derive the patch.`);
  let out = text;
  for (const edit of patch.edits) {
    if (count(out, edit.find) !== 1) throw new Error(`probe hooks: ${repoPath}: anchor found ${count(out, edit.find)} times, expected once: ${JSON.stringify(edit.find.slice(0, 80))}`);
    if (edit.replace !== undefined) {
      out = out.replace(edit.find, edit.replace);
      continue;
    }
    const at = edit.at ?? edit.find;
    const start = out.indexOf(edit.find) + edit.find.indexOf(at);
    if (edit.find.indexOf(at) < 0) throw new Error(`probe hooks: ${repoPath}: 'at' not inside its anchor`);
    const line = out.slice(start, out.indexOf('\n', start));
    const indent = line.match(/^ */)[0];
    const code = edit.code.map((c) => `${indent}${c}\n`).join('');
    const where = edit.after ? start + at.length : start;
    out = out.slice(0, where) + code + out.slice(where);
  }
  return out + expose(patch.module, patch.names);
}

// ---- the Node hooks (module.register) -----------------------------------------------------------------------------------------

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
  if (!PATCHES[repoPath]) return result;
  const source = typeof result.source === 'string' ? result.source : Buffer.from(result.source).toString('utf8');
  return { ...result, source: patchModule(repoPath, source), shortCircuit: true };
}
