// `node --import <this file> unity/Tools~/live/livesim.mjs` with HACS_HOST_STEP_MS set: the sidecar itself, unmodified, on the host golden's
// recorded clock, telling what its sim receives (slice B4a).
//
// The clock. The wall clock decides how many steps a tick takes in one place only (livesim.mjs:235, simworker.js:64: past SIM_WORKER.budgetMs
// of a tick the time left is dropped), so here the clock is the steps: performance.now() reads the steps begun so far times HACS_HOST_STEP_MS
// (a step counted at the top of sim.js stepSim by host-hooks.mjs), and the rest of a tick takes no time. The budget check after a tick's s-th
// step then reads s x HACS_HOST_STEP_MS on any machine, as the C# host's injected clock does (Game/Host/SimHost.cs). 0 is the clock-free
// run: no tick is ever cut. Every other reading of the clock (the status' times, the load time) reads the same steps.
//
// What the sim receives. With HACS_HOST_INPUTS set, each step writes a line `HACSIN <digest>` to stderr (fd 2, synchronously): the first 8
// hex of the SHA-256 of what the sim received since the last step, `a` + each action and the orders as applyAction got them, then `s` + the
// command and the orders as stepSim got them, each value in the canonical form `canonical` writes (Tests/HostTests.cs writes the C#'s the
// same way). With HACS_HOST_INPUTS=dump the line carries the text after the digest.
import { register } from 'node:module';
import { createHash } from 'node:crypto';
import { writeSync } from 'node:fs';
import { performance } from 'node:perf_hooks';

register('./host-hooks.mjs', import.meta.url);

const stepMs = Number(process.env.HACS_HOST_STEP_MS);
if (process.env.HACS_HOST_STEP_MS === undefined || !Number.isFinite(stepMs)) throw new Error('host-register: HACS_HOST_STEP_MS (the ms each step adds to the clock) is not a number');
const inputs = process.env.HACS_HOST_INPUTS;

/**
 * A value's canonical JSON: an object's keys sorted (UTF-16 code units, String's default sort), a key whose value is null, undefined or a
 * number JSON cannot write (NaN, the infinities: null in JSON) left out, an array's such items written null, numbers as JSON.stringify writes
 * them. So a key absent and a key null are one (a typed C# field is null for both) and key order is no part of the value.
 */
export function canonical(value) {
  if (value === null || value === undefined || typeof value === 'function') return undefined;
  if (typeof value === 'number') return Number.isFinite(value) ? JSON.stringify(value) : undefined;
  if (typeof value !== 'object') return JSON.stringify(value);
  if (Array.isArray(value)) return `[${value.map((item) => canonical(item) ?? 'null').join(',')}]`;
  const parts = [];
  for (const key of Object.keys(value).sort()) {
    const text = canonical(value[key]);
    if (text !== undefined) parts.push(`${JSON.stringify(key)}:${text}`);
  }
  return `{${parts.join(',')}}`;
}

let begun = 0;
let since = '';
globalThis.__hacsHostAction = (world, action, orders) => {
  if (inputs) since += `a${canonical(action)}${canonical(orders)}`;
};
globalThis.__hacsHostStep = (world, command, orders) => {
  begun += 1;
  if (!inputs) return;
  since += `s${canonical(command)}${canonical(orders)}`;
  const digest = createHash('sha256').update(since, 'utf8').digest('hex').slice(0, 8);
  writeSync(2, `HACSIN ${digest}${inputs === 'dump' ? ` ${since}` : ''}\n`);
  since = '';
};
performance.now = () => begun * stepMs;
