// A torch carried lit (weapons.js torch; physics/flame.js FLAME.torch, searClothes): its flames set cloth alight by touch, in about a
// second held on it, a lacquered harness only after some twenty; a brief touch cools off; what follows is the flamethrower's own
// burning (igniteMan), smothered by rolling in snow; the torch-bearers of the Last Night carry one, never sear their own kit on their
// rounds, and one who sees the civilian runs him down and sets him alight.

import test from 'node:test';
import assert from 'node:assert/strict';
import { thinkAll } from '../src/ai.js';
import { P } from '../src/body.js';
import { directFighter, newOrders, toggleCrawl } from '../src/control.js';
import { lightAt } from '../src/levelmode/awareness.js';
import { createLevelWorld, levelThink } from '../src/levelmode/level.js';
import { levelPreset } from '../src/levelmode/presets.js';
import { updateStage } from '../src/levelmode/stage.js';
import { NIGHT_CAST, PYONGYANG_NIGHT } from '../src/levelmode/stages/pyongyang-night.js';
import { STYLES } from '../src/moves.js';
import { advance, createWorld, placeOnFloor } from '../src/physics.js';
import { FLAME, litTorch, stepFlame, torchFire, torchFlameHeight } from '../src/physics/flame.js';
import { floorAt } from '../src/physics/terrain.js';
import { WEAPONS } from '../src/weapons.js';

const STEP = 1 / 60;
const fire = { base: [0, 0, 0], tip: [0, 0, 0], top: [0, 0, 0] };

/** Move a man whole (every particle) so that his trunk's middle is at `at`. */
function trunkTo(man, at) {
  const middle = [0, 1, 2].map((axis) => (man.x[P.pelvis * 3 + axis] + man.x[P.neck * 3 + axis]) / 2);
  for (let index = 0; index < man.x.length; index += 3) for (let axis = 0; axis < 3; axis += 1) man.x[index + axis] += at[axis] - middle[axis];
}

/** A torch-bearer and a man, his trunk held in the torch's burning head; only the fire stepped (nothing moves). */
function held(other) {
  const world = createWorld([levelPreset('torchSamurai'), levelPreset(other)], { seed: 3 });
  const [bearer, man] = world.fighters;
  torchFire(bearer, litTorch(bearer, true), fire);
  trunkTo(man, [(fire.base[0] + fire.tip[0]) / 2, (fire.base[1] + fire.tip[1]) / 2 - 0.05, (fire.base[2] + fire.tip[2]) / 2]);
  return { world, bearer, man };
}

/** Seconds of the fire stepped until he is alight (Infinity past `most`). */
function untilAlight(world, man, most) {
  for (let t = 0; t < most; t += STEP) {
    stepFlame(world, STEP);
    if (man.burning) return t;
  }
  return Infinity;
}

test('the torch: a pitch-pine stave of 0.65 m, its head lit; carried in the left hand by the torch-bearer, the katana in the right', () => {
  const torch = WEAPONS.torch;
  assert.ok(Math.abs(torch.length + torch.handle - 0.65) < 0.051, 'about 60-70 cm');
  assert.ok(torch.torch.head > 0.1 && Math.abs(torch.strikeFrom - (torch.length - torch.torch.head)) < 1e-9, 'only the head strikes');
  // (Heskestad's height for a ~5 kW fire on a 7 cm head.)
  assert.ok(Math.abs(torchFlameHeight(torch) - 0.376) < 0.01, `${torchFlameHeight(torch)}`);
  const world = createWorld([levelPreset('torchSamurai'), levelPreset('pyFather')], { seed: 1 });
  const bearer = world.fighters[0];
  assert.equal(STYLES[bearer.style].weapon, 'katana');
  assert.equal(bearer.weapon.kind, 'katana');
  assert.equal(litTorch(bearer, true)?.kind, 'torch');
  assert.equal(litTorch(bearer, true).main, 'l');
  assert.equal(world.flame?.torches, true, 'a world with a lit torch steps its touch');
  assert.equal(createWorld([levelPreset('demonOdachi'), levelPreset('pyFather')], { seed: 1 }).flame, undefined, 'and one without has no fire');
});

