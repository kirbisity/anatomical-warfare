// The cue packets of the played-session corpus (slice CUES): the sound packet the live sidecar sends Unity (packet 0x8d: unity/Tools~/audio/
// livesound.mjs createLiveSound, feed.mjs soundPacket), made by the sidecar's own producer over each committed session (unity/Tools~/live/
// sessions/*.json, B1b's, knight-closes.json apart: LS4's live-check session) and written a packet a step. The C# producer
// (Assets/Hacs/Sim/Core/Game/Frames/HrplCues.cs) over C#'s replay of the same recording must write the same text, byte for byte, at every step
// (Sim/Tests/Frames/CuePacketTests). Node 22, no change to src/ or to the producer.
//
//   node unity/Tools~/golden/cuepackets.mjs            write unity/Assets/Hacs/Sim/Tests/Probes~/cues (<session>.jsonl.gz and index.json)
//   node unity/Tools~/golden/cuepackets.mjs --check    make them again in memory and compare them with the committed files (exit 1 if one differs)
//
// Each session's recording (the sidecar's: the world as made, the orders, the actions, each step's command) is replayed as sessions.mjs replaySplit
// replays it (sim.js thinkStep, then physics.js step), with the sidecar's sound on the world:
// - the ear: livesound's `ear(world, json.ear)` once a step, before it, as the sidecar calls it once a tick before the tick's steps. A session's
//   ticks carry no `ear`, so the first call sets the default one (the men's midpoint) on the world as made, as the sidecar's first tick does
//   before anything of it is applied, and no later call moves it;
// - after the step: the bout judged as the sidecar judges it after a tick (battleend.js judgeBattle, `!world.stage`: livesim.mjs:243), then
//   livesound's `packet(world)`, one line of the session's file.
// The cadence is a sidecar tick of one step: the sidecar's own ticks (several steps, or none) are its host's (simworker.js workerTick, slice B4a),
// not the producer's. A packet a step is the finer measure: every step's men, every event in the packet of the step that logged it.
// The world is the recording's at every step (worldHash against the file's expect.hashes, checked here): the ear and the judging change nothing
// the fight does. index.json: per session the steps, the packets' bytes, the events by type and the ear.

import { mkdirSync, readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gunzipSync, gzipSync } from 'node:zlib';
import { createLiveSound } from '../audio/livesound.mjs';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..', '..');
const SESSIONS = join(ROOT, 'unity', 'Tools~', 'live', 'sessions');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'cues');
const CHECK = process.argv.includes('--check');
// (the data format's version, as every data file's; the harness's own edition is raised whenever what it records changes)
const EDITION = 1;

const sim = await import('../../../src/sim.js');
const physics = await import('../../../src/physics.js');
const control = await import('../../../src/control.js');
const { judgeBattle } = await import('../../../src/battleend.js');

/** sim.js restoreOrders (a private function there): the orders made to read as the recorded ones. */
function restoreOrders(orders, from) {
  for (const key of Object.keys(orders)) if (!(key in from)) delete orders[key];
  Object.assign(orders, structuredClone(from));
}

/** A session's recording replayed with the sidecar's sound: its packets, a line a step, and what index.json says of it. */
function packetsOf(name, file) {
  const { recording, expect } = file;
  const world = sim.createSim(recording.setup);
  const orders = control.newOrders();
  const sound = createLiveSound();
  let command = sim.newCommand();
  if (sim.worldHash(world) !== expect.hashes[0]) throw new Error(`cuepackets: ${name}: the world as made is not the recording's`);
  sound.ear(world, null);
  const ear = { ...world.ear };
  const lines = [];
  const types = {};
  let step = 0;
  for (const entry of recording.stream) {
    if (entry.o) restoreOrders(orders, entry.o);
    else if (entry.a) sim.applyAction(world, entry.a, orders);
    else if (entry.s) {
      command = { ...command, ...structuredClone(entry.s) };
      if (command.detailShare === null) command.detailShare = undefined;
      sound.ear(world, null);
      sim.thinkStep(world, command, orders, sim.SIM_STEP);
      physics.step(world, sim.SIM_STEP);
      step += 1;
      const hash = sim.worldHash(world);
      if (hash !== expect.hashes[step]) throw new Error(`cuepackets: ${name}: step ${step}: worldHash ${hash}, the recording's ${expect.hashes[step]}`);
      if (!world.stage) judgeBattle(world);
      const text = sound.packet(world);
      for (const event of JSON.parse(text).events) types[event?.type ?? 'undefined'] = (types[event?.type ?? 'undefined'] ?? 0) + 1;
      lines.push(text);
    }
  }
  if (step !== expect.steps) throw new Error(`cuepackets: ${name}: ${step} steps replayed, the recording's ${expect.steps}`);
  const text = `${lines.join('\n')}\n`;
  const sorted = Object.fromEntries(Object.entries(types).sort(([a], [b]) => (a < b ? -1 : a > b ? 1 : 0)));
  return { text, entry: { name, steps: step, bytes: Buffer.byteLength(text, 'utf8'), events: sorted, ear } };
}

const names = readdirSync(SESSIONS).filter((f) => f.endsWith('.json') && f !== 'knight-closes.json').map((f) => f.slice(0, -5)).sort();
const made = new Map();
const index = { version: 1, source: 'unity/Tools~/golden/cuepackets.mjs', edition: EDITION, sessions: [] };
for (const name of names) {
  const { text, entry } = packetsOf(name, JSON.parse(readFileSync(join(SESSIONS, `${name}.json`), 'utf8')));
  made.set(`${name}.jsonl.gz`, Buffer.from(text, 'utf8'));
  index.sessions.push(entry);
  const events = Object.entries(entry.events).map(([type, n]) => `${type} ${n}`).join(', ');
  console.log(`${name}: ${entry.steps} packets, ${entry.bytes} bytes; events ${events || 'none'}`);
}
made.set('index.json', Buffer.from(`${JSON.stringify(index, null, 1)}\n`, 'utf8'));

if (CHECK) {
  let bad = 0;
  for (const [file, bytes] of made) {
    let have = null;
    try {
      have = readFileSync(join(OUT, file));
      if (file.endsWith('.gz')) have = gunzipSync(have);
    } catch {
      have = null;
    }
    if (!have || !have.equals(bytes)) {
      bad += 1;
      console.log(`DIFFERENT ${file}`);
    }
  }
  let present = [];
  try {
    present = readdirSync(OUT);
  } catch {
    present = [];
  }
  const extra = present.filter((file) => !made.has(file));
  for (const file of extra) console.log(`EXTRA ${file}`);
  bad += extra.length;
  console.log(bad ? `cuepackets --check: ${bad} files differ (run node unity/Tools~/golden/cuepackets.mjs)` : `cuepackets --check: every file the same (${made.size})`);
  process.exit(bad ? 1 : 0);
}
mkdirSync(OUT, { recursive: true });
for (const [file, bytes] of made) writeFileSync(join(OUT, file), file.endsWith('.gz') ? gzipSync(bytes, { level: 9 }) : bytes);
console.log(`cuepackets: ${names.length} sessions, ${index.sessions.reduce((n, s) => n + s.steps, 0)} packets, into ${OUT}`);
