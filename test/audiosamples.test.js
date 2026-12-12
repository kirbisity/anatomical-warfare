// The recorded sound effects (src/audio/samples): small MP3 files, every set's files there, the events mapped to them (sfx/sampled.js)
// with their loudness, length and pitch following the event, the synth left for the rest; and the bundle carrying their bytes.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { existsSync, readFileSync, readdirSync, statSync } from 'node:fs';
import { LOOP_FILES, SAMPLE_FILES, SAMPLE_SETS, createSampleBank, transientStart } from '../src/audio/samples.js';
import { BLOW_TAIL, BOW_DRAW_PLAY, BREATH_TAKES, breathHeard, breathPlan, playPlan, playSample, playWithSamples, samplePlan, SHOE_GROUND, SHOE_PLAY, SHOE_STEPS, shoeStep, uiSamplePlan } from '../src/audio/sfx/sampled.js';
import { SOUND_FAMILIES } from '../src/audio/families.js';
import { breathParams } from '../src/audio/sfx/voice.js';
import { exertionOf } from '../src/audio/engine.js';
import { buildBody, normaliseInputs, PRESETS } from '../src/body.js';
import { advance, createWorld, placeFighter, throwPunch } from '../src/physics.js';
import { machineFxCreate, machineFxHear } from '../src/machinefx.js';
import { OUTFITS } from '../src/outfits.js';
import { weaponPart } from '../src/audio/log.js';
import { WEAPONS } from '../src/weapons.js';
import { EAR, levelAtEar, thinningKeeps } from '../src/audio/ear.js';
import { ARMOUR_COVERING, armourOf, coveringAt } from '../src/audio/log.js';
import { gainOfLevel } from '../src/audio/synth.js';

const DIR = 'src/audio/samples';
// (A thunder's roar is the longest single take, 2.6 s; the army's charge loop, 6 s of a dull roar at 32 kb/s, is the largest one-shot file.)
const FILE_CAP = 25 * 1024;
// (The one-shot takes ~300 KB, the cries and the charge ~170 KB, the three ambience beds ~230 KB.)
// (1000 KB since the lamellar and mail steps and the deflects, 2026-11-18: was 900; the custom page has room, 12.98 of its 15.5 MB.)
// (1100 KB since the word to fire, 2026-11-28: twelve short calls, 68 KB, three languages, a man's and a woman's.)
// (1200 KB since the screams in flight, 2026-12-04: four takes, 72 KB, a man's 5.8 s and a woman's 2.4 s; the test page's size is no
// reason to hold work back.)
const TOTAL_CAP = 1200 * 1024;
const half = () => 0.5;
const plan = (event) => samplePlan(event.type, SOUND_FAMILIES[event.type].params(event), event, half);

test('every sample is a small MP3 that is there, and nothing else is in the folder', () => {
  let total = 0;
  for (const name of SAMPLE_FILES) {
    const path = `${DIR}/${name}.mp3`;
    assert.ok(existsSync(path), `${path} is missing`);
    const bytes = readFileSync(path);
    assert.ok(bytes.length > 500 && bytes.length <= FILE_CAP, `${name}: ${bytes.length} bytes`);
    assert.ok(bytes[0] === 0xff && (bytes[1] & 0xe0) === 0xe0, `${name}: no MPEG frame sync`);
    total += bytes.length;
  }
  assert.ok(total <= TOTAL_CAP, `${total} bytes in all`);
  const mp3s = readdirSync(DIR).filter((file) => file.endsWith('.mp3')).map((file) => file.replace(/\.mp3$/, ''));
  assert.deepEqual(mp3s.sort(), [...SAMPLE_FILES, ...LOOP_FILES].sort());
  const readme = readFileSync(`${DIR}/README.md`, 'utf8');
  for (const name of SAMPLE_FILES) assert.ok(readme.includes(`${name}.mp3`), `README lists ${name}`);
});

test('the events a recording fits play it; the rest are left to the synth', () => {
  assert.equal(plan({ type: 'clash', speed: 10, a: 'blade', b: 'blade' }).set, 'clash');
  assert.equal(plan({ type: 'hit', energy: 150, striker: 'blade', covering: 'flesh' }).set, 'slice');
  assert.equal(plan({ type: 'hit', energy: 150, striker: 'blunt', covering: 'flesh' }).set, 'bonehit');
  assert.equal(plan({ type: 'hit', energy: 300, striker: 'blade', covering: 'plate' }).set, 'break');
  assert.equal(plan({ type: 'hit', energy: 60, striker: 'fist', covering: 'plate' }).set, 'platepunch');
  assert.equal(plan({ type: 'hit', energy: 150, striker: 'blade', covering: 'mail' }).set, 'mail');
  assert.equal(plan({ type: 'wound', kind: 'cut', severity: 0.8 }).set, 'gore');
  assert.equal(plan({ type: 'wound', kind: 'bone', severity: 0.8 }).set, 'bones');
  assert.equal(plan({ type: 'wound', kind: 'stab', severity: 0.8 }).set, 'stab');
  const step = plan({ type: 'step', speed: 2, mass: 90, surface: 'sand', armour: 'plate' });
  assert.equal(step.set, 'step-grass-walk', 'sand: the grass\'s steps, lower');
  assert.deepEqual(step.extra.map((layer) => layer.set), ['armourstep']);
  assert.equal(step.synth.armour, 'none', 'the synth\'s crunch of the sand beside it, without the armour');
  assert.equal(plan({ type: 'step', speed: 2, mass: 80, surface: 'snow', armour: 'none' }).set, 'step-grass-walk');
  assert.equal(plan({ type: 'fall', mass: 85, speed: 4, surface: 'earth', armour: 'plate' }).set, 'clatter');
  assert.equal(plan({ type: 'clatter', speed: 3, mass: 1.2 }).set, 'clatter');
  assert.equal(plan({ type: 'swing', speed: 15, length: 0.7, mass: 1.6, head: 'blunt' }).set, 'maceswing');
  assert.equal(plan({ type: 'swing', speed: 22, length: 1, mass: 1.3, head: 'blade' }).set, 'bladeswing');
  assert.equal(plan({ type: 'shot', kind: 'matchlock' }).set, 'gunshot');
  assert.equal(plan({ type: 'shot', kind: 'bow' }).set, 'bow');
  for (const set of ['clash', 'slice', 'bonehit', 'break', 'gore', 'bones', 'armourstep', 'clatter', 'maceswing', 'gunshot', 'step-heel', 'helmet', 'woodshield', 'hafthit', 'haftslide', 'punch', 'fistswing', 'thunder']) assert.ok(SAMPLE_SETS[set]?.length, set);
});

test('a harder event plays longer and louder; a heavier weapon lower', () => {
  const light = plan({ type: 'hit', energy: 10, striker: 'blade', covering: 'flesh', mass: 1.2 });
  const heavy = plan({ type: 'hit', energy: 300, striker: 'blade', covering: 'flesh', mass: 1.2 });
  assert.ok(heavy.seconds > light.seconds && heavy.fade > light.fade);
  const slow = plan({ type: 'clash', speed: 2, a: 'blade', b: 'blade', mass: 1.2 });
  const fast = plan({ type: 'clash', speed: 18, a: 'blade', b: 'blade', mass: 1.2 });
  assert.ok(fast.seconds > slow.seconds);
  const knife = plan({ type: 'hit', energy: 100, striker: 'blade', covering: 'flesh', mass: 0.3 });
  const axe = plan({ type: 'hit', energy: 100, striker: 'blade', covering: 'flesh', mass: 3 });
  assert.ok(axe.rate < 1 && knife.rate > 1, `${axe.rate} < 1 < ${knife.rate}`);
  // (The loudness itself is the family's level from the energy: the engine's gain, which the trim scales.)
  assert.ok(SOUND_FAMILIES.clash.params({ speed: 18, a: 'blade', b: 'blade' }).level > SOUND_FAMILIES.clash.params({ speed: 2, a: 'blade', b: 'blade' }).level);
  // Each take a little off at random.
  const rates = [0, 1].map((r) => samplePlan('clash', SOUND_FAMILIES.clash.params({ speed: 10, a: 'blade', b: 'blade' }), { mass: 1.2 }, () => r).rate);
  assert.ok(rates[1] / rates[0] > 1.08 && rates[1] / rates[0] < 1.2);
});