test('held on cloth, its flames catch it in about a second (as a small flame catches light cotton); on a lacquered harness, only after some twenty', () => {
  const cloth = held('pyFather');
  const caught = untilAlight(cloth.world, cloth.man, 5);
  assert.ok(caught > 0.6 && caught < 1.4, `cloth caught at ${caught.toFixed(2)} s`);
  assert.ok(cloth.man.burning.clothes > 0 && cloth.man.burning.fuel === 0, 'his clothes, as from a patch underfoot: no fuel on him');
  assert.equal(cloth.man.burning.by, cloth.bearer.id);
  const shell = held('torchSamurai');
  const lacquer = untilAlight(shell.world, shell.man, 60);
  assert.ok(lacquer > 15 && lacquer < 40, `the harness caught at ${lacquer.toFixed(1)} s`);
});

test('a brief touch does not set it alight, and it cools off between touches', () => {
  const { world, man } = held('pyFather');
  for (let t = 0; t < 0.4; t += STEP) stepFlame(world, STEP);
  assert.equal(man.burning, undefined);
  const warm = Math.max(...Object.values(man.seared).map((part) => part.rise));
  assert.ok(warm > 60, `${warm.toFixed(0)} K over the air`);
  trunkTo(man, [man.x[P.pelvis * 3] + 3, man.x[P.pelvis * 3 + 1] + 0.3, man.x[P.pelvis * 3 + 2]]);
  for (let t = 0; t < 4; t += STEP) stepFlame(world, STEP);
  const cooled = Math.max(0, ...Object.values(man.seared ?? {}).map((part) => part.rise));
  assert.ok(cooled < warm * 0.6, `${cooled.toFixed(0)} K after 4 s apart`);
});

/** The night, the player put in the market street before its torch-bearer, both awake and the rest asleep; `orders` his. */
function night(who, seed) {
  const world = createLevelWorld(PYONGYANG_NIGHT, levelPreset(NIGHT_CAST[who]), { seed });
  const me = world.fighters[0];
  const bearer = world.fighters.find((fighter) => fighter.spawn?.id === 'street');
  const terrain = world.arena.terrain;
  placeOnFloor(me, 62, 67, floorAt(terrain, 62, 67, 3), -Math.PI / 2);
  placeOnFloor(bearer, 62, 58, floorAt(terrain, 62, 58, 3), -Math.PI / 2);
  const others = world.fighters.filter((fighter) => fighter !== me && fighter !== bearer);
  const orders = newOrders();
  const step = (current, dt) => {
    updateStage(current);
    for (const fighter of others) fighter.dormant = true;
    bearer.dormant = false;
    levelThink(current, dt);
    thinkAll(current, dt, new Set([0]));
    directFighter(current, me, orders, dt);
  };
  return { world, me, bearer, orders, step };
}

test('alight in the snow: his clothes burn their 4 s on his feet; dropped and rolling (Crawl), the snow smothers them in a fraction of that', () => {
  const smothered = (roll) => {
    const { world, me, bearer, orders } = night('father', 7);
    // (Set alight as the torch does it, its head held on him where he stands in the snow of the street: the torch-bearer moved whole so
    // that it is; then gone.)
    placeOnFloor(me, 50, 80, floorAt(world.arena.terrain, 50, 80, 3), 0);
    bearer.dormant = false;
    torchFire(bearer, litTorch(bearer, true), fire);
    const trunk = [0, 1, 2].map((axis) => (me.x[P.pelvis * 3 + axis] + me.x[P.neck * 3 + axis]) / 2);
    const shift = [0, 1, 2].map((axis) => trunk[axis] - (fire.base[axis] + fire.tip[axis]) / 2);
    for (let index = 0; index < bearer.x.length; index += 3) for (let axis = 0; axis < 3; axis += 1) bearer.x[index + axis] += shift[axis];
    // (Whether he drops and rolls of himself as he catches is a draw (physics/flame.js catchAlight, FLAME.man.rollShare): held to the run
    // here, so that the burn on his feet is measured whatever the night's random stream, which every man added to the night moves.)
    const random = world.random;
    world.random = () => 1;
    untilAlight(world, me, 3);
    world.random = random;
    assert.ok(me.burning, 'alight');
    assert.equal(me.state, 'up');
    world.flame.torches = false;
    if (roll) assert.equal(toggleCrawl(world, me, orders), true, 'Crawl drops him to roll');
    let t = 0;
    for (; t < 8 && me.burning; t += STEP) advance(world, STEP, (current, dt) => {
      bearer.dormant = true;
      levelThink(current, dt);
    });
    return t;
  };
  const standing = smothered(false);
  const rolling = smothered(true);
  assert.ok(standing > 3.5 && standing < 4.5, `on his feet ${standing.toFixed(2)} s`);
  assert.ok(rolling < standing / 3, `rolling in the snow ${rolling.toFixed(2)} s`);
});

