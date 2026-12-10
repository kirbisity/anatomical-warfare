// The live packets' golden (slice B4, the swap: the C# producer, Core/Game/Host/LiveHost.cs, against the sidecar). Node 22, no change to src/ or
// to livesim.mjs.
//
//   node unity/Tools~/golden/livepackets.mjs                write unity/Assets/Hacs/Sim/Tests/Golden/livepackets.json
//   node unity/Tools~/golden/livepackets.mjs --check        build the same text and compare it with the committed file
//   node unity/Tools~/golden/livepackets.mjs --dump SESSION ANSWER [DIR]   the comparable bytes of each packet of one answer, into DIR
//
// Each recorded session (Tools~/live/sessions/*.json: its start and its ticks) is fought by the sidecar itself, spawned as Unity spawns it, with
// `hashEvery: 1`, clock-free on host-register.mjs's clock (stepMs 0: no tick is cut, and every reading of the clock, the status' times and the
// load time among them, is 0). Each answer (the start's, each tick's, the stop's) is kept as the kinds of its packets in order (a letter each,
// 'a' for 0x81 hello to 'o' for 0x8f error) and a digest of their comparable bytes (LivePackets.cs's rule, the same here: the status' measured
// numbers zeroed, the recording's worldHashes only, an error's kind only). Tests/LiveHostTests.cs gives LiveHost the same input packets and
// must make the same answers, so the frames, events, wounds, tables, feel, look, sound, banner, player and status packets are byte-equal, and
// worldHash is equal at every step (the stop's recording, every step's hash).

