// Golden data for slice B3-S's voice readers (Physics/CryVoice.cs): node unity/Tools~/golden/cry-voice.mjs [--check]
// src/audio/sfx/voice.js cryPersonal over ids (0..63, and far ones), cryRate over a grid of voices (each sex, heights and masses inside and
// past sfxClamp's bounds, the young under 18 and the old past 40 to the floor, ids) at jitters -1, 0, 0.5 and 1, then src/audio/cries.js
// voiceOfFighter and flightScreamSeconds of the men of worlds the source makes (createWorld of presets chosen for their voices: men and
// women, young, old, a machine, a rider), as bits. --check: builds it again in memory and compares, writing nothing (run.mjs writeGolden).

import { f64, load, writeGolden } from './run.mjs';

const { cryPersonal, cryRate, crySex } = await load('src/audio/sfx/voice.js');
const { voiceOfFighter, flightScreamSeconds } = await load('src/audio/cries.js');
const { createWorld } = await load('src/physics.js');
const { PRESETS } = await load('src/body.js');

const personal = [];
for (let id = 0; id < 64; id += 1) personal.push({ id, share: f64(cryPersonal(id)) });
for (const id of [127, 255, 1000, 65535, 2147483646, -1, -2]) personal.push({ id, share: f64(cryPersonal(id)) });

const rates = [];
for (const sex of ['male', 'female', 'other']) {
  for (const height of [0.5, 1.2, 1.65, 1.78, 1.95, 3]) {
    for (const mass of [10, 45, 62, 80, 130, 300]) {
      for (const age of [8, 17.5, 30, 41, 70, 200]) {
        for (const id of [0, 7]) {
          for (const jitter of [-1, 0, 0.5, 1]) {
            rates.push({ sex, height: f64(height), mass: f64(mass), age: f64(age), id, jitter: f64(jitter), rate: f64(cryRate({ sex, height, mass, age, id }, jitter)) });
          }
        }
      }
    }
  }
}

/** The worlds: [preset keys, seed], a duel each (one man a side: no general to pick by kit), made by createWorld of the presets cloned. */
const WORLDS = [
  [['heavy', 'sumo'], 3],
  [['contender', 'saber'], 5],
  [['joan', 'naginata'], 5],
  [['veteran', 'taichi'], 7],
  [['saladin', 'centurion'], 7],
  [['combatBot', 'heavy'], 2],
  [['starved', 'knight'], 11],
];
const fighters = [];
for (const [keys, seed] of WORLDS) {
  const world = createWorld(keys.map((key, index) => ({ inputs: structuredClone(PRESETS[key]), corner: index % 2 ? 'blue' : 'red' })), { seed });
  world.fighters.forEach((fighter, index) => {
    const voice = voiceOfFighter(fighter);
    fighters.push({
      seed, presets: keys, index, preset: keys[index], sex: voice.sex, height: f64(voice.height), mass: f64(voice.mass), age: f64(voice.age), strength: f64(voice.strength),
      id: voice.id, machine: voice.machine, seconds: f64(flightScreamSeconds(fighter)),
    });
  });
}

writeGolden('cry-voice', { sexes: ['male', 'female', 'other', null].map((sex) => ({ sex, voice: crySex(sex) })), personal, rates, fighters });
console.log(`golden/cry-voice: ${personal.length} ids, ${rates.length} rates, ${fighters.length} men`);
