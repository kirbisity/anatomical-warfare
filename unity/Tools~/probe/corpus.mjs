// The fights the census and the step dumps run: the oracle corpus' setups (tools/oracle.js MATRIX, PAIRS, STAFF_SMASH, BATTLES and
// runJob :124-195, one seed each), the source's own snapshot cases (tools/snapshot.js: the 2v2, custom100), every level of
// scenarios.js as scenarioWorld builds it, and an animal against a robot (E1). Every setup is the
// source's own (tools/simcases.js); the drivers are runJob's, copied so the world stays in hand. The source is imported only
// after the probe hooks are registered (dynamic imports), so the modules are the hooked ones.
//
// E4a widened it to every fight and situation the physics slices meet, each set up as the source sets it up (its own tools and tests):
// - every story battle (story/battles, as tools/storynorth.js and test/walkfield.test.js make one: storyNorthLife, storyBattleWorld), long
//   enough for the siege ladders of Pyongyang and Ulsan to be raised, climbed and thrown down;
// - every roster warrior (roster.js WARRIORS) against himself, every body.js preset the roster does not list, and every preset that can
//   ride (horses.js canRide) mounted against a yari footman, as test/mounted.test.js sets riders: nets, whips, thrown weapons, flame, belt
//   pistols, robot dogs and their turrets, grappling and shooting in, dive rolls, brush, couched lances;
// - two riders meeting (test/mounted.test.js 'two alike on horseback': knight and Saladin, seed 21);
// - a gun firing down a file (test/artillery.test.js file(5)), a flamethrower's jet (test/flame.test.js douse) and a torch carried lit
//   (test/torch.test.js);
// - every level-mode stage (levelmode/stages.js) as main.js makes it (createLevelWorld) and played as sim.js plays it (stepSim, the AI
//   playing the man: a trailer's autopilot), and a played duel (test/simreplay.test.js playedDuel): the stage, the man played, the view;
// - three of the source's tests' situations no fight above reaches: a man sickened by a stench (test/afflictions.test.js), a belt
//   pistol drawn and fired (test/beltpistol.test.js), a robot dog's leg cut off (test/robodogs.test.js); the first and last heard
//   (`world.ear`, as the audio engine sets it), so the sound log runs;
// - the scenario levels fought 1800 steps, not 300 (BATTLE_STEPS: pride's shoot from step 605, a dive roll, jumps).
// A fight is { key, make() -> world, drive(world) }; each runs in a process of its own in the census (gen-shape.mjs), as the oracle forks one
// per fight.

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
    // E4a: the setups of the widened corpus.
    sim,
    body: await import('../../../src/body.js'),
    roster: await import('../../../src/roster.js'),
    horses: await import('../../../src/horses.js'),
    cast: await import('../../../src/cast.js'),
    control: await import('../../../src/control.js'),
    flame: await import('../../../src/physics/flame.js'),
    mounted: await import('../../../src/physics/mounted.js'),
    story: { ...(await import('../../../src/story/battles/index.js')), ...(await import('../../../src/story/runner.js')), ...(await import('../../../tools/storynorth.js')) },
    levels: { ...(await import('../../../src/levelmode/level.js')), ...(await import('../../../src/levelmode/presets.js')), ...(await import('../../../src/levelmode/stages.js')), night: await import('../../../src/levelmode/stages/pyongyang-night.js') },
    // E4c (A6): the setups of the fights for the census' last keys.
    e4c: {
      custombattle: await import('../../../src/custombattle.js'),
      battleend: await import('../../../src/battleend.js'),
      lastgate: await import('../../../src/lastgate.js'),
      stage: await import('../../../src/levelmode/stage.js'),
      items: await import('../../../src/levelmode/items.js'),
      testyard: (await import('../../../src/levelmode/stages/testyard.js')).TESTYARD,
    },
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

