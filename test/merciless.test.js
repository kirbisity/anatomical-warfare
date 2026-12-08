// A merciless man (`inputs.merciless`, ai.js merciless: the Last Night's patrols, levelmode/presets.js demonOdachi and torchSamurai):
// he never kneels over a man to finish him with a knife and never holds him down; a man low before him (down, getting up, crawling) within
// reach is struck where he lies, the low strike the player has (lowstrike.js), the torch held on him setting him alight by its touch. In a
// chase he runs his man down (levelmode/awareness.js AWARE.mercilessAway): no stopping short at his reach to walk and run again, and he
// strikes on the run.

import test from 'node:test';
import assert from 'node:assert/strict';
import { AI, thinkAll } from '../src/ai.js';
import { P } from '../src/body.js';
import { advance, createWorld, placeFighter, placeOnFloor, reachOf } from '../src/physics.js';
import { slabOf } from '../src/physics/terrain.js';
import { mindState, updateAwareness } from '../src/levelmode/awareness.js';
import { levelPreset } from '../src/levelmode/presets.js';
import { createStageWorld, stageThink } from '../src/levelmode/stage.js';

const STEP = 1 / 60;

/**
 * The father lying 1.4 m before the samurai `preset` (merciless as the preset says, or as `merciless`), stepped `seconds`; what was done
 * to him. `rules`: the world's (a bout's `noPins`); `spared`: he gave himself up and was granted quarter (ai.js sparedOnFloor).
 */
function overFallen(preset, { seconds = 6, merciless, seed = 2, rules, spared = false } = {}) {
  const samurai = levelPreset(preset);
  if (merciless !== undefined) samurai.merciless = merciless;
  const world = createWorld([{ inputs: levelPreset('pyFather'), corner: 'red' }, { inputs: samurai, corner: 'blue' }], { seed });
  world.armed = true;
  if (rules) world.rules = rules;
  const [me, him] = world.fighters;
  if (spared) {
    me.yielded = true;
    me.spared = true;
  }
  placeFighter(him, me.root[0] + 1.4, me.root[1]);
  const step = (span) => advance(world, span, (w, dt) => thinkAll(w, dt, new Set([0])));
  me.state = 'down';
  me.downTimer = 60;
  me.knockdowns = 1;
  const t0 = world.time;
  const low = [];
  let alightBy = null;
  for (let t = 0; t < seconds; t += STEP) {
    // (Kept on the floor: the rise is not what is tested.)
    if (me.state !== 'out') me.state = 'down';
    step(STEP);
    alightBy ??= me.burning?.by ?? null;
  }
  const mine = world.events.filter((event) => event.time >= t0 && event.attacker === him.id);
  for (const event of mine) if (event.kind === 'landed' && event.defender === me.id) low.push(event.punch);
  return { world, me, him, low, alightBy, finishers: mine.filter((event) => event.kind === 'finisher').length, pins: mine.filter((event) => event.kind === 'pinning').length };
}

test('the night\'s samurai are merciless; the rest of the cast is not', () => {
  assert.equal(levelPreset('demonOdachi').merciless, true);
  assert.equal(levelPreset('torchSamurai').merciless, true);
  assert.ok(!levelPreset('noname').merciless);
  assert.ok(!levelPreset('dunnottarGuard').merciless);
});

test('a merciless samurai never kneels with a knife over a man lying before him, nor holds him down: he cuts him where he lies', () => {
  const { low, finishers, pins, him } = overFallen('demonOdachi');
  assert.equal(finishers, 0, 'no finisher');
  assert.equal(pins, 0, 'no pin');
  assert.ok(low.length >= 1, `struck where he lies: ${low.join(' ')}`);
  assert.ok(low.every((move) => ['shomen', 'kesagiri', 'yokogiri', 'kiriage', 'tsuki'].includes(move)), `with the ōdachi: ${low.join(' ')}`);
  assert.ok(him.weapon?.held && him.weapon.spec.name !== 'knife', 'the ōdachi still in his hands');
  // (The same man not merciless kneels and finishes him, as before.)
  const before = overFallen('demonOdachi', { merciless: false });
  assert.ok(before.finishers >= 1, 'not merciless: the finisher');
});

test('a stage whose rules spare a man on the floor holds a merciless man too: not under `noPins`, and not a man spared', () => {
  assert.deepEqual(overFallen('demonOdachi', { seconds: 4, rules: { noPins: true } }).low, [], 'a bout of rules');
  assert.deepEqual(overFallen('demonOdachi', { seconds: 4, spared: true }).low, [], 'quarter granted');
});

