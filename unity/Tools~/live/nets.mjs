// The retiarius's net, its golden (slice V3b): what the look packet says of the nets over the Colosseum flagship's bout, and the page's cloth run
// through a set scene, for the Unity port of netcloth.js (Assets/Hacs/Viewer/Showcase/Fx/Net) to be held to.
//
//   node unity/Tools~/live/nets.mjs            writes Assets/Hacs/Viewer/Showcase/Tests/Golden/duel-colosseum-nets.json
//   node unity/Tools~/live/nets.mjs --check    makes it again and compares the bytes (exit 1 if they differ)
//
// `said`: duel-colosseum seed 152 stepped 1140 steps as livesim.mjs steps it, and after each step look.mjs lookNets and lookBodies, kept where they
// changed (what the sidecar sends in the look packet, 0x8e). The page's own code decides when a net is held, thrown, on a man and on the sand, and where.
// `cloth`: netcloth.js itself (the page's module, nothing copied) hung from the retiarius's hand, thrown at the murmillo, fouled on him, shed and left to
// lie, the men standing as the bout's world is made; every knot at five moments, in full doubles. The men's points and capsules it fell on are in the file.

import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { lookBodies, lookNets } from './look.mjs';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..', '..');
const GOLDEN = join(ROOT, 'unity', 'Assets', 'Hacs', 'Viewer', 'Showcase', 'Tests', 'Golden', 'duel-colosseum-nets.json');
const src = (path) => pathToFileURL(join(ROOT, 'src', path)).href;

const BOUT = { fight: 'duel-colosseum', seed: 152, steps: 1140, entries: ['murmillo', 'retiarius'], place: 'colosseum' };

