// Golden data for the march (B5s; the lead and review-b5s.md 6, 2026-12-12: pinned against a JS recording, values by bits, not a hand
// number): node unity/Tools~/golden/march.mjs
// command.js:828 marchOn moves a march's offset each tick (keepOrders, ai.js:999): To me toward where the formation should stand to him,
// min(the distance short, (beyond runFrom 6 m: run 2.4, else rallyWalk 1.3 m/s) x the dressing x dt) (:848); Advance along its heading at
// advance x dressing x dt till its front is within chargeAt, then a charge (:857-865, becomeCharge :911); Fall back against its heading at
// fallBack x dressing x dt unless a man's way back is shut (:867-869). Each run is on test/command.test.js:16 legion() (12 a side, seed 3,
// SCENARIOS.legion's own arena and formation), made fresh:
// - rally: :56 'To me with a formation''s run: To me, 2 s of him standing (tools/orders.js runOrders), 6 s of him walking across the field
//   (the test's walkPlayer, yaw -PI/2): the walk inside runFrom, where rallyWalk acts;
// - advance: Advance, 6 s standing (the march, and the charge it becomes once the fronts are near);
// - fallback: :118 'Fall back''s run: Fall back, 7 s standing.
// Each tick, at the end of the tick's callback (after thinkAll), the side's standing order's kind and serial, its offset (none: null), the
// march this tick (Math.hypot of the offset's change), the distance still short of him (To me), and the formation's anchor, by bits.
// Each run must reach the pace it pins (a tick that moves the offset at that pace's branch), else the script throws.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { f64, load, writeGolden } from './run.mjs';

const { P } = await load('src/body.js');
const { advance, createWorld, seededRandom } = await load('src/physics.js');
const { legionSides, SCENARIOS } = await load('src/scenarios.js');
const { thinkAll } = await load('src/ai.js');
const { COMMAND, giveOrder } = await load('src/command.js');

const count = 12;
const seed = 3;
const spec = COMMAND.march;

/** test/command.test.js:16 legion(count, seed), as the test makes it. */
function legion() {
  const sides = legionSides(seededRandom(seed), count);
  const level = SCENARIOS.legion;
  const world = createWorld([...sides.red.map((inputs) => ({ inputs, corner: 'red' })), ...sides.blue.map((inputs) => ({ inputs, corner: 'blue' }))], { seed, arena: level.arena, formation: level.formation });
  const player = world.fighters.find((fighter) => fighter.corner === 'red');
  return { world, player };
}

function run(kind, legs) {
  const { world, player } = legion();
  const players = new Set([player.id]);
  const given = giveOrder(world, player, kind);
  if (given.kind !== kind || !given.offset) throw new Error(`${kind} on legion(): not a march`);
  const ticks = [];
  let last = [...given.offset];
  let paced = 0;
  const record = (phase) => {
    const command = world.commands.red;
    const offset = command.offset ?? null;
    const walked = offset && last ? Math.hypot(offset[0] - last[0], offset[1] - last[1]) : null;
    const him = [player.x[P.pelvis * 3], player.x[P.pelvis * 3 + 2]];
    const short = command.kind === 'rally' && offset ? Math.hypot(him[0] - command.ref[0] - offset[0], him[1] - command.ref[1] - offset[1]) : null;
    const anchor = world.formations.red.anchor;
    if (walked > 0 && (kind !== 'rally' || short <= spec.runFrom)) paced++;
    ticks.push({
      phase,
      kind: command.kind,
      serial: command.serial,
      offset: offset ? [f64(offset[0]), f64(offset[1])] : null,
      walked: walked === null ? null : f64(walked),
      short: short === null ? null : f64(short),
      anchor: [f64(anchor[0]), f64(anchor[1])],
    });
    last = offset ? [...offset] : null;
  };
  for (const [phase, seconds] of legs) {
    advance(world, seconds, (current, dt) => {
      thinkAll(current, dt, players);
      if (phase === 'walk') {
        // test/command.test.js:44 walkPlayer(world, player, -Math.PI / 2, seconds).
        player.yaw = -Math.PI / 2;
        player.move = 1;
        player.strafe = 0;
        player.running = false;
      } else {
        // tools/orders.js runOrders(world, player, seconds).
        player.move = 0;
        player.strafe = 0;
      }
      record(phase);
    });
  }
  if (paced === 0) throw new Error(`${kind}: no tick moved the offset at its pace`);
  const kinds = [...new Set(ticks.map((tick) => tick.kind))];
  console.log(`${kind}: ${ticks.length} ticks, ${paced} moved at its pace; kinds ${kinds.join(' -> ')}`);
  return { kind, legs: legs.map(([phase, seconds]) => ({ phase, seconds })), ticks };
}

const runs = [
  run('rally', [['stand', 2], ['walk', 6]]),
  run('advance', [['stand', 6]]),
  run('fallback', [['stand', 7]]),
];
writeGolden('march', {
  count,
  seed,
  rallyWalk: f64(spec.rallyWalk),
  run: f64(spec.run),
  runFrom: f64(spec.runFrom),
  advance: f64(spec.advance),
  fallBack: f64(spec.fallBack),
  runs,
});
