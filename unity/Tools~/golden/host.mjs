// The C# host's golden (slice B4a: src/simworker.js workerTick as livesim.mjs runs it, and Tools~/live/pad.mjs, in Core/Game/Host/). Node 22,
// no change to src/ or to livesim.mjs.
//
//   node unity/Tools~/golden/host.mjs           write unity/Assets/Hacs/Sim/Tests/Golden/host.json
//   node unity/Tools~/golden/host.mjs --check   build the same text and compare it with the committed file (writeGolden): "host.json: up to
//                                               date", or OUT OF DATE and exit 1
//
// Each recorded session's key log (Tools~/live/sessions/*.json: its start and its ticks, the keys, the view, the orders and actions a script
// gave) is fought by the sidecar itself (livesim.mjs, spawned as Unity spawns it, pad.mjs making the keys into the command, the orders and the
// actions) with `hashEvery: 1`, on a recorded clock (host-register.mjs: the clock reads the steps begun times `stepMs`, so the budget check after
// a tick's s-th step reads s x stepMs on any machine), one sidecar a run. What is kept of each run (redesigned 2026-12-09, the owner's
// direction: what the sim receives is exact, the recording's encoding is free):
// - `perTick`: each tick's steps, a digit, or a letter where the budget cut the tick (A for 0 steps, B for 1 ... G for 6): the clock's effect;
// - `inputs`: what the sim received, a digest a step (host-register.mjs: the actions and the orders as applyAction got them, then the command
//   and the orders as stepSim got them, by value in a canonical form), joined, so a C# run that parts is named at its step;
// - `hashes`: the stream's worldHashes in order, joined (the world as made, then one a step).
// stepMs 0 is the clock-free run, the one sessions.mjs writes: there the recording must be the session file's own (checked here, by value: the
// file's recording written again is the sidecar's text; a session file with no recording, LS4's knight-closes, is fought the same way).
// stepMs 23 cuts a tick after its second step (46 > 45 ms).
// The pad's constants from the source (TOUCH.guardTap, command.js's order keys) and keyMap()'s JSON (livesim.mjs's hello) are kept too.

