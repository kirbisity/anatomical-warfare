// LS3's proof of the page's pace over the sidecar: duel-sengoku at seed 7 fought for 900 steps in ticks of 1/60 s, once at speed 1 and once at the speed
// the page's own pace gives (src/drama.js startMoment and timeScale, fed the feel packets' moments at the player's clock): the bout's world hash at the
// 900th step is the same (pacing changes only the seconds handed to the sim, never the step), and the slow motions are at the page's numbers.
//   node unity/Tools~/live/pace-check.mjs            (exit 1 if a proof fails)
import { spawn } from 'node:child_process';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { Cursor, IN, OUT, packetReader, textOf, textPacket, tickPacket, Writer } from './protocol.mjs';
import { DRAMA, momentPlaying, startMoment, timeScale } from '../../../src/drama.js';

const HERE = dirname(fileURLToPath(import.meta.url));
const writer = new Writer(1 << 12);

async function fight({ paced, fight = 'duel-sengoku', seed = 7, steps = 900 }) {
  const child = spawn(process.execPath, [join(HERE, 'livesim.mjs')], { stdio: ['pipe', 'pipe', 'inherit'] });
  const queue = [];
  let wake = null;
  const reader = packetReader((kind, payload) => { queue.push({ kind, payload: payload.slice() }); wake?.(); });
  child.stdout.on('data', (chunk) => reader.push(chunk));
  const next = async () => { while (!queue.length) await new Promise((done) => { wake = done; }); return queue.shift(); };
  const until = async (kind, each) => { for (;;) { const p = await next(); if (p.kind === OUT.error) throw new Error(textOf(p.payload)); each?.(p); if (p.kind === kind) return p; } };
  const send = (fill) => { writer.reset(); fill(); child.stdin.write(Buffer.from(writer.done())); };
  await until(OUT.hello);
  send(() => textPacket(writer, IN.start, JSON.stringify({ fight, seed })));
  await until(OUT.status);
  const drama = { active: null, flash: null, icons: [] };
  const log = { moments: [], minPace: 1, slowSeconds: 0, ticks: 0, hash: null, frames: 1, slowest: [] };
  let now = 0;
  let momentAt = [];
  while (log.frames < steps + 1) {
    const pace = paced ? timeScale(drama, now) : 1;
    if (pace < 1) log.slowSeconds += 1 / 60;
    log.minPace = Math.min(log.minPace, pace);
    if (pace < 1 && log.slowest.length < 4000) log.slowest.push(pace);
    send(() => tickPacket(writer, { dt: 1 / 60, speed: pace, realNow: now, json: null }));
    log.ticks += 1;
    const status = await until(OUT.status, (p) => {
      if (p.kind !== OUT.feel) return;
      for (const event of JSON.parse(textOf(p.payload)).events) {
        if (!event.moment) continue;
        log.moments.push({ at: +now.toFixed(3), kind: event.moment.kind, time: event.time });
        if (paced) startMoment(drama, event.moment, now);
      }
    });
    const c = new Cursor(status.payload);
    log.frames = c.u32();
    c.u16(); c.u8(); for (let i = 0; i < 5; i += 1) c.f32(); c.f64();
    log.hash = c.u32().toString(16).padStart(8, '0');
    now += 1 / 60;
  }
  child.stdin.end();
  return log;
}

const plain = await fight({ paced: false });
const paced = await fight({ paced: true });
let bad = 0;
const check = (ok, text) => { console.log(`${ok ? 'ok  ' : 'FAIL'} ${text}`); if (!ok) bad += 1; };
check(plain.hash === paced.hash, `hash at step 900 at speed 1: ${plain.hash}; at the page's pace: ${paced.hash} (${plain.ticks} ticks against ${paced.ticks})`);
check(plain.hash === '7bb1a04c', `the replay's hash 7bb1a04c`);
console.log(`moments seen: ${JSON.stringify(paced.moments)}`);
console.log(`slowest pace ${paced.minPace.toFixed(3)}, ${paced.slowSeconds.toFixed(2)} s of the clock slowed`);
// the knockout rule alone, at the page's numbers: 0.15 at the hold's depth for the moment's 2.8 s
const spec = DRAMA.knockout;
const probe = { active: null, flash: null };
startMoment(probe, { kind: 'knockout', fighter: 0, particle: 0 }, 10);
const samples = [0, 0.18, 0.5, 1.0, 1.54, 2.0, 2.5, 2.8, 3].map((s) => [s, timeScale(probe, 10 + s)]);
console.log(`knockout pace by seconds: ${samples.map(([s, p]) => `${s}:${p.toFixed(3)}`).join(' ')}`);
check(Math.abs(samples[3][1] - spec.slowest) < 1e-12 && spec.slowest === 0.15 && spec.seconds === 2.8, 'a knockout is 0.15x for 2.8 s (drama.js DRAMA.knockout)');
process.exit(bad ? 1 : 0);