/** Steps of think then step, `steps` of them, on past a winner (as the page goes on running a fight that is over). */
function stepOn(S, world, steps) {
  for (let index = 0; index < steps; index += 1) {
    S.thinkAll(world, DT);
    S.step(world, DT);
  }
}

/**
 * `steps` of sim.js stepSim with the man `player` played by the AI (a trailer's autopilot; the stick and walk mode's keys at rest, its camera
 * overhead: sim.js walkAbout then keeps his own facing), as main.js steps a bout.
 */
function played(S, world, steps, player = 0) {
  const orders = S.control.newOrders();
  for (let index = 0; index < steps; index += 1) {
    const command = S.sim.newCommand();
    command.player = player;
    command.autopilot = true;
    command.stick = { keys: [], axes: { ahead: [1, 0], right: [0, 1] }, running: false, throttle: 0 };
    command.walk = { keys: [], look: [0, 0], running: false };
    S.sim.stepSim(world, command, orders);
  }
}

/**
 * How long a scenario level, a story battle and a level-mode stage are fought (steps; 30 s): what lives later than the first 300 steps
 * (E1's length) shows by then (pride's shoot in flight at steps 605-617 and its clinch and pin; Sekigahara's dive roll at 1440; the
 * Akō rōnin's jumps at 836; Ulsan's ladders raised at 688, climbed at 722, thrown down at 891, climbed over at 1451). Pyongyang's
 * ladders go up only at 9489 (the same kinds as Ulsan's).
 */
const BATTLE_STEPS = 1800;

/**
 * The corpus: { key, make() -> world, drive(world) }, as the oracle fights them. `only`: just the fight of that key (a key of the whole
 * list), built without running any source code first: a process that runs one fight starts as a fresh one would.
 */
