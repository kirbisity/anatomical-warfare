// The flagship battle through the live sidecar, headless (slice P1): livesim.mjs run as Unity runs it (a child process, packets on its
// stdio, one tick in flight), the battle watched for its anchor's steps, and what that costs measured. Node 22, no change to src/.
//
//   node unity/Tools~/live/battle-check.mjs                    battle-pyongyang watched 3600 steps: exit 1 unless the hash at step 3600 is the anchor
//   node unity/Tools~/live/battle-check.mjs --steps 600        fewer steps (no anchor check)
//   node unity/Tools~/live/battle-check.mjs --seed 7           another seed (no anchor check)
//   node unity/Tools~/live/battle-check.mjs --ear 8,-6         each tick carries a listener at x,z (HacsAudio's ear), as the player's does (the anchor must still hold)
//   node unity/Tools~/live/battle-check.mjs --paced            ticks sent at 60 a second on the wall clock, as the player sends them
//   node unity/Tools~/live/battle-check.mjs --fight battle-pyongyang-walls     the flagship's bout (510 men), its anchor, the proof's camera view in every tick
//   node unity/Tools~/live/battle-check.mjs --fight NAME --to-verdict 40000    stepped until the battle is decided (or so many steps): the steps to its verdict
//   node unity/Tools~/live/battle-check.mjs --no-view          a large battle with no camera's view (what its step costs then)
//   node unity/Tools~/live/battle-check.mjs --replay recording.json            a live bout's recording fought again on its own schedule: its setup, each
//                                                              tick's steps (`ticks`) and the view its steps were handed; exit 1 unless every hash is the recording's
//
// (Slice P1b) The anchor is lockstep: one step a tick, the battle judged after each step: the page at a steady 60 frames a second. A battle's outcome
// depends on where its ticks fall (the page judges after a tick: a source finding), so a live bout's recording holds its ticks' steps and is fought again
// by them. A large battle (over 70 men) also fights in full what the camera sees: the proof's camera stands at fixed stations (battles.mjs BATTLES proof).
//
// The anchor (the hash at step 3600 with the proof's camera view: ANCHORS below): the page's own simulation (src/, stepped by sim.js stepSim, judged by battleend.js judgeBattle after each tick), Pyongyang
// as Battle Mode sets it up (battles.mjs), seed 1593, 74 men and 16 horses: the world's hash (sim.js worldHash) after 3600 steps.

import { spawn } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { performance } from 'node:perf_hooks';
import { Cursor, IN, OUT, packetReader, textOf, textPacket, tickPacket, Writer } from './protocol.mjs';
import { proofView } from './battles.mjs';

export const ANCHORS = {
  // (with the proof's camera view; with no view, --no-view, the hash at step 3600 is 27d7e71f, slice P1's anchor: this battle of 74 is a large one, so the page hands it the view)
  'battle-pyongyang': { seed: 1593, step: 3600, hash: 'aa5fdf00' },
  'battle-pyongyang-walls': { seed: 1593, step: 3600, hash: 'WALLS_HASH' },
};

const HERE = dirname(fileURLToPath(import.meta.url));
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};
const REPLAY = argument('--replay') ? JSON.parse(readFileSync(argument('--replay'), 'utf8')) : null;
const FIGHT = argument('--fight') ?? 'battle-pyongyang';
const ANCHOR = { fight: FIGHT, ...ANCHORS[FIGHT] };
const TO_VERDICT = argument('--to-verdict') ? Number(argument('--to-verdict')) : 0;
const STEPS = REPLAY ? REPLAY.steps : TO_VERDICT || Number(argument('--steps') ?? ANCHOR.step);
const SEED = Number(argument('--seed') ?? ANCHOR.seed);
const NO_VIEW = process.argv.includes('--no-view');
// (a recording's schedule: each tick's steps, and for each step the view its command held, from the stream's changes; its hashes by step)
const schedule = REPLAY ? (() => {
  if (!REPLAY.ticks) throw new Error('battle-check: the recording has no `ticks` (made before slice P1b)');
  const views = [], hashes = new Map();
  let view = null;
  for (const entry of REPLAY.stream) {
    if (entry.s) { if ('view' in entry.s) view = entry.s.view; views.push(view); } else if (entry.h) hashes.set(views.length, entry.h);
  }
  return { ticks: REPLAY.ticks, views, hashes };
})() : null;
const PACED = process.argv.includes('--paced');
// (--per 2: each tick is 2/60 s, so two steps are judged once, as a player's long frame makes them: the anchor is the fight judged after every step)
const PER = Number(argument('--per') ?? 1);
const EAR = argument('--ear')?.split(',').map(Number) ?? null;
const NAMES = Object.fromEntries(Object.entries(OUT).map(([name, kind]) => [kind, name]));

