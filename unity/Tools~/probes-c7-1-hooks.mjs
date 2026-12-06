// Slice C7.1's load hook (probes-c7-1.mjs): physics.js createWorld wrapped, in memory as Node loads it, so each call reports its arguments
// before it runs and its world as it returns (`globalThis.__hacsWorld0`), and nothing else changes. Registered after the probe hooks
// (probe/register.mjs), so it patches their output: their hash check runs on the file as it is in src/ (frozen), and this anchor must occur
// exactly once in it. With no listener the wrapper only calls through (the source's own function, under another name).

const ANCHOR = 'export function createWorld(fighterInputs, ';
const WRAPPER = [
  'export function createWorld(...args) {',
  "  globalThis.__hacsWorld0?.('before', args);",
  '  const made = createWorldMade(...args);',
  "  globalThis.__hacsWorld0?.('after', args, made);",
  '  return made;',
  '}',
  'function createWorldMade(fighterInputs, ',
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
  if (count !== 1) throw new Error(`probes-c7-1 hooks: createWorld's head found ${count} times in src/physics.js, expected once`);
  return { ...result, source: source.replace(ANCHOR, WRAPPER), shortCircuit: true };
}
