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
// CENSUS-3 added the sounds no fight heard (a clash, a horse, a bow drawn, a report, a ball's crack, a weapon's clatter, a chained man's
// hit and his shackles), a horse archer refilled at the train, a pod's charge and flank, a robot dog's hurdle, and the orders' keys (the
// march, an arm's order, a shape, the last charge, a standing Hold): each the source's own test's setup and drive.
// B1b-2 added the keys player control writes (findings/b1b.md): a tap's order (orderAt, orderComboZone, orderComboAt), a pin's (orderPin), a pick-up's
// (orderPickup), the yard's bow laid out (debris.offered), harness (world.kitStands) and wrestle (offerWrestle), an execution's blow home
// (finisher.struck) and an art's hold (clinch.art): each the source's own test's setup and drive.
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
    // CENSUS-3: the setups of the fights for the sound log's, the riders' and the orders' keys.
    census3: {
      audio: await import('../../../src/audio/log.js'),
      command: await import('../../../src/command.js'),
      doctrine: await import('../../../src/doctrine.js'),
      orders: await import('../../../tools/orders.js'),
      randomarmy: await import('../../../src/randomarmy.js'),
      scenarios: await import('../../../src/scenarios.js'),
      armourroster: await import('../../../src/armourroster.js'),
      testbench: await import('../../../src/testbench.js'),
      dunnottar: await import('../../../src/levelmode/stages/dunnottar.js'),
    },
    // B1b-2: the setups of the fights for player control's keys.
    b1b: {
      deflect: await import('../../../src/physics/deflect.js'),
      moves: await import('../../../src/moves.js'),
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
 * list), built without running any source code first: a process that runs one fight starts as a fresh one would. `seed`: the fights'
 * seed (1, the census'; B10a's battles table runs the levels at seeds 1 to 4, PLAN-b2 O2-4b), where a fight takes it from here.
 */