test('a footstep plays its ground\'s recording, walking or running by the pace, the armour\'s clank on top', () => {
  assert.equal(plan({ type: 'step', speed: 1.4, mass: 80, surface: 'stone', armour: 'none' }).set, 'step-stone-walk');
  assert.equal(plan({ type: 'step', speed: 5, mass: 80, surface: 'stone', armour: 'none' }).set, 'step-stone-run');
  assert.equal(plan({ type: 'step', speed: 1.4, mass: 80, surface: 'grass', armour: 'none' }).set, 'step-grass-walk');
  assert.equal(plan({ type: 'step', speed: 5, mass: 80, surface: 'earth', armour: 'none' }).set, 'step-grass-run');
  assert.equal(plan({ type: 'step', speed: 1.4, mass: 80, surface: 'mud', armour: 'none' }).set, 'step-mud');
  assert.equal(plan({ type: 'step', speed: 1.4, mass: 80, surface: 'water', depth: 0.3, armour: 'none' }).set, 'step-water');
  const boards = plan({ type: 'step', speed: 1.4, mass: 80, surface: 'wood', armour: 'none' });
  assert.equal(boards.set, 'step-stone-walk', 'no recording of boards (the ring\'s canvas): the stone\'s steps, lower');
  assert.ok(boards.synth && boards.synthGain > 0, 'the synth\'s knock of the planks beside them');
  const plated = plan({ type: 'step', speed: 1.4, mass: 90, surface: 'stone', armour: 'plate' });
  assert.equal(plated.set, 'step-stone-walk');
  assert.deepEqual(plated.extra.map((layer) => layer.set), ['armourstep']);
  assert.equal(plan({ type: 'step', speed: 1.4, mass: 90, surface: 'sand', armour: 'plate' }).extra[0].set, 'armourstep');
});

test('a heavier man\'s step is louder, lower and drawn out; a lighter man\'s quieter, shorter, crisper', () => {
  const light = plan({ type: 'step', speed: 1.4, mass: 50, surface: 'stone', armour: 'none' });
  const heavy = plan({ type: 'step', speed: 1.4, mass: 120, surface: 'stone', armour: 'none' });
  assert.ok(heavy.trim > light.trim * 2, `${heavy.trim} vs ${light.trim}`);
  assert.ok(heavy.rate <= 0.9 && light.rate > 1.05, `${heavy.rate} ${light.rate}`);
  assert.ok(heavy.share > light.share && heavy.fade > light.fade);
  // (And the step's own level already grows with the mass.)
  assert.ok(SOUND_FAMILIES.step.params({ speed: 1.4, mass: 120, surface: 'stone' }).level > SOUND_FAMILIES.step.params({ speed: 1.4, mass: 50, surface: 'stone' }).level);
  const run = plan({ type: 'step', speed: 5, mass: 80, surface: 'stone', armour: 'none' });
  const walk = plan({ type: 'step', speed: 1.4, mass: 80, surface: 'stone', armour: 'none' });
  assert.ok(run.trim > walk.trim && run.share < walk.share);
});

test('hooves: hard ground clops, soft ground thuds, by the gait; the neigh recorded, the snort synthesised', () => {
  const hoof = (surface, gait) => plan({ type: 'horse', kind: 'hoof', surface, gait, speed: 3, mass: 550 });
  assert.equal(hoof('stone', 'walk').set, 'hoof-stone');
  assert.equal(hoof('earth', 'gallop').set, 'hoof-soft');
  assert.equal(hoof('mud', 'trot').set, 'step-mud');
  assert.ok(hoof('grass', 'gallop').trim > hoof('grass', 'walk').trim);
  assert.equal(plan({ type: 'horse', kind: 'neigh', mass: 500 }).set, 'neigh');
  assert.equal(plan({ type: 'horse', kind: 'snort', mass: 500 }), null);
});

test('a decoded take starts at its transient, past any silence before it', () => {
  const data = new Float32Array(1000);
  data[480] = 0.9;
  assert.ok(Math.abs(transientStart(data, 1000) - 0.479) < 1e-9);
});

test('the bank decodes every file and picks only among the decoded', async () => {
  const embed = Object.fromEntries([...SAMPLE_FILES, ...LOOP_FILES].map((name) => [name, readFileSync(`${DIR}/${name}.mp3`).toString('base64')]));
  let decoded = 0;
  const ctx = { decodeAudioData: async (bytes) => (decoded += 1, { duration: bytes.byteLength / 5000, sampleRate: 1000, getChannelData: () => new Float32Array([0, 0, 0.5, 0.2]) }) };
  const bank = createSampleBank(ctx, { embed, random: () => 0 });
  assert.equal(await bank.ready, SAMPLE_FILES.length + LOOP_FILES.length);
  assert.equal(decoded, SAMPLE_FILES.length + LOOP_FILES.length);
  assert.deepEqual([bank.loop('rain').loopStart, bank.loop('rain').loopEnd], [0.25, 0.25 + 9.24]);
  assert.equal(bank.pick('clash').offset, 0.001);
  assert.equal(bank.pick('nothing'), null);
});

test('the bundle carries every sample\'s bytes', { skip: !existsSync('dist/anatomical-warfare.html') && 'no dist/anatomical-warfare.html (node tools/bundle.js)' }, () => {
  const page = readFileSync('dist/anatomical-warfare.html', 'utf8');
  assert.ok(statSync('dist/anatomical-warfare.html').mtimeMs >= Math.max(...[...SAMPLE_FILES, ...LOOP_FILES].map((name) => statSync(`${DIR}/${name}.mp3`).mtimeMs)), 'the bundle is older than the samples: rebuild it');
  for (const name of [...SAMPLE_FILES, ...LOOP_FILES]) assert.ok(page.includes(readFileSync(`${DIR}/${name}.mp3`).toString('base64')), `${name} is not in the bundle`);
});

test('the third batch: heels, a helmet, a wooden shield, punches, the fist\'s whoosh, thunder', () => {
  const heel = (surface, mass = 60) => plan({ type: 'step', speed: 1.4, mass, surface, armour: 'none', heels: true });
  assert.equal(heel('stone').set, 'step-heel');
  assert.equal(heel('tile').set, 'step-heel');
  assert.equal(heel('wood').set, 'step-heel');
  assert.ok(heel('wood').synth, 'heels on boards: the synth\'s knock of the boards under them');
  assert.equal(heel('grass').set, 'step-grass-walk', 'heels on grass: the grass');
  assert.equal(plan({ type: 'step', speed: 1.4, mass: 60, surface: 'stone', armour: 'none' }).set, 'step-stone-walk', 'no heels: the stone');
  assert.ok(heel('stone', 110).trim > heel('stone', 50).trim, 'a heavier woman in heels louder');
  assert.equal(plan({ type: 'hit', energy: 150, striker: 'blade', covering: 'plate', part: 'head' }).set, 'helmet');
  assert.equal(plan({ type: 'hit', energy: 60, striker: 'fist', covering: 'plate', part: 'head' }).set, 'helmet');
  assert.equal(plan({ type: 'hit', energy: 150, striker: 'blade', covering: 'plate', part: 'trunk' }).set, 'break');
  assert.equal(plan({ type: 'hit', energy: 150, striker: 'blade', covering: 'wood', part: 'shield' }).set, 'woodshield');
  assert.equal(plan({ type: 'hit', energy: 80, striker: 'body', covering: 'wood', part: 'shield' }).set, 'woodshield');
  assert.equal(plan({ type: 'clash', speed: 10, a: 'blade', b: 'shield' }).set, 'woodshield');
  // A weapon met on a wooden shaft: the recorded knock, or the blade drawn along it where they bind; never the synth's chop.
  const haft = plan({ type: 'clash', speed: 10, a: 'blade', b: 'haft' });
  assert.equal(haft.set, 'hafthit');
  assert.ok(haft.sampledOnly && !haft.synth);
  assert.equal(plan({ type: 'clash', speed: 4, a: 'blunt', b: 'haft', slide: true }).set, 'haftslide');
  assert.deepEqual(plan({ type: 'clash', speed: 10, a: 'blade', b: 'haft', deflect: true }).extra.map((layer) => layer.set), ['haftslide'], 'turned aside: the knock, then the glance along the wood');
  assert.ok(plan({ type: 'clash', speed: 10, a: 'haft', b: 'haft' }).seconds < haft.seconds, 'two shafts knock shorter');
  for (const striker of ['fist', 'foot', 'knee', 'elbow']) assert.equal(plan({ type: 'hit', energy: 60, striker, covering: 'flesh', part: 'head' }).set, 'punch', striker);
  assert.equal(plan({ type: 'hit', energy: 60, striker: 'fist', covering: 'padded', part: 'trunk' }).set, 'punch');
  assert.ok(plan({ type: 'hit', energy: 60, striker: 'foot', covering: 'flesh' }).rate < plan({ type: 'hit', energy: 60, striker: 'fist', covering: 'flesh' }).rate, 'a kick lower than a punch');
  const whoosh = plan({ type: 'swing', speed: 8, length: 0.7, mass: 2, head: 'fist', reach: 0.2 });
  assert.equal(whoosh.set, 'fistswing');
  assert.ok(whoosh.fromEnd, 'the whoosh\'s rising end, into the blow');
  assert.equal(plan({ type: 'swing', speed: 8, length: 0.9, mass: 8, head: 'foot', reach: 0.2 }).set, 'fistswing');
  const near = plan({ type: 'thunder', distance: 200 });
  const far = plan({ type: 'thunder', distance: 4000 });
  assert.equal(near.set, 'thunder');
  // (Since 2026-11-10 all recorded: far thunder its own takes, the rumble without a crack, lower; no synth under either.)
  assert.equal(far.set, 'thunder-far');
  assert.ok(far.rate < near.rate, 'far thunder lower');
  assert.ok(!near.synth && !far.synth && near.synthGain === 0 && far.synthGain === 0, 'no synth under the recording');
});