import { spawn } from 'node:child_process';
import { createHash } from 'node:crypto';
import { mkdirSync, readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { root, writeGolden } from './run.mjs';
import { IN, OUT, packetReader, textOf, textPacket, tickPacket, Writer } from '../live/protocol.mjs';

const LIVE = join(root, 'unity', 'Tools~', 'live');
const SESSIONS = join(LIVE, 'sessions');
const REGISTER = pathToFileURL(join(root, 'unity', 'Tools~', 'golden', 'host-register.mjs')).href;
/** The status' measured numbers (tick ms, sim ms, record ms, RSS): bytes [11, 27) of its payload (LivePackets.StatusMeasuredAt). */
const MEASURED_AT = 11;
const MEASURED_BYTES = 16;

/** A packet's comparable bytes (LivePackets.Comparable). */
export function comparable(kind, payload) {
  if (kind === OUT.hello) {
    const at = 12 + 1 + payload[12];
    const tail = at + 1 + payload[at];
    return Buffer.concat([Buffer.from(payload.subarray(0, 4)), Buffer.from(payload.subarray(tail))]);
  }
  if (kind === OUT.status) {
    const kept = Buffer.from(payload);
    kept.fill(0, MEASURED_AT, Math.min(kept.length, MEASURED_AT + MEASURED_BYTES));
    return kept;
  }
  if (kind === OUT.recording) {
    const hashes = [...textOf(payload).matchAll(/\{"h":"([0-9a-f]{8})"/g)].map((m) => m[1]);
    return Buffer.from(hashes.join(','), 'utf8');
  }
  if (kind === OUT.error) return Buffer.alloc(0);
  return Buffer.from(payload);
}

/** An answer's record: its kinds as letters and the digest of its packets (each: kind, u32 length, comparable bytes). */
export function answerOf(packets) {
  const hash = createHash('sha256');
  let kinds = '';
  for (const { kind, payload } of packets) {
    const bytes = comparable(kind, payload);
    const head = Buffer.alloc(5);
    head[0] = kind;
    head.writeUInt32LE(bytes.length, 1);
    hash.update(head);
    hash.update(bytes);
    kinds += String.fromCharCode(97 + kind - 0x81);
  }
  return { kinds, digest: hash.digest('hex').slice(0, 16) };
}

class Sidecar {
  constructor() {
    this.child = spawn(process.execPath, ['--import', REGISTER, join(LIVE, 'livesim.mjs')], { stdio: ['pipe', 'pipe', 'inherit'], env: { ...process.env, HACS_HOST_STEP_MS: '0' } });
    this.queue = [];
    this.waiting = null;
    this.closed = new Promise((done) => this.child.on('close', done));
    const reader = packetReader((kind, payload) => { this.queue.push({ kind, payload: payload.slice() }); this.wake(); });
    this.child.stdout.on('data', (chunk) => reader.push(chunk));
    this.child.on('exit', () => this.wake());
  }
  wake() { const w = this.waiting; this.waiting = null; w?.(); }
  async next() {
    while (!this.queue.length) {
      if (this.child.exitCode !== null) throw new Error(`livepackets: the sidecar exited (${this.child.exitCode})`);
      await new Promise((done) => { this.waiting = done; });
    }
    return this.queue.shift();
  }
  /** The packets of one answer: up to and with `until` (status, or the recording for a stop). */
  async ask(bytes, until) {
    this.child.stdin.write(Buffer.from(bytes));
    const got = [];
    for (;;) {
      const packet = await this.next();
      got.push(packet);
      if (packet.kind === until) return got;
    }
  }
  async finish() { this.child.stdin.end(); await this.closed; }
}

const writer = new Writer(1 << 12);
const startBytes = (request) => { writer.reset(); textPacket(writer, IN.start, JSON.stringify(request)); return writer.done().slice(); };
const tickBytes = (tick) => { writer.reset(); tickPacket(writer, tick); return writer.done().slice(); };
const stopBytes = () => { writer.reset(); const at = writer.at; writer.u32(1); writer.u8(IN.stop); return writer.done().slice(at); };

/** One session fought by the sidecar: the hello, then each answer's packets (start, ticks, stop). */
export async function fightSession(file) {
  const sidecar = new Sidecar();
  const hello = await sidecar.next();
  if (hello.kind !== OUT.hello) throw new Error('livepackets: no hello');
  const answers = [await sidecar.ask(startBytes({ ...file.start, hashEvery: 1 }), OUT.status)];
  for (const tick of file.ticks) answers.push(await sidecar.ask(tickBytes({ dt: tick.dt, speed: 1, realNow: tick.realNow, json: tick.json }), OUT.status));
  answers.push(await sidecar.ask(stopBytes(), OUT.recording));
  await sidecar.finish();
  return { hello, answers };
}

const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv.slice(at + 1) : null;
};

const dump = argument('--dump');
if (dump) {
  const [session, answer, dir = join(root, 'unity', 'Tools~', 'golden', 'livepackets-dump')] = dump;
  const file = JSON.parse(readFileSync(join(SESSIONS, `${session}.json`), 'utf8'));
  const { answers } = await fightSession(file);
  mkdirSync(dir, { recursive: true });
  answers[Number(answer)].forEach(({ kind, payload }, index) => writeFileSync(join(dir, `${session}-${answer}-${index}-${kind.toString(16)}.bin`), comparable(kind, payload)));
  console.log(`${session} answer ${answer}: ${answers[Number(answer)].length} packets into ${dir}`);
} else {
  const runs = [];
  for (const session of readdirSync(SESSIONS).filter((f) => f.endsWith('.json')).map((f) => f.slice(0, -5)).sort()) {
    const file = JSON.parse(readFileSync(join(SESSIONS, `${session}.json`), 'utf8'));
    const { hello, answers } = await fightSession(file);
    const records = answers.map(answerOf);
    const errors = answers.flat().filter((p) => p.kind === OUT.error).map((p) => textOf(p.payload).split('\n')[0]);
    if (errors.length) throw new Error(`livepackets: ${session}: the sidecar sent errors: ${errors.join(' | ')}`);
    const packets = answers.reduce((n, a) => n + a.length, 0);
    runs.push({ session, hello: answerOf([hello]).digest, answers: records.length, packets, kinds: records.map((r) => r.kinds).join(' '), digests: records.map((r) => r.digest).join('') });
    console.log(`${session}: ${records.length} answers, ${packets} packets`);
  }
  writeGolden('livepackets', { measuredAt: MEASURED_AT, measuredBytes: MEASURED_BYTES, runs });
}