export function corpus(S, only = null, seed = 1) {
  const { MATRIX, PAIRS, STAFF_SMASH, BATTLES } = S.oracle;
  const fights = [];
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

  // ---- CENSUS-3: the sound log's kinds no fight above heard (AUD-b's census stops), the riders' and the orders' keys (needs/b5.md), each
  // fight the source's own test's setup and drive ----
  const C = S.census3;
  /** test/soundlog.test.js:24-26 listenTo: the ear on a man's head, as the engine puts it each frame. */
  const listenTo = (world, fighter, radius = 20) => {
    const P = S.body.P;
    world.ear = { x: fighter.x[P.head * 3], y: fighter.x[P.head * 3 + 1], z: fighter.x[P.head * 3 + 2], radius };
  };
  const duelOf = (red, blue) => S.createWorld([{ inputs: preset(red), corner: 'red' }, { inputs: preset(blue), corner: 'blue' }], { seed: 7 });
  // test/soundlog.test.js:89-99 'recording changes nothing' (its heard bout): a knight and a samurai, 8 s, the ear on the knight's head: their
  // blades meet (physics.js:11292 a clash: `a`, `b`, `slide`, `deflect`, `byPlayer`, `big`; :10484 a deflect's), a blow's swing, a fall.
  fights.push({
    key: 'heard:blades',
    make: () => duelOf('knight', 'samurai'),
    drive: (world) => {
      for (let k = 0; k < 8 * 60; k += 1) {
        S.advance(world, 1 / 60, (current, dt) => {
          listenTo(current, current.fighters[0]);
          S.thinkAll(current, dt);
        });
      }
    },
  });
  // test/soundlog.test.js:141-147 'a rider': a knight on his horse and a yari footman (seed 1, the field 30 by 20), 8 s, the ear on the
  // footman (60 m): each hoof (mounted.js:792 `gait`, `horse`, `leg`, `bard`, `rider`).
  fights.push({
    key: 'heard:rider',
    make: () => S.createWorld([{ inputs: preset('knight', { mounted: true }), corner: 'red' }, { inputs: preset('yari'), corner: 'blue' }], { seed: 1, arena: { halfX: 30, halfZ: 20 } }),
    drive: (world) => {
      S.advance(world, 8, (current, dt) => {
        listenTo(current, current.fighters[1], 60);
        S.thinkAll(current, dt);
      });
    },
  });
  // test/soundlog.test.js:154-167 'a battle (Rhodes, 1522)': the scenario's cast (seed 7) on its beach, heard from the middle (40 m), fought
  // 10 s, then on in 2 s spells until a man dies aloud, to 30 s: the bows drawn (physics.js:3462 `seconds`), the matchlocks' reports
  // (ranged.js:1140 `weapon`), the arrows going in, the men falling and their weapons let fall (physics.js:11380 the clatter: no `who`).
  fights.push({
    key: 'heard:rhodes',
    make: () => {
      const scenario = C.scenarios.SCENARIOS.rhodes;
      const cast = scenario.cast(S.seededRandom(7));
      const world = S.createWorld([...cast.red.map((inputs) => ({ inputs, corner: 'red' })), ...cast.blue.map((inputs) => ({ inputs, corner: 'blue' }))], { seed: 7, arena: scenario.arena, formation: scenario.formation });
      world.place = scenario.scene;
      return world;
    },
    drive: (world) => {
      const fight = (seconds) => S.advance(world, seconds, (current, dt) => {
        current.ear = { x: 0, y: 1.6, z: 0, radius: 40 };
        S.thinkAll(current, dt);
      });
      const died = () => C.audio.readSounds(world, 0).events.some((event) => event.type === 'voice' && event.kind === 'death');
      fight(10);
      while (world.time < 30 && !died()) fight(2);
    },
  });
  // test/suppression.test.js:17-25 field([0, 0.45]) and :56-63 shoot (seed 1): a matchlock man at x -3 fires his long shot at the man at x 3, the
  // bystander close beside its line; that bystander the man played (`player`, as deflect:big's) with the ear on his head (soundlog.test.js
  // listenTo): the ball's crack by his ear (suppression.js:213 the whizz: `closest`), and the report (ranged.js:1140 `weapon`).
  fights.push({
    key: 'heard:nearMiss',
    make: () => {
      const arquebusier = { ...structuredClone(PRESETS.contender), name: 'Hans Brenner', sex: 'male', style: 'matchlock', outfit: { kind: 'footman', design: 1 }, accessories: [] };
      const man = (style) => S.body.normaliseInputs({ ...structuredClone(PRESETS.contender), sex: 'male', heightCm: 176, style, outfit: null, accessories: [] });
      const world = S.createWorld([{ inputs: arquebusier, corner: 'red' }, { inputs: man('unskilled'), corner: 'blue' }, { inputs: man('boxing'), corner: 'blue' }], { seed: 1, arena: { halfX: 12, halfZ: 6 } });
      S.placeFighter(world.fighters[0], -3, 0);
      S.placeFighter(world.fighters[1], 3, 0);
      S.placeFighter(world.fighters[2], 0, 0.45);
      S.advance(world, 0.5);
      world.fighters[2].player = true;
      return world;
    },
    drive: (world) => {
      const bystander = world.fighters[2];
      world.fighters[0].focus = 1;
      listenTo(world, bystander);
      S.throwPunch(world, world.fighters[0], 'fireLong', 'body');
      S.advance(world, 2.5, (current) => listenTo(current, bystander));
    },
  });
  // test/dunnottarbosses.test.js:28-40, :273-291 'dungeon: the lasher': the Dunnottar level (seed 4), the player put in the vault, the ghost walk,
  // the ear on the whipped prisoner chained at the wall (30 m), stepped 40 half seconds with the stage, the level and the AI: the lash on a
  // chained man (log.js:198 `chained`), his shackles (awareness.js:1342 a mech: `state`, `id`).
  fights.push({
    key: 'heard:whipping',
    make: () => {
      const world = levels.createLevelWorld(C.dunnottar.DUNNOTTAR, levels.levelPreset('forger'), { seed: 4 });
      S.placeOnFloor(world.fighters[0], 30.5, -20.5, C.dunnottar.DN_Y.vault, 0);
      E.stage.updateStage(world, true);
      return world;
    },
    drive: (world) => {
      const P = S.body.P;
      const victim = world.fighters.find((fighter) => fighter.spawn?.id === 'whipped');
      world.stage.ghost = true;
      world.ear = { x: victim.x[P.head * 3], y: victim.x[P.head * 3 + 1], z: victim.x[P.head * 3 + 2], radius: 30 };
      for (let k = 0; k < 40; k += 1) {
        S.advance(world, 0.5, (current, dt) => {
          E.stage.updateStage(current);
          levels.levelThink(current, dt);
          S.thinkAll(current, dt, new Set([0]));
        });
      }
    },
  });
  // test/horsepeoples.test.js:79-82 field and :126-144 'a counted quiver runs out': a Parthian horse archer (seed 11) with his side's camel train
  // 6 m from the floor's end, a Roman before him, one arrow left; fought in tenths until he is refilled (riding.js:983-995 resupply:
  // `refilling`, `resupplied`).
  fights.push({
    key: 'train:resupply',
    make: () => {
      const random = S.seededRandom(11);
      const red = [S.cast.lateRomanSoldier(random, 'spathaOval')];
      const blue = [S.cast.parthianRider(random)];
      const entries = [...red.map((inputs) => ({ inputs: S.body.normaliseInputs(inputs), corner: 'red' })), ...blue.map((inputs) => ({ inputs: S.body.normaliseInputs(inputs), corner: 'blue' }))];
      const world = S.createWorld(entries, { seed: 2, arena: { halfX: 50, halfZ: 32 }, formation: { red: { front: 6, spacing: 1.2 }, blue: { front: 30, spacing: 5, train: { back: 6 } } } });
      world.fighters.find((fighter) => fighter.corner === 'blue').arrows = 1;
      return world;
    },
    drive: (world) => {
      const archer = world.fighters.find((fighter) => fighter.corner === 'blue');
      let resupplied = false;
      let cursor = 0;
      for (let t = 0; t < 60 && !resupplied && archer.state === 'up'; t += 0.1) {
        S.advance(world, 0.1, (current, dt) => S.thinkAll(current, dt));
        for (; cursor < world.events.length; cursor += 1) if (world.events[cursor].fighter === archer.id && world.events[cursor].kind === 'resupplied') resupplied = true;
      }
    },
  });
  // test/doctrine.test.js:17-25 battle (Kirbisity against the Pavia French) and :67-101 'alpha': the betas locked with the French foot, the alpha
  // 30 m back, one Swiss far off; fought in tenths until he has charged, broken off and re-formed (doctrine.js:565 alphaRide: the pod's
  // `closeSince`, `charges`, `lastCharge`; :177 worthOf, the prizes' `docWorth`). The test's own `DOCTRINE.line.hold = false` (its betas
  // not halted on their spots), put back after as its t.after does.
  const kirbisity = (ranks, foes, seed) => {
    const random = S.seededRandom(seed);
    const { ARMIES } = C.scenarios;
    const red = ranks.map((rank) => C.randomarmy.rankMan('optimal', rank, ARMIES.optimal.ranks[rank].styles[0], random));
    const blue = foes.map(([rank, style]) => C.randomarmy.rankMan('france1525', rank, style, random));
    return S.createWorld([...red.map((inputs) => ({ inputs, corner: 'red' })), ...blue.map((inputs) => ({ inputs, corner: 'blue' }))], { seed, arena: { halfX: 80, halfZ: 40 } });
  };
  const sideOf = (world, corner) => world.fighters.filter((fighter) => fighter.corner === corner);
  const place = (fighter, x, z, yaw = 0) => (fighter.mount ? S.mounted.placeMounted(fighter, x, z, yaw) : S.placeFighter(fighter, x, z));
  fights.push({
    key: 'pods:alpha',
    make: () => {
      const world = kirbisity(['alpha', 'beta', 'beta', 'beta'], [['swiss', 'halberd'], ['swiss', 'halberd'], ['swiss', 'halberd']], 3);
      const [alpha, ...betas] = sideOf(world, 'red');
      const foes = sideOf(world, 'blue');
      betas.forEach((beta, index) => place(beta, -0.8, index * 1.5 - 1.5));
      foes.forEach((foe, index) => place(foe, index === 0 ? 60 : 0.8, index * 1.5 - 1.5, Math.PI));
      place(alpha, -30, 0, 0);
      foes.forEach((foe, index) => index && place(foe, 40, index * 1.5 - 1.5, Math.PI));
      return world;
    },
    drive: (world) => {
      const { DOCTRINE } = C.doctrine;
      const held = DOCTRINE.line.hold;
      DOCTRINE.line.hold = false;
      try {
        const [alpha, ...betas] = sideOf(world, 'red');
        const foes = sideOf(world, 'blue');
        S.advance(world, 1, (current, dt) => S.thinkAll(current, dt));
        foes.forEach((foe, index) => index && place(foe, 0.8, index * 1.5 - 1.5, Math.PI));
        betas.forEach((beta, index) => place(beta, -0.8, index * 1.5 - 1.5));
        let brokeAt = null;
        let homeAt = null;
        for (let time = 0; time < 60 && homeAt === null; time += 0.1) {
          S.advance(world, 0.1, (current, dt) => S.thinkAll(current, dt));
          const phase = alpha.pod?.phase;
          if (phase === 'withdraw' && brokeAt === null) brokeAt = world.time;
          if (brokeAt !== null && phase === 'reserve') homeAt = world.time;
          if (alpha.state !== 'up') break;
        }
      } finally {
        DOCTRINE.line.hold = held;
      }
    },
  });
  // test/doctrine.test.js:307-342 'gamma': a gamma among a packed body of Swiss, his prey a straggler; ridden by doctrineRide alone (the test's
  // ride stand-in, half seconds of world time) until he rides out, then home at the reserve and on again (doctrine.js:620 gammaRide: the pod's
  // `side`, :632 undefined at the reserve, :645 `??=`; `closeSince`).
  fights.push({
    key: 'pods:gamma',
    make: () => {
      const world = kirbisity(['gamma', 'beta', 'beta'], [['swiss', 'pike'], ['swiss', 'pike'], ['swiss', 'pike'], ['swiss', 'pike'], ['swiss', 'pike']], 6);
      const [gamma, ...betas] = sideOf(world, 'red');
      betas.forEach((beta, index) => place(beta, -20, index * 2));
      const [lone, ...body] = sideOf(world, 'blue');
      place(gamma, 0, 0);
      place(lone, 30, -25, Math.PI);
      body.forEach((man, index) => place(man, 10 + (index % 2), (index >> 1) * 1.5, Math.PI));
      return world;
    },
    drive: (world) => {
      const D = C.doctrine;
      const [gamma] = sideOf(world, 'red');
      const [lone, ...body] = sideOf(world, 'blue');
      D.keepDoctrine(world);
      D.doctrineFocus(world, gamma, body[0]);
      place(gamma, 11, 1);
      gamma.pod.phase = 'strike';
      const ride = () => {};
      for (let step = 0; step < 20; step += 1) {
        world.time += 0.5;
        D.doctrineRide(world, gamma, body[0], {}, 0.5, { ride, gunfight: null });
        if (gamma.pod.phase === 'withdraw') break;
      }
      const home = world.doctrine.red.reserve;
      place(gamma, home[0], home[1]);
      for (let step = 0; step < 3; step += 1) {
        world.time += 0.5;
        D.doctrineRide(world, gamma, lone, {}, 0.5, { ride, gunfight: null });
      }
    },
  });
  // test/robodogs.test.js:24-39 shift, hold and :154-171 'a robot dog jumps a low wall': a Go2 run at a 0.2 m wooden wall across the floor, a
  // man far off, 240 steps, jumped as riding.js robotJumps jumps it (fieldworks.js:998 horseBalks: the horse's `hurdle`, an object).
  fights.push({
    key: 'dog:hurdle',
    make: () => {
      const P = S.body.P;
      const world = S.createWorld([{ inputs: preset('dogGo2'), corner: 'red' }, { inputs: preset('street'), corner: 'blue' }], { seed: 1, arena: { halfX: 30, halfZ: 30, works: { walls: [{ points: [[0, -10], [0, 10]], height: 0.2, kind: 'wood' }] } } });
      const [core, man] = world.fighters;
      S.mounted.placeMounted(core, -6, 0, 0);
      const dx = 20 - man.x[P.pelvis * 3];
      const dz = 15 - man.x[P.pelvis * 3 + 2];
      for (let index = 0; index < man.x.length; index += 3) {
        man.x[index] += dx;
        man.prev[index] += dx;
        man.x[index + 2] += dz;
        man.prev[index + 2] += dz;
      }
      man.root[0] += dx;
      man.root[1] += dz;
      core.mount.goal = { heading: 0, speed: 99 };
      core.mount.goalAt = Infinity;
      return world;
    },
    drive: (world) => {
      const horse = world.fighters[0].mount;
      for (let step = 0; step < 240; step += 1) {
        if (horse.hurdle && horse.hurdle.distance <= S.mounted.mountJumpLead(world, horse) && !horse.air) S.mounted.mountJump(world, horse, { kind: 'up' });
        S.advance(world, 1 / 60);
      }
    },
  });
  // test/command.test.js:85-93 'Advance' (tools/orders.js orderBattle, runOrders: the player standing, not thought for): the legion level (seed 1),
  // Advance to all, 8 s: the march (command.js:767 startMarch: the order's `base`, `offset`, `heading`, `anchor`).
  fights.push({
    key: 'orders:advance',
    make: () => C.orders.orderBattle('legion', 1).world,
    drive: (world) => {
      const player = world.fighters.find((fighter) => fighter.corner === 'red');
      C.command.giveOrder(world, player, 'advance');
      C.orders.runOrders(world, player, 3);
      C.orders.runOrders(world, player, 5);
    },
  });
  // test/command.test.js:146-150 'the march by arms' and :274-282 'arms: the horse held': the Catalaunian Plains (seed 1), Advance to the shot
  // (world.groupCommands' `shot`, the march's keys but no anchor), marched 1 s; Hold to the horse (`horse`), the wing's time gone, 1 s, then
  // Charge to the horse.
  fights.push({
    key: 'orders:arms',
    make: () => C.orders.orderBattle('catalaunian', 1).world,
    drive: (world) => {
      const player = world.fighters.find((fighter) => fighter.corner === 'red');
      C.command.giveOrder(world, player, 'advance', { group: 'shot' });
      C.orders.runOrders(world, player, 1);
      C.command.giveOrder(world, player, 'hold', { group: 'horse' });
      world.wings.by = 0;
      C.orders.runOrders(world, player, 1);
      C.command.giveOrder(world, player, 'charge', { group: 'horse' });
      C.orders.runOrders(world, player, 1);
    },
  });
  // test/command.test.js:300-307 'Line, Wedge, Square': the wokou level (seed 2), the first shape given toward the enemy, 8 s: each man's place in
  // it (command.js:345 shapePlaces: the order's `places`).
  fights.push({
    key: 'orders:shape',
    make: () => C.orders.orderBattle('wokou', 2).world,
    drive: (world) => {
      const player = world.fighters.find((fighter) => fighter.corner === 'red');
      C.command.giveOrder(world, player, C.command.ORDER_SHAPES[0], { dir: C.orders.towardEnemy(world, player) });
      C.orders.runOrders(world, player, 8);
    },
  });
  // test/finalcharge.test.js:91-104 'the last charge takes the archers in': six yumi archers against six samurai (seed 4), the samurai under a
  // standing Hold (command.js:359: `by` null, `shootWithin`, `engage`, `leash` null), the archers' last charge (:650: `final`, `giver`), 4 s.
  fights.push({
    key: 'charge:final',
    make: () => {
      const red = Array.from({ length: 6 }, () => ({ inputs: preset('archerYumi'), corner: 'red' }));
      const blue = Array.from({ length: 6 }, () => ({ inputs: preset('samurai'), corner: 'blue' }));
      const world = S.createWorld([...red, ...blue], { seed: 4, arena: { halfX: 40, halfZ: 40 } });
      world.fighters.forEach((fighter, index) => S.placeFighter(fighter, fighter.corner === 'red' ? -16 : 16, (index % 6) * 1.5 - 4));
      C.command.standingHold(world, 'blue');
      return world;
    },
    drive: (world) => {
      C.command.giveFinalCharge(world, 'red', { auto: true });
      S.advance(world, 4, (current, dt) => S.thinkAll(current, dt));
    },
  });
  // test/testbench.test.js:38-58 runBench and :131-142 'the gauntlet fights headless': Test armour's bench for knight/sallet (seed 5), the four
  // men at their posts under a standing Hold of the gauntlet's own reach (testbench.js GAUNTLET: `shootWithin` 7, `engage` 1.5, `leash` 2.5),
  // the player set down before the spearman and held, 5 s as sim.js steps it.
  fights.push({
    key: 'bench:gauntlet',
    make: () => {
      const bench = C.testbench.armourBench(C.armourroster.armourRoster().find((entry) => entry.id === 'knight/sallet'));
      const entries = [{ inputs: S.body.normaliseInputs(structuredClone(bench.player)), corner: 'red' }, ...bench.opponents.map((inputs) => ({ inputs: S.body.normaliseInputs(structuredClone(inputs)), corner: 'blue' }))];
      const world = S.sim.createSim({ mode: 'versus', scenario: null, muster: null, entries, seed: 5, place: bench.place, general: null, posts: bench.posts });
      const post = bench.posts.blue[bench.weapons.indexOf('longSpear')];
      S.placeFighter(world.fighters.find((fighter) => fighter.corner === 'red'), post[0] - Math.sign(post[0]) * 2.2, post[1]);
      return world;
    },
    drive: (world) => {
      const orders = S.control.newOrders();
      const held = [world.fighters.find((fighter) => fighter.corner === 'red').id];
      for (let index = 0; index < 5 * 60; index += 1) {
        const command = S.sim.newCommand();
        command.mode = 'versus';
        command.standStill = '';
        command.held = held;
        S.sim.stepSim(world, command, orders);
      }
    },
  });

  // ---- B1b-2: the keys player control writes that no fight above reaches (findings/b1b.md), each fight the source's own test's setup and
  // drive (control.js, weaponarts.js and the finisher an execution starts) ----
  const PB = S.body.P;
  /** test/control.test.js:10-19 played's and test/yardkit-control.test.js:14-22 yard's step: the AI thinks for blue (or nobody), the orders drive red. */
  const playedBy = (world, thinkers) => {
    const orders = S.control.newOrders();
    const step = (seconds) => S.advance(world, seconds, (current, dt) => {
      S.thinkAll(current, dt, new Set(thinkers));
      S.control.directFighter(current, current.fighters[0], orders, dt);
    });
    return { orders, step };
  };
  const bout = (red, blue, { distance = 2.5, seed: boutSeed = 1 } = {}) => S.createWorld([{ inputs: structuredClone(red), corner: 'red' }, { inputs: structuredClone(blue), corner: 'blue' }], { seed: boutSeed, distance });
  // test/control.test.js:107-125 'a tap always strikes': a samurai played (both still), a tap at the air off his side, then at the man's head
  // (control.js:1062-1065 attack: `orderCombo`, `orderComboZone`, `orderComboAt`, `orderAt`).
  fights.push({
    key: 'control:tap',
    make: () => bout(PRESETS.samurai, PRESETS.light),
    drive: (world) => {
      const { orders, step } = playedBy(world, [0, 1]);
      const [me, him] = world.fighters;
      const hips = S.point(me.x, PB.pelvis);
      orders.requests.push({ point: [hips[0], 1.3, hips[2] + 1], strength: 'quick', at: world.time });
      step(1 / 60);
      step(0.5);
      step(1);
      orders.requests.push({ point: S.point(him.x, PB.head), strength: 'quick', at: world.time });
      step(1 / 60);
    },
  });
  // test/control.test.js:127-143 'press and hold': a sumo wrestler played (both still), locked on, a press held at the man (a shove); the man
  // put on the floor and a press held at him: held down (control.js:1161 pressHeld `orderPin`, :1180 goPin).
  fights.push({
    key: 'control:pin',
    make: () => bout(Object.values(PRESETS).find((entry) => entry.style === 'sumo'), PRESETS.light),
    drive: (world) => {
      const { orders, step } = playedBy(world, [0, 1]);
      const him = world.fighters[1];
      orders.lock = him.id;
      step(3);
      orders.holds = [S.point(him.x, PB.pelvis)];
      step(1 / 60);
      step(1);
      him.state = 'down';
      him.motorScale = 0;
      him.downTimer = 10;
      orders.holds = [S.point(him.x, PB.pelvis)];
      step(2);
    },
  });
  // test/control.test.js:186-199 (the special button's last case): a knight's sword let fall, his dagger drawn, his sword offered and taken up
  // again (control.js:1465 doAction 'pickUp' `orderPickup`, :1508/:1522 goPickUp's null).
  fights.push({
    key: 'control:sidearm',
    make: () => bout(PRESETS.knight, PRESETS.light, { distance: 4 }),
    drive: (world) => {
      const { step } = playedBy(world, [0, 1]);
      const me = world.fighters[0];
      S.dropWeapon(world, me, 'dropped', [0.5, 0, 0]);
      let offered = null;
      for (let tick = 0; tick < 40 && offered !== 'pickUp'; tick += 1) {
        step(0.1);
        offered = S.control.contextAction(world, me);
      }
      S.control.doAction(world, me, 'pickUp');
      for (let tick = 0; tick < 40 && me.weapon?.kind === 'dagger'; tick += 1) step(0.1);
    },
  });
  // test/yardkit-control.test.js:11-12 the trainee and his partner, :14-22 yard (seed 3, both still, red played).
  const trainee = { ...PRESETS.ronin, style: 'katana', accessories: [] };
  const partner = { ...PRESETS.knight, style: 'staff' };
  const yardOf = (distance = 4) => S.createWorld([{ inputs: structuredClone(trainee), corner: 'red' }, { inputs: structuredClone(partner), corner: 'blue' }], { seed: 3, distance });
  // test/yardkit-control.test.js:34-43 (its lit yard): a bow laid out to be taken (physics.js:2793 layWeapon `offered`), taken up.
  fights.push({
    key: 'yard:bow',
    make: () => yardOf(),
    drive: (world) => {
      const { step } = playedBy(world, [0, 1]);
      const me = world.fighters[0];
      const here = S.point(me.x, PB.pelvis);
      S.layWeapon(world, 'yumi', [here[0] + 0.5, here[2] + 0.3], { offered: true });
      step(1);
      S.control.contextAction(world, me);
      S.control.doAction(world, me, 'pickUp');
      step(3);
      S.control.contextAction(world, me);
    },
  });
  // test/yardkit-control.test.js:46-58: a harness on its frame (`world.kitStands`, control.js:1312 kitStandNear), too far, then within reach:
  // put on (control.js doAction 'putOn': `taken`, the event).
  fights.push({
    key: 'yard:harness',
    make: () => yardOf(),
    drive: (world) => {
      const { step } = playedBy(world, [0, 1]);
      const me = world.fighters[0];
      const at = S.point(me.x, PB.pelvis);
      world.kitStands = [{ id: 0, x: [at[0] + 6, 0, at[2]], taken: false }];
      step(0.2);
      S.control.contextAction(world, me);
      world.kitStands[0].x = [at[0] + 0.6, 0, at[2]];
      S.control.contextAction(world, me);
      S.control.doAction(world, me, 'putOn');
      S.control.contextAction(world, me);
      S.control.doAction(world, me, 'putOn');
    },
  });
  // test/yardkit-control.test.js:60-68: the brawl's offer (control.js:1344 `offerWrestle`): Wrestle up close, his weapon let fall.
  fights.push({
    key: 'yard:wrestle',
    make: () => yardOf(1.4),
    drive: (world) => {
      const { step } = playedBy(world, [0, 1]);
      const me = world.fighters[0];
      step(0.3);
      me.offerWrestle = true;
      S.control.contextAction(world, me);
      S.control.doAction(world, me, 'wrestle');
    },
  });
  // test/execute.test.js:22-49 opened('dagger', 'none') and :193-215 (the dagger, the player): a contender with a dagger played, a katana man
  // broken open by a big deflect (deflect.js breakOpen), one tap, the execution carried out (finisher.js:781 `struck`), its point left in the
  // man and Pick up drawing it out again (`orderPickup`).
  fights.push({
    key: 'execute:lodged',
    make: () => {
      const world = S.createWorld([{ inputs: { ...structuredClone(PRESETS.contender), style: 'dagger' }, corner: 'red' }, { inputs: { ...structuredClone(PRESETS.contender), style: 'katana' }, corner: 'blue' }], { seed: 1 });
      world.armed = true;
      const [me, him] = world.fighters;
      me.player = true;
      S.placeFighter(me, -1.1 / 2, 0);
      S.placeFighter(him, 1.1 / 2, 0);
      const still = new Set(world.fighters.map((man) => man.id));
      S.advance(world, 0.4, (w, dt) => S.thinkAll(w, dt, still), 1 / 120);
      S.b1b.deflect.breakOpen(world, him, { effects: [] });
      him.executableUntil = world.time + S.WORLD.deflect.big.open;
      return world;
    },
    drive: (world) => {
      const [me, him] = world.fighters;
      const orders = S.control.newOrders();
      const idle = new Set(world.fighters.filter((man) => man !== him).map((man) => man.id));
      const step = (seconds) => S.advance(world, seconds, (w, dt) => {
        S.thinkAll(w, dt, idle);
        S.control.directFighter(w, me, orders, dt);
      }, 1 / 120);
      orders.requests.push({ move: S.control.attackLayout(me.style)[0]?.move, zone: 'head', strength: 'quick', at: world.time });
      for (let t = 0; t < 3; t += 1 / 60) step(1 / 60);
      const left = world.debris.find((piece) => piece.stuck && piece.weapon === 'dagger');
      for (const piece of world.debris) if (piece !== left) piece.taken = true;
      S.control.doAction(world, me, 'pickUp');
      step(3);
    },
  });
  // test/situational-arts.test.js:12-21 scene('judo', 'boxing', 0.55) and :112-121: the judoka's art pressed, a hold taken for the throw
  // (weaponarts.js:298 `clinch.art`), and the throw once he has hold (grappling.js:40-46).
  fights.push({
    key: 'arts:judo',
    make: () => {
      const world = S.createWorld([{ ...PRESETS.contender, style: 'judo' }, { ...PRESETS.contender, style: 'boxing' }], { seed: 1 });
      const [me, him] = world.fighters;
      S.placeFighter(me, 0, 0);
      S.placeFighter(him, 0.55, 0);
      S.advance(world, 0.5);
      me.yaw = 0;
      return world;
    },
    drive: (world) => {
      const [me, him] = world.fighters;
      const orders = S.control.newOrders();
      me.adrenaline = 0.9;
      orders.actions = ['art'];
      S.advance(world, 1 / 60, (current, dt) => S.control.directFighter(current, me, orders, dt));
      orders.actions = [];
      for (let frame = 0; frame < 120 && him.state === 'up'; frame += 1) S.advance(world, 1 / 60, (current, dt) => S.control.directFighter(current, me, orders, dt));
    },
  });
  // test/situational-arts.test.js:127-132 'situational art artGrapple (dagger): it lands', its first try (tools/situational-arts.js:89 CASES and
  // :51 artSurvey: distance 0.5, seed 1; :10-28 artAt): the dagger's hold on a knight taken for the stab (`clinch.art` with `then` and `zone`),
  // and the stab once he has hold (grappling.js:47).
  fights.push({
    key: 'arts:grapple',
    make: () => {
      const world = S.createWorld([{ ...PRESETS.contender, style: 'dagger' }, { ...PRESETS.contender, style: 'longsword', outfit: { kind: 'knight', design: 0 } }], { seed: 1 });
      const [attacker, target] = world.fighters;
      S.placeFighter(attacker, -0.5 / 2, 0);
      S.placeFighter(target, 0.5 / 2, 0);
      S.advance(world, 0.8);
      return world;
    },
    drive: (world) => {
      const attacker = world.fighters[0];
      const spec = S.b1b.moves.MOVES.artGrapple;
      world.events.length = 0;
      if (S.throwPunch(world, attacker, 'artGrapple')) attacker.clinch.art = { throw: Boolean(spec.throw), then: spec.then ?? null, zone: 'throat' };
      S.advance(world, (spec.duration ?? 1) + 1.6);
    },
  });
  // test/evade.test.js:13-24 facing('samurai') and :52-57 'a duck takes the head down under a cut': a level cut at the played man's head and
  // his step out under it (physics.js:4757 startEvade's event: `how` the kind, `from` the striker's id), then :38-42 facing('samurai', 3),
  // stepped out of nothing (`from: null`).
  const facing = (gap = 1.45, seed = 1) => {
    const world = S.createWorld([structuredClone(PRESETS.samurai), { ...structuredClone(PRESETS.samurai), style: 'katana' }], { seed, arena: { halfX: 10, halfZ: 10 } });
    const [striker, man] = world.fighters;
    man.player = true;
    S.advance(world, 0.4, () => {});
    S.placeFighter(striker, -gap / 2, 0);
    S.placeFighter(man, gap / 2, 0);
    striker.yaw = 0;
    man.yaw = Math.PI;
    S.advance(world, 0.2, () => {});
    return world;
  };
  fights.push({
    key: 'evade:duck',
    make: () => facing(),
    drive: (world) => {
      const [striker, man] = world.fighters;
      S.throwPunch(world, striker, 'yokogiri', 'head');
      S.startEvade(world, man);
      S.advance(world, 0.2, () => {});
    },
  });
  fights.push({
    key: 'evade:aside',
    make: () => facing(3),
    drive: (world) => {
      const man = world.fighters[1];
      S.startEvade(world, man);
      S.advance(world, S.WORLD.evade.seconds.aside, () => {});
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
