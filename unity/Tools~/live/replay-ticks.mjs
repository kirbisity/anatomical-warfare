// A live bout's input given to the sidecar again (slice B4: the built player's run on the C# producer, compared with the JS). Node 22, no change
// to src/ or to livesim.mjs.
//
//   node unity/Tools~/live/replay-ticks.mjs SESSION.json
//
// SESSION.json is CSharpSim.SessionJson()'s (written by the player's proof as session.json): the start as sent, then each tick as sent (dt,
// speed, the player's clock, flags, the keys form's JSON) with what the C#'s status said of it (steps, cut, worldHash). The sidecar
// (livesim.mjs, spawned on host-register.mjs's clock, stepMs 0: it never cuts) is given the same start and ticks, and each status is compared
// with the C#'s: its steps and its worldHash. A tick the C#'s budget cut (a clocked run: the machine's load) ends the comparison there, said
// by name, since the sidecar took every step it was due; the recording's replay (replay-cs.mjs) covers the run past it. Exit 1 if a status
// differs before any cut.

import { spawn } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { root } from '../golden/run.mjs';
import { IN, OUT, packetReader, textOf, textPacket, tickPacket, Writer } from './protocol.mjs';

const file = process.argv[2];
if (!file) {
  console.error('usage: node unity/Tools~/live/replay-ticks.mjs SESSION.json');
  process.exit(2);
}
const session = JSON.parse(readFileSync(file, 'utf8'));
const REGISTER = pathToFileURL(join(root, 'unity', 'Tools~', 'golden', 'host-register.mjs')).href;
const child = spawn(process.execPath, ['--import', REGISTER, join(root, 'unity', 'Tools~', 'live', 'livesim.mjs')], { stdio: ['pipe', 'pipe', 'inherit'], env: { ...process.env, HACS_HOST_STEP_MS: '0' } });
const queue = [];
let wake = null;
const reader = packetReader((kind, payload) => { queue.push({ kind, payload: payload.slice() }); wake?.(); });
child.stdout.on('data', (chunk) => reader.push(chunk));
child.on('exit', () => wake?.());
async function next() {
  while (!queue.length) {
    if (child.exitCode !== null) throw new Error(`replay-ticks: the sidecar exited (${child.exitCode})`);
    await new Promise((done) => { wake = done; });
    wake = null;
  }
  return queue.shift();
}
async function answer(bytes, until) {
  child.stdin.write(Buffer.from(bytes));
  const got = [];
  for (;;) {
    const p = await next();
    got.push(p);
    if (p.kind === until) return got;
  }
}
/** A status' steps, cut, worldHash and verdict (PROTOCOL.md: u32 frames, u16 steps, u8 flags, f32 since, four f32, f64 time, u32 hash, u8 winner). */
const statusOf = (payload) => {
  const view = Buffer.from(payload);
  return { steps: view.readUInt16LE(4), cut: (view[6] & 1) !== 0, hash: view.readUInt32LE(35).toString(16).padStart(8, '0'), winner: ['none', 'red', 'blue', 'draw'][view[39]] ?? '?' };
};

const writer = new Writer(1 << 12);
await next(); // the hello
writer.reset();
textPacket(writer, IN.start, JSON.stringify(session.start));
const started = await answer(writer.done().slice(), OUT.status);
const errors = started.filter((p) => p.kind === OUT.error).map((p) => textOf(p.payload).split('\n')[0]);
let compared = 0;
let steps = 0;
let parted = null;
let cutAt = -1;
let last = statusOf(started.at(-1).payload);
for (let i = 0; i < session.ticks.length; i++) {
  const t = session.ticks[i];
  if (t.cut) { cutAt = i; break; }
  writer.reset();
  tickPacket(writer, { dt: t.dt, speed: t.speed, realNow: t.realNow, flags: t.flags, json: t.json ?? undefined });
  const got = await answer(writer.done().slice(), OUT.status);
  for (const p of got) if (p.kind === OUT.error) errors.push(textOf(p.payload).split('\n')[0]);
  last = statusOf(got.at(-1).payload);
  compared += 1;
  steps += last.steps;
  if (!parted && (last.steps !== t.steps || last.hash !== t.hash)) parted = { tick: i, js: last, cs: { steps: t.steps, hash: t.hash } };
}
child.stdin.end();
const tail = cutAt >= 0 ? `; the C#'s budget cut tick ${cutAt} (of ${session.ticks.length}): compared up to it` : '';
const where = parted ? `; FIRST DIFFERENCE at tick ${parted.tick}: the sidecar ${parted.js.steps} steps hash ${parted.js.hash}, the C# ${parted.cs.steps} steps hash ${parted.cs.hash}` : '';
console.log(`${parted ? 'FAIL' : 'PASS'} ${file}: ${compared} ticks given to the sidecar, ${steps} steps, every status' steps and worldHash ${parted ? 'NOT ' : ''}the C#'s; `
  + `last hash ${last.hash}, verdict ${last.winner}${tail}${where}; errors ${errors.join(' | ') || 'none'}`);
process.exitCode = parted ? 1 : 0;