test('the merciless torch-bearer thrusts his torch at a man down, and its touch sets him alight', () => {
  const { low, alightBy, finishers, pins, him } = overFallen('torchSamurai', { seconds: 5 });
  assert.equal(finishers + pins, 0);
  assert.ok(low.includes('torchThrust'), `the torch at him: ${low.join(' ')}`);
  assert.equal(alightBy, him.id, 'alight from his torch');
});

/** A flat field, the father at the origin, the samurai `preset` at (x, 0) facing him; the night's sight by stance. */
function field(preset, x) {
  const spawns = [{ id: 'g', preset, role: 'enemy', tier: 2, post: [x, 0, 0], facing: Math.PI }];
  const section = { id: 'a', name: 'A', bounds: [{ at: [0, 0], size: [400, 400] }], terrain: [slabOf([0, 0], [400, 400], 0, { id: 'floor' })], portals: [], spawns, items: [], levers: [], gates: [], ladders: [] };
  const stage = { id: 'field', title: 'Field', sea: -8, start: { section: 'a', at: [0, 0, 0], facing: 0 }, sections: [section], aware: { sightByStance: { run: 14, walk: 10, still: 5, crawl: 2 }, sprintUnseen: false } };
  return createStageWorld(stage, levelPreset('pyFather'), { seed: 7 });
}

const guardOf = (world) => world.fighters.find((fighter) => fighter.spawn?.id === 'g');

/** The father held moving at [vx, vz] (no physics) while the watch steps `seconds`. */
function hold(world, seconds, velocity) {
  const me = world.fighters[0];
  for (let t = 0; t < seconds - 1e-9; t += 0.05) {
    world.time += 0.05;
    me.rootVelocity[0] = velocity[0];
    me.rootVelocity[1] = velocity[1];
    me.runMode = Math.hypot(...velocity) > 2;
    updateAwareness(world);
  }
}

test('a merciless chaser within his reach of a man running from him runs on (no stopping short); of a man who stands, the fight has him', () => {
  const world = field('demonOdachi', 10);
  hold(world, 0.6, [-2.7, 0]);
  const guard = guardOf(world);
  const me = world.fighters[0];
  assert.equal(mindState(world, guard.id), 'charge');
  const into = reachOf(guard) * AI.chargeInto;
  placeOnFloor(me, guard.x[P.pelvis * 3] - into * 0.8, guard.x[P.pelvis * 3 + 2], 0, 0);
  hold(world, 0.4, [-2.7, 0]);
  assert.equal(mindState(world, guard.id), 'charge', 'running from him within his reach: still the run');
  assert.equal(guard.runMode, true);
  hold(world, 0.4, [0, 0]);
  assert.equal(mindState(world, guard.id), 'aggro', 'standing: the fight');
  // Off again out of his reach, getting away: at once, not past the margin. (The blow he struck on the run back: no physics here.)
  guard.punch = null;
  placeOnFloor(me, guard.x[P.pelvis * 3] - into * 1.2, guard.x[P.pelvis * 3 + 2], 0, 0);
  hold(world, 0.4, [-2.7, 0]);
  assert.equal(mindState(world, guard.id), 'charge');
});

test('the physics: the merciless samurai runs the fleeing father down without a stop at his reach, and strikes on the run', () => {
  const world = field('demonOdachi', 9);
  const me = world.fighters[0];
  const guard = guardOf(world);
  let toggles = 0;
  let offWhileUp = false;
  let wasRunning = false;
  let runStrike = null;
  let landed = null;
  const think = (current, dt) => {
    thinkAll(current, dt, new Set([0]));
    // (Flat out away from him, as control.js steers a run, while on his feet.)
    me.goTo = [me.x[P.pelvis * 3] - 3, 0, me.x[P.pelvis * 3 + 2]];
    me.move = 1;
    me.running = true;
    me.runMode = me.state === 'up';
    me.walking = true;
  };
  const t0 = world.time;
  let cursor = world.events.length;
  // (On until he is off his feet: a stop at the reach came after the first blow, with the father running on from it.)
  for (let t = 0; t < 12 && me.state === 'up'; t += STEP) {
    advance(world, STEP, (current, dt) => stageThink(current, dt, think));
    const running = Boolean(guard.runMode);
    if (wasRunning && !running) offWhileUp = me.state === 'up' && guard.state === 'up';
    if (!wasRunning && running && offWhileUp) toggles += 1;
    wasRunning = running;
    if (guard.punch && guard.runMode && runStrike === null) runStrike = guard.punch.name ?? true;
    for (; cursor < world.events.length; cursor += 1) {
      const event = world.events[cursor];
      if (event.kind === 'landed' && event.attacker === guard.id && event.defender === me.id) landed ??= world.time - t0;
    }
  }
  assert.equal(toggles, 0, 'no run, walk and run again');
  assert.ok(runStrike, 'a blow begun in his run');
  assert.ok(landed !== null && landed < 9, `landed at ${landed}`);
});