test('the new sets scale with the blow: a harder one louder and longer, a faster drive louder', () => {
  const blow = (type, fields) => [plan({ type, ...fields, energy: 8 }), plan({ type, ...fields, energy: 400 })];
  for (const [light, heavy] of [
    blow('hit', { striker: 'blade', covering: 'plate', part: 'head', mass: 1.2 }),
    blow('hit', { striker: 'blade', covering: 'wood', part: 'shield', mass: 1.2 }),
    blow('hit', { striker: 'fist', covering: 'flesh', part: 'head' }),
  ]) {
    assert.equal(light.set, heavy.set);
    assert.ok(heavy.trim > light.trim && heavy.seconds > light.seconds && heavy.fade > light.fade, `${heavy.set}: ${light.trim}/${light.seconds} -> ${heavy.trim}/${heavy.seconds}`);
  }
  const slowClash = plan({ type: 'clash', speed: 2, a: 'blade', b: 'shield' });
  const fastClash = plan({ type: 'clash', speed: 18, a: 'blade', b: 'shield' });
  assert.ok(fastClash.trim > slowClash.trim && fastClash.seconds > slowClash.seconds);
  const jab = plan({ type: 'swing', speed: 5, length: 0.7, mass: 2, head: 'fist', reach: 0.2 });
  const cross = plan({ type: 'swing', speed: 13, length: 0.7, mass: 2, head: 'fist', reach: 0.2 });
  assert.ok(cross.trim > jab.trim && cross.seconds > jab.seconds);
  // (And the level the trim scales grows with the speed: v^6.)
  assert.ok(SOUND_FAMILIES.swing.params({ speed: 13, length: 0.7, mass: 2 }).level > SOUND_FAMILIES.swing.params({ speed: 5, length: 0.7, mass: 2 }).level + 20);
});

test('a take played from its end plays its last seconds', () => {
  const started = [];
  const node = () => ({ gain: { setValueAtTime() {}, exponentialRampToValueAtTime() {} }, connect() {}, playbackRate: { value: 1 }, start: (when, offset) => started.push(offset), stop() {} });
  const voice = { ctx: { createGain: node, createBufferSource: node }, nodes: [], live: 0, end: 0 };
  playSample(voice, {}, { buffer: { duration: 0.4 }, offset: 0.01 }, { rate: 1, trim: 1, seconds: 0.15, fade: 0.03, fromEnd: true }, 0, 0.5);
  assert.ok(Math.abs(started[0] - 0.25) < 1e-9, `${started[0]}`);
});

test('the fourth batch: a body falling, a whip\'s lash, a wooden door\'s creak and slam', () => {
  for (const set of ['bodyfall', 'whip', 'door-creak', 'door-slam']) assert.ok(SAMPLE_SETS[set]?.length, set);
  assert.equal(SAMPLE_SETS.bodyfall.length, 5);
  const fall = (fields) => plan({ type: 'fall', mass: 80, speed: 4, surface: 'stone', armour: 'none', ...fields });
  for (const surface of ['stone', 'tile', 'wood', 'earth', 'grass', 'sand', 'snow']) assert.equal(fall({ surface }).set, 'bodyfall', surface);
  assert.equal(fall({ surface: 'stone' }).synth, null);
  assert.equal(fall({ surface: 'water' }).set, 'step-water', 'a fall in water: the steps\' splash, lower');
  assert.ok(fall({ surface: 'water' }).synth, 'the synth\'s splash beside it');
  const plated = fall({ armour: 'plate', surface: 'earth' });
  assert.equal(plated.set, 'clatter');
  assert.deepEqual(plated.extra.map((layer) => layer.set), ['bodyfall'], 'the kit\'s crash over the body\'s thud');
  assert.equal(plated.synth, null);
  assert.equal(plan({ type: 'land', mass: 80, speed: 4, surface: 'stone', armour: 'none' }), null, 'landing on his feet is not a fall');
  for (const covering of ['flesh', 'leather', 'mail', 'plate', 'wood']) assert.equal(plan({ type: 'hit', energy: 10, striker: 'lash', covering, part: 'trunk' }).set, 'whip', covering);
  const lashSkin = plan({ type: 'hit', energy: 10, striker: 'lash', covering: 'flesh', part: 'trunk' });
  const lashPlate = plan({ type: 'hit', energy: 10, striker: 'lash', covering: 'plate', part: 'trunk' });
  assert.ok(lashPlate.seconds < lashSkin.seconds && lashPlate.rate > lashSkin.rate && lashPlate.synth && !lashSkin.synth, 'on armour shorter, higher, the synth\'s knock beside it');
  assert.equal(plan({ type: 'hit', energy: 10, striker: 'blade', covering: 'flesh' }).set, 'slice', 'a blade still slices');
  const door = (state, kind = 'door') => plan({ type: 'mech', kind, state });
  assert.equal(door('opening').set, 'door-creak');
  assert.equal(door('opening').extra, undefined, 'opening: no slam');
  const shut = door('closing');
  assert.equal(shut.set, 'door-creak');
  assert.deepEqual(shut.extra.map((layer) => layer.set), ['door-slam']);
  assert.ok(shut.extra[0].delay > 0 && shut.extra[0].delay < shut.seconds + 0.2, 'the slam into the creak');
  assert.equal(door('closed').extra[0].set, 'door-slam');
  assert.equal(door('closing', 'chest').extra[0].set, 'door-slam');
  assert.equal(door('closing', 'pickup'), null, 'a thing picked up: the synth\'s');
});

test('the fourth batch scales: a harder fall or lash louder and longer, a heavier body lower, a door heavier than a chest', () => {
  const fall = (speed, mass = 80) => plan({ type: 'fall', mass, speed, surface: 'stone', armour: 'none' });
  assert.ok(fall(8).trim > fall(1.2).trim && fall(8).seconds > fall(1.2).seconds && fall(8).fade > fall(1.2).fade);
  assert.ok(fall(4, 120).trim > fall(4, 50).trim && fall(4, 120).seconds > fall(4, 50).seconds && fall(4, 120).rate < fall(4, 50).rate, 'a heavier man louder, longer, lower');
  assert.ok(SOUND_FAMILIES.fall.params({ speed: 8, mass: 80, surface: 'stone' }).level > SOUND_FAMILIES.fall.params({ speed: 1.2, mass: 80, surface: 'stone' }).level);
  const lash = (energy) => plan({ type: 'hit', energy, striker: 'lash', covering: 'flesh', part: 'trunk' });
  assert.ok(lash(30).trim > lash(3).trim && lash(30).seconds > lash(3).seconds && lash(30).fade > lash(3).fade);
  assert.ok(lash(3).trim > 1.5, 'lifted over the tip\'s few joules to be heard');
  const door = plan({ type: 'mech', kind: 'door', state: 'closing' });
  const chest = plan({ type: 'mech', kind: 'chest', state: 'closing' });
  assert.ok(door.trim > chest.trim && door.rate < chest.rate && door.extra[0].seconds > chest.extra[0].seconds && door.extra[0].trim > chest.extra[0].trim);
});