async function make() {
  const sim = await import(src('sim.js'));
  const cases = await import(pathToFileURL(join(ROOT, 'tools', 'simcases.js')).href);
  const { judgeBattle } = await import(src('battleend.js'));
  const { newOrders } = await import(src('control.js'));
  const { P } = await import(src('body.js'));
  const { capsules } = await import(src('physics.js'));
  const { NET } = await import(src('weapons.js'));
  const cloths = await import(src('netcloth.js'));

  const setup = {
    mode: 'sandbox', scenario: null, muster: null,
    entries: BOUT.entries.map((name, index) => ({ inputs: structuredClone(cases.WARRIOR.get(name)), corner: index ? 'blue' : 'red' })),
    seed: BOUT.seed, place: BOUT.place, general: null, battleMode: false, simQuality: 'high',
  };

  // ---- the cloth, in a set scene (the men as the world is made: they stand still)
  const still = sim.createSim(structuredClone(setup));
  const [murmillo, retiarius] = still.fighters;
  const cloth = cloths.makeCloth(cloths.ROPE_NET);
  const dt = 1 / 60;
  const moments = [];
  const keep = (name) => moments.push({ name, still: cloth.still, tangled: cloth.tangled ? [...cloth.tangled.knots.keys()] : null, x: [...cloth.x] });
  const hand = cloths.holdingHand(retiarius);
  cloths.layCloth(cloth, hand, { hang: true });
  cloths.pinCloth(cloth, hand);
  for (let step = 0; step < 90; step += 1) cloths.stepCloth(cloth, dt, still.fighters);
  keep('hung 90 steps from the hand');
  // (arenaview.js updateNets, a net new in the air: opened from the bundle, the pin let go, steered to the physics' net)
  const point = (fighter, p) => [fighter.x[p * 3], fighter.x[p * 3 + 1], fighter.x[p * 3 + 2]];
  const lerp = (a, b, t) => a.map((value, axis) => value + (b[axis] - value) * t);
  const aim = lerp(point(murmillo, P.neck), point(murmillo, P.pelvis), 0.35);
  const flight = 20;
  const velocity = aim.map((value, axis) => (value - hand[axis]) / (flight * dt));
  cloths.layCloth(cloth, hand, { gather: 0.22, velocity, spread: (NET.radius * (1 - 0.22)) / NET.open, yaw: 1.3, dt });
  cloths.pinCloth(cloth, null);
  for (let step = 1; step <= flight; step += 1) {
    cloths.steerCloth(cloth, hand.map((value, axis) => value + velocity[axis] * dt * step), dt, 0.06);
    cloths.stepCloth(cloth, dt, still.fighters);
  }
  keep(`thrown, ${flight} steps in the air`);
  cloths.tangleCloth(cloth, murmillo);
  const on = lerp(point(murmillo, P.neck), point(murmillo, P.pelvis), 0.4);
  for (let step = 0; step < 120; step += 1) {
    if (cloth.tangled.knots.size === 0) cloths.steerCloth(cloth, [on[0], on[1] + 0.35, on[2]], dt, 0.12);
    cloths.stepCloth(cloth, dt, still.fighters);
  }
  keep('fouled on the murmillo, 120 steps');
  cloths.shedCloth(cloth, murmillo);
  for (let step = 0; step < 45; step += 1) cloths.stepCloth(cloth, dt, still.fighters);
  keep('shed, 45 steps');
  for (let step = 0; step < 400; step += 1) cloths.stepCloth(cloth, dt, still.fighters);
  keep('lying, 400 steps more');
  const scene = {
    design: cloths.ROPE_NET, radius: NET.radius, knots: cloth.count, cords: cloth.woven.cords.length, rim: cloth.woven.rim.length, middle: cloths.middleKnot(cloth),
    hand, velocity, on,
    men: still.fighters.map((fighter) => ({
      id: fighter.id, x: [...fighter.x].slice(0, 45),
      capsules: capsules(fighter).map((capsule) => ({ key: capsule.key, a: capsule.a, b: capsule.b, share: capsule.bLength ?? 0, radius: capsule.radius })),
    })),
    moments,
  };

  // ---- the bout, as the sidecar says it
  const world = sim.createSim(structuredClone(setup));
  const command = Object.assign(sim.newCommand(), { mode: setup.mode });
  const orders = newOrders();
  const said = [];
  let bodies = null;
  let last = 'null';
  let lastBodies = 'null';
  const bodiesSaid = [];
  for (let step = 1; step <= BOUT.steps; step += 1) {
    sim.stepSim(world, command, orders);
    if (!world.stage) judgeBattle(world);
    const nets = JSON.stringify(lookNets(world));
    if (nets !== last) said.push({ step, ...JSON.parse(nets) });
    last = nets;
    const now = JSON.stringify(lookBodies(world));
    if (now !== lastBodies) { bodiesSaid.push(step); bodies ??= JSON.parse(now); }
    lastBodies = now;
  }
  const events = world.events.filter((event) => ['netCast', 'netted', 'freed'].includes(event.kind)).map((event) => ({ kind: event.kind, step: Math.round(event.time * 60), fighter: event.fighter }));
  const states = {};
  for (let index = 0; index < said.length; index += 1) {
    const until = index + 1 < said.length ? said[index + 1].step : BOUT.steps + 1;
    const key = said[index].nets.length ? said[index].nets.map((net) => net.state).join('+') : said[index].held.length ? 'held' : 'none';
    states[key] = (states[key] ?? 0) + until - said[index].step;
  }
  return {
    about: 'The retiarius\'s net (slice V3b): unity/Tools~/live/nets.mjs. `said`: the look packet\'s nets over the bout, where they changed. `cloth`: src/netcloth.js through a set scene, every knot.',
    fight: BOUT.fight, seed: BOUT.seed, steps: BOUT.steps, hash: sim.worldHash(world).toString(16).padStart(8, '0'),
    events, stepsIn: states, bodiesSaidAt: bodiesSaid, bodies, said, cloth: scene,
  };
}

const text = `${JSON.stringify(await make())}\n`;
if (process.argv.includes('--check')) {
  // (a checkout may give the file CRLF line ends: the text is compared, not its line ends)
  const same = readFileSync(GOLDEN, 'utf8').replace(/\r\n/g, '\n') === text;
  console.log(`nets: ${same ? 'EQUAL' : 'DIFFERENT'} (${text.length} bytes) ${GOLDEN}`);
  process.exit(same ? 0 : 1);
}
writeFileSync(GOLDEN, text);
const made = JSON.parse(text);
console.log(`nets: wrote ${text.length} bytes; hash ${made.hash}; ${made.said.length} changes; steps in each state ${JSON.stringify(made.stepsIn)}; events ${JSON.stringify(made.events)}; cloth ${made.cloth.knots} knots, ${made.cloth.cords} cords, ${made.cloth.rim} rim`);
for (const moment of made.cloth.moments) console.log(`  ${moment.name}: still ${moment.still.toFixed(3)}, fouled knots ${moment.tangled ? moment.tangled.length : '-'}, lowest ${Math.min(...moment.x.filter((_, i) => i % 3 === 1)).toFixed(3)}, highest ${Math.max(...moment.x.filter((_, i) => i % 3 === 1)).toFixed(3)}`);