export function corpus(S, only = null) {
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
  // an animal and a robot, roster.js), fought as a pair. (E4a: BATTLE_STEPS.)
  for (const key of Object.keys(S.SCENARIOS)) fights.push({ key: `scenario:${key}`, make: () => S.scenarioWorld(key, seed), drive: (world) => stepOut(S, world, BATTLE_STEPS) });
  fights.push({ key: 'pair:gorilla:humanoid', make: () => S.cases.duel('gorilla', 'humanoid', seed), drive: (world) => fightOut(S, world, 30) });

  // ---- E4a ----
  const { PRESETS } = S.body;
  const preset = (key, extra = {}) => ({ ...structuredClone(PRESETS[key]), ...extra });
  const story = S.story;
  for (const id of Object.keys(story.STORY_BATTLES)) {
    fights.push({
      key: `story:${id}`,
      make: () => {
        const battle = story.STORY_BATTLES[id];
        const life = story.storyNorthLife(battle, { rank: 'soldier', place: 'front' });
        return story.storyBattleWorld(battle.setup(life, seed), life);
      },
      drive: (world) => stepOn(S, world, BATTLE_STEPS),
    });
  }
  for (const warrior of S.roster.WARRIORS) fights.push({ key: `mirror:${warrior.key}`, make: () => S.cases.duel(warrior.key, warrior.key, seed), drive: (world) => stepOn(S, world, 900) });
  const listed = new Set(S.roster.WARRIORS.map((warrior) => warrior.key));
  for (const key of Object.keys(PRESETS)) {
    if (listed.has(key)) continue;
    fights.push({ key: `preset:${key}`, make: () => S.createWorld([{ inputs: preset(key), corner: 'red' }, { inputs: preset(key), corner: 'blue' }], { seed }), drive: (world) => stepOn(S, world, 900) });
  }
  // test/mounted.test.js:15-18: FIELD, a rider `{ ...PRESETS[key], mounted: true }`, a footman PRESETS[key].
  const FIELD = { halfX: 30, halfZ: 20 };
  for (const key of Object.keys(PRESETS)) {
    // (canRide reads his kit, warming the outfits memos: asked only for the whole list, never in a process that runs one fight.)
    if (!only && !S.horses.canRide(PRESETS[key]) && !PRESETS[key].mounted) continue;
    fights.push({ key: `ride:${key}`, make: () => S.createWorld([{ inputs: preset(key, { mounted: true }), corner: 'red' }, { inputs: preset('yari'), corner: 'blue' }], { seed, arena: FIELD }), drive: (world) => stepOn(S, world, 900) });
  }
  fights.push({ key: 'riders:knight:saladin', make: () => S.createWorld([{ inputs: preset('knight', { mounted: true }), corner: 'red' }, { inputs: preset('saladin', { mounted: true }), corner: 'blue' }], { seed: 21, arena: FIELD }), drive: (world) => stepOn(S, world, 1200) });
  // test/artillery.test.js:19-29 file(5): two Ming gunners at a folangji, five ashigaru in a file before it; fought (the gun served and laid by its crew).
  fights.push({
    key: 'artillery:file',
    make: () => {
      const random = S.seededRandom(seed);
      const men = [{ inputs: S.cast.mingSoldier(random, 'dao', 'brigandine'), corner: 'red' }, { inputs: S.cast.mingSoldier(random, 'dao', 'brigandine'), corner: 'red' }];
      for (let k = 0; k < 5; k += 1) men.push({ inputs: S.cast.sengokuWarrior(random, { tint: {} }, 'yari', 'ashigaru'), corner: 'blue' });
      const world = S.createWorld(men, { seed, arena: { halfX: 40, halfZ: 12 }, artillery: [{ kind: 'folangji', at: [-12, 0], facing: [1, 0], crew: [0, 1], load: 'ball' }] });
      S.placeFighter(world.fighters[0], -13, -0.8);
      S.placeFighter(world.fighters[1], -13, 0.8);
      for (let k = 0; k < 5; k += 1) S.placeFighter(world.fighters[2 + k], k * 1.2, 0);
      return world;
    },
    drive: (world) => stepOn(S, world, 900),
  });
  // test/flame.test.js:38-55 douse('swordShield'): a flamethrower 6 m from a man, his valve held open at him 0.6 s, the fire stepped 4 s.
  fights.push({
    key: 'flame:douse',
    make: () => {
      const world = S.createWorld([
        { inputs: S.flame.withTanks({ ...preset('rifle'), style: 'flamethrower' }), corner: 'red' },
        { inputs: preset('swordShield'), corner: 'blue' },
      ], { seed: 3, arena: { halfX: 20, halfZ: 20 } });
      S.placeFighter(world.fighters[0], -3, 0);
      S.placeFighter(world.fighters[1], 3, 0);
      world.fighters[0].aimAt = world.fighters[1].id;
      return world;
    },
    drive: (world) => {
      const [shooter] = world.fighters;
      for (let t = 0; t < 4; t += DT) {
        if (t < 0.6) S.flame.flamePulse(world, shooter, shooter.weapon);
        S.step(world, DT);
      }
    },
  });
  // Level mode (main.js:5180 createLevelWorld; the night of Pyongyang with its own cast, test/pyongyangnight.test.js:127), played.
  const levels = S.levels;
  for (const key of Object.keys(levels.STAGES)) {
    const hero = key === 'pyongyangNight' ? levels.night.NIGHT_CAST.father : 'forger';
    fights.push({ key: `level:${key}`, make: () => levels.createLevelWorld(levels.STAGES[key], levels.levelPreset(hero), { seed: levels.STAGES[key].seed ?? seed }), drive: (world) => played(S, world, BATTLE_STEPS) });
  }
  // test/torch.test.js:33-38 held: the Last Night's torch-bearer and the civilian (createWorld lights the torches: world.flame.torches),
  // fought.
  fights.push({ key: 'torch:pyFather', make: () => S.createWorld([levels.levelPreset('torchSamurai'), levels.levelPreset('pyFather')], { seed: 3 }), drive: (world) => stepOn(S, world, 900) });
  // The listener: `world.ear = { x, y, z, radius }`, which the audio engine sets each frame (audio/log.js:9, simworker.js:41) and the
  // source's tests set (test/afflictions.test.js:29). Under it the sound log runs (audio/log.js) and the world holds what it heard.
  const EAR = () => ({ x: 0, y: 1.6, z: 0, radius: 200 });
  // test/afflictions.test.js:27-45 sickened: a man breathing a stench (`stench`, `steeped`, as levelmode/level.js:254 sets them each
  // step), heard; 10 s in it, 10 s clear of it: his nausea, a gag.
  fights.push({
    key: 'nausea:unskilled',
    make: () => {
      const world = S.createWorld([{ inputs: preset('unskilled'), corner: 'red' }], { seed: 3 });
      world.ear = EAR();
      return world;
    },
    drive: (world) => {
      const [man] = world.fighters;
      for (let index = 0; index < 1200; index += 1) {
        man.stench = index < 600 ? 1 : 0;
        man.steeped = index < 600 ? 0.5 : 0;
        S.thinkAll(world, DT);
        S.step(world, DT);
      }
    },
  });
  // test/beltpistol.test.js:76-80 closeOn(knight): a Kirbisity beta with his wheellock at the belt, 4 m from a plate knight, both thinking:
  // he draws, fires once and lets it fall.
  fights.push({
    key: 'pistol:beta:knight',
    make: () => {
      const beta = { ...S.cast.orderMan(S.seededRandom(seed), 'beta', 'warhammer'), pistol: 'wheellockPistol' };
      const world = S.createWorld([{ inputs: beta, corner: 'red' }, { inputs: preset('knight'), corner: 'blue' }], { seed, arena: { halfX: 40, halfZ: 40 } });
      S.placeFighter(world.fighters[0], 0, 0);
      S.placeFighter(world.fighters[1], 4, 0);
      return world;
    },
    drive: (world) => stepOn(S, world, 600),
  });
  // test/robodogs.test.js:15-21, :42-55: a Vision 60 robot dog and a man, heard; a cut through its left foreleg (harmHorse, as the test
  // strikes it) after 1 s: the leg off (horse.severed, severedDebris), the dog down; fought on.
  fights.push({
    key: 'dog:legSevered',
    make: () => {
      const world = S.createWorld([{ inputs: preset('dogVision60'), corner: 'red' }, { inputs: preset('street'), corner: 'blue' }], { seed, arena: { halfX: 40, halfZ: 40 } });
      world.ear = EAR();
      return world;
    },
    drive: (world) => {
      const horse = world.fighters[0].mount;
      for (let index = 0; index < 600; index += 1) {
        if (index === 60) {
          const event = { time: world.time, kind: 'horseHit', normal: [0, 0, 1], effects: [] };
          S.mounted.harmHorse(world, horse, horse.capsules.find((capsule) => capsule.key === 'lFore'), { blunt: 0, cut: horse.spec.harm.legSever * 1.2, pierce: 0 }, event);
        }
        S.thinkAll(world, DT);
        S.step(world, DT);
      }
    },
  });
  // test/simreplay.test.js:20-52 playedDuel(600): a duel played by a script (the stick, blows, a parry, walk mode), as the page plays one.
  fights.push({
    key: 'played:duel',
    make: () => {
      const inputsOf = (key) => structuredClone(S.roster.WARRIORS.find((warrior) => warrior.key === key).inputs);
      return S.sim.createSim({ mode: 'sandbox', scenario: null, muster: null, entries: [{ inputs: inputsOf('plate'), corner: 'red' }, { inputs: inputsOf('tosei'), corner: 'blue' }], seed: 11, place: 'meadow', general: null });
    },
    drive: (world) => {
      let orders = S.control.newOrders();
      for (let index = 0; index < 600; index += 1) {
        if (index === 60) S.sim.applyAction(world, { kind: 'swing', fighter: 0, move: 'jab', zone: 'head' }, orders);
        if (index === 140) S.sim.applyAction(world, { kind: 'perform', fighter: 0, move: 'parry' }, orders);
        if (index === 200) S.sim.applyAction(world, { kind: 'walking', fighter: 0, on: true }, orders);
        if (index === 260) S.sim.applyAction(world, { kind: 'walking', fighter: 0, on: false }, orders);
        if (index === 300) orders.guard = true;
        if (index === 330) orders.guard = false;
        if (index === 400) orders = S.control.newOrders();
        const command = S.sim.newCommand();
        command.mode = 'sandbox';
        command.player = 0;
        const turn = index / 90;
        command.view = { eye: [Math.cos(turn) * 4, Math.sin(turn) * 4], ahead: [-Math.cos(turn), -Math.sin(turn)], half: 0.6 };
        command.stick = { keys: index % 120 < 50 ? ['w'] : index % 120 < 70 ? ['a', 'w'] : [], axes: { ahead: [1, 0], right: [0, 1] }, running: false, throttle: 0 };
        command.walk = { keys: index % 50 < 30 ? ['w'] : [], look: [1, 0.2], running: false };
        S.sim.stepSim(world, command, orders);
      }
    },
  });

  // ---- E4c (A6): the census' last keys, each fight the source's own test's setup and drive ----
  const E = S.e4c;
  // test/battlegeneral.test.js:20-37 customBattle(20, { mounted: true, seed: 9 }) and its replay test (:348-367): a Battle Mode custom battle,
  // the red general (on horse) played, his stick as there and his charge at step 60; then his Hold to the foot alone at step 300 (an order to
  // one arm: test/battlegeneral.test.js:356's action with `group`); the battle judged each frame after its step, as main.js:1496 does
  // (judgeBattle: its contact, defeat and verdict). Battle Mode's generals, guards and orders; the side's and the arms' orders; the verdict.
  fights.push({
    key: 'battle:general',
    make: () => {
      const count = 20;
      const block = (unit, x) => Array.from({ length: count }, (_, index) => ({ unit, at: [x + (index % 2) * (x < 0 ? -1.2 : 1.2), (Math.floor(index / 2) - count / 4) * 1.1] }));
      const red = block('plate', -6);
      red[0] = { unit: 'plate.horse', at: [-13, 0] };
      const battle = E.custombattle.settleBattle({ map: 'field', factions: { red: 'knights', blue: 'japanese' }, sides: { red: { men: red }, blue: { men: block('ashigaruSpear', 6) } } });
      const muster = E.custombattle.customSetup(battle);
      const setup = { mode: 'level', scenario: E.custombattle.CUSTOM_BATTLE.key, muster, seed: 9, place: 'field', general: { corner: 'red', index: 0 }, battleMode: true };
      const level = S.sim.simLevel(setup);
      const cast = level.cast();
      setup.entries = ['red', 'blue'].flatMap((corner) => cast[corner].map((inputs) => ({ inputs, corner })));
      return S.sim.createSim(setup, level);
    },
    drive: (world) => {
      const orders = S.control.newOrders();
      const player = world.commanders.red;
      for (let index = 0; index < BATTLE_STEPS; index += 1) {
        if (index === 60) S.sim.applyAction(world, { kind: 'order', fighter: player, order: 'charge', dir: [1, 0] }, orders);
        if (index === 300) S.sim.applyAction(world, { kind: 'order', fighter: player, order: 'hold', group: 'foot' }, orders);
        const command = S.sim.newCommand();
        command.mode = 'level';
        command.player = player;
        command.stick = { keys: index % 60 < 30 ? ['w'] : [], axes: { ahead: [1, 0], right: [0, 1] }, running: false, throttle: 0 };
        S.sim.stepSim(world, command, orders);
        E.battleend.judgeBattle(world);
      }
    },
  });
  // The Last Gate (lastgate.js:400 createLastGate, as test/lastgate.test.js makes a run): its arena's puddles (`shape: 'ellipse'`, murk, bare),
  // the squad and the dormant pool, fought.
  fights.push({ key: 'lastgate:samurai', make: () => E.lastgate.createLastGate('samurai', { seed: 1 }), drive: (world) => stepOn(S, world, 300) });
  // test/flame.test.js:40-55 douse(preset) with a robot dog's rider (test/robodogs.test.js's dogVision60): the jet's fuel on his mount
  // (flame.js:286 igniteHorse: a machine's load is the dog's), a burning mount.
  fights.push({
    key: 'flame:dog',
    make: () => {
      const world = S.createWorld([
        { inputs: S.flame.withTanks({ ...preset('rifle'), style: 'flamethrower' }), corner: 'red' },
        { inputs: preset('dogVision60'), corner: 'blue' },
      ], { seed: 3, arena: { halfX: 20, halfZ: 20 } });
      S.placeFighter(world.fighters[0], -3, 0);
      S.placeFighter(world.fighters[1], 3, 0);
      world.fighters[0].aimAt = world.fighters[1].id;
      return world;
    },
    drive: (world) => {
      const [shooter] = world.fighters;
      for (let t = 0; t < 4; t += DT) {
        if (t < 0.6) S.flame.flamePulse(world, shooter, shooter.weapon);
        S.step(world, DT);
      }
    },
  });
  // test/torch.test.js:31-37 held('pyFather') and :76-86 (a brief touch): the civilian's trunk held in the torch's burning head 0.4 s of the
  // fire, then moved off and the fire stepped 4 s: his skin seared (flame.js:453 `seared`), not alight.
  const trunkTo = (man, at) => {
    const middle = [0, 1, 2].map((axis) => (man.x[S.body.P.pelvis * 3 + axis] + man.x[S.body.P.neck * 3 + axis]) / 2);
    for (let index = 0; index < man.x.length; index += 3) for (let axis = 0; axis < 3; axis += 1) man.x[index + axis] += at[axis] - middle[axis];
  };
  fights.push({
    key: 'torch:touch',
    make: () => {
      const world = S.createWorld([levels.levelPreset('torchSamurai'), levels.levelPreset('pyFather')], { seed: 3 });
      const [bearer, man] = world.fighters;
      const fire = { base: [0, 0, 0], tip: [0, 0, 0], top: [0, 0, 0] };
      S.flame.torchFire(bearer, S.flame.litTorch(bearer, true), fire);
      trunkTo(man, [(fire.base[0] + fire.tip[0]) / 2, (fire.base[1] + fire.tip[1]) / 2 - 0.05, (fire.base[2] + fire.tip[2]) / 2]);
      return world;
    },
    drive: (world) => {
      const man = world.fighters[1];
      for (let t = 0; t < 0.4; t += DT) S.flame.stepFlame(world, DT);
      const P = S.body.P;
      trunkTo(man, [man.x[P.pelvis * 3] + 3, man.x[P.pelvis * 3 + 1] + 0.3, man.x[P.pelvis * 3 + 2]]);
      for (let t = 0; t < 4; t += DT) S.flame.stepFlame(world, DT);
    },
  });
  // test/deflect.test.js:8-36 pair and meet('katana', 'kesagiri', 'katana', { lead: 0.06 }) (:108-113): the man played's guard up closest of all
  // before the blow, a big deflect (deflect.js:96 breakOpen: `event.big`, the striker `brokenOpen`).
  fights.push({
    key: 'deflect:big',
    make: () => {
      const world = S.createWorld([
        { inputs: { ...preset('contender'), style: 'katana' }, corner: 'red' },
        { inputs: { ...preset('contender'), style: 'katana' }, corner: 'blue' },
      ], { seed: 1 });
      const [striker, man] = world.fighters;
      man.player = true;
      const distance = S.reachOf(striker) * 0.85;
      S.placeFighter(striker, -distance / 2, 0);
      S.placeFighter(man, distance / 2, 0);
      S.advance(world, 0.6);
      return world;
    },
    drive: (world) => {
      const [striker, man] = world.fighters;
      const lead = 0.06;
      const landAt = 0.26;
      const guard = (current) => {
        man.guardHeld = true;
        S.holdGuard(current, man, striker.punch?.target === man.id ? striker : null);
      };
      S.throwPunch(world, striker, 'kesagiri', 'body');
      for (let t = 0; t < landAt + 0.5; t += 1 / 120) S.advance(world, 1 / 120, (current) => (t >= landAt - lead ? guard(current) : (man.guardHeld = false)));
    },
  });
  // test/lowstrike.test.js:20-52 tapAt('samurai', 'kneeling', { apart: 2.6 }) (:72-76): a man kneeling (`kneel`) low before the man played, one
  // tap of the first pad move: he steps in and bends to it (lowstrike.js:206 `lowStrike`).
  fights.push({
    key: 'lowstrike:kneeling',
    make: () => {
      const world = S.createWorld([{ inputs: preset('samurai'), corner: 'red' }, { inputs: preset('light'), corner: 'blue' }], { seed: 1 });
      S.placeFighter(world.fighters[0], 0, 0);
      S.placeFighter(world.fighters[1], 2.6, 0);
      return world;
    },
    drive: (world) => {
      const orders = S.control.newOrders();
      const [me, him] = world.fighters;
      const step = (seconds) => S.advance(world, seconds, (w, dt) => {
        S.thinkAll(w, dt, new Set([0, 1]));
        S.control.directFighter(w, me, orders, dt);
      });
      step(0.3);
      him.kneel = { share: 1 };
      step(1);
      const t0 = world.time;
      orders.requests.push({ move: S.control.attackLayout(me.style)[0].move, zone: 'body', strength: 'quick', at: world.time });
      let landed = null;
      for (let index = 0; index < 150 && !landed; index += 1) {
        step(1 / 60);
        landed = world.events.find((event) => event.time >= t0 && (event.kind === 'landed' || event.kind === 'blocked') && event.attacker === me.id && event.defender === him.id);
      }
    },
  });
  // test/levelplayer.test.js:24-39 (the calm yard, `run`) and :107-131: the player bleeding binds his wound, a 2.5 s action (items.js:42
  // `tending`; the level's `action`).
  fights.push({
    key: 'level:bandage',
    make: () => levels.createLevelWorld({ ...E.testyard, aware: { ...E.testyard.aware, chase: false } }, levels.levelPreset('forger'), { seed: 3 }),
    drive: (world) => {
      const me = world.fighters[0];
      me.bleed = 0.08;
      levels.useItem(world, 'bandage');
      const orders = S.control.newOrders();
      orders.keyStick = { dir: [1, 0], amount: 1 };
      S.advance(world, 2.6, (w, dt) => {
        E.stage.stageThink(w, dt);
        levels.levelThink(w, dt);
        if (levels.levelBusy(w)) E.items.holdPlayer(me);
        else S.control.directFighter(w, me, orders, dt);
      });
    },
  });
  // test/soundlog.test.js:20-25, :113-118: a bout of fists heard (the ear on the first man's head each frame, as the engine puts it): the
  // blows' sounds (audio/log.js:198 soundHit: `energy`, `impulse`, `striker`, `covering` ...).
  fights.push({
    key: 'heard:fists',
    make: () => S.createWorld([{ inputs: preset('heavy'), corner: 'red' }, { inputs: preset('light'), corner: 'blue' }], { seed: 7 }),
    drive: (world) => {
      const P = S.body.P;
      S.advance(world, 20, (current, dt) => {
        const fighter = current.fighters[0];
        current.ear = { x: fighter.x[P.head * 3], y: fighter.x[P.head * 3 + 1], z: fighter.x[P.head * 3 + 2], radius: 20 };
        S.thinkAll(current, dt);
      });
    },
  });

  // ---- A11c: the verdict's keys battle:general does not reach (its 30 s break no side), each fight the source's own test's setup and drive ----
  // test/battleend.test.js:11-18 battle(6, 6): twelve Ming garrison spearmen (:9 man) in two lines 6 m apart (seed 3), every blue broken and
  // running (`panicked`, as :35 and :85 set them), judged as the battle goes (:21-28 judgeFor: a judgment each half second). The test moves
  // world.time by hand; here each half second is stepped (`advance`, no think: the test's men stand as they were set, and nothing in a step
  // clears `panicked`), so the census walks the world between the judgments. (:9's `weightKg: 65` is left out of the man: nothing in src reads
  // a man's inputs.weightKg, his body is of his calories, so he is the same man; BodyInputs, gen-body's, has no such key, and gen-shape's
  // owner check refuses a key a test alone puts there.)
  const ranks = () => {
    const man = (corner) => ({ inputs: S.body.normaliseInputs({ name: 'x', sex: 'male', heightCm: 170, age: 28, style: 'spear', outfit: { kind: 'mingGarrison', design: 0 } }), corner });
    const world = S.createWorld([...Array(6).fill('red'), ...Array(6).fill('blue')].map(man), { seed: 3, arena: { halfX: 20, halfZ: 12 }, rules: {} });
    for (const corner of ['red', 'blue']) world.fighters.filter((fighter) => fighter.corner === corner).forEach((fighter, index) => S.placeFighter(fighter, corner === 'red' ? -3 : 3, index - 3));
    return world;
  };
  const blues = (world, panicked) => {
    for (const fighter of world.fighters) if (fighter.corner === 'blue') fighter.panicked = panicked;
  };
  const judgeFor = (world, seconds) => {
    for (let t = 0; t < seconds; t += 0.5) {
      S.advance(world, 0.5);
      E.battleend.judgeBattle(world);
    }
  };
  const HOLD_FOR = E.battleend.BATTLE_END.holdFor;
  const CONFIRM_FOR = E.battleend.BATTLE_END.confirmFor;
  // :31-47: the defeat after the hold (battleend.js:244 world.verdictPending `{ winner, loser, how, time }`), standing `confirmFor` s, then the
  // verdict (:198-199 settleVerdict: world.verdictPending null, world.verdict `{ winner, how, since, time }`), kept when the runners rally. The
  // world made as tools/battlesim.js:24 makes it with --noauto (`world.finalChargeAuto = { red: false, blue: false }`, the key's one writer:
  // battleend.js:265 lastChargeDue reads it).
  fights.push({
    key: 'verdict:collapsed',
    make: () => {
      const world = ranks();
      world.finalChargeAuto = { red: false, blue: false };
      return world;
    },
    drive: (world) => {
      E.battleend.judgeBattle(world);
      blues(world, true);
      E.battleend.judgeBattle(world);
      judgeFor(world, HOLD_FOR + 0.5);
      judgeFor(world, CONFIRM_FOR - 1);
      judgeFor(world, 1.5);
      blues(world, false);
      judgeFor(world, 5);
    },
  });
  // :83-94: the defeat, then the player's Conclude, as the page sends it (sim.js:327 applyAction 'conclude', battleend.js:277 concludeBattle:
  // world.verdict `{ winner, how, since, concluded: true, time }`). The break is judged at once, as :35-36 judge it: the hold then counts
  // from it (thirteen stepped half seconds from the first judgment fall a rounding short of the test's hand-moved 6 s: no defeat).
  fights.push({
    key: 'verdict:concluded',
    make: ranks,
    drive: (world) => {
      E.battleend.concludeBattle(world);
      blues(world, true);
      E.battleend.judgeBattle(world);
      judgeFor(world, HOLD_FOR + 0.5);
      S.sim.applyAction(world, { kind: 'conclude' }, null);
      E.battleend.judgeBattle(world);
      E.battleend.concludeBattle(world);
    },
  });
  return only ? fights.filter((fight) => fight.key === only) : fights;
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
