// The golden of the forest flagship's sound (slice V1-audio): the page's own sound engine (src/audio/engine.js, unchanged) run in Node on
// the duel-sengoku bout (seed 7, as livesim.mjs and replay.mjs fight it), its WebAudio graph stood in for (fakeaudio.mjs), and every sound
// it decides to play written down: which take, when, how loud, at what rate, through which voice and at what rank. The C# port
// (Assets/Hacs/Viewer/Audio: HacsAudioDirector) is fed what this run fed the engine (the sound log's events, the men's state, the
// listener, the dice) and must decide the same (Assets/Hacs/Viewer/Audio/Tests: AudioGoldenTests).
//
//   node unity/Tools~/audio/cues.mjs            write the golden (Assets/Hacs/Viewer/Audio/Tests/Golden/duel-sengoku-audio.json)
//   node unity/Tools~/audio/cues.mjs --check    run it again in a fresh process and compare byte for byte with the file; exit 1 if it differs
//   node unity/Tools~/audio/cues.mjs --takes    remake the takes table (HacsAudioTakes.json; needs ffmpeg): every sample's length, first loud sample and a loop's level
//   node unity/Tools~/audio/cues.mjs --stdout   the golden on stdout
//
// What is the page's and what is chosen here:
// - The bout is livesim.mjs's: sim.createSim(the named duel-sengoku setup), sim.stepSim one step a frame at 60 frames a second, judged
//   after each (battleend.js judgeBattle), 900 steps; the engine's frame after each step (main.js frame: the steps, then audio.frame), so
//   its 30 Hz tick runs every second frame. Watched (main.js audioScene with nobody played): the circle's centre the camera's target, the
//   listener the camera. The camera here is the page's starting orbit (main.js:690: yaw -0.5, pitch 0.2, 5.2 m) about a target between
//   the two men's heads (no lower than 1.6 m): the C# test is given the same listener, so its choice only has to be consistent.
// - Math.random: the page's is unseeded. Here it is two seeded streams: the dice, for the engine's decisions (the cry director, a take's
//   pick, a plan's pitch, a breath's start, a bird's call: their call sites below, DICE), each draw written down with its site so the C#
//   test can replay them in order; and the rest (the synths' own noise and ringing, the reverb's noise), which only shapes how a sound
//   is rendered.
// - Every take has decoded before the bout (the page plays the synth for a sample still loading; that is not ported).
// - The takes' lengths and transients are the real files' decoded at 48 kHz by ffmpeg (the takes table, Play/Resources/HacsAudioTakes.json), as the browser's decodeAudioData
//   gives them to a 48 kHz context.

import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { FakeAudioContext } from './fakeaudio.mjs';
import { audioFighter, audioVoice } from './feed.mjs';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..', '..');
const SAMPLES = join(ROOT, 'src', 'audio', 'samples');
// (the live game's bank reads the same table: Assets/Hacs/Viewer/Audio/Play/Resources, a TextAsset in the player)
const TAKES = join(ROOT, 'unity', 'Assets', 'Hacs', 'Viewer', 'Audio', 'Play', 'Resources', 'HacsAudioTakes.json');
const goldenOf = (fight) => join(ROOT, 'unity', 'Assets', 'Hacs', 'Viewer', 'Audio', 'Tests', 'Golden', `${fight}-audio.json`);
const src = (path) => pathToFileURL(join(ROOT, 'src', path)).href;

export const BOUT = { fight: 'duel-sengoku', seed: 7, steps: 900, frameHz: 60, place: 'sengoku', orbit: { yaw: -0.5, pitch: 0.2, distance: 5.2 } };
// (Slice V3: the Colosseum flagship's bout, livesim.mjs NAMED['duel-colosseum'] and replay.mjs's: the roster's murmillo against its retiarius, seed 152, 1140 steps.
// `--fight duel-colosseum` makes its golden. The place keeps the camera inside its podium wall (followcam.js cameraRoom), which is also the room the page's sound
// probes (main.js audioScene: `room: cameraWalls`), and its ambience has the arena's crowd (ambience.js PLACE_AMBIENCE.colosseum).)
export const BOUTS = {
  'duel-sengoku': BOUT,
  'duel-colosseum': { fight: 'duel-colosseum', seed: 152, steps: 1140, frameHz: 60, place: 'colosseum', orbit: { yaw: -0.5, pitch: 0.2, distance: 5.2 }, entries: ['murmillo', 'retiarius'] },
};

