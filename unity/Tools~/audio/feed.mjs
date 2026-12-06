// What the Unity sound module (Assets/Hacs/Viewer/Audio) hears of the simulation (slice V1-audio): the page's sound log (src/audio/log.js:
// the events the simulation writes once the ear is set) and, each tick, the few things of each man that the page's sound engine reads of
// the world besides it (src/audio/engine.js breathe, src/audio/cries.js). Shared by the golden (cues.mjs: what the C# test is fed) and the
// live sidecar (livesim.mjs: the sound packet), so that both carry the same numbers.
//
// The ear: as on the page (src/simhost.js tick: `ear`), the listener's circle is sent with each tick and set on the world before its
// steps; the sound log keeps only what falls inside it (log.js soundEvent). Setting it changes nothing the simulation does (the world's
// hash is the same with it and without it at every step: cues.mjs checks it).

import { readSounds } from '../../../src/audio/log.js';
import { exertionOf } from '../../../src/audio/engine.js';
import { P } from '../../../src/body.js';

/** The packet kind the sidecar sends the sound in (after a tick's frames, before its status): JSON, `soundPacket` below. */
export const SOUND_PACKET = 0x8d;

/** The ear set on the world (the page's `world.ear`): `ear` = { x, y, z, radius } in JS axes, or null to leave it as it is. */
export function setEar(world, ear) {
  if (!ear) return;
  world.ear ??= { x: 0, y: 0, z: 0, radius: 20 };
  world.ear.x = ear.x;
  world.ear.y = ear.y;
  world.ear.z = ear.z;
  world.ear.radius = ear.radius ?? 20;
}

/** What never changes of a man, for his voice (cries.js voiceOfFighter, engine.js fighterHeight, fighterMass): sent once. */
export function audioVoice(fighter) {
  const body = fighter.body ?? {};
  const inputs = body.inputs ?? {};
  return {
    id: fighter.id,
    sex: inputs.sex ?? null,
    heightM: body.heightM ?? null,
    heightCm: inputs.heightCm ?? null,
    bodyMassKg: body.bodyMassKg ?? null,
    massKg: body.massKg ?? null,
    age: inputs.age ?? null,
    exercise: inputs.exercise ?? null,
    machine: Boolean(body.gear?.machine),
  };
}

const point = (fighter, index) => [fighter.x[index * 3], fighter.x[index * 3 + 1], fighter.x[index * 3 + 2]];

/**
 * What the engine reads of a man at a tick (cries.js tick: state, dormant, crawling, panicked, fear, adrenaline, his pelvis and head;
 * engine.js breathe: his exertion, engine.js exertionOf, and his head). `fear` null where the man has none (cries.js then takes 1 if he
 * has panicked, else 0).
 */
export function audioFighter(fighter) {
  return {
    id: fighter.id,
    state: fighter.state,
    dormant: Boolean(fighter.dormant),
    crawling: Boolean(fighter.crawling),
    panicked: Boolean(fighter.panicked),
    fear: fighter.fear ?? null,
    adrenaline: fighter.adrenaline ?? null,
    exertion: exertionOf(fighter),
    head: fighter.x ? point(fighter, P.head) : null,
    pelvis: fighter.x ? point(fighter, P.pelvis) : null,
  };
}

/**
 * A reader of the world's sound log for the sidecar: `take(world)` → the events logged since the last take (oldest first), as the
 * page's tick reads them (log.js readSounds). A new world starts it at what that world has already logged (engine.js frame: what was
 * logged before the ear came to it is not played).
 */
export function soundReader() {
  let world = null;
  let cursor = 0;
  return {
    take(now) {
      if (now !== world) {
        world = now;
        cursor = readSounds(now, 0).cursor;
      }
      const read = readSounds(now, cursor);
      cursor = read.cursor;
      return read.events;
    },
  };
}

/**
 * The sound packet's JSON: the new events, every man's state, the winning corner once there is one (world.verdict: the sting of the man
 * played, main.js audioScene's outcome), and the first time for a world (`withVoices`) what never changes: each man's voice and corner,
 * and the place (its ambience: ambience.js PLACE_AMBIENCE).
 */
export function soundPacket(world, events, withVoices) {
  const packet = { time: world.time ?? 0, events, fighters: world.fighters.map(audioFighter), winner: world.verdict?.winner ?? null };
  if (withVoices) {
    packet.voices = world.fighters.map(audioVoice);
    packet.corners = world.fighters.map((fighter) => fighter.corner ?? null);
    packet.place = world.place ?? null;
  }
  return packet;
}