test('a layer with a delay is played that long after the take', () => {
  const started = [];
  const node = () => ({ gain: { setValueAtTime() {}, exponentialRampToValueAtTime() {} }, connect() {}, playbackRate: { value: 1 }, start: (when) => started.push(when), stop() {} });
  const voice = { ctx: { createGain: node, createBufferSource: node }, nodes: [], live: 0, end: 0, out: {} };
  const bank = { pick: () => ({ buffer: { duration: 1.5 }, offset: 0 }) };
  const event = { type: 'mech', kind: 'door', state: 'closing' };
  playWithSamples(bank, voice, SOUND_FAMILIES.mech, event, SOUND_FAMILIES.mech.params(event), 1, 0.5);
  assert.equal(started.length, 2);
  assert.ok(started[1] - started[0] > 0.3, `${started}`);
});

test('the fifth batch: a bow, a crossbow, a portcullis, a sword on mail and into leather, each in its set', () => {
  for (const set of ['bow', 'crossbow', 'crossbow-latch', 'crossbow-crank', 'portcullis-chain', 'portcullis-slam', 'mail', 'stab', 'platepunch', 'lamellar', 'bladeswing', 'shieldclang']) assert.ok(SAMPLE_SETS[set]?.length, set);
  assert.equal(plan({ type: 'shot', kind: 'bow' }).set, 'bow');
  assert.ok(plan({ type: 'shot', kind: 'bow' }).synth, 'the synth\'s thrum of the string under the release');
  assert.equal(plan({ type: 'shot', kind: 'crossbow' }).set, 'crossbow');
  const cannon = plan({ type: 'shot', kind: 'cannon' });
  assert.equal(cannon.set, 'explosion-big');
  assert.ok(cannon.extra[0].set === 'gunshot' && cannon.extra[0].rate < 0.6 && cannon.synth, 'a cannon: the big explosion\'s roar, the report slowed over its head, the synth\'s boom under it');
  const down = plan({ type: 'mech', kind: 'portcullis', state: 'down' });
  assert.equal(down.set, 'portcullis-chain');
  assert.deepEqual(down.extra.map((layer) => layer.set), ['portcullis-slam']);
  assert.equal(plan({ type: 'mech', kind: 'portcullis', state: 'opening' }).extra, undefined, 'raised: the chain alone');
  assert.equal(plan({ type: 'mech', kind: 'gate', state: 'closing' }).extra[0].set, 'portcullis-slam');
  assert.equal(plan({ type: 'mech', kind: 'lock', state: 'unlocked' }).set, 'crossbow-latch');
  assert.equal(plan({ type: 'mech', kind: 'lever', state: 'opening' }).set, 'crossbow-crank');
  for (const striker of ['blade', 'point', 'blunt']) assert.equal(plan({ type: 'hit', energy: 100, striker, covering: 'mail', part: 'trunk' }).set, 'mail', striker);
  assert.ok(plan({ type: 'hit', energy: 100, striker: 'blunt', covering: 'mail', mass: 1.2 }).rate < plan({ type: 'hit', energy: 100, striker: 'blade', covering: 'mail', mass: 1.2 }).rate, 'a weight on mail lower');
  assert.equal(plan({ type: 'hit', energy: 100, striker: 'point', covering: 'flesh', part: 'trunk' }).set, 'stab');
  assert.equal(plan({ type: 'hit', energy: 100, striker: 'blade', covering: 'leather', part: 'trunk' }).set, 'stab');
  assert.equal(plan({ type: 'hit', energy: 100, striker: 'blade', covering: 'flesh', part: 'trunk' }).set, 'slice', 'an edge into flesh still slices');
  assert.equal(plan({ type: 'arrowhit', speed: 50, covering: 'mail' }).set, 'mail');
  assert.equal(plan({ type: 'arrowhit', speed: 50, covering: 'flesh' }).set, 'stab');
  assert.equal(plan({ type: 'arrowhit', speed: 50, covering: 'ground' }), null, 'into the ground: the synth\'s');
});

test('what was the synth\'s plays recordings: a punch on plate (four variants), lamellar, a steel shield, a sword\'s swing', () => {
  // A fist or a gauntlet on plate: its own set of at least three derived takes, a harder blow louder and longer, a kick lower.
  assert.ok(SAMPLE_SETS.platepunch.length >= 3);
  const punch = (energy, striker = 'fist') => plan({ type: 'hit', energy, striker, covering: 'plate', part: 'trunk' });
  for (const striker of ['fist', 'foot', 'knee', 'elbow', 'body']) assert.equal(punch(60, striker).set, 'platepunch', striker);
  assert.equal(plan({ type: 'hit', energy: 60, striker: 'fist', covering: 'shieldmetal', part: 'shield' }).set, 'platepunch');
  assert.ok(punch(250).trim > punch(5).trim && punch(250).seconds > punch(5).seconds && punch(250).fade > punch(5).fade);
  assert.ok(punch(60, 'foot').rate < punch(60).rate, 'a kick lower');
  assert.ok(punch(250).seconds < plan({ type: 'hit', energy: 250, striker: 'blade', covering: 'plate', part: 'trunk', mass: 1.2 }).seconds, 'shorter than a blade\'s');
  assert.equal(plan({ type: 'hit', energy: 60, striker: 'fist', covering: 'plate', part: 'head' }).set, 'helmet', 'on a helmet: the helmet');
  // On mail: the punch, the rings under it.
  const mailPunch = plan({ type: 'hit', energy: 60, striker: 'fist', covering: 'mail', part: 'trunk' });
  assert.equal(mailPunch.set, 'punch');
  assert.deepEqual(mailPunch.extra.map((layer) => layer.set), ['mail']);
  // Lamellar and scale: the lamellar set, scale higher; a harder blow longer.
  const lam = (energy, covering = 'lamellar') => plan({ type: 'hit', energy, striker: 'blade', covering, part: 'trunk', mass: 1.2 });
  assert.equal(lam(100).set, 'lamellar');
  assert.equal(lam(100, 'scale').set, 'lamellar');
  assert.ok(lam(100, 'scale').rate > lam(100).rate);
  assert.ok(lam(300).seconds > lam(10).seconds && lam(300).trim > lam(10).trim);
  // Steel on a steel shield.
  const clang = (speed) => plan({ type: 'clash', speed, a: 'blade', b: 'shieldmetal', mass: 1.2 });
  assert.equal(clang(10).set, 'shieldclang');
  assert.ok(clang(18).seconds > clang(2).seconds && clang(18).trim > clang(2).trim);
  // A sword's swing: a faster stroke louder and higher.
  const swing = (speed) => plan({ type: 'swing', speed, length: 1, mass: 1.3, head: 'blade' });
  assert.equal(swing(20).set, 'bladeswing');
  assert.ok(swing(32).trim > swing(10).trim && swing(32).rate > swing(10).rate);
  assert.equal(plan({ type: 'wound', kind: 'stab', severity: 1 }).set, 'stab');
  assert.ok(plan({ type: 'wound', kind: 'stab', severity: 1 }).seconds > plan({ type: 'wound', kind: 'stab', severity: 0 }).seconds);
});

