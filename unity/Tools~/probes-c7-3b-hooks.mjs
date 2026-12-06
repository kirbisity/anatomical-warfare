// Slice C7.3b's load hook (probes-c7-3b.mjs): physics.js updateIntent wrapped, in memory as Node loads it, so each call reports its
// arguments before it runs and after it returns (`globalThis.__hacsIntent`), and nothing else changes. Registered after the probe hooks
// (probe/register.mjs), so it patches their output: their hash check runs on the file as it is in src/ (frozen), and each anchor must occur
// exactly once in it. With no listener a wrapper only calls through (the source's own function, under another name).
//
// The stages (part 2): throwPunch, perform and holdGuard (exported: the AI's calls and the source's own reach the wrapper alike) report to
// `globalThis.__hacsStage(edge, stage, world, fighter, args, made)`; applyDefence and runCarry (updateIntent's, with the intent it is
// building) to `globalThis.__hacsPose(edge, stage, world, fighter, intent, dt)` (applyDefence has no world: the one updateIntent was
// called with, kept by its wrapper).

const PATCHES = [
  {
    anchor: 'function updateIntent(world, fighter, dt) {',
    wrapper: [
      'function updateIntent(world, fighter, dt) {',
      "  globalThis.__hacsIntent?.('before', world, fighter, dt);",
      '  globalThis.__hacsIntentWorld = world;',
      '  updateIntentMade(world, fighter, dt);',
      '  globalThis.__hacsIntentWorld = undefined;',
      "  globalThis.__hacsIntent?.('after', world, fighter, dt);",
      '}',
      'function updateIntentMade(world, fighter, dt) {',
    ],
  },
  {
    anchor: 'export function throwPunch(world, fighter, type, zone = null, { heavy = false, at = null, riposte = false, coil = 0, gap = false, man = null } = {}) {',
    wrapper: [
      'export function throwPunch(world, fighter, type, zone, options) {',
      "  globalThis.__hacsStage?.('before', 'throwPunch', world, fighter, { type, zone, options });",
      '  const made = throwPunchMade(world, fighter, type, zone, options);',
      "  globalThis.__hacsStage?.('after', 'throwPunch', world, fighter, { type, zone, options }, made);",
      '  return made;',
      '}',
      'function throwPunchMade(world, fighter, type, zone = null, { heavy = false, at = null, riposte = false, coil = 0, gap = false, man = null } = {}) {',
    ],
  },
  {
    anchor: "export function perform(world, fighter, name, { side = world.random() < 0.5 ? 1 : -1, from = null, held = false } = {}) {",
    wrapper: [
      'export function perform(world, fighter, name, options) {',
      "  globalThis.__hacsStage?.('before', 'perform', world, fighter, { name, options });",
      '  const made = performMade(world, fighter, name, options);',
      "  globalThis.__hacsStage?.('after', 'perform', world, fighter, { name, options }, made);",
      '  return made;',
      '}',
      "function performMade(world, fighter, name, { side = world.random() < 0.5 ? 1 : -1, from = null, held = false } = {}) {",
    ],
  },
  {
    anchor: 'export function holdGuard(world, fighter, striker) {',
    wrapper: [
      'export function holdGuard(world, fighter, striker) {',
      "  globalThis.__hacsStage?.('before', 'holdGuard', world, fighter, { striker });",
      '  holdGuardMade(world, fighter, striker);',
      "  globalThis.__hacsStage?.('after', 'holdGuard', world, fighter, { striker });",
      '}',
      'function holdGuardMade(world, fighter, striker) {',
    ],
  },
  {
    anchor: 'function applyDefence(fighter, intent, dt) {',
    wrapper: [
      'function applyDefence(fighter, intent, dt) {',
      "  globalThis.__hacsPose?.('before', 'applyDefence', globalThis.__hacsIntentWorld, fighter, intent, dt);",
      '  applyDefenceMade(fighter, intent, dt);',
      "  globalThis.__hacsPose?.('after', 'applyDefence', globalThis.__hacsIntentWorld, fighter, intent, dt);",
      '}',
      'function applyDefenceMade(fighter, intent, dt) {',
    ],
  },
  {
    anchor: 'function runCarry(world, fighter, intent, dt) {',
    wrapper: [
      'function runCarry(world, fighter, intent, dt) {',
      "  globalThis.__hacsPose?.('before', 'runCarry', world, fighter, intent, dt);",
      '  runCarryMade(world, fighter, intent, dt);',
      "  globalThis.__hacsPose?.('after', 'runCarry', world, fighter, intent, dt);",
      '}',
      'function runCarryMade(world, fighter, intent, dt) {',
    ],
  },
];

let repoRoot = null;

export async function initialize(data) {
  repoRoot = data.repoRoot.replace(/\\/g, '/').replace(/\/$/, '');
}

export async function load(url, context, nextLoad) {
  const result = await nextLoad(url, context);
  if (!url.startsWith('file:')) return result;
  const path = decodeURIComponent(new URL(url).pathname).replace(/^\/([A-Za-z]:)/, '$1');
  if (path.toLowerCase() !== `${repoRoot.toLowerCase()}/src/physics.js`) return result;
  let source = typeof result.source === 'string' ? result.source : Buffer.from(result.source).toString('utf8');
  for (const { anchor, wrapper } of PATCHES) {
    const count = source.split(anchor).length - 1;
    if (count !== 1) throw new Error(`probes-c7-3b hooks: "${anchor.slice(0, 60)}" found ${count} times in src/physics.js, expected once`);
    source = source.replace(anchor, wrapper.join('\n'));
  }
  return { ...result, source, shortCircuit: true };
}