/** The bout's setup, as livesim.mjs NAMED['duel-sengoku'] makes it (`cases`: tools/simcases.js). */
export function boutSetup(cases, bout = BOUT) {
  const [red, blue] = bout.entries ?? ['plate', 'tosei'];
  return {
    mode: 'sandbox', scenario: null, muster: null,
    entries: [{ inputs: structuredClone(cases.WARRIOR.get(red)), corner: 'red' }, { inputs: structuredClone(cases.WARRIOR.get(blue)), corner: 'blue' }],
    seed: bout.seed, place: bout.place, general: null, battleMode: false, simQuality: 'high',
  };
}
const SAMPLE_RATE = 48000;

// ---- the takes table -------------------------------------------------------------------------------------------------------------------

/** Every sample decoded by ffmpeg at 48 kHz, its first channel: { length, first (the first sample within 24 dB of the peak), rms (a loop's period) }. */
async function makeTakes() {
  const samples = await import(src('audio/samples.js'));
  const { gainOfLevel } = await import(src('audio/synth.js'));
  const { ambienceTargets } = await import(src('audio/ambience.js'));
  const { OPEN_ROOM } = await import(src('audio/acoustics.js'));
  const loops = { ...samples.AMBIENCE_LOOPS, fire: samples.FIRE_LOOP, din: samples.DIN_LOOP, ring: samples.RING_LOOP };
  const loopOf = Object.fromEntries(Object.values(loops).map((loop) => [loop.file, loop]));
  const table = {};
  for (const name of [...samples.SAMPLE_FILES, ...samples.LOOP_FILES].sort()) {
    const raw = execFileSync('ffmpeg', ['-v', 'error', '-i', join(SAMPLES, `${name}.mp3`), '-af', 'pan=mono|c0=c0', '-ar', String(SAMPLE_RATE), '-f', 'f32le', 'pipe:1'], { maxBuffer: 1 << 28 });
    const data = new Float32Array(raw.buffer, raw.byteOffset, raw.length / 4);
    let peak = 0;
    for (let index = 0; index < data.length; index += 1) peak = Math.max(peak, Math.abs(data[index]));
    const bar = peak * 0.063;
    let first = 0;
    while (first < data.length && Math.abs(data[first]) < bar) first += 1;
    const entry = { length: data.length, first };
    const loop = loopOf[name];
    if (loop) {
      const from = Math.floor(loop.lead * SAMPLE_RATE);
      const to = Math.min(data.length, Math.floor((loop.lead + loop.seconds) * SAMPLE_RATE));
      let sum = 0;
      for (let index = from; index < to; index += 1) sum += data[index] * data[index];
      entry.rms = Math.sqrt(sum / Math.max(1, to - from));
    }
    table[name] = entry;
  }
  writeFileSync(TAKES, `${JSON.stringify({ sampleRate: SAMPLE_RATE, decoder: 'ffmpeg -af pan=mono|c0=c0 -ar 48000 -f f32le', takes: table }, null, 1)}\n`);
  console.log(`HacsAudioTakes.json: ${Object.keys(table).length} files`);
}

// ---- The dice ------------------------------------------------------------------------------------------------------------------------

