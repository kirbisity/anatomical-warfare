import test from 'node:test';
import assert from 'node:assert/strict';
import { PRESETS } from '../src/body.js';
import { adrenalineGain, AI, confidence, thinkAll } from '../src/ai.js';
import { advance, createWorld, WORLD } from '../src/physics.js';

test('a passive fighter never strikes back, and keeps away', () => {
  const world = createWorld([{ ...PRESETS.passive }, { ...PRESETS.contender, style: 'boxing' }], { seed: 4, arena: { halfX: 6.5, halfZ: 4.4 } });
  // How far apart while he is on his feet: keeping away is what he does standing. (Over all 20 s it took in where he lay
  // once knocked out, about 13 s in: a frame's change in an earlier rise (rising.js, 2026-12-04) had him knocked out a
  // moment later, the boxer stood over another spot and the mean fell 1.20 to 1.04 m; on his feet it was 2.30 m both times.)
  let apart = 0;
  let standing = 0;
  for (let second = 0; second < 20; second += 0.1) {
    advance(world, 0.1, (current, dt) => thinkAll(current, dt));
    const [a, b] = world.fighters;
    if (a.state !== 'up') continue;
    apart += Math.hypot(a.x[24] - b.x[24], a.x[26] - b.x[26]);
    standing += 1;
  }
  assert.equal(world.fighters[0].stats.thrown, 0);
  assert.equal(world.fighters[0].style, 'passive', 'chosen passive, he stays so');
  assert.ok(apart / standing > 1.2, `kept ${(apart / standing).toFixed(2)} m away on average on his feet`);
});

test('armour is courage: the same man is bolder in plate than in a suit', () => {
  const world = createWorld([{ ...PRESETS.contender, style: 'longsword', outfit: { kind: 'knight', design: 0 } }, { ...PRESETS.contender, style: 'longsword', outfit: { kind: 'casual', design: 0 } }, { ...PRESETS.contender, style: 'longsword' }]);
  const [knight, plain, opponent] = world.fighters;
  assert.ok(confidence(knight, opponent) > confidence(plain, opponent) + 0.2);
});

test('adrenaline surges more in a young big man than in an older, smaller woman', () => {
  const world = createWorld([{ ...PRESETS.heavy, age: 24 }, { ...PRESETS.amateur, sex: 'female', heightCm: 160, age: 55 }]);
  assert.ok(adrenalineGain(world.fighters[0]) > adrenalineGain(world.fighters[1]) * 1.4);
});

test('a body out for longer than the limit is left where it lies, unsimulated', () => {
  const world = createWorld([{ ...PRESETS.contender }, { ...PRESETS.contender }]);
  const body = world.fighters[1];
  body.state = 'out';
  body.motorScale = 0;
  advance(world, WORLD.goneSeconds + 1);
  const before = Array.from(body.x);
  body.v.fill(5);
  advance(world, 1);
  assert.deepEqual(Array.from(body.x), before);
  assert.ok(AI.panic.breakAt < 1);
});
