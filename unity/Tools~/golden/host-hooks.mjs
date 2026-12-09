// A module load hook (slice B4a, the host golden's clock and what the sim receives): nothing is written to src/. As Node loads src/sim.js,
// the one-line signatures of stepSim and applyAction get a call after their brace, on the same line, so line numbers stay (this throws if a
// signature is not one line): `globalThis.__hacsHostStep?.(world, command, orders);` and `globalThis.__hacsHostAction?.(world, action,
// orders);`. With nothing set the optional calls evaluate nothing: the run is the source's. Registered by host-register.mjs.

const HOOKS = [
  [/^export function stepSim\(world, command, orders, hooks = \{\}\) \{(\r?)$/m, 'export function stepSim(world, command, orders, hooks = {}) { globalThis.__hacsHostStep?.(world, command, orders);$1'],
  [/^export function applyAction\(world, action, orders\) \{(\r?)$/m, 'export function applyAction(world, action, orders) { globalThis.__hacsHostAction?.(world, action, orders);$1'],
];

/** sim.js's text with the calls at the top of stepSim's and applyAction's bodies. */
export function hookText(text) {
  let hooked = text;
  for (const [signature, replacement] of HOOKS) {
    if (!signature.test(hooked)) throw new Error(`host-hooks: src/sim.js has no one-line ${signature.source}`);
    hooked = hooked.replace(signature, replacement);
  }
  return hooked;
}

export async function load(url, context, nextLoad) {
  const result = await nextLoad(url, context);
  if (!url.endsWith('/src/sim.js')) return result;
  const text = typeof result.source === 'string' ? result.source : new TextDecoder().decode(result.source);
  return { ...result, source: hookText(text) };
}