const child = spawn(process.execPath, [join(HERE, 'livesim.mjs')], { stdio: ['pipe', 'pipe', 'inherit'] });
const queue = [];
let waiting = null;
const reader = packetReader((kind, payload) => {
  queue.push({ kind, payload: payload.slice(), size: payload.length + 5 });
  waiting?.();
});
child.stdout.on('data', (chunk) => reader.push(chunk));
child.on('exit', () => waiting?.());
async function next() {
  while (!queue.length) {
    if (child.exitCode !== null) throw new Error(`battle-check: the sidecar exited (${child.exitCode})`);
    await new Promise((done) => { waiting = done; });
    waiting = null;
  }
  return queue.shift();
}
const bytes = {};
const counts = {};
async function ask(sent, until) {
  if (sent) child.stdin.write(Buffer.from(sent));
  const got = [];
  for (;;) {
    const packet = await next();
    if (packet.kind === OUT.error) throw new Error(`battle-check: the sidecar said:\n${textOf(packet.payload)}`);
    const name = NAMES[packet.kind] ?? `0x${packet.kind.toString(16)}`;
    bytes[name] = (bytes[name] ?? 0) + packet.size;
    counts[name] = (counts[name] ?? 0) + 1;
    got.push(packet);
    if (packet.kind === until) return got;
  }
}
function readStatus(payload) {
  const c = new Cursor(payload);
  return { frames: c.u32(), steps: c.u16(), flags: c.u8(), since: c.f32(), ms: c.f32(), simMs: c.f32(), recMs: c.f32(), rss: c.f32(), time: c.f64(), hash: c.u32().toString(16).padStart(8, '0'), winner: c.u8(), how: c.str() };
}
const writer = new Writer(1 << 12);
const quantile = (values, q) => [...values].sort((a, b) => a - b)[Math.min(values.length - 1, Math.floor(q * values.length))];
const line = (name, values) => `${name}: mean ${(values.reduce((a, b) => a + b, 0) / values.length).toFixed(2)} p50 ${quantile(values, 0.5).toFixed(2)} p90 ${quantile(values, 0.9).toFixed(2)} p99 ${quantile(values, 0.99).toFixed(2)} max ${Math.max(...values).toFixed(2)}`;

const hello = new Cursor((await ask(null, OUT.hello)).at(-1).payload);
hello.u16(); hello.u16();
console.log(`sidecar loaded in ${hello.f64().toFixed(0)} ms`);
const began = performance.now();
writer.reset();
textPacket(writer, IN.start, JSON.stringify(REPLAY ? { setup: REPLAY.setup, command: { mode: REPLAY.setup.mode ?? null } } : { fight: ANCHOR.fight, seed: SEED }));
const first = await ask(writer.done().slice(), OUT.status);
const startMs = performance.now() - began;
const startBytes = { ...bytes };
const ready = new Cursor(first.find((packet) => packet.kind === OUT.ready).payload);
ready.u32();
const hash0 = ready.u32().toString(16).padStart(8, '0');
const men = ready.u16();
console.log(`start: ${startMs.toFixed(0)} ms, ${men} men, hash as made ${hash0}, bytes ${JSON.stringify(startBytes)}`);