test('every blow is played a little longer than before, the heaviest the longest, with a slower fade', () => {
  // (Before BLOW_TAIL: a blade on flesh played 0.22 s at 5 J and 0.75 s at 400 J, its fade 0.04 and 0.2 s; a clash 0.15-0.8 s.)
  const blade = (energy) => plan({ type: 'hit', energy, striker: 'blade', covering: 'flesh', part: 'trunk', mass: 1.2 });
  assert.ok(blade(5).seconds > 0.22 * 1.1 && blade(5).seconds < 0.22 * 1.3, `${blade(5).seconds}`);
  assert.ok(blade(400).seconds >= 0.75 * 1.5, `${blade(400).seconds}`);
  assert.ok(blade(5).fade > 0.04 && blade(400).fade > 0.2 * 2);
  const clash = (speed) => plan({ type: 'clash', speed, a: 'blade', b: 'blade', mass: 1.2 });
  assert.ok(clash(1).seconds > 0.15 * 1.1 && clash(20).seconds >= 0.8 * 1.5);
  // The length rises with the energy, and the share it is drawn out by rises too.
  for (const blow of [blade, (e) => plan({ type: 'hit', energy: e, striker: 'blunt', covering: 'plate', part: 'trunk', mass: 1.6 }), (e) => plan({ type: 'hit', energy: e, striker: 'fist', covering: 'flesh', part: 'head' }), (e) => plan({ type: 'hit', energy: e, striker: 'blade', covering: 'mail', part: 'trunk' })]) {
    const lengths = [5, 20, 80, 400].map((energy) => blow(energy).seconds);
    for (let k = 1; k < lengths.length; k += 1) assert.ok(lengths[k] > lengths[k - 1], `${lengths}`);
  }
  assert.ok(BLOW_TAIL.heavy > BLOW_TAIL.light && BLOW_TAIL.light > 1 && BLOW_TAIL.fadeHeavy > BLOW_TAIL.fadeLight);
  // The loudness is as it was.
  assert.equal(blade(400).trim, 0.85);
});

test('the sixth batch: a robot\'s shock, a heavy chain and shackles, a man\'s and a woman\'s breath, the menu\'s tap and chime, each in its set', () => {
  for (const set of ['shock', 'chain', 'shackle', 'breath-male-in', 'breath-male-out', 'breath-female-in', 'breath-female-out', 'ui-tap', 'ui-chime']) {
    assert.ok(SAMPLE_SETS[set]?.length, set);
    for (const name of SAMPLE_SETS[set]) assert.ok(SAMPLE_FILES.includes(name), name);
  }
});

test('a robot\'s short (robotSpark) plays the shock, a death louder and longer than a stump; a man\'s death or cut never does', () => {
  const world = createWorld([
    { inputs: structuredClone(PRESETS.humanoid), corner: 'red' },
    { inputs: normaliseInputs(structuredClone(PRESETS.contender)), corner: 'blue' },
  ], { seed: 1 });
  world.ear = { x: 0, z: 0, radius: 100 };
  const [robot, man] = world.fighters;
  const store = machineFxCreate();
  machineFxHear(store, { kind: 'killed', fighter: man.id }, world, 0);
  machineFxHear(store, { kind: 'severed', fighter: robot.id, joint: 'elbow', side: 'l' }, world, 0);
  machineFxHear(store, { kind: 'killed', fighter: robot.id }, world, 0.5);
  const sparks = world.sounds.slice(0, world.soundsCount).filter((event) => event.type === 'robotSpark');
  assert.deepEqual(sparks.map((event) => [event.kind, event.fighter]), [['stump', robot.id], ['death', robot.id]], 'the robot\'s two shorts, nothing of the man\'s');
  const [stump, death] = sparks.map((event) => plan(event));
  assert.equal(stump.set, 'shock');
  assert.equal(death.set, 'shock');
  assert.ok(death.trim > stump.trim && death.seconds > stump.seconds && death.rate < stump.rate, 'a death louder, longer, lower');
  assert.ok(SOUND_FAMILIES.robotSpark.params(sparks[1]).level > SOUND_FAMILIES.robotSpark.params(sparks[0]).level);
  // (The death and the cut themselves are not the shock: no double play, a robot's or a man's.)
  for (const event of [{ type: 'wound', kind: 'cut', severity: 1 }, { type: 'voice', kind: 'death', strength: 1, sex: 'male' }]) assert.notEqual(plan(event)?.set, 'shock');
});

test('a chain: a portcullis raised and a drawbridge on the heavy chain; a chained prisoner\'s shackles as he sobs and under the lash', () => {
  assert.equal(plan({ type: 'mech', kind: 'portcullis', state: 'opening' }).set, 'chain');
  assert.equal(plan({ type: 'mech', kind: 'portcullis', state: 'down' }).set, 'portcullis-chain', 'let down: its own chain into its slam');
  const bridge = plan({ type: 'mech', kind: 'drawbridge', state: 'down' });
  assert.equal(bridge.set, 'chain');
  assert.equal(bridge.extra[0].set, 'chain');
  assert.ok(bridge.extra[0].delay > 1 && bridge.synth, 'two runs, the synth\'s timber beside');
  const sob = plan({ type: 'mech', kind: 'shackles', state: 'open', strength: 0.45 });
  const wail = plan({ type: 'mech', kind: 'shackles', state: 'open', strength: 0.85 });
  assert.equal(sob.set, 'shackle');
  assert.ok(wail.trim > sob.trim && wail.seconds > sob.seconds);
  assert.equal(plan({ type: 'hit', energy: 20, striker: 'lash', covering: 'flesh', part: 'trunk', chained: true }).extra[0].set, 'shackle');
  assert.equal(plan({ type: 'hit', energy: 20, striker: 'lash', covering: 'flesh', part: 'trunk' }).extra, undefined, 'a man not chained: the lash alone');
});

test('breathing is silent through a fight with breath in hand, heard (recorded, by sex, at the voice\'s pitch) from the stamina\'s last third, louder and louder', () => {
  const at = (stamina) => exertionOf({ stamina });
  // (From the stamina's last third since 2026-11-18, a warning that he is tiring, swelling to empty and louder in the overdraft.)
  for (const stamina of [1, 0.6, 0.5, 0.36]) assert.equal(breathPlan(breathParams(at(stamina)), true, at(stamina), 'male'), null, `stamina ${stamina}: silent`);
  for (const stamina of [0.3, 0.18, 0.08, 0, -0.3]) {
    const exertion = at(stamina);
    const breath = breathParams(exertion);
    const inhale = breathPlan(breath, true, exertion, 'male', 0.9);
    const exhale = breathPlan(breath, false, exertion, 'female', 1.2);
    assert.equal(inhale.set, 'breath-male-in', `stamina ${stamina}`);
    assert.equal(exhale.set, 'breath-female-out');
    assert.equal(inhale.rate, 0.9, 'his voice\'s pitch');
    assert.ok(Math.abs(inhale.seconds - breath.inSeconds * BREATH_TAKES.length) < 1e-9 && Math.abs(exhale.seconds - breath.outSeconds * BREATH_TAKES.length) < 1e-9, 'in step with the breathing rate');
  }
  assert.ok(breathHeard(at(0)) && breathHeard(at(0.3)) && !breathHeard(at(0.5)));
  // Stronger and stronger: louder at each step down, loudest in the overdraft.
  const levels = [0.3, 0.2, 0.1, 0, -0.5].map((stamina) => breathParams(at(stamina)).level);
  for (let index = 1; index < levels.length; index += 1) assert.ok(levels[index] > levels[index - 1], `louder: ${levels}`);
});

test('the menu\'s buttons play the recorded tap (a back lower, a confirm higher with the chime under it); victory and defeat stay the synth\'s', () => {
  const click = uiSamplePlan('click', half);
  const back = uiSamplePlan('back', half);
  const confirm = uiSamplePlan('confirm', half);
  for (const kind of [click, back, confirm]) assert.equal(kind.set, 'ui-tap');
  assert.ok(back.rate < click.rate && confirm.rate > click.rate);
  assert.deepEqual(confirm.extra.map((layer) => layer.set), ['ui-chime']);
  assert.equal(uiSamplePlan('victory', half), null);
  assert.equal(uiSamplePlan('defeat', half), null);
  // Played from the bank (the take and its layers), or null to leave it to the synth until the takes load.
  const started = [];
  const node = () => ({ gain: { setValueAtTime() {}, exponentialRampToValueAtTime() {} }, connect() {}, playbackRate: { value: 1 }, start: (when) => started.push(when), stop() {} });
  const voice = { ctx: { createGain: node, createBufferSource: node }, nodes: [], live: 0, end: 0, out: {} };
  assert.ok(playPlan({ pick: () => ({ buffer: { duration: 0.8 }, offset: 0 }) }, voice, confirm, 1, 0.8) > 1);
  assert.equal(started.length, 2, 'the tap and the chime');
  assert.equal(playPlan({ pick: () => null }, voice, click, 1, 0.8), null);
});

