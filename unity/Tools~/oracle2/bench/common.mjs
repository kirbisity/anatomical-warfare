// ORACLE-2 (slice O2-3, part B): what the bench's probes share. A probe (bench/c*.mjs) is { id, name, why, cells(), world(S, cell),
// drive(S, cell, world) }: each cell a prescribed input (no think, no shared random stream but the world's own seeded one); `world` is the
// one createWorld call the cell makes (its entries and options), recorded so the C# makes the same world again (Tests/Oracle/OracleBench.cs,
// OracleX1.Make's way); `drive` sets the input and returns the cell's numbers, `out`, as an object of numbers, words, booleans and nulls in
// a fixed key order (the C# writes the same keys in the same order, and the two are compared as JSON text: number for number).

import { join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

export const REPO = resolve(fileURLToPath(import.meta.url), '..', '..', '..', '..', '..');
const at = (path) => pathToFileURL(join(REPO, path)).href;

/** The source the probes read (the frozen tree's own modules; never a copy). */
export async function benchSource() {
  const physics = await import(at('src/physics.js'));
  return {
    ...physics,
    body: await import(at('src/body.js')),
    moves: await import(at('src/moves.js')),
    weapons: await import(at('src/weapons.js')),
    ranged: await import(at('src/physics/ranged.js')),
    pose: await import(at('src/pose.js')),
    terrain: await import(at('src/physics/terrain.js')),
    roster: await import(at('src/roster.js')),
  };
}

/**
 * One number of a src/ table scaled in this process before the probes run (tools/oracle.js --perturb's way: the exported object's own
 * number, so every reader of it sees the change; a value a module copied out at its load is not reached, and its constant shows as unseen).
 */
export async function perturb(spec) {
  const [, file, path, factor] = spec.match(/^([\w/.-]+\.js):([\w.$[\]]+)\*([-\d.e]+)$/) ?? [];
  if (!file) throw new Error(`--perturb ${spec}: expected module.js:TABLE.key.key*factor`);
  const keys = path.split('.');
  let holder = await import(at(`src/${file}`));
  for (const key of keys.slice(0, -1)) holder = holder[key];
  const last = keys.at(-1);
  if (typeof holder?.[last] !== 'number') throw new Error(`--perturb ${spec}: not a number`);
  holder[last] *= Number(factor);
}

/**
 * The createWorld call recorded as the C# makes it again (ledger.mjs --world0's recorder: the plain arguments, and the objects among them
 * as a probe record with the table objects listed).
 */
export async function world0Recorder() {
  const { kitLevel } = await import(at('src/armycost.js'));
  const { snapshotWorld } = await import(at('src/simsnapshot.js'));
  const { tablePaths, withTables } = await import('../../probe/identity.mjs');
  const { bitsOf } = await import('../../probe/world0.mjs');
  const paths = await tablePaths();
  return (fighterInputs, options = {}) => {
    const entries = fighterInputs.map((entry) => ({ inputs: entry.inputs ?? entry, corner: entry.corner ?? null }));
    const args = { options: Object.keys(options) };
    for (const name of ['seed', 'place', 'climate', 'timeLimit', 'general', 'formation', 'artillery']) if (name in options && options[name] !== undefined) args[name] = options[name];
    args.corners = entries.map((entry) => entry.corner);
    args.kitLevels = entries.map((entry) => bitsOf(kitLevel(entry.inputs)));
    const world = { fighters: entries.map((entry) => ({ body: { inputs: entry.inputs } })) };
    if (options.arena !== undefined) world.arena = options.arena;
    if (options.rules !== undefined) world.rules = options.rules;
    return { args: JSON.parse(JSON.stringify(args)), rec: JSON.stringify(snapshotWorld(withTables({ world }, paths))) };
  };
}

/** A preset's inputs, kitted: `outfit` an outfits.js kind (its own colours and look), `style` a moves.js style. */
export function inputsOf(S, preset, { outfit = null, style = null } = {}) {
  const inputs = structuredClone(S.body.PRESETS[preset]);
  if (style) inputs.style = style;
  if (outfit) inputs.outfit = { kind: outfit, design: 0 };
  return inputs;
}

/** The effects of events, joined as readBout joins them. */
export const words = (event) => (event?.effects ?? []).join('; ');

/** A man's broken joints, sorted, joined. */
export const brokenOf = (fighter) => [...fighter.broken].sort().join(',');

/** A number or null (an absent field). */
export const num = (value) => (typeof value === 'number' ? value : null);
