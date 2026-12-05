// The fights the census and the step dumps run: the oracle corpus' setups (tools/oracle.js MATRIX, PAIRS, STAFF_SMASH, BATTLES and
// runJob :124-195, one seed each), the source's own snapshot cases (tools/snapshot.js: the 2v2, custom100), every level of
// scenarios.js as scenarioWorld builds it, and an animal against a robot (E1). Every setup is the
// source's own (tools/simcases.js); the drivers are runJob's, copied so the world stays in hand. The source is imported only
// after the probe hooks are registered (dynamic imports), so the modules are the hooked ones.

export async function loadSource() {
  const physics = await import('../../../src/physics.js');
  const ai = await import('../../../src/ai.js');
  const cases = await import('../../../tools/simcases.js');
  const tableduel = await import('../../../src/tableduel.js');
  const snapshot = await import('../../../src/simsnapshot.js');
  const sim = await import('../../../src/sim.js');
  const oracle = await import('../../../tools/oracle.js');
  const scenarios = await import('../../../src/scenarios.js');
  return {
    ...physics, thinkAll: ai.thinkAll, cases, TABLE_DUEL: tableduel.TABLE_DUEL, snapshotWorld: snapshot.snapshotWorld, restoreWorld: snapshot.restoreWorld, worldHash: sim.worldHash, oracle,
    SCENARIOS: scenarios.SCENARIOS, scenarioWorld: scenarios.scenarioWorld,
  };
}

const DT = 1 / 60;

/** tools/oracle.js:131-133 fightOut: whole seconds of advance with the think, until a winner. */
function fightOut(S, world, seconds) {
  for (let second = 0; second < seconds && !S.boutWinner(world); second += 1) S.advance(world, 1, (current, dt) => S.thinkAll(current, dt));
}

/** Steps of think then step (tools/snapshot.js fight, tools/oracle.js battle loop :184-190), `steps` of them or to a winner. */
function stepOut(S, world, steps) {
  for (let index = 0; index < steps && !S.boutWinner(world); index += 1) {
    S.thinkAll(world, DT);
    S.step(world, DT);
  }
}

/** The corpus: { key, make(S) -> world, drive(S, world) }. `seconds`/`steps` as the oracle fights them unless `short`. */
export function corpus(S) {
  const { MATRIX, PAIRS, STAFF_SMASH, BATTLES } = S.oracle;
  const fights = [];
  const seed = 1;
  for (const weapon of MATRIX.weapons) {
    for (const armour of MATRIX.armours) {
      const mine = { style: weapon, outfit: armour };
      const theirs = { style: MATRIX.foe, outfit: armour };
      fights.push({ key: `matrix:${weapon}:${armour}`, make: () => S.cases.kitDuel(mine, theirs, seed, MATRIX.body), drive: (world) => fightOut(S, world, MATRIX.seconds) });
    }
  }
  for (const [a, b] of PAIRS) fights.push({ key: `pair:${a}:${b}`, make: () => S.cases.duel(a, b, seed), drive: (world) => fightOut(S, world, 90) });
  for (const gap of STAFF_SMASH.gaps) {
    for (const parrying of STAFF_SMASH.parrying) {
      fights.push({
        key: `staff:${gap}:${parrying}`,
        make: () => S.cases.duel(STAFF_SMASH.monk, STAFF_SMASH.knight, seed),
        drive: (world) => {
          // tools/oracle.js:156-165, as test/staffflex.test.js sets it.
          const [monk, knight] = world.fighters;
          S.placeFighter(monk, -gap / 2, 0);
          S.placeFighter(knight, gap / 2, 0);
          const think = (current, dt) => { if (parrying) S.thinkAll(current, dt, new Set([monk.id])); };
          S.advance(world, 0.3, think);
          monk.cooldown = 9;
          if (!parrying) knight.cooldown = 9;
          S.throwPunch(world, monk, 'staffSmash', 'head');
          S.advance(world, STAFF_SMASH.seconds, think);
        },
      });
    }
  }
  fights.push({ key: 'team:2v2', make: () => S.cases.team(['plate', 'footSpear'], ['tosei', 'mingDao'], 7), drive: (world) => stepOut(S, world, 1200) });
  fights.push({ key: 'custom:100', make: () => S.cases.custom(100, 7), drive: (world) => stepOut(S, world, 600) });
  for (const spec of BATTLES) {
    fights.push({
      key: `battle:${spec.key}`,
      table: spec.table,
      make: () => S.cases.scaledBattle(spec.battle, spec.men, seed),
      drive: (world) => stepOut(S, world, Math.round(spec.seconds * 60)),
    });
  }
  // E1: every level as the source builds it (scenarios.js scenarioWorld, seed 1: a battle's cast at full size, a duel level's two
  // fighters), 300 steps (5 s: the armies set up, the first shots and the first contacts); and fixed builds (body.inputs.build:
  // an animal and a robot, roster.js), fought as a pair.
  for (const key of Object.keys(S.SCENARIOS)) fights.push({ key: `scenario:${key}`, make: () => S.scenarioWorld(key, seed), drive: (world) => stepOut(S, world, 300) });
  fights.push({ key: 'pair:gorilla:humanoid', make: () => S.cases.duel('gorilla', 'humanoid', seed), drive: (world) => fightOut(S, world, 30) });
  return fights;
}

/** Runs one fight with TABLE_DUEL.enabled as the oracle sets it (:132, :179), restoring it after. */
export function runFight(S, fight, onWorld) {
  S.TABLE_DUEL.enabled = Boolean(fight.table);
  try {
    const world = fight.make();
    if (onWorld) onWorld(world);
    fight.drive(world);
    return world;
  } finally {
    S.TABLE_DUEL.enabled = false;
  }
}
