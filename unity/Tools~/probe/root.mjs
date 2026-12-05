// The probe root `{ world, engine, memo }` (unity/ENGINE-DESIGN.md 4.1, 4.4): the world, the module state its phases share and
// the identity memos, as one object, so one snapshotWorld row table keeps what they share shared. Which fields go in is
// unity/Tools~/probe-fields.json, written from the C# [Lives] and [Memo] attributes (gen-shape.mjs): nothing is listed by hand here.

import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

export const PROBE_FIELDS_FILE = join(dirname(fileURLToPath(import.meta.url)), '..', 'probe-fields.json');

export const readProbeFields = () => JSON.parse(readFileSync(PROBE_FIELDS_FILE, 'utf8'));

const RANK = { Scratch: 0, Substep: 1, Step: 2, Carried: 3 };

/** The lifetime a boundary dumps from: a substep phase's boundary everything from Substep, a step phase's from Step, between steps Carried. */
export const fromOf = (level) => (level === 'substep' ? 'Substep' : level === 'step' ? 'Step' : 'Carried');

/**
 * The root at a boundary. `level` 'substep' | 'step' | 'between'; `locals` stepWorld's shared locals, or undefined where they
 * are not declared yet (a local's key is then absent, as the variable is). Throws when the hooks do not expose a listed name.
 */
export function probeRoot(world, level, locals, fields) {
  const state = globalThis.__hacsState;
  if (!state) throw new Error('probe root: no module state exposed (run with the probe hooks: probe/register.mjs)');
  const from = RANK[fromOf(level)];
  const engine = {};
  for (const [module, list] of Object.entries(fields.engine)) {
    const values = state[module]?.();
    if (!values) throw new Error(`probe root: module ${module} is not hooked`);
    const out = {};
    for (const field of list) {
      if (RANK[field.lifetime] < from) continue;
      if (field.local) {
        if (locals && field.key in locals) out[field.key] = locals[field.key];
        continue;
      }
      if (!(field.key in values)) throw new Error(`probe root: ${module}.${field.key} is not exposed by the hooks (probe/hooks.mjs PATCHES)`);
      out[field.key] = values[field.key];
    }
    engine[module] = out;
  }
  const memo = {};
  for (const field of fields.memo) {
    const values = state[field.module]?.();
    if (!values || !(field.key in values)) throw new Error(`probe root: memo ${field.module}.${field.key} is not exposed by the hooks`);
    memo[field.key] = values[field.key];
  }
  return { world, engine, memo };
}