test('on their rounds the torch-bearers\' own flames never touch their kit', () => {
  const world = createLevelWorld(PYONGYANG_NIGHT, levelPreset(NIGHT_CAST.father), { seed: PYONGYANG_NIGHT.seed });
  const bearers = world.fighters.filter((fighter) => litTorch(fighter, true));
  assert.equal(bearers.length, 3);
  advance(world, 40, (current, dt) => {
    updateStage(current);
    for (const fighter of bearers) fighter.dormant = false;
    levelThink(current, dt);
    thinkAll(current, dt, new Set([0]));
  });
  for (const fighter of bearers) {
    assert.equal(fighter.burning, undefined, fighter.spawn.id);
    assert.equal(fighter.seared, undefined, `${fighter.spawn.id}: ${JSON.stringify(fighter.seared)}`);
  }
});

test('the night: a torch-bearer who sees the civilian runs him down, presses the torch into him and sets him alight; he screams', () => {
  const { world, me, bearer, orders, step } = night('father', 1002);
  const t0 = world.time;
  let charged = false;
  let pressed = 0;
  let alight = null;
  let screamed = false;
  let cursor = world.events.length;
  while (world.time - t0 < 30 && me.state !== 'out' && alight === null) {
    // (Away from him down the street, flat out.)
    orders.keyStick = { dir: [0, 1], amount: 1 };
    advance(world, STEP, step);
    charged ||= bearer.runMode === true;
    screamed ||= Boolean(me.screaming);
    for (; cursor < world.events.length; cursor += 1) {
      const event = world.events[cursor];
      if (event.kind === 'landed' && event.attacker === bearer.id && event.defender === 0 && event.punch === 'torchThrust') pressed += 1;
      if (event.kind === 'alight' && event.fighter === 0) alight = world.time - t0;
    }
  }
  assert.ok(charged, 'he ran at him');
  assert.ok(pressed >= 1, 'the torch pressed into him');
  assert.notEqual(alight, null, 'alight');
  assert.equal(me.burning.by, bearer.id);
  assert.ok(screamed, 'he screamed in flight');
  assert.ok(FLAME.man.cryEvery > 0);
});

test('a torch-bearer carries its light: the watch reads a man near him as lit (awareness.js lightAt), and none once it is out', () => {
  const { world, bearer, step } = night('father', 9);
  advance(world, STEP, step);
  assert.deepEqual(bearer.carriesLight, { kind: 'torch', hand: 'lHand' });
  const [x, y, z] = [bearer.x[P.lHand * 3], bearer.x[P.lHand * 3 + 1], bearer.x[P.lHand * 3 + 2]];
  assert.ok(lightAt(world, x + 4, y - 0.5, z) > 0.4, 'lit 4 m off');
  assert.equal(lightAt(world, x + 9, y, z), 0, 'dark 9 m off');
  litTorch(bearer, true).lit = false;
  advance(world, STEP, step);
  assert.equal(bearer.carriesLight, undefined);
  assert.equal(lightAt(world, x + 1, y, z), 0);
});