test('the seventh batch: a bow drawn, each take in its set; the fire\'s loop among the loops', () => {
  assert.deepEqual(SAMPLE_SETS.bowdraw, ['bowdraw-1', 'bowdraw-2', 'bowdraw-3']);
  for (const name of SAMPLE_SETS.bowdraw) assert.ok(SAMPLE_FILES.includes(name) && existsSync(`${DIR}/${name}.mp3`), name);
  assert.ok(LOOP_FILES.includes('loop-fire') && existsSync(`${DIR}/loop-fire.mp3`));
});

/** A shooter (`preset`) and a man 10 m off, heard; one shot (`move`) and 2 s after it: the sound events of his. */
function oneShot(preset, move, setUp = () => {}) {
  const world = createWorld([
    { inputs: normaliseInputs(structuredClone(PRESETS[preset])), corner: 'red' },
    { inputs: normaliseInputs(structuredClone(PRESETS.contender)), corner: 'blue' },
  ], { seed: 3, arena: { halfX: 14, halfZ: 6 } });
  const [shooter, target] = world.fighters;
  placeFighter(shooter, -5, 0);
  placeFighter(target, 5, 0);
  setUp(shooter);
  world.ear = { x: 0, y: 1.6, z: 0, radius: 100 };
  advance(world, 0.3);
  const from = world.soundsCount ?? 0;
  assert.ok(throwPunch(world, shooter, move, 'body'), `${preset}: ${move} thrown`);
  const thrown = world.time;
  advance(world, 2);
  return { thrown, sounds: world.sounds.slice(from, world.soundsCount).filter((event) => event.who === shooter.id && (event.type === 'draw' || event.type === 'shot')) };
}

test('a bow\'s shot: the creak from the draw\'s start, then the release at the loose (two sounds, one action); a crossbow or a gun no creak', () => {
  // A bow, a composite bow, a yumi, a longbow.
  for (const preset of ['bow', 'steppeBow', 'tametomo', 'longbow']) {
    const { thrown, sounds } = oneShot(preset, 'loose');
    assert.deepEqual(sounds.map((event) => event.type), ['draw', 'shot'], preset);
    const [draw, shot] = sounds;
    assert.equal(shot.kind, 'bow');
    assert.ok(draw.t - thrown < 0.05, `${preset}: the creak at the draw's start (${(draw.t - thrown).toFixed(3)} s in)`);
    // The creak lasts the draw: it ends about when the release comes (the loose waits on the sights a little at most).
    assert.ok(shot.t >= draw.t + draw.seconds - 0.05 && shot.t - (draw.t + draw.seconds) < 0.25, `${preset}: drawn ${draw.seconds.toFixed(2)} s, loosed at ${(shot.t - draw.t).toFixed(2)} s`);
    const creak = plan(draw);
    assert.equal(creak.set, 'bowdraw');
    assert.ok(creak.fromEnd && Math.abs(creak.seconds - draw.seconds) < 1e-9 && Math.abs(creak.fit - draw.seconds) < 1e-9, 'fitted to the draw, ending at the loose');
    // The release as before.
    assert.equal(plan(shot).set, 'bow');
  }
  const crossbow = oneShot('crossbow', 'fireLong');
  assert.ok(crossbow.sounds.some((event) => event.type === 'shot' && event.kind === 'crossbow'), 'the crossbow shot');
  assert.ok(!crossbow.sounds.some((event) => event.type === 'draw'), 'no creak for a crossbow');
  const gun = oneShot('matchlock', 'fireLong');
  assert.ok(gun.sounds.some((event) => event.type === 'shot' && event.kind === 'matchlock'), 'the gun shot');
  assert.ok(!gun.sounds.some((event) => event.type === 'draw'), 'no creak for a gun');
});

test('a bow\'s creak is fitted to its draw: a quick draw squeezed, a slow one stretched, never past its range; it ends at the loose', () => {
  const started = [];
  const node = () => ({ gain: { setValueAtTime() {}, exponentialRampToValueAtTime() {} }, connect() {}, playbackRate: { value: 1 }, start: (when, offset) => started.push({ when, offset }), stop() {} });
  const voice = { ctx: { createGain: node, createBufferSource: node }, nodes: [], live: 0, end: 0, out: {} };
  const take = { buffer: { duration: 1.12 }, offset: 0 };
  const at = (seconds) => {
    const creak = plan({ type: 'draw', seconds });
    started.length = 0;
    const end = playSample(voice, voice.out, take, { ...creak, rate: 1 }, 10, 0.5);
    return { end, start: started[0] };
  };
  const quick = at(0.5);
  assert.ok(Math.abs(quick.end - 10.51) < 1e-9, 'it ends at the loose');
  assert.ok(Math.abs(quick.start.offset - (1.12 - 0.5 * BOW_DRAW_PLAY.stretch[1])) < 1e-9, 'squeezed as far as it goes, its last part played');
  const slow = at(1.6);
  // Stretched to its most and still short of the draw: started late, so it still ends at the loose.
  assert.ok(Math.abs(slow.end - 11.61) < 1e-9 && slow.start.when > 10, `${slow.start.when}`);
  // Not a crossbow's nor a gun's: the shot's plans are as they were.
  assert.equal(plan({ type: 'shot', kind: 'crossbow' }).set, 'crossbow');
  assert.equal(SOUND_FAMILIES.draw.sampledOnly, true, 'no synth creak: silent until the takes load');
});

test('grenades: a frag is a grenade blast with the big explosion\'s rumble under it, a flashbang the crack alone; both heard map-wide', () => {
  for (const set of ['grenade', 'flashbang', 'explosion-big', 'explosion-rumble']) assert.ok(SAMPLE_SETS[set]?.length, set);
  const frag = plan({ type: 'shot', kind: 'frag' });
  assert.equal(frag.set, 'grenade');
  assert.deepEqual(frag.extra.map((layer) => layer.set), ['explosion-rumble']);
  const flash = plan({ type: 'shot', kind: 'flashbang' });
  assert.equal(flash.set, 'flashbang');
  assert.ok(flash.seconds < 0.5 && !flash.extra, 'short, no rumble');
  assert.ok(SOUND_FAMILIES.shot.params({ kind: 'frag' }).level > 160);
});

test('armour heard as it moves: lamellar rattles with the step, plate clanks, mail jingles, leather creaks; a barded horse rattles or clanks with its forehooves and its rider\'s armour with the hoof', () => {
  const half = () => 0.5;
  const step = (armour) => samplePlan('step', { surface: 'grass', pace: 2, armour }, { mass: 85 }, half);
  const lamellar = step('lamellar');
  assert.equal(lamellar.extra[0].set, 'lamellarstep', 'a lamellar coat rattles');
  const plate = step('plate').extra[0];
  const mail = step('mail').extra[0];
  assert.equal(plate.set, 'armourstep');
  assert.equal(mail.set, 'mailstep', 'mail its own jingle');
  assert.ok(plate.trim > 1.2 && mail.trim >= 1.2, 'both raised to be heard over the step');
  assert.equal(step('leather').extra[0].set, 'lamellarstep', 'hard leather a placeholder creak');
  assert.ok(step('leather').extra[0].trim < lamellar.extra[0].trim, 'quieter than iron');
  assert.equal(step('padded').extra.length, 0, 'quilting silent');
  assert.equal(step('none').extra.length, 0);
  const hoof = (event) => samplePlan('horse', { kind: 'hoof', surface: 'grass' }, { gait: 'gallop', speed: 9, mass: 600, ...event }, half);
  assert.equal(hoof({}).extra.length, 0, 'an unarmoured horse: the hoof alone');
  assert.deepEqual(hoof({ bard: 'lamellar' }).extra.map((take) => take.set), ['lamellarstep', 'lamellarstep'], 'the plates\' rattle and their settling after it');
  assert.ok(hoof({ bard: 'lamellar' }).extra[1].within <= SHOE_PLAY.near, 'the settling near the ear only');
  assert.deepEqual(hoof({ bard: 'plate', rider: 'plate' }).extra.map((take) => take.set), ['armourstep', 'armourstep']);
  assert.ok(hoof({ bard: 'lamellar' }).extra[0].rate < lamellar.extra[0].rate * 1.1, 'the bard lower than a man\'s coat');
});

