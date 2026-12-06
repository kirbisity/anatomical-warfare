// Slice C7.3b's load hook (probes-c7-3b.mjs): physics.js updateIntent wrapped, in memory as Node loads it, so each call reports its
// arguments before it runs and after it returns (`globalThis.__hacsIntent`), and nothing else changes. Registered after the probe hooks
// (probe/register.mjs), so it patches their output: their hash check runs on the file as it is in src/ (frozen), and this anchor must occur
// exactly once in it. With no listener the wrapper only calls through (the source's own function, under another name).

const ANCHOR = 'function updateIntent(world, fighter, dt) {';
const WRAPPER = [
  'function updateIntent(world, fighter, dt) {',
  "  globalThis.__hacsIntent?.('before', world, fighter, dt);",
  '  updateIntentMade(world, fighter, dt);',
  "  globalThis.__hacsIntent?.('after', world, fighter, dt);",
  '}',
  'function updateIntentMade(world, fighter, dt) {',
].join('\n');

let repoRoot = null;

export async function initialize(data) {
  repoRoot = data.repoRoot.replace(/\\/g, '/').replace(/\/$/, '');
}

export async function load(url, context, nextLoad) {
  const result = await nextLoad(url, context);
  if (!url.startsWith('file:')) return result;
  const path = decodeURIComponent(new URL(url).pathname).replace(/^\/([A-Za-z]:)/, '$1');
  if (path.toLowerCase() !== `${repoRoot.toLowerCase()}/src/physics.js`) return result;
  const source = typeof result.source === 'string' ? result.source : Buffer.from(result.source).toString('utf8');
  const count = source.split(ANCHOR).length - 1;
  if (count !== 1) throw new Error(`probes-c7-3b hooks: updateIntent's head found ${count} times in src/physics.js, expected once`);
  return { ...result, source: source.replace(ANCHOR, WRAPPER), shortCircuit: true };
}
