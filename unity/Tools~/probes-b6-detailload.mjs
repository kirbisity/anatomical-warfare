// detailload.js worldDetailShare as the JS walks it (slice B6b): node unity/Tools~/probes-b6-detailload.mjs [--check]
//   -> unity/Assets/Hacs/Sim/Tests/Probes~/b6-detailload/shares.json
// Scripts of steps (each a run of one `stepLoad`, as physics.js physicalMen counts a step's men, at one quality tier), each stepped by
// worldDetailShare(world, 1/60) on a world of its own; the share after every step is written run-length coded ([share, steps]). DetailLoadTests
// (Tests/Content) replays the same segments through the C# port and compares the runs. The scripts cover every tier (and none, and an unknown one),
// a load that stays over the budget (the circle shrinks to the floor), one that eases (it grows back), a swing between the two, a world with no
// stepLoad yet, and a NaN cost (`cost >= 0` fails: the share as it is). `--check` writes nothing and exits 1 where the committed file differs.

import { join } from 'node:path';
import { CHECK, writeGeneratedFile } from './genfile.mjs';
import { load, root } from './golden/run.mjs';

const { worldDetailShare } = await load('src/detailload.js');
const out = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'b6-detailload', 'shares.json');
const SECONDS = 1 / 60;

const heavy = { full: 90, unseen: 40, coarse: 120, pose: 150, horseFull: 6, horseCoarse: 14 };
const medium = { full: 30, unseen: 20, coarse: 80, pose: 100, horseFull: 2, horseCoarse: 6 };
const light = { full: 4, unseen: 3, coarse: 10, pose: 20, horseFull: 0, horseCoarse: 1 };
const nan = { full: Number.NaN, unseen: 0, coarse: 0, pose: 0, horseFull: 0, horseCoarse: 0 };
const SCRIPTS = [
  ...[['high'], ['medium'], ['low'], [undefined], ['bogus']].map(([quality]) => ({ name: `swing-${quality ?? 'none'}`, quality, segments: [[heavy, 900], [light, 1500], [medium, 600], [heavy, 600], [light, 900]] })),
  { name: 'over-budget-low', quality: 'low', segments: [[medium, 1200]] },
  { name: 'easy-high', quality: 'high', segments: [[light, 1200]] },
  { name: 'no-load-yet', quality: 'high', segments: [[null, 120], [heavy, 300]] },
  { name: 'nan-cost', quality: 'medium', segments: [[heavy, 300], [nan, 60], [heavy, 300]] },
];

const shares = [];
for (const script of SCRIPTS) {
  const world = { simQuality: script.quality };
  const runs = [];
  for (const [stepLoad, steps] of script.segments) {
    world.stepLoad = stepLoad ?? undefined;
    for (let step = 0; step < steps; step += 1) {
      const share = worldDetailShare(world, SECONDS);
      const last = runs[runs.length - 1];
      if (last && Object.is(last[0], share)) last[1] += 1;
      else runs.push([share, 1]);
    }
  }
  shares.push({ name: script.name, quality: script.quality ?? null, segments: script.segments.map(([stepLoad, steps]) => ({ load: stepLoad, steps })), runs });
}
const text = `${JSON.stringify({ version: 1, source: 'unity/Tools~/probes-b6-detailload.mjs: src/detailload.js worldDetailShare, 1/60 s a step', seconds: SECONDS, scripts: shares }, (key, value) => (typeof value === 'number' && Number.isNaN(value) ? 'NaN' : value))}\n`;
if (!writeGeneratedFile(out, text, { generator: 'probes-b6-detailload.mjs', label: 'Tests/Probes~/b6-detailload/shares.json' })) process.exit(1);
console.log(`probes-b6-detailload${CHECK ? ' --check' : ''}: shares.json ${CHECK ? 'up to date' : 'written'} (${SCRIPTS.length} scripts, ${shares.map((s) => s.runs.length).join('/')} runs)`);