const tickMs = [], simMs = [], recMs = [], roundMs = [], frameBytes = [], tickBytes = [];
let status = null, cuts = 0, verdictAt = 0, rss = 0, stepped = 0, behind = 0, parted = 0;
if (schedule && schedule.hashes.get(0) !== hash0) { parted += 1; console.log(`PARTS as made: ${hash0}, recorded ${schedule.hashes.get(0)}`); }
const wall = performance.now();
for (let tick = 0; schedule ? tick < schedule.ticks.length : stepped < STEPS && !(TO_VERDICT && verdictAt); tick += 1) {
  const wanted = schedule ? schedule.ticks[tick] : Math.min(PER, STEPS - stepped);
  const json = {};
  if (EAR) json.ear = { x: EAR[0] + Math.sin(tick / 200) * 6, y: 1.6, z: EAR[1], radius: 20 };
  if (schedule) {
    json.steps = wanted;
    if (wanted > 0) json.command = { view: schedule.views[stepped] ?? null };
  } else if (!NO_VIEW) {
    const view = proofView(FIGHT, stepped);
    if (view) json.watch = view;
  }
  if (PACED) {
    const due = wall + (tick * 1000) / 60;
    while (performance.now() < due) await new Promise((done) => setTimeout(done, 1));
  }
  writer.reset();
  tickPacket(writer, { dt: wanted / 60 + 1e-9, speed: 1, realNow: tick / 60, json: Object.keys(json).length ? json : null });
  const sent = performance.now();
  const got = await ask(writer.done().slice(), OUT.status);
  roundMs.push(performance.now() - sent);
  if (roundMs.at(-1) > 1000 / 60) behind += 1;
  status = readStatus(got.at(-1).payload);
  stepped += status.steps;
  if (schedule && schedule.hashes.has(stepped) && status.steps > 0 && schedule.hashes.get(stepped) !== status.hash) {
    if (!parted) console.log(`PARTS at step ${stepped}: ${status.hash}, recorded ${schedule.hashes.get(stepped)}`);
    parted += 1;
  }
  if (TO_VERDICT && stepped % 600 === 0) console.log(`  step ${stepped}: hash ${status.hash}`);
  if (!schedule && PER === 1 && status.steps !== 1) throw new Error(`battle-check: a tick of 1/60 s stepped ${status.steps} times at step ${stepped}`);
  tickMs.push(status.ms); simMs.push(status.simMs); recMs.push(status.recMs);
  frameBytes.push(got.filter((packet) => packet.kind === OUT.frame).reduce((sum, packet) => sum + packet.size, 0));
  tickBytes.push(got.reduce((sum, packet) => sum + packet.size, 0));
  if (status.flags & 1) cuts += 1;
  if (status.flags & 2 && !verdictAt) verdictAt = stepped;
  rss = Math.max(rss, status.rss);
}
const seconds = (performance.now() - wall) / 1000;
console.log(`${stepped} steps in ${seconds.toFixed(1)} s of wall clock (${(stepped / 60 / seconds).toFixed(2)}x real time${PACED ? ', paced' : ', unpaced'}; ${behind} ticks answered later than 16.67 ms); budget cuts ${cuts}; rss ${rss.toFixed(0)} MB`);
console.log(line('tick ms (sidecar)', tickMs));
console.log(line('  step ms', simMs));
console.log(line('  record ms', recMs));
console.log(line('round trip ms (driver)', roundMs));
console.log(line('frame packet bytes', frameBytes));
console.log(line('tick bytes, all packets', tickBytes));
console.log(`packets ${JSON.stringify(counts)}`);
console.log(`bytes ${JSON.stringify(bytes)}`);
console.log(`verdict at step ${verdictAt || 'none'}: winner ${['none', 'red', 'blue', 'draw'][status.winner]} (${status.how}); hash at step ${stepped}: ${status.hash}`);
child.stdin.end();
if (schedule) {
  const same = !parted && status.hash === REPLAY.hash && stepped === REPLAY.steps;
  console.log(same ? `REPLAY EQUAL ${status.hash} at step ${stepped} (${schedule.ticks.length} ticks, ${schedule.hashes.size} hashes on the way)` : `REPLAY PARTS: ${parted} hashes on the way; at step ${stepped} ${status.hash}, recorded ${REPLAY.hash} at ${REPLAY.steps}`);
  process.exit(same ? 0 : 1);
}
const anchored = !NO_VIEW && PER === 1 && SEED === ANCHOR.seed && STEPS === ANCHOR.step && stepped === STEPS;
if (anchored) console.log(status.hash === ANCHOR.hash ? `ANCHOR EQUAL ${ANCHOR.hash} at step ${ANCHOR.step}` : `ANCHOR DIFFERS: ${status.hash}, expected ${ANCHOR.hash}`);
process.exit(anchored && status.hash !== ANCHOR.hash ? 1 : 0);