test('the man played\'s deflect plays its own recording in place of the clash (the big deflect its own), lower for heavier weapons and louder for a harder meeting; a weapon art its mortal blow', () => {
  const half = () => 0.5;
  const params = SOUND_FAMILIES.clash.params({ a: 'blade', b: 'blade', speed: 8, mass: 1.2 });
  const deflect = (event) => samplePlan('clash', params, { deflect: true, byPlayer: true, mass: 1.2, energy: 60, ...event }, half);
  assert.equal(deflect({}).set, 'deflect');
  assert.equal(deflect({ big: true }).set, 'bigdeflect');
  assert.ok(deflect({ mass: 4 }).rate < deflect({ mass: 1 }).rate, 'a heavier weapon lower');
  assert.ok(deflect({ energy: 250 }).trim > deflect({ energy: 10 }).trim, 'a harder meeting louder');
  assert.notEqual(samplePlan('clash', params, { deflect: true, mass: 1.2 }, half).set, 'deflect', 'the AI\'s deflect: the clash as before');
  assert.equal(samplePlan('mortal', SOUND_FAMILIES.mortal.params({}), {}, half).set, 'mortal');
});

test('what is on the foot shapes its step: a bare foot soft and dull, a hard heel a knock, plates a tick; all of it on stone, little on grass, next to none in water', () => {
  const step = (shoe, surface = 'stone', more = {}) => plan({ type: 'step', speed: 1.4, mass: 80, surface, armour: 'none', shoe, ...more });
  const plain = step(undefined);
  // No shoe said, the plain boot and a kind no table names: the step as it was.
  for (const shoe of ['compactBoot', 'clog']) {
    assert.deepEqual(step(shoe), plain, shoe);
    assert.deepEqual(step(shoe, 'grass'), step(undefined, 'grass'), shoe);
  }
  assert.equal(plain.lowpass, null);
  assert.deepEqual(plain.extra, []);
  // Every kind a design wears or will wear has its line (outfits.js `feet.kind`, and the seven to come).
  const feet = new Set(Object.values(OUTFITS).flatMap((spec) => (spec.designs ?? []).flatMap((design) => [design.feet?.kind, design.femaleFeet?.kind])).filter(Boolean));
  for (const kind of [...feet, 'turnshoe', 'clothBoot', 'lamellarBoot', 'kogake', 'feltBoot', 'ottomanBoot', 'lugBoot']) assert.ok(SHOE_STEPS[kind], `${kind} has no step`);
  // Soft soles: quieter, lower, dulled, shorter; the softest the most.
  for (const shoe of ['bare', 'footRags', 'tabi', 'jipsin', 'clothBoot', 'trainer']) {
    const soft = step(shoe);
    assert.ok(soft.trim < plain.trim * 0.45 && soft.rate < plain.rate && soft.lowpass <= 1500 && soft.share < plain.share, shoe);
  }
  assert.ok(step('turnshoe').trim > step('bare').trim && step('turnshoe').trim < plain.trim && step('turnshoe').lowpass > step('clothBoot').lowpass, 'a thin leather sole: a pat, between the bare foot and a boot');
  assert.ok(step('lugBoot').rate < step('trainer').rate && step('lugBoot').trim > step('trainer').trim * 1.5 && step('lugBoot').lowpass < 2000, 'a lug sole: a dull thud, lower and louder than a trainer');
  // A bare sole slaps on stone, a hard heel knocks: a take over the step, on a hard floor only.
  assert.deepEqual(step('bare').extra.map((layer) => layer.set), ['punch']);
  assert.ok(step('bare').extra[0].trim < 0.12 && step('bare').extra[0].seconds <= 0.05, 'a little slap');
  for (const shoe of ['ridingBoot', 'dressShoe']) {
    assert.deepEqual(step(shoe).extra.map((layer) => layer.set), ['step-heel'], shoe);
    assert.ok(step(shoe).trim > plain.trim, shoe);
    assert.deepEqual(step(shoe, 'grass').extra, [], `${shoe}: no knock on grass`);
  }
  assert.ok(step('dressShoe').extra[0].rate > step('ridingBoot').extra[0].rate, 'a shoe\'s small heel higher than a boot\'s');
  assert.deepEqual(step('bare', 'grass').extra, []);
  // Heels: their own take on a hard floor (the kit's `heels`), a narrow heel higher than a platform's block.
  const heels = (shoe) => step(shoe, 'stone', { heels: true });
  assert.equal(heels('heelAnkleBoot').set, 'step-heel');
  assert.ok(heels('heelAnkleBoot').rate > heels('platformShoe').rate * 1.2);
  // Plates on the foot tick: a small steel click (not the harness's step take), quiet, after the heel, on any ground he stands on.
  for (const shoe of ['sabaton', 'lamellarBoot', 'kogake']) {
    for (const surface of ['stone', 'grass']) {
      const tick = step(shoe, surface).extra.at(-1);
      assert.ok(['crossbow-latch', 'mailstep'].includes(tick.set) && tick.trim <= 0.36 && tick.seconds < 0.1 && tick.delay > 0 && tick.rate >= 0.85, `${shoe} on ${surface}`);
    }
    assert.ok(step(shoe, 'water').extra.at(-1).trim < step(shoe).extra.at(-1).trim, `${shoe}: less of it under water`);
  }
  assert.deepEqual(step('kogake').extra.map((layer) => layer.set), ['step-grass-walk', 'mailstep'], 'straw under the plates: its rustle on stone');
  // Under a harness: the clank as it was, the sabaton's tick after it, another take.
  const knight = step('sabaton', 'stone', { armour: 'plate' });
  assert.deepEqual(knight.extra.map((layer) => layer.set), ['armourstep', 'crossbow-latch']);
  assert.deepEqual(knight.extra[0], step(undefined, 'stone', { armour: 'plate' }).extra[0], 'the harness\'s clank unchanged');
  assert.ok(knight.extra[1].trim < knight.extra[0].trim / 3);
  // The ground decides how much of the shoe is heard (SHOE_GROUND): the spread from the quietest to the loudest shoe.
  const spread = (surface) => {
    const trims = Object.keys(SHOE_STEPS).map((shoe) => step(shoe, surface).trim);
    return 20 * Math.log10(Math.max(...trims) / Math.min(...trims));
  };
  assert.ok(spread('stone') > 10 && spread('grass') < 0.4 * spread('stone') && spread('mud') < 2 && spread('water') < 0.7, `${spread('stone')} ${spread('grass')} ${spread('mud')} ${spread('water')}`);
  for (const surface of Object.keys(SHOE_GROUND)) assert.ok(shoeStep('bare', surface).length <= 1 && shoeStep('lugBoot', surface).length <= 1);
  assert.equal(step('bare', 'water').lowpass, null, 'a filter left open is not made');
});

test('a shoe\'s layers are for the steps near the ear: past SHOE_PLAY.near a step is its ground take and the armour\'s, as before; a dulled take goes through one filter', () => {
  const made = { sources: 0, filters: 0 };
  const node = () => ({ gain: { setValueAtTime() {}, exponentialRampToValueAtTime() {} }, playbackRate: {}, frequency: {}, Q: {}, connect() {}, start() {}, stop() {} });
  const ctx = { createGain: node, createBufferSource: () => { made.sources += 1; return node(); }, createBiquadFilter: () => { made.filters += 1; return node(); } };
  const bank = { pick: () => ({ buffer: { duration: 0.3 }, offset: 0 }) };
  const play = (shoe, distance, armour = 'none') => {
    made.sources = 0;
    made.filters = 0;
    const event = { type: 'step', speed: 1.4, mass: 80, surface: 'stone', armour, shoe };
    const voice = { ctx, nodes: [], live: 0, end: 0, out: {}, chain: distance === null ? undefined : { distance } };
    playWithSamples(bank, voice, SOUND_FAMILIES.step, event, SOUND_FAMILIES.step.params(event), 1, 0.5);
    return { ...made };
  };
  assert.deepEqual(play(undefined, 3), { sources: 1, filters: 0 }, 'as before');
  assert.deepEqual(play('kogake', 3), { sources: 3, filters: 1 });
  assert.deepEqual(play('kogake', SHOE_PLAY.near + 1), { sources: 1, filters: 1 }, 'far: the footfall alone');
  assert.deepEqual(play('sabaton', SHOE_PLAY.near + 1, 'plate'), { sources: 2, filters: 1 }, 'far: the footfall and the harness, as before');
  assert.deepEqual(play('sabaton', 2, 'plate'), { sources: 3, filters: 1 });
  assert.deepEqual(play('ridingBoot', null), { sources: 2, filters: 0 }, 'no chain (the sound board): heard as near');
  assert.ok(SHOE_PLAY.near <= EAR.full, 'inside the circle where every step is its own voice');
});