import { spawn } from 'node:child_process';
import { readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { f64, load, root, writeGolden } from './run.mjs';
import { Cursor, IN, OUT, STATUS_FLAG, packetReader, textOf, textPacket, tickPacket, Writer } from '../live/protocol.mjs';
import { loadPad } from '../live/pad.mjs';

const LIVE = join(root, 'unity', 'Tools~', 'live');
const SESSIONS = join(LIVE, 'sessions');
const REGISTER = pathToFileURL(join(root, 'unity', 'Tools~', 'golden', 'host-register.mjs')).href;

/** The runs: every recorded session clock-free, and two on a clock that cuts (the second step of a tick of three is past the budget). */
const SLOW = 23;
const sessionNames = readdirSync(SESSIONS).filter((f) => f.endsWith('.json')).map((f) => f.slice(0, -5)).sort();
const RUNS = [...sessionNames.map((session) => ({ session, stepMs: 0 })), { session: 'sengoku-watch-play', stepMs: SLOW }, { session: 'sengoku-lock-strikes', stepMs: SLOW }];

class Sidecar {
  constructor(stepMs) {
    this.child = spawn(process.execPath, ['--import', REGISTER, join(LIVE, 'livesim.mjs')], { stdio: ['pipe', 'pipe', 'pipe'], env: { ...process.env, HACS_HOST_STEP_MS: String(stepMs), HACS_HOST_INPUTS: '1' } });
    this.queue = [];
    this.waiting = null;
    this.inputs = [];
    this.closed = new Promise((done) => this.child.on('close', done));
    const reader = packetReader((kind, payload) => { this.queue.push({ kind, payload: payload.slice() }); this.wake(); });
    this.child.stdout.on('data', (chunk) => reader.push(chunk));
    // (stderr: the register's `HACSIN <digest>` lines; any other line is the sidecar's, passed on)
    let partial = '';
    this.child.stderr.on('data', (chunk) => {
      const lines = (partial + chunk.toString('utf8')).split('\n');
      partial = lines.pop();
      for (const line of lines) {
        if (line.startsWith('HACSIN ')) this.inputs.push(line.slice(7, 15));
        else process.stderr.write(`${line}\n`);
      }
    });
    this.child.on('exit', () => this.wake());
  }
  wake() { const w = this.waiting; this.waiting = null; w?.(); }
  async next() {
    while (!this.queue.length) {
      if (this.child.exitCode !== null) throw new Error(`host: the sidecar exited (${this.child.exitCode})`);
      await new Promise((done) => { this.waiting = done; });
    }
    return this.queue.shift();
  }
  async ask(bytes, until) {
    this.child.stdin.write(Buffer.from(bytes));
    const got = [];
    for (;;) {
      const packet = await this.next();
      got.push(packet);
      if (packet.kind === until) return got;
    }
  }
  /** stdin closed (livesim exits on its end) and every stderr line read: the digests of the run. */
  async finish() { this.child.stdin.end(); await this.closed; return this.inputs; }
}

const writer = new Writer(1 << 12);
const startBytes = (request) => { writer.reset(); textPacket(writer, IN.start, JSON.stringify(request)); return writer.done().slice(); };
const tickBytes = (tick) => { writer.reset(); tickPacket(writer, tick); return writer.done().slice(); };
const stopBytes = () => { writer.reset(); const at = writer.at; writer.u32(1); writer.u8(IN.stop); return writer.done().slice(at); };

/** A session's key log fought by the sidecar: each tick's steps and cut, and the recording's text. Any error packet fails the run. */
async function fight(sidecar, name, file) {
  const errors = [];
  const ticks = [];
  const take = (packets, tick) => {
    for (const { kind, payload } of packets) {
      if (kind === OUT.error) errors.push(textOf(payload).split('\n')[0]);
      // status: frames u32, steps u16, flags u8 (STATUS_FLAG.cut)
      if (kind === OUT.status && tick) ticks.push({ steps: new Cursor(payload, 4).u16(), cut: Boolean(new Cursor(payload, 6).u8() & STATUS_FLAG.cut) });
    }
  };
  take(await sidecar.ask(startBytes({ ...file.start, hashEvery: 1 }), OUT.status), false);
  for (const tick of file.ticks) take(await sidecar.ask(tickBytes({ dt: tick.dt, speed: 1, realNow: tick.realNow, json: tick.json }), OUT.status), true);
  const packets = await sidecar.ask(stopBytes(), OUT.recording);
  take(packets, false);
  if (errors.length) throw new Error(`host: ${name}: the sidecar sent errors: ${errors.join(' | ')}`);
  if (ticks.length !== file.ticks.length) throw new Error(`host: ${name}: ${ticks.length} statuses for ${file.ticks.length} ticks`);
  return { ticks, text: textOf(packets.at(-1).payload) };
}

const tickMark = ({ steps, cut }) => (cut ? String.fromCharCode(65 + steps) : String(steps));

const runs = [];
for (const { session, stepMs } of RUNS) {
  const sidecar = new Sidecar(stepMs);
  if ((await sidecar.next()).kind !== OUT.hello) throw new Error('host: no hello');
  const file = JSON.parse(readFileSync(join(SESSIONS, `${session}.json`), 'utf8'));
  const { ticks, text } = await fight(sidecar, session, file);
  const inputs = await sidecar.finish();
  const recording = JSON.parse(text);
  if (stepMs === 0 && file.recording && text !== JSON.stringify(file.recording)) {
    throw new Error(`host: ${session}: the sidecar's recording clock-free is not the session file's (run sessions.mjs --check ${session}; the corpus is B1b's, not this golden's to move)`);
  }
  const hashes = recording.stream.filter((entry) => entry.h).map((entry) => entry.h);
  if (hashes.length !== recording.steps + 1) throw new Error(`host: ${session}: ${hashes.length} hashes for ${recording.steps} steps`);
  if (inputs.length !== recording.steps) throw new Error(`host: ${session}: ${inputs.length} input digests for ${recording.steps} steps`);
  const cut = ticks.filter((t) => t.cut).length;
  runs.push({
    session, stepMs, hashEvery: 1, ticks: ticks.length, steps: recording.steps, cut, hash: recording.hash,
    perTick: ticks.map(tickMark).join(''), inputs: inputs.join(''), hashes: hashes.join(''),
  });
  console.log(`${session} @ ${stepMs} ms a step: ${ticks.length} ticks, ${recording.steps} steps, ${cut} cut, hash ${recording.hash}${file.recording && stepMs === 0 ? ' (the session file\'s recording)' : ''}`);
}

// ---- the pad's constants and the key map --------------------------------------------------------------------------------------------------

const { TOUCH } = await load('src/touch.js');
const command = await load('src/command.js');
const { SIM_WORKER } = await load('src/simworker.js');
const { SIM_HOST } = await load('src/simhost.js');
const sim = await load('src/sim.js');
const { keyMap } = await loadPad();
const pad = {
  guardTap: f64(TOUCH.guardTap),
  fireOrderKey: command.FIRE_ORDER_KEY,
  finalChargeKey: command.FINAL_CHARGE_KEY,
  commandOrders: command.COMMAND_ORDERS.map(({ kind, key }) => ({ kind, key })),
  keyMap: JSON.stringify(keyMap()),
};
const tick = { budgetMs: f64(SIM_WORKER.budgetMs), mostSteps: SIM_WORKER.mostSteps, mostOwed: f64(SIM_HOST.mostOwed), simStep: f64(sim.SIM_STEP), recordingVersion: sim.SIM_RECORDING_VERSION };

writeGolden('host', { tick, pad, runs });
