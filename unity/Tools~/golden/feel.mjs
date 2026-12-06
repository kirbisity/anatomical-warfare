// The golden of slice LS3's pace and feel (unity/Assets/Hacs/Viewer/Live/LiveFeel.cs): the page's own drama.js (startMoment, timeScale), hitfeel.js
// (createHitFeel: hear, pace) and artdrama.js (createArtDrama: hear, pace) run on scripted fights, their pace (fightPace, main.js:423, the three's product)
// sampled every 1/60 s of the player's clock. Each event goes in as the sidecar's feel record (live/feel.mjs feelRecord) and as the world's event the page reads.
//
//   node unity/Tools~/golden/feel.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/feel.json
//   node unity/Tools~/golden/feel.mjs --check   builds it again and compares it with the file (exit 1 if it differs)

import { join } from 'node:path';
import { root, load } from './run.mjs';
import { writeGeneratedFile } from '../genfile.mjs';
import { feelRecord } from '../live/feel.mjs';

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'feel.json');
const drama = await load('src/drama.js');
const hitfeel = await load('src/hitfeel.js');
const artdrama = await load('src/artdrama.js');

const landed = (time, attacker, defender, extra = {}) => ({ time, kind: 'landed', attacker, defender, target: 'torso', impulse: 60, cut: 0, pierce: 0, harm: 0.4, point: [0, 1, 0], normal: [1, 0, 0], effects: ['hits'], weapon: 'sword', ...extra });
const RUNS = [
  // watching: nobody is played, the moments alone set the pace
  { name: 'watch', player: -1, fighters: 2, seconds: 9, events: [
    { time: 0.5, kind: 'knockdown-ish', ...landed(0.5, 0, 1, { effects: ['knockdown: he falls'] }) },
    { time: 1.2, ...landed(1.2, 1, 0, { effects: ['knockdown'], knockout: true }) },
    { time: 2.0, kind: 'knockout', fighter: 1, effects: ['knocked out'] },
    { time: 3.5, kind: 'severed', fighter: 0, joint: 'wrist', side: 'r', effects: ['severed'] },
    { time: 5.0, kind: 'staggered', fighter: 1, effects: ['staggers'] },
    { time: 5.1, kind: 'killed', fighter: 1, effects: ['dies'] },
    { time: 6.0, kind: 'bledOut', fighter: 0, effects: [] },
    { time: 7.0, kind: 'deflect', fighter: 1, attacker: 0, byPlayer: false, big: false, impulse: 5, effects: [] },
    { time: 7.5, kind: 'disarmed', fighter: 1, effects: ['knocked away'] },
  ] },
  // played: his own blows, hit-stops, a block, a deflect and the big one, an execution, a near miss
  { name: 'played', player: 0, fighters: 2, seconds: 12, events: [
    landed(0.4, 0, 1, { impulse: 90 }),
    landed(0.9, 1, 0, { impulse: 30, harm: 0.5 }),
    { time: 1.5, kind: 'blocked', attacker: 0, defender: 1, target: 'shield', impulse: 20, effects: ['blocked'], point: [0, 1, 0], normal: [0, 0, 1] },
    { time: 2.0, kind: 'parry', attacker: 1, fighter: 0, impulse: 15, effects: [], point: [0, 1, 0] },
    { time: 2.6, kind: 'deflect', fighter: 0, attacker: 1, byPlayer: true, big: false, impulse: 12, effects: [], point: [0, 1, 0], normal: [0, 1, 0] },
    { time: 3.4, kind: 'deflect', fighter: 0, attacker: 1, byPlayer: true, big: true, impulse: 12, effects: [], point: [0, 1, 0] },
    { time: 4.4, kind: 'execution', attacker: 0, fighter: 1, effects: [] },
    { time: 4.8, kind: 'executionThrust', attacker: 0, fighter: 1, effects: [] },
    landed(5.0, 0, 1, { impulse: 80 }),
    { time: 5.6, kind: 'executionBlow', attacker: 0, fighter: 1, defender: 1, impulse: 100, effects: [], point: [0, 1, 0] },
    { time: 7.0, kind: 'nearMiss', fighter: 0, strength: 0.8, effects: [] },
    { time: 8.0, kind: 'art', attacker: 0, punch: 'artIai', effects: [] },
    { time: 8.3, ...landed(8.3, 0, 1, { punch: 'artIai', impulse: 70 }) },
    { time: 9.5, kind: 'art', attacker: 0, punch: 'artIai', effects: [] },
    { time: 9.6, kind: 'clash', fighter: 0, other: 1, impulse: 8, point: [0, 1, 0], effects: [] },
    { time: 10.2, kind: 'knockout', fighter: 1, effects: [] },
  ] },
];

const out = { runs: [] };
for (const run of RUNS) {
  const state = { active: null, flash: null, icons: [] };
  const hit = hitfeel.createHitFeel();
  const art = artdrama.createArtDrama();
  const steps = [];
  const samples = [];
  const lens = [];
  const where = (fighter, particle, now) => [1 + 0.5 * Math.sin(now), 1.2 + particle * 0.01, 2 + fighter];
  let at = 0;
  const events = run.events.map((event) => ({ ...event, kind: event.kind === 'knockdown-ish' ? 'landed' : event.kind }));
  const frames = Math.round(run.seconds * 60);
  for (let f = 0; f < frames; f += 1) {
    const now = f / 60;
    // each event is heard at the first frame at or after its time, as the page's consumeEvents hears what the tick made
    const heard = [];
    while (at < events.length && events[at].time <= now + 1e-9) {
      const event = events[at];
      at += 1;
      const moment = drama.momentFor(event);
      if (moment && (run.fighters <= 2 || moment.always)) drama.startMoment(state, moment, now);
      if (run.player >= 0) {
        hit.hear(event, run.player, now);
        art.hear(event, run.player, now);
      }
      const record = feelRecord(event);
      if (record) heard.push(record);
    }
    if (heard.length) steps.push({ now, events: heard });
    const scale = drama.timeScale(state, now);
    const hitPace = hit.pace(now);
    const artPace = art.pace(now);
    if (run.player >= 0) hit.frame(now);
    // the push-in's lens (dramaCamera, drama.js dramaLens): the moment playing asks its amount (pushEnvelope) and the point its body part is at
    const active = state.active;
    const spec = active ? drama.DRAMA[active.kind] : null;
    const u = spec ? Math.min(1, (now - active.start) / spec.seconds) : 1;
    const wanted = spec && u < 1 ? { amount: drama.pushEnvelope(u), focus: where(active.fighter, active.particle, now) } : { amount: 0, focus: null };
    const l = drama.dramaLens(state, wanted, now);
    lens.push(l.amount, ...(l.focus ?? [0, 0, 0]));
    samples.push(now, scale * hitPace * artPace, scale, hitPace, artPace);
  }
  out.runs.push({ name: run.name, player: run.player, fighters: run.fighters, frames, steps, samples, lens });
}
const text = `${JSON.stringify(out)}\n`;
const ok = writeGeneratedFile(OUT, text, { generator: 'golden/feel.mjs', label: 'feel.json' });
if (!ok) process.exit(1);
console.log(`feel.json: ${out.runs.map((r) => `${r.name} ${r.frames} frames ${r.steps.length} steps, min pace ${Math.min(...r.samples.filter((_, i) => i % 5 === 1)).toFixed(3)}`).join('; ')}`);
