// C8b's think parity, the JS side: the steps chosen, then ORC's recorder (unity/Tools~/live/orc.mjs, unchanged) writes each step's
// think.json (the world before the think) and 000-before-begin.json (after it). The C# side: `dotnet run -c Release --project
// unity/dotnet-sim/orc -- --think --corpus <dir> --table <md>` (ThinkParity.cs beside OrcRunner) runs ThinkAll between the two.
//
//   node unity/Tools~/golden/ai-thinkparity.mjs --out <dir> [--only duel-sengoku,2v2] [--most 40]   choose and record
//   node unity/Tools~/golden/ai-thinkparity.mjs --scout <fight> [--most 40]                       the steps chosen for one fight, as JSON
//
// The steps (scratchpad c8b2/HARNESS.md): step 1 (the first think), every 30th to 600 (or the fight's end), and the steps whose think
// changed a decision (a man's stroke, defence, plan, style, man, rush, goal, panic or flight, read before and after the think), at most
// `most` of those, evenly spread. The scout makes and drives the fight as ORC does (replay.mjs fights: make, then think and step at 1/60 s),
// with the probe hooks registered as ORC registers them; it writes nothing.
//
// The men played (THINK-R): thinkAll(world, dt, playerIds) thinks for every man but those (ai.js:896; sim.js:254 hands it the player's
// man, the held and the still; replay.mjs's staff hands it the monk). The records hold the world only, so the scout notes the ids the
// fight's own think hands thinkAll at each step (S.thinkAll wrapped, every argument passed on as it came), and the recording writes them
// for the chosen steps to <fight>/played.json beside ORC's index.json ({ version, fight, steps: [{ step, played: [id ...] }] }, the
// set's order; [] where the think hands none, thinkAll's default), which ThinkParity.cs hands Think.ThinkAll.

import { execFileSync } from 'node:child_process';
import { writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { root } from './run.mjs';

const ME = fileURLToPath(import.meta.url);
const ORC = join(root, 'unity', 'Tools~', 'live', 'orc.mjs');
/** HARNESS.md's fights: the flagship duels, the field, two against two, the staff. */
const FIGHTS = ['duel-sengoku', 'duel-colosseum', 'duel-field', '2v2', 'staff'];
const UPTO = 600;
const EVERY = 30;

const argument = (name) => (process.argv.includes(name) ? process.argv[process.argv.indexOf(name) + 1] : undefined);

/** What a think decides, per man (HARNESS.md): compared before and after it. */
function decisions(world) {
  return JSON.stringify(world.fighters.map((f) => [
    f.punch ? [f.punch.type ?? null, f.punch.target ?? null] : null,
    f.defence ? (f.defence.name ?? f.defence) : null,
    f.aiStrategy ?? null, f.style ?? null, f.focus ?? null, f.rush ?? null, f.goTo ?? null, f.panicked ?? null, f.fled ?? null,
  ]));
}

async function scout(fight, most) {
  await import('../probe/register.mjs');
  const { loadSource } = await import('../hrpl.mjs');
  const S = await loadSource();
  // (the ids the fight's think hands thinkAll: its third argument as it came, read before the call; the default where none came)
  const thinkAll = S.thinkAll;
  let handed = null;
  S.thinkAll = (...args) => {
    handed = args[2] === undefined ? [] : [...args[2]];
    return thinkAll(...args);
  };
  const { fights } = await import('../replay.mjs');
  const spec = fights(S)[fight];
  if (!spec) throw new Error(`ai-thinkparity: no fight ${fight}`);
  const { world, think } = spec.make();
  const length = Math.min(UPTO, spec.steps);
  const changed = [];
  const played = {};
  for (let step = 1; step <= length; step += 1) {
    const before = decisions(world);
    handed = null;
    think(world, 1 / 60);
    if (handed === null) throw new Error(`ai-thinkparity: ${fight} step ${step}: the fight's think did not call thinkAll`);
    played[step] = handed;
    if (decisions(world) !== before) changed.push(step);
    S.step(world, 1 / 60);
  }
  const fixed = new Set([1]);
  for (let step = EVERY; step <= length; step += EVERY) fixed.add(step);
  const others = changed.filter((step) => !fixed.has(step));
  const picked = [];
  for (let i = 0; i < Math.min(most, others.length); i += 1) picked.push(others[Math.floor((i * others.length) / Math.min(most, others.length))]);
  const steps = [...new Set([...fixed, ...picked])].sort((a, b) => a - b);
  return { fight, length, changed: changed.length, decisions: picked, steps, played: steps.map((step) => ({ step, played: played[step] })) };
}

const most = Number(argument('--most') ?? 40);
if (argument('--scout')) {
  console.log(JSON.stringify(await scout(argument('--scout'), most)));
} else {
  const out = argument('--out');
  if (!out) throw new Error('ai-thinkparity: --out <dir>');
  const only = argument('--only')?.split(',') ?? FIGHTS;
  for (const fight of only) {
    const chosen = JSON.parse(execFileSync(process.execPath, [ME, '--scout', fight, '--most', String(most)], { encoding: 'utf8', maxBuffer: 1 << 26, cwd: root }));
    execFileSync(process.execPath, [ORC, '--fight', fight, '--steps', chosen.steps.join(','), '--out', out], { stdio: ['ignore', 'ignore', 'inherit'], cwd: root });
    // (after ORC's recording, which makes <fight>/ afresh)
    writeFileSync(join(out, fight, 'played.json'), `${JSON.stringify({ version: 1, fight, steps: chosen.played }, null, 1)}\n`);
    console.log(`ai-thinkparity: ${fight}: ${chosen.steps.length} steps (1, every ${EVERY}th to ${chosen.length}, ${chosen.decisions.length} of the ${chosen.changed} whose think changed a decision)`);
  }
}