/** mulberry32 (the scenery's seeded random elsewhere in the port): the same sequence in the C# port's AudioDice. */
export function mulberry32(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

/**
 * The engine's decisions that draw on Math.random, by file and function: the cry director (cries.js), a plan's pitch (sampled.js
 * samplePlan's jitter), a take picked from its set (samples.js pick), a breath's first moment (engine.js breathe), a bird's call
 * (ambience.js update: its wait, bearing, distance, height and pitch), the word to fire (firecall.js). Everything else is rendering.
 */
function isDice(file, fn) {
  if (file === 'cries.js' || file === 'sampled.js' || file === 'firecall.js') return true;
  if (file === 'samples.js') return /\bpick$/.test(fn);
  if (file === 'engine.js') return /\bbreathe$/.test(fn);
  if (file === 'ambience.js') return /\bupdate$/.test(fn);
  return false;
}

function callerOf() {
  const lines = new Error().stack.split('\n');
  // [0] Error, [1] callerOf, [2] the stand-in Math.random, [3] its caller
  const line = lines[3] ?? '';
  const match = /at (?:(.+?) \()?(?:file:\/\/\/)?.*?([\w.-]+\.m?js):(\d+):\d+\)?$/.exec(line.trim());
  return match ? { fn: match[1] ?? '', file: match[2], line: Number(match[3]) } : { fn: '', file: '?', line: 0 };
}

// ---- The run ---------------------------------------------------------------------------------------------------------------------

/** The page's orbit camera (three.js matrixWorld elements, column-major) at `target` (main.js scene.orbit, CameraArm.Position). */
function orbitCamera(target, { yaw, pitch, distance }) {
  const eye = [target[0] + Math.cos(pitch) * Math.cos(yaw) * distance, target[1] + Math.sin(pitch) * distance, target[2] + Math.cos(pitch) * Math.sin(yaw) * distance];
  const norm = (v) => { const l = Math.hypot(...v) || 1; return v.map((x) => x / l); };
  const back = norm([eye[0] - target[0], eye[1] - target[1], eye[2] - target[2]]);
  const right = norm([back[2], 0, -back[0]]);
  const up = [back[1] * right[2] - back[2] * right[1], back[2] * right[0] - back[0] * right[2], back[0] * right[1] - back[1] * right[0]];
  return [right[0], right[1], right[2], 0, up[0], up[1], up[2], 0, back[0], back[1], back[2], 0, eye[0], eye[1], eye[2], 1];
}

const r9 = (value) => (typeof value === 'number' && Number.isFinite(value) ? Number(value.toPrecision(12)) : value);

export async function run(BOUT = BOUTS['duel-sengoku']) {
  const takes = JSON.parse(readFileSync(TAKES, 'utf8')).takes;
  const dice = mulberry32(BOUT.seed);
  const render = mulberry32(0x5eed);
  const counts = { sim: 0, build: 0, render: 0, dice: 0 };
  let phase = 'build';
  let tickDice = [];
  const sites = new Map();
  const realRandom = Math.random;
  Math.random = function random() {
    if (phase !== 'frame') {
      counts[phase] += 1;
      return render();
    }
    const { file, fn, line } = callerOf();
    const site = `${file}:${fn || line}`;
    sites.set(site, (sites.get(site) ?? 0) + 1);
    if (isDice(file, fn)) {
      const value = dice();
      tickDice.push([site, value]);
      counts.dice += 1;
      return value;
    }
    counts.render += 1;
    return render();
  };
  Error.stackTraceLimit = 6;

  const sim = await import(src('sim.js'));
  const cases = await import(pathToFileURL(join(ROOT, 'tools', 'simcases.js')).href);
  const { judgeBattle } = await import(src('battleend.js'));
  const { newOrders } = await import(src('control.js'));
  const { createAudioEngine } = await import(src('audio/engine.js'));
  const { SOUND_FAMILIES } = await import(src('audio/families.js'));
  const samples = await import(src('audio/samples.js'));
  const { gainOfLevel } = await import(src('audio/synth.js'));
  const { ambienceTargets } = await import(src('audio/ambience.js'));
  const { OPEN_ROOM } = await import(src('audio/acoustics.js'));

  // The bout, as livesim.mjs NAMED['duel-sengoku'] makes it and steps it (watched: nobody played).
  const setup = boutSetup(cases, BOUT);
  // (main.js 687: cameraWalls = cameraRoom(place, arena); null in the wood, the podium wall's oval in the Colosseum.)
  const { cameraRoom } = await import(src('followcam.js'));
  phase = 'sim';
  const world = sim.createSim(setup);
  const command = Object.assign(sim.newCommand(), { mode: setup.mode });
  const orders = newOrders();
  const room = cameraRoom(BOUT.place, world.arena);

  // The page: its context, its samples fetched by name (fakeaudio decodes a name to its takes-table entry).
  let decoded = 0;
  const contexts = [];
  class Context extends FakeAudioContext {
    constructor() {
      super({ sampleRate: SAMPLE_RATE, takes, loaded: () => { decoded += 1; } });
      contexts.push(this);
    }
  }
  const fetchWas = globalThis.fetch;
  globalThis.fetch = async (url) => {
    const name = /\/src\/audio\/samples\/([\w.-]+)\.mp3$/.exec(String(url))?.[1];
    if (!name) throw new Error(`cues.mjs: no fetch of ${url}`);
    return { ok: true, status: 200, arrayBuffer: async () => ({ take: name }) };
  };
  phase = 'build';
  const engine = createAudioEngine({ AudioContext: Context, localStorage: null, navigator: {} });
  engine.unlock();
  const ctx = contexts[0];
  const expected = samples.SAMPLE_FILES.length + samples.LOOP_FILES.length;
  for (let turn = 0; turn < 50 && engine.status().samples < expected; turn += 1) await new Promise((done) => setTimeout(done, 0));
  if (engine.status().samples !== expected) throw new Error(`cues.mjs: ${engine.status().samples} of ${expected} samples decoded`);

  // The synth families' parts, where a plan plays one beside its take (sampled.js playWithSamples: plan.synth), written down as they are asked for.
  let synthCall = null;
  for (const [type, family] of Object.entries(SOUND_FAMILIES)) {
    const play = family.play;
    family.play = (voice, out, params, when, gain) => {
      synthCall = { family: type, when, gain, params, sources: [] };
      const ends = play(voice, out, params, when, gain);
      synthCall.ends = ends;
      frameSynths.push(synthCall);
      synthCall = null;
      return ends;
    };
  }
  let frameSources = [];
  let frameSynths = [];
  ctx.onStart = (source) => {
    if (synthCall) synthCall.sources.push(source);
    else frameSources.push(source);
  };
  let traced = null;
  engine.trace((info) => { traced = info; });

  // The chains: a placed voice's (engine.js placeVoice) occlusion gain → air low-pass → [panner, reverb send, open-air send].
  const chains = new Map();
  let chainCount = 0;
  const chainOf = (node, depth = 0) => {
    if (!node || depth > 8) return null;
    const filter = node.kind === 'gain' ? node.connections[0] : null;
    if (filter?.kind === 'biquad' && filter.connections.length >= 3 && (filter.connections[0].kind === 'panner' || filter.connections[0].kind === 'stereo')) return node;
    for (const next of node.connections ?? []) {
      const found = chainOf(next, depth + 1);
      if (found) return found;
    }
    return null;
  };
  const chainRecord = (occlusion, tick) => {
    let chain = chains.get(occlusion);
    if (chain) return chain;
    const filter = occlusion.connections[0];
    const [panner, send, tail] = filter.connections;
    chain = {
      id: chainCount++, tick,
      at: panner.kind === 'panner' ? [panner.positionX.value, panner.positionY.value, panner.positionZ.value].map(r9) : null,
      pan: panner.kind === 'stereo' ? r9(panner.pan.value) : null,
      occlusion: r9(occlusion.gain.value), cutoff: r9(filter.frequency.value), send: r9(send.gain.value), tail: r9(tail.gain.value),
      sources: [],
    };
    chains.set(occlusion, chain);
    return chain;
  };
  const envelopeOf = (source) => {
    const envelope = source.connections[0];
    const events = envelope?.gain?.events ?? [];
    const peak = Math.max(...events.filter((e) => e[0] !== 'cancel').map((e) => e[1]));
    const fadeIn = events[1]?.[0] === 'exp' && events[1][1] === peak ? r9(events[1][2] - events[0][2]) : 0;
    const fadeAt = events.find((e, i) => i > 0 && e[0] === 'set')?.[2];
    const dull = envelope?.connections[0]?.kind === 'biquad' && envelope.connections[0].connections[0]?.kind === 'gain' ? envelope.connections[0] : null;
    return { peak, fadeIn, fadeAt, lowpass: dull ? dull.frequency.value : null };
  };

  const ticks = [];
  const takeTable = new Map();
  const beds = new Map();
  const head = [0, 0, 0];
  let lastBed = '';
  for (let frame = 1; frame <= BOUT.steps; frame += 1) {
    const now = frame / BOUT.frameHz;
    phase = 'build';
    ctx.advance(now);
    phase = 'sim';
    sim.stepSim(world, command, orders);
    if (!world.stage) judgeBattle(world);
    // main.js audioScene, watched: the camera's target between the men's heads, at a man's height at least.
    const [a, b] = world.fighters;
    head[0] = (a.x[0] + b.x[0]) / 2;
    head[1] = Math.max((a.x[1] + b.x[1]) / 2, 1.6);
    head[2] = (a.x[2] + b.x[2]) / 2;
    const info = {
      world, camera: orbitCamera(head, BOUT.orbit), head, watching: true, player: null, terrain: null, room, place: BOUT.place, strike: null,
      ambience: { place: BOUT.place, rain: 0, night: false, sea: undefined, fires: null, drips: null, waters: null },
      music: { menu: false, game: 'sandbox', boss: false, outcome: null, outcomeAt: null, scene: BOUT.place, place: null },
    };
    traced = null;
    tickDice = [];
    frameSources = [];
    frameSynths = [];
    phase = 'frame';
    engine.frame(info, 1 / BOUT.frameHz);
    phase = 'build';
    if (!traced) {
      if (tickDice.length || frameSources.length || frameSynths.length) throw new Error(`cues.mjs: frame ${frame} played or drew outside a tick`);
      continue;
    }
    const tick = ticks.length;
    const L = engine.listener;
    const record = {
      tick, frame, now: r9(traced.now), time: r9(world.time),
      listener: { at: [L.x, L.y, L.z].map(r9), right: L.right.map(r9), up: L.up.map(r9), forward: L.forward.map(r9), circle: [L.circle.x, L.circle.y, L.circle.z].map(r9), makeup: r9(L.makeup) },
      events: traced.events,
      fighters: world.fighters.map(audioFighter),
      dice: tickDice,
      candidates: traced.candidates.map((c) => ({ type: c.event.type, atEar: c.atEar, distance: c.distance, reach: c.reach, played: Boolean(c.played), cry: c.event.cry ? { kind: c.event.cry.kind, delay: c.event.cry.delay, rate: c.event.cry.rate, intensity: c.event.cry.intensity } : undefined })),
      voices: traced.voices,
      cues: [],
    };
    // The started candidates in the order their voices were placed (ear.js allocateVoices: loudest first), each its chain's rank.
    const ranked = traced.candidates.map((c, i) => ({ c, i })).sort((x, y) => y.c.atEar - x.c.atEar || x.i - y.i).filter(({ c }) => c.played).map(({ c }) => c);
    let rankAt = 0;
    const seen = new Set();
    for (const source of frameSources) {
      const name = source.buffer?.name;
      if (!name || source.loop) continue;
      const occlusion = chainOf(source);
      const chain = occlusion ? chainRecord(occlusion, tick) : null;
      if (chain && !seen.has(chain.id) && chain.tick === tick) {
        seen.add(chain.id);
        if (!name.startsWith('breath-') && !name.startsWith('bird-') && rankAt < ranked.length) {
          const c = ranked[rankAt++];
          chain.type = c.event.type;
          chain.atEar = r9(c.atEar);
        }
      }
      const env = envelopeOf(source);
      takeTable.set(name, takes[name]);
      record.cues.push({
        kind: 'take', chain: chain?.id ?? null, take: name, when: r9(source.startAt), offset: r9(source.offset), rate: r9(source.playbackRate.value),
        peak: r9(env.peak), stop: r9(source.stopAt), fadeAt: r9(env.fadeAt), fadeIn: env.fadeIn || undefined, lowpass: env.lowpass === null ? undefined : r9(env.lowpass),
      });
      chain?.sources.push(source);
    }
    for (const call of frameSynths) {
      const occlusion = call.sources.length ? chainOf(call.sources[0]) : null;
      const chain = occlusion ? chainRecord(occlusion, tick) : null;
      const stop = Math.max(...call.sources.map((s) => s.stopAt));
      record.cues.push({ kind: 'synth', chain: chain?.id ?? null, family: call.family, when: r9(call.when), gain: r9(call.gain), stop: r9(stop), ends: r9(call.ends), sources: call.sources.length, params: synthParams(call.family, call.params) });
      chain?.sources.push(...call.sources);
    }
    record.chains = [...chains.values()].filter((c) => c.tick === tick).map(({ sources, ...rest }) => rest);
    // The beds (ambience.js): each recorded loop's gain, eased toward its target; written when the targets change.
    for (const source of frameSources) {
      if (!source.loop || !source.buffer?.name) continue;
      // (startLoop: the two reads into a merger, the merger into the bed's gain.)
      const merger = source.connections[0];
      const gain = merger?.kind === 'merger' ? merger.connections[0] : null;
      if (gain?.gain && !beds.has(source.buffer.name)) beds.set(source.buffer.name, gain);
    }
    const bedNow = [...beds].map(([name, gain]) => [name, r9(gain.gain.events.filter((e) => e[0] === 'target').at(-1)?.[1] ?? gain.gain.value)]);
    const bedKey = JSON.stringify(bedNow);
    if (bedKey !== lastBed) {
      record.beds = Object.fromEntries(bedNow);
      lastBed = bedKey;
    }
    ticks.push(record);
  }
  Math.random = realRandom;
  globalThis.fetch = fetchWas;
  const hash = sim.worldHash(world);
  const cues = ticks.flatMap((t) => t.cues);
  const summary = {
    events: ticks.reduce((n, t) => n + t.events.length, 0),
    eventsByType: countBy(ticks.flatMap((t) => t.events), (e) => e.type),
    cues: cues.length,
    takes: cues.filter((c) => c.kind === 'take').length,
    synths: cues.filter((c) => c.kind === 'synth').length,
    sets: countBy(cues.filter((c) => c.kind === 'take'), (c) => c.take.replace(/-\d+$/, '')),
    distinctTakes: takeTable.size,
    dice: counts.dice,
    renderDraws: counts.render,
    simDraws: counts.sim,
    music: engine.status().music,
    loops: engine.status().loops,
  };
  return {
    golden: {
      about: `The page's own sound decisions for ${BOUT.fight} seed ${BOUT.seed} (unity/Tools~/audio/cues.mjs): the C# port (Hacs.Viewer.Audio) fed the same events, men, listener and dice decides the same.`,
      bout: BOUT, hash, sampleRate: SAMPLE_RATE,
      voices: world.fighters.map(audioVoice),
      takes: Object.fromEntries([...takeTable].sort(([x], [y]) => (x < y ? -1 : 1)).map(([name, t]) => [name, { length: t.length, first: t.first }])),
      bedMatch: bedMatches(ticks, gainOfLevel, ambienceTargets({ place: BOUT.place, rain: 0, night: false, room: OPEN_ROOM, ear: [0, 1.6, 0], excitement: 0, duck: 0 })),
      summary,
      ticks,
    },
    sites: Object.fromEntries([...sites].sort()),
  };
}

/** What the C# port needs of a synth part's parameters (the earth's step: the heel's thud). */
function synthParams(family, params) {
  if (family === 'step') return { surface: params.surface, thud: r9(params.thud), seconds: r9(params.seconds), groundGain: r9(params.groundGain), armour: params.armour };
  return { level: r9(params.level) };
}

/**
 * Each recorded bed's level against its synth bed's (ambience.js adopt: `match`, the synth bed's RMS over the loop's): the gain the bed
 * first eases to over its level's (ambience.js ambienceTargets at the first update, before any blow: no duck).
 */
function bedMatches(ticks, gainOfLevel, targets) {
  const first = ticks.find((t) => t.beds)?.beds ?? {};
  const out = {};
  for (const [file, gain] of Object.entries(first)) {
    const bed = file.replace(/^loop-/, '').replace(/^stream$/, 'flow');
    const level = targets[bed];
    out[file] = Number.isFinite(level) && gain > 0 ? r9(gain / gainOfLevel(level)) : null;
  }
  return out;
}

function countBy(list, key) {
  const out = {};
  for (const item of list) out[key(item)] = (out[key(item)] ?? 0) + 1;
  return Object.fromEntries(Object.entries(out).sort(([x], [y]) => (x < y ? -1 : 1)));
}

/**
 * The synth beds' levels the recorded loops are matched to (ambience.js adopt: `match` = the synth bed's RMS ÷ the loop's): each bed's synth
 * buffer RMS, read through the page's own createAmbience with every loop a constant 1 (so `match` is the synth RMS itself). The synth beds are
 * seeded (sfxRandom), so this is a constant of the page: AmbiencePlan.SynthBedRms in the C# port.
 */
async function bedLevels() {
  const { createAmbience, AMBIENCE_BEDS } = await import(src('audio/ambience.js'));
  const samples = await import(src('audio/samples.js'));
  const takes = {};
  for (const loop of Object.values(samples.AMBIENCE_LOOPS)) takes[loop.file] = { length: Math.ceil((loop.lead + loop.seconds + 1) * SAMPLE_RATE), first: 0, rms: 1 };
  const ctx = new FakeAudioContext({ sampleRate: SAMPLE_RATE, takes, loaded: () => {} });
  const loops = {};
  for (const [name, loop] of Object.entries(samples.AMBIENCE_LOOPS)) loops[name] = { buffer: await ctx.decodeAudioData({ take: loop.file }), loopStart: loop.lead, loopEnd: loop.lead + loop.seconds };
  const ambience = createAmbience(ctx, ctx.createGain(), () => null, { loop: (name) => loops[name] ?? null, pick: () => null });
  ambience.update({ birds: 0, cutoff: 20000 }, {}, 0, 0.25);
  const out = AMBIENCE_BEDS.map((bed) => [bed, Number(ambience.recorded[bed].match.toPrecision(12))]);
  console.log(JSON.stringify(Object.fromEntries(out)));
}

async function main() {
  const args = process.argv.slice(2);
  if (args.includes('--takes')) return makeTakes();
  if (args.includes('--beds')) return bedLevels();
  const fight = args.includes('--fight') ? args[args.indexOf('--fight') + 1] : 'duel-sengoku';
  const bout = BOUTS[fight];
  if (!bout) throw new Error(`cues.mjs: no bout ${fight}`);
  const GOLDEN = goldenOf(fight);
  if (args.includes('--check')) {
    const again = execFileSync(process.execPath, [fileURLToPath(import.meta.url), '--stdout', '--fight', fight], { maxBuffer: 1 << 30 });
    const same = existsSync(GOLDEN) && readFileSync(GOLDEN).equals(again);
    console.log(`${fight}-audio.json: ${again.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
    process.exit(same ? 0 : 1);
  }
  const { golden, sites } = await run(bout);
  // (One line and no line end: git's autocrlf has nothing to change, so a checkout is byte for byte what --check makes.)
  const text = JSON.stringify(golden);
  if (args.includes('--stdout')) return process.stdout.write(text);
  mkdirSync(dirname(GOLDEN), { recursive: true });
  writeFileSync(GOLDEN, text);
  console.log(JSON.stringify({ hash: golden.hash, summary: golden.summary, sites }, null, 1));
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) await main();
