// The C#'s recordings fought again by the JS (slice B4, B4a's open item 3a). Node 22, no change to src/ or to livesim.mjs.
//
//   node unity/Tools~/live/replay-cs.mjs DIR [--verdict]
//
// Each DIR/*.json is a recording made by the C# live host (Core/Game/Host LiveHost, its stop's 0x89: HostRecording.cs's encoding, D41), written
// by Tests/LiveHostTests.cs under HACS_LIVE_RECORDINGS=DIR or by the built player's proof (PlayerProof: recording.json). Its setup is the start's
// named duel ({ fight, seed }); the setup createSim takes is made from it as livesim.mjs NAMED makes it (:71-93, the same data). Then sim.js
// replayRecording fights its stream (orders, actions, each step's command) and compares every recorded worldHash ({h}: every step at
// hashEvery 1) and the last with the replay's. Each recording's line says how many hashes agreed; exit 1 if one differs. --verdict also judges
// the replayed world as the sidecar does after a tick (battleend.js judgeBattle, with no stage) but after every step, the recording holding no
// tick's bounds: so the winner and how are the sidecar's, and since is at most a tick's steps before the host's (which judges at the tick's end).

import { readFileSync, readdirSync, statSync } from 'node:fs';
import { basename, join } from 'node:path';
import { loadSource } from '../hrpl.mjs';

const S = await loadSource();
const sim = await import('../../../src/sim.js');
const control = await import('../../../src/control.js');
const { judgeBattle } = await import('../../../src/battleend.js');

/** livesim.mjs NAMED's setups (the plain data createSim takes, as main.js newBoutSteps makes it). */
const NAMED = {
  'duel-sengoku': (seed) => ({
    mode: 'sandbox', scenario: null, muster: null,
    entries: [{ inputs: structuredClone(S.cases.WARRIOR.get('plate')), corner: 'red' }, { inputs: structuredClone(S.cases.WARRIOR.get('tosei')), corner: 'blue' }],
    seed: seed ?? 7, place: 'sengoku', general: null, battleMode: false, simQuality: 'high',
  }),
  'duel-colosseum': (seed) => ({
    mode: 'sandbox', scenario: null, muster: null,
    entries: [{ inputs: structuredClone(S.cases.WARRIOR.get('murmillo')), corner: 'red' }, { inputs: structuredClone(S.cases.WARRIOR.get('retiarius')), corner: 'blue' }],
    seed: seed ?? 152, place: 'colosseum', general: null, battleMode: false, simQuality: 'high',
  }),
};

const args = process.argv.slice(2);
const dir = args.find((a) => !a.startsWith('--'));
const wantVerdict = args.includes('--verdict');
if (!dir) {
  console.error('usage: node unity/Tools~/live/replay-cs.mjs DIR [--verdict]');
  process.exit(2);
}
const files = statSync(dir).isDirectory() ? readdirSync(dir).filter((f) => f.endsWith('.json')).sort().map((f) => join(dir, f)) : [dir];
let failed = 0;
for (const file of files) {
  const recording = JSON.parse(readFileSync(file, 'utf8'));
  const named = NAMED[recording.setup?.fight];
  if (!named) throw new Error(`replay-cs: ${file}: its setup names no duel livesim.mjs makes (${JSON.stringify(recording.setup)})`);
  const recorded = recording.stream.filter((e) => e.h).length;
  let verdictAt = null;
  const { world, steps, hash, parted } = sim.replayRecording({ ...recording, setup: named(recording.setup.seed) }, {
    newOrders: control.newOrders,
    onStep: (w, step) => {
      if (wantVerdict && !w.verdict && !w.stage) judgeBattle(w);
      if (verdictAt === null && w.verdict) verdictAt = step;
    },
  });
  const ok = parted.length === 0 && steps === recording.steps;
  if (!ok) failed += 1;
  const first = parted[0] ? `; first difference at step ${parted[0].step}: recorded ${parted[0].recorded}, replayed ${parted[0].replayed}` : '';
  const verdict = wantVerdict ? `; verdict ${world.verdict ? `${world.verdict.winner} (${world.verdict.how}) at ${world.verdict.since}, from step ${verdictAt}` : 'none'}` : '';
  console.log(`${ok ? 'PASS' : 'FAIL'} ${basename(file, '.json')}: ${recording.setup.fight} seed ${recording.setup.seed ?? '-'}, ${steps} steps (recorded ${recording.steps}), `
    + `${recorded - (parted.length - (hash !== recording.hash ? 1 : 0))} of ${recorded} step hashes equal, last ${hash} (recorded ${recording.hash})${first}${verdict}`);
}
console.log(failed ? `replay-cs: ${failed} of ${files.length} recordings DIFFER` : `replay-cs: ${files.length} of ${files.length} C# recordings fought again by the JS, every hash equal`);
process.exitCode = failed ? 1 : 0;
