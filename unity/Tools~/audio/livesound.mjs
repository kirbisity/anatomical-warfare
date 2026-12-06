// The live sidecar's sound (slice V1-audio): what livesim.mjs adds to a tick so the Unity sound module (Assets/Hacs/Viewer/Audio: HacsAudio)
// hears what the page's sound engine hears. Two calls in livesim.mjs's tick (see scratchpad INTEGRATE.md, or below):
//
//   import { createLiveSound } from '../audio/livesound.mjs';
//   const sound = createLiveSound();
//   ...in tick(payload), before the steps:     sound.ear(world, json.ear);
//   ...after feelPacket(world):                  textPacket(out, sound.kind, sound.packet(world));
//
// `json.ear` is the tick JSON's ear (HacsAudio.WithEar: the listener's circle, JS axes, as main.js audioScene puts it on the world: the man
// played's head, or what the camera looks at); with none ever sent, the men's midpoint at a man's height (the watched camera's target, as
// the cue golden has it). The packet (0x8d, JSON: feed.mjs soundPacket) carries the tick's new sound events, every man's state, the winner,
// and with a new world's first one the men's voices, corners and the place. LiveJsFrames ignores a kind it does not know, so the sidecar may
// send it before the Unity side reads it.
//
//   node unity/Tools~/audio/livesound.mjs --check   the forest duel stepped as the sidecar steps it, its packets read back: the events
//                                                   they carry are the cue golden's, in order, every one (exit 1 if not)

import { readFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { SOUND_PACKET, setEar, soundPacket, soundReader } from './feed.mjs';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..', '..');

/** The ear when Unity sends none: the men's midpoint (their first points), at a man's height at least, 20 m round. */
function defaultEar(world) {
  const men = world.fighters.filter((fighter) => fighter.x);
  if (!men.length) return { x: 0, y: 1.6, z: 0, radius: 20 };
  const mean = (k) => men.reduce((sum, fighter) => sum + fighter.x[k], 0) / men.length;
  return { x: mean(0), y: Math.max(mean(1), 1.6), z: mean(2), radius: 20 };
}

/** One sidecar's sound: `ear(world, ear)` before a tick's steps, `packet(world)` after them (the JSON text of packet `kind`). */
export function createLiveSound() {
  const reader = soundReader();
  let voiced = null;
  return {
    kind: SOUND_PACKET,
    ear(world, ear) {
      if (ear && Number.isFinite(ear.x) && Number.isFinite(ear.z)) setEar(world, { x: ear.x, y: ear.y ?? 1.6, z: ear.z, radius: ear.radius ?? 20 });
      else if (!world.ear) setEar(world, defaultEar(world));
    },
    packet(world) {
      const events = reader.take(world);
      const first = voiced !== world;
      voiced = world;
      return JSON.stringify(soundPacket(world, events, first));
    },
  };
}

async function check() {
  // (slice V3: `--fight duel-colosseum` checks the Colosseum's bout against its golden; the default is the forest's)
  const { BOUTS, boutSetup } = await import('./cues.mjs');
  const fight = process.argv.includes('--fight') ? process.argv[process.argv.indexOf('--fight') + 1] : 'duel-sengoku';
  const BOUT = BOUTS[fight];
  const src = (path) => pathToFileURL(join(ROOT, 'src', path)).href;
  const sim = await import(src('sim.js'));
  const cases = await import(pathToFileURL(join(ROOT, 'tools', 'simcases.js')).href);
  const { judgeBattle } = await import(src('battleend.js'));
  const { newOrders } = await import(src('control.js'));
  const golden = JSON.parse(readFileSync(join(ROOT, 'unity', 'Assets', 'Hacs', 'Viewer', 'Audio', 'Tests', 'Golden', `${fight}-audio.json`), 'utf8'));

  const setup = boutSetup(cases, BOUT);
  const world = sim.createSim(setup);
  const command = Object.assign(sim.newCommand(), { mode: setup.mode });
  const orders = newOrders();
  const sound = createLiveSound();
  const heard = [];
  let first = null;
  let last = null;
  let bytes = 0;
  for (let frame = 1; frame <= BOUT.steps; frame += 1) {
    sound.ear(world, null);
    sim.stepSim(world, command, orders);
    if (!world.stage) judgeBattle(world);
    const text = sound.packet(world);
    bytes += text.length;
    last = JSON.parse(text);
    first ??= last;
    heard.push(...last.events);
  }
  const expected = golden.ticks.flatMap((tick) => tick.events);
  const problems = [];
  if (JSON.stringify(heard) !== JSON.stringify(expected)) {
    const at = heard.findIndex((event, index) => JSON.stringify(event) !== JSON.stringify(expected[index]));
    problems.push(`events: ${heard.length} heard, the golden's ${expected.length}; the first different is #${at}`);
  }
  if (JSON.stringify(first.voices) !== JSON.stringify(golden.voices)) problems.push('voices: not the golden\'s');
  if (first.place !== BOUT.place) problems.push(`place: ${first.place}`);
  if (JSON.stringify(first.corners) !== JSON.stringify(['red', 'blue'])) problems.push(`corners: ${JSON.stringify(first.corners)}`);
  if (last.winner !== 'red') problems.push(`winner: ${last.winner}`);
  if (last.voices || last.corners) problems.push('a later packet carries the voices again');
  console.log(`livesound: ${BOUT.steps} packets, ${(bytes / BOUT.steps).toFixed(0)} bytes each on average; ${heard.length} events, the golden's ${expected.length}; place ${first.place}, corners ${first.corners.join('/')}, winner ${last.winner}`);
  for (const problem of problems) console.log(`  DIFFERENT ${problem}`);
  process.exit(problems.length ? 1 : 0);
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url) && process.argv.includes('--check')) await check();