// The sets an armour's step plays (sfx/sampled.js STEP_ARMOUR).
const ARMOUR_SETS = new Set(['armourstep', 'mailstep', 'lamellarstep']);
// A step as the log writes one for a man (log.js soundStep), and what plays of his armour with it: the armour's layers at their gain.
const stepOf = (body, surface, speed = 1.4) => ({ type: 'step', speed, mass: body.massKg, kit: body.gearKg, surface, armour: armourOf({ body }), shoe: body.gear?.cover?.feet ?? 'bare' });
const armourHeard = (event, distance = 2) => {
  const params = SOUND_FAMILIES.step.params(event);
  const step = plan(event);
  const gain = gainOfLevel(levelAtEar(params.level, distance));
  return { layers: (step?.extra ?? []).filter((layer) => ARMOUR_SETS.has(layer.set) && !(layer.within < distance)), gain, ground: step && !ARMOUR_SETS.has(step.set) ? gain * step.trim : 0, params };
};

test('every armoured outfit\'s step carries its armour: each kit\'s armour is in the table, and iron on the trunk (plate, mail, lamellar, scale) is heard with every step on every ground', () => {
  const unlisted = new Set();
  const silent = [];
  for (const [kind, outfit] of Object.entries(OUTFITS)) {
    outfit.designs.forEach((design, index) => {
      const armorKind = design.armor?.kind;
      if (armorKind && !(armorKind in ARMOUR_COVERING)) unlisted.add(armorKind);
      const body = buildBody(normaliseInputs({ ...structuredClone(PRESETS.contender), outfit: { kind, design: index }, accessories: [] }));
      const covering = coveringAt({ body }, 'trunk');
      if (!['plate', 'mail', 'lamellar', 'scale'].includes(covering)) return;
      for (const surface of ['stone', 'grass', 'earth', 'sand', 'wood']) {
        const { layers, gain } = armourHeard(stepOf(body, surface));
        if (!layers.length || layers[0].trim * gain < 0.01) silent.push(`${kind}#${index} (${armorKind}, ${covering}) on ${surface}`);
      }
    });
  }
  assert.deepEqual([...unlisted], [], 'every armour kind says what it is made of (log.js ARMOUR_COVERING)');
  assert.deepEqual(silent, [], 'an armoured man\'s step has its armour\'s take, at a gain to be heard');
  const preset = (key) => armourOf({ body: buildBody(normaliseInputs(structuredClone(PRESETS[key]))) });
  assert.equal(preset('ironPagoda'), 'lamellar');
  assert.equal(preset('nanbanLord'), 'plate', 'the nanban dō a breastplate');
  assert.equal(armourOf({ body: buildBody(normaliseInputs({ ...structuredClone(PRESETS.contender), outfit: { kind: 'ironMan', design: 0 } })) }), 'lamellar', 'the iron men\'s scale rattles');
});

test('an armour moving is heard at its own level, not the floor\'s: as loud on grass, earth and sand as on stone, over the footfall near and far, and kept by the ear past 10 m where a bare step thins out', () => {
  const pagoda = buildBody(normaliseInputs(structuredClone(PRESETS.ironPagoda)));
  const loudness = (layer, gain) => layer.trim * gain;
  for (const distance of [2, 8]) {
    const stone = armourHeard(stepOf(pagoda, 'stone'), distance);
    for (const surface of ['grass', 'earth', 'sand']) {
      const soft = armourHeard(stepOf(pagoda, surface), distance);
      assert.ok(Math.abs(loudness(soft.layers[0], soft.gain) / loudness(stone.layers[0], stone.gain) - 1) < 0.01, `the plates as loud on ${surface} as on stone at ${distance} m`);
      const bare = armourHeard({ ...stepOf(pagoda, surface), armour: 'none' }, distance);
      assert.ok(Math.abs(soft.ground / bare.ground - 1) < 0.01, `the footfall on ${surface} as it was without the armour`);
    }
  }
  const at15 = (event) => thinningKeeps(levelAtEar(SOUND_FAMILIES.step.params(event).level, 15), 15);
  assert.ok(at15(stepOf(pagoda, 'grass')), 'the iron pagoda walking on grass is heard 15 m off');
  assert.ok(!at15({ ...stepOf(pagoda, 'grass'), armour: 'none' }), 'a bare step there is not');
  const knight = buildBody(normaliseInputs(structuredClone(PRESETS.knight)));
  const walk = armourHeard(stepOf(knight, 'grass', 1.4)).layers[0];
  const run = armourHeard(stepOf(knight, 'grass', 4)).layers[0];
  const walkParams = SOUND_FAMILIES.step.params(stepOf(knight, 'grass', 1.4));
  const runParams = SOUND_FAMILIES.step.params(stepOf(knight, 'grass', 4));
  assert.ok(runParams.armourLevel > walkParams.armourLevel + 3 && run.trim > walk.trim * 0.9, 'louder running');
  // Heavier kit heavier and lower: what he carries (kg) sets the level and the pitch.
  const heavy = SOUND_FAMILIES.step.params({ ...stepOf(knight, 'stone'), kit: 33 });
  const light = SOUND_FAMILIES.step.params({ ...stepOf(knight, 'stone'), kit: 8 });
  assert.ok(heavy.armourLevel > light.armourLevel + 3);
  assert.ok(plan({ ...stepOf(knight, 'stone'), kit: 33 }).extra[0].rate < plan({ ...stepOf(knight, 'stone'), kit: 8 }).extra[0].rate);
  // A barded horse's plates and his rider's armour the same on soft ground as on hard.
  const hoof = (surface) => {
    const event = { type: 'horse', kind: 'hoof', gait: 'trot', speed: 4, mass: 600, surface, bard: 'lamellar', rider: 'lamellar' };
    const params = SOUND_FAMILIES.horse.params(event);
    return gainOfLevel(params.level) * samplePlan('horse', params, event, half).extra[0].trim;
  };
  assert.ok(Math.abs(hoof('grass') / hoof('stone') - 1) < 0.01, 'the bard as loud on grass as on stone');
});

test('a meeting on a wooden shaft is silent until its recording decodes, never the synth', () => {
  let synth = 0;
  const family = { ...SOUND_FAMILIES.clash, play: () => { synth += 1; return 0; } };
  const bank = { pick: () => null };
  playWithSamples(bank, { out: null }, family, { type: 'clash', speed: 10, a: 'blade', b: 'haft' }, SOUND_FAMILIES.clash.params({ type: 'clash', speed: 10, a: 'blade', b: 'haft' }), 0, 1);
  assert.equal(synth, 0);
  playWithSamples(bank, { out: null }, family, { type: 'clash', speed: 10, a: 'blade', b: 'blade' }, SOUND_FAMILIES.clash.params({ type: 'clash', speed: 10, a: 'blade', b: 'blade' }), 0, 1);
  assert.equal(synth, 1, 'steel on steel still has the synth until its takes load');
});

test('the wood of a weapon is its shaft, a staff, a gun\'s stock or a bow; a sword\'s grip and guard are steel', () => {
  const at = (kind, along) => weaponPart({ spec: WEAPONS[kind] }, along);
  assert.equal(at('spear', 0.5), 'haft');
  assert.equal(at('spear', 1.2), 'blade');
  assert.equal(at('staff', 0.3), 'haft');
  assert.equal(at('warhammer', 0.6), 'haft');
  assert.equal(at('flintlock', 0.6), 'haft');
  assert.equal(at('flintlock', 1.3), 'blade', 'the bayonet');
  assert.equal(at('longsword', 0.05), 'blunt');
  for (const club of ['kanabo', 'bat', 'macuahuitl']) assert.equal(at(club, WEAPONS[club].length * 0.8), 'haft', club);
});
