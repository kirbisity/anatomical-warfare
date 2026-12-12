// The played-session corpus (slice B1b): player control's proof under PARITY D35. Each session is the flagship duel played by a script of the
// page's keys, its pad's orders and actions (as main.js, touch.js and fightui make them), fought by the sidecar itself (livesim.mjs) with
// `hashEvery: 1`, and kept in the committed form (sessions/<name>.json: start, ticks, expect) with the sidecar's recording (the per-step command,
// orders and actions). C#'s SessionReplayTests replays that recording through its own thinkStep and step, its worldHash at every step against
// expect's. Node 22, no change to src/; live-check.mjs (LS4's) is not touched.
//
//   node unity/Tools~/live/sessions.mjs --write [name...]   rehearse each session here (the same tick as livesim.mjs's, so a script can react to
//                                                          the world: a deflect timed to a blow), fight its ticks through the sidecar, check the
//                                                          sidecar's recording is the rehearsal's, replay it headless (thinkStep, then the step:
//                                                          a hash after each half), and write the file
//   node unity/Tools~/live/sessions.mjs --check [name...]   fight each file's ticks again through the sidecar and replay its recording headless:
//                                                          every hash against the file's (exit 1 if one differs)
//   node --import ./unity/Tools~/live/count-register.mjs unity/Tools~/live/sessions.mjs --coverage
//                                                          the coverage table (sessions/COVERAGE.md): each function of control.js, lowstrike.js,
//                                                          weaponarts.js, runsteer.js and sim.js's played step, the sessions that call it and how
//                                                          often (count-hooks.mjs), and each SIM_ACTIONS kind by the recordings' actions
//
// A tick is cut by the sidecar's budget (SIM_WORKER.budgetMs, wall-clock) only past 45 ms: the ticks here hold at most three steps, and a cut
// tick (its status flag) fails the run, since a cut is the machine's, not the session's. So the sidecar is started clock-free (livesim.mjs
// --clock-free, SRC-MOVE-4): it never cuts, and a session written or checked beside a heavy job is the one written on an idle machine. The
// step-dropping is not what a session means (the rehearsal below takes every step it is due, and a cut never reached a file: --write refused
// it); a tick still takes at most SIM_WORKER.mostSteps.

import { spawn } from 'node:child_process';
import { readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { loadSource } from '../hrpl.mjs';
import { Cursor, IN, OUT, STATUS_FLAG, packetReader, textOf, textPacket, tickPacket, Writer } from './protocol.mjs';
import { loadPad } from './pad.mjs';

const HERE = dirname(fileURLToPath(import.meta.url));
const DIR = join(HERE, 'sessions');
const S = await loadSource();
const sim = await import('../../../src/sim.js');
const physics = await import('../../../src/physics.js');
const control = await import('../../../src/control.js');
const finisher = await import('../../../src/finisher.js');
const { judgeBattle } = await import('../../../src/battleend.js');
const { SIM_WORKER } = await import('../../../src/simworker.js');
const { SIM_HOST } = await import('../../../src/simhost.js');
const { artPrimed } = await import('../../../src/weaponarts.js');
const { P } = await import('../../../src/body.js');
const { MOVES, STYLES } = await import('../../../src/moves.js');
const { createPad } = await loadPad();

// ---- The fights (livesim.mjs NAMED, as it makes them) --------------------------------------------------------------------------------------

const NAMED = {
  'duel-sengoku': (seed) => ({
    mode: 'sandbox', scenario: null, muster: null,
    entries: [{ inputs: structuredClone(S.cases.WARRIOR.get('plate')), corner: 'red' }, { inputs: structuredClone(S.cases.WARRIOR.get('tosei')), corner: 'blue' }],
    seed: seed ?? 7, place: 'sengoku', general: null, battleMode: false, simQuality: 'high',
  }),
  'duel-colosseum': (seed) => ({
    mode: 'sandbox', scenario: null, muster: null,
    entries: [{ inputs: structuredClone(S.cases.WARRIOR.get('murmillo')), corner: 'red' }, { inputs: structuredClone(S.cases.WARRIOR.get('retiarius')), corner: 'blue' }],
    seed: seed ?? 152, place: 'colosseum', general: null, battleMode: false, simQuality: 'high',
  }),
};

// (B5r: a band's battle with orders. livesim.mjs NAMED holds the duels only, so a band's start hands livesim the setup itself (its `setup`,
// livesim.mjs boutOf), made from the roster as NAMED makes a duel: each man `structuredClone(WARRIOR.get(key))`, the red side's first the man
// played (`general`: its general in Battle Mode). The start keeps the band's roster keys (`cast`, which livesim does not read) as a record
// of who fights; a port reads the men from the setup itself.)
const BANDS = {
  // Sengoku foot: a samurai and his ashigaru (spears, two bows) against an odachi man's (spears, two matchlocks), in the sengoku clearing.
  'band-sengoku': {
    place: 'sengoku',
    red: ['tosei', 'ashigaruSpear', 'ashigaruSpear', 'ashigaruSpear', 'ashigaruSpear', 'ashigaruBow', 'ashigaruBow'],
    blue: ['odachi', 'ashigaruSpear', 'ashigaruSpear', 'ashigaruSpear', 'ashigaruSpear', 'teppo', 'teppo'],
  },
  // The same, ten a side: in Battle Mode each general has a guard (battlegeneral.js guardCount: one from ten men).
  'band-sengoku-ten': {
    place: 'sengoku',
    red: ['tosei', ...Array(6).fill('ashigaruSpear'), ...Array(3).fill('ashigaruBow')],
    blue: ['odachi', ...Array(6).fill('ashigaruSpear'), ...Array(3).fill('teppo')],
  },
};

/** The band's setup (createSim's plain data, as main.js newBoutSteps makes a battle's): `battleMode` arms each side's general. */
function bandSetup(band, seed, battleMode) {
  const cast = BANDS[band];
  const entries = [...cast.red.map((key) => ({ key, corner: 'red' })), ...cast.blue.map((key) => ({ key, corner: 'blue' }))]
    .map(({ key, corner }) => ({ inputs: structuredClone(S.cases.WARRIOR.get(key)), corner }));
  return { mode: 'sandbox', scenario: null, muster: null, entries, seed, place: cast.place, general: { corner: 'red', index: 0 }, battleMode, simQuality: 'high' };
}

// ---- The sessions ----------------------------------------------------------------------------------------------------------------------------
//
// keys: [t, key, held s] pressed at t (the player's clock) and let go at t + held; at: [t, (ctx) => tick JSON] once at t; react: [name,
// when(ctx), (ctx) => tick JSON] once, the first tick `when` holds. ctx: { world, orders, command, me(), foe(), time } of the rehearsal.

const pelvisOf = (man) => physics.point(man.x, P.pelvis);
const request = (fields) => (ctx) => ({ orders: { requests: [{ strength: 'quick', ...fields, at: ctx.world.time }] } });
/** A pad move (a request's `move`): the first strike of his style's attacks. */
const padMove = (zone) => (ctx) => {
  const move = Object.keys(STYLES[ctx.me().style]?.attacks ?? {}).find((name) => MOVES[name]?.kind === 'strike');
  return { orders: { requests: [{ move, zone, strength: 'quick', at: ctx.world.time }] } };
};
const foeAt = (part, off = [0, 0, 0], fields = {}) => (ctx) => {
  const at = physics.point(ctx.foe().x, P[part]);
  return { orders: { requests: [{ strength: 'quick', ...fields, point: [at[0] + off[0], at[1] + off[1], at[2] + off[2]], at: ctx.world.time }] } };
};

const SESSIONS = {
  // Walk and run with the throttle (W, Shift held), circling, back; walk mode (V) with its keys and its run; the window's focus lost.
  'sengoku-walk-run': {
    fight: 'duel-sengoku', seed: 8, player: 0, seconds: 13,
    keys: [[0.3, 'w', 2.8], [1.0, 'shift', 1.6], [3.3, 'a', 1.0], [4.5, 'd', 0.6], [5.2, 's', 0.6], [6.0, 'v', 0.05], [6.2, 'w', 1.8], [7.0, 'a', 0.5],
      [7.2, 'shift', 0.6], [8.5, 'v', 0.05], [9.0, 'w', 0.4], [10.5, 'w', 1.6], [10.6, 'shift', 1.2]],
    at: [[9.6, () => ({ blur: true })]],
  },
  // Lock (Tab), guard held and tapped (T), every attack key at the head and at the body (B), step out (E), jump (Space), a rush, a roll, a collar tie.
  'sengoku-lock-strikes': {
    fight: 'duel-sengoku', seed: 8, player: 0, seconds: 14,
    keys: [[0.3, 'w', 1.5], [1.6, 'tab', 0.08], [2.4, 't', 0.8], [3.4, 'j', 0.07], [3.9, 'k', 0.07], [4.4, 'h', 0.07], [4.9, 'u', 0.07], [5.4, 'l', 0.07],
      [5.9, 'o', 0.07], [6.4, 'i', 0.07], [6.9, 'n', 0.07], [7.4, 'm', 0.07], [7.9, ',', 0.07], [8.4, 'y', 0.07], [8.8, 'b', 0.05], [9.0, 'j', 0.07],
      [9.5, 'k', 0.07], [10.0, 'e', 0.07], [10.6, 't', 0.08], [11.2, ' ', 0.07], [11.8, 'r', 0.07], [12.3, 'q', 0.07], [12.8, 'g', 0.07], [13.3, 'tab', 0.08]],
  },
  // Down to crawl (C), crawling, up in stages; down refused while locked on; a jump standing and one in a run.
  'sengoku-crawl-jump': {
    fight: 'duel-sengoku', seed: 8, player: 0, seconds: 11,
    keys: [[0.5, 'c', 0.05], [1.0, 'w', 1.5], [3.0, 'c', 0.05], [4.5, 'tab', 0.08], [5.0, 'c', 0.05], [5.5, 'tab', 0.08], [6.0, ' ', 0.07], [6.5, 'w', 1.2],
      [6.6, 'shift', 0.9], [7.1, ' ', 0.07]],
  },
  // The pad's requests: each line at each strength, a combination tapped twice, a pad move, taps on him (off him: a cut from that side; on his
  // chest: a point), a press held (a shove), a tap in the air, and a blow with no lock (attackMark).
  'sengoku-requests': {
    fight: 'duel-sengoku', seed: 8, player: 0, seconds: 13,
    keys: [[0.3, 'w', 1.2], [1.5, 'tab', 0.08], [11.0, 'tab', 0.08]],
    at: [[2.5, request({ line: 'high' })], [3.2, request({ line: 'mid', strength: 'heavy' })], [3.9, request({ line: 'low' })], [4.6, request({ line: 'close' })],
      [5.3, request({ line: 'lunge' })], [6.0, request({ line: 'high', strength: 'combo' })], [6.2, request({ line: 'high', strength: 'combo' })],
      [7.0, padMove('head')], [7.8, foeAt('head', [0, 0.25, 0.6])], [8.6, foeAt('pelvis', [0, 0.35, 0])],
      [9.4, (ctx) => ({ orders: { holds: [pelvisOf(ctx.foe())] } })], [10.2, (ctx) => ({ orders: { requests: [{ strength: 'quick', point: [pelvisOf(ctx.me())[0] - 2, 1.2, pelvisOf(ctx.me())[2] + 2], at: ctx.world.time }] } })],
      [11.5, request({ line: 'high' })], [12.2, request({ line: 'mid', strength: 'heavy' })]],
  },
  // The samurai played (fighter 1): in at the knight, locked on, the special action of the moment (F), the art when charged (P), the sidearm (.).
  'sengoku-samurai': {
    fight: 'duel-sengoku', seed: 8, player: 1, seconds: 13,
    keys: [[0.3, 'w', 1.5], [1.6, 'tab', 0.08], [2.4, 'j', 0.07], [3.0, 'k', 0.07], [3.6, 'f', 0.05], [4.4, 'p', 0.05], [5.0, '.', 0.05], [6.0, 't', 0.6],
      [7.0, 'j', 0.07], [7.6, 'f', 0.05], [8.4, 'p', 0.05], [9.2, '.', 0.05], [10.0, 'f', 0.05], [11.0, 'u', 0.07], [12.0, 'f', 0.05]],
  },
  // The murmillo played: in behind his shield, a press (the shield's bash), the guard held, his strikes, the special action and the art.
  'colosseum-murmillo': {
    fight: 'duel-colosseum', seed: 152, player: 0, seconds: 13,
    keys: [[0.3, 'w', 1.6], [1.8, 'tab', 0.08], [2.5, 't', 0.9], [4.0, 'j', 0.07], [4.6, 'k', 0.07], [6.0, 'f', 0.05], [7.0, 'p', 0.05], [8.0, 'u', 0.07],
      [9.0, 'e', 0.07], [10.0, 'l', 0.07], [11.0, 'f', 0.05], [12.0, 'p', 0.05]],
    at: [[3.5, (ctx) => ({ orders: { holds: [pelvisOf(ctx.foe())] } })], [5.0, request({ line: 'mid', strength: 'heavy' })], [5.6, request({ line: 'close' })],
      [8.6, request({ line: 'high', strength: 'combo' })], [8.8, request({ line: 'high', strength: 'combo' })]],
  },
  // The retiarius played: the net and the trident at range and close, the guard tapped (a dodge, his hands his own), step out.
  'colosseum-retiarius': {
    fight: 'duel-colosseum', seed: 152, player: 1, seconds: 12,
    keys: [[0.3, 'w', 1.0], [1.4, 'tab', 0.08], [2.0, 'j', 0.07], [2.8, 'k', 0.07], [3.6, 't', 0.08], [4.4, 'e', 0.07], [5.2, 'f', 0.05], [6.0, 'u', 0.07],
      [7.0, 't', 0.08], [8.0, 'p', 0.05], [9.0, 'l', 0.07], [10.0, 'f', 0.05], [11.0, 'j', 0.07]],
    at: [[6.5, request({ line: 'lunge' })], [7.5, request({ line: 'low' })], [9.5, request({ line: 'close' })]],
  },
  // The fight AI plays the knight (autopilot, a trailer's capture) until the samurai is down; then the player has him: a blow at the man on the
  // floor (the low strike), the special action (the finisher when offered), a press on him (the pin).
  'sengoku-autopilot-down': {
    fight: 'duel-sengoku', seed: 8, player: 0, seconds: 30, command: { autopilot: true },
    react: [
      ['down', (ctx) => ctx.foe() && ctx.foe().state !== 'up', () => ({ command: { autopilot: false } })],
      ['low', (ctx) => ctx.once.has('down') && ctx.foe().state !== 'up' && !ctx.me().punch, request({ line: 'low' })],
      // (the special action as the pad's F puts it, in the orders' actions: a tick's `actions` are applyAction's objects, and a bare 'finish'
      // there is no action, B4a's finding; B4 re-recorded this session for it)
      ['finish', (ctx) => ctx.once.has('low') && control.contextAction(ctx.world, ctx.me()) === 'finish', () => ({ orders: { actions: ['finish'] } })],
      ['pin', (ctx) => ctx.once.has('low') && ctx.foe().state !== 'up' && ctx.world.time > ctx.at.low + 2, (ctx) => ({ orders: { holds: [pelvisOf(ctx.foe())] } })],
    ],
  },
  // Deflects timed to his blows (the guard tapped with a weapon in hand as a blow comes), the art it charges (P), the execution asked for in a
  // big deflect's window (a request) and carried out.
  'sengoku-deflect': {
    fight: 'duel-sengoku', seed: 8, player: 0, seconds: 24,
    keys: [[0.3, 'w', 1.2], [1.5, 'tab', 0.08]],
    repeat: [
      ['tap', (ctx) => { const p = ctx.foe()?.punch; return p && p.target === ctx.me().id && p.t > 0.05 && p.t < 0.25; }, () => ({ keys: [{ key: 't', down: true }, { key: 't', down: false }] }), 0.6],
      ['art', (ctx) => artPrimed(ctx.me()), () => ({ keys: [{ key: 'p', down: true }, { key: 'p', down: false }] }), 1.0],
      ['execute', (ctx) => Boolean(finisher.executionOffered(ctx.world, ctx.me(), { locked: ctx.orders.lock })), request({ line: 'high' }), 1.0],
    ],
  },
  // In close on the samurai, locked on, the special action of each moment pressed again and again (F): the clinch when it is offered, then
  // what the hold offers (a throw); a press held on him (a shove, or the pin once he is down).
  'sengoku-clinch': {
    fight: 'duel-sengoku', seed: 8, player: 0, seconds: 12,
    keys: [[0.3, 'w', 3.2], [1.4, 'tab', 0.08], [3.0, 'f', 0.05], [3.6, 'f', 0.05], [4.2, 'f', 0.05], [4.8, 'f', 0.05], [5.6, 'f', 0.05], [6.4, 'f', 0.05],
      [7.2, 'w', 1.0], [8.4, 'f', 0.05], [9.2, 'f', 0.05], [10.0, 'f', 0.05]],
    at: [[7.8, (ctx) => ({ orders: { holds: [pelvisOf(ctx.foe())] } })], [10.6, (ctx) => ({ orders: { holds: [pelvisOf(ctx.foe())] } })]],
  },
  // test/execute.test.js:150-179 'through a real big deflect': the guard up at the last moment of his cut (the test's 0.06 s before a cut that
  // lands 0.26 s after it is thrown: within WORLD.deflect.big's share of the window), the striker broken open, one tap (a request) and the
  // execution carried out (finisher.js:781 `struck` once its point is home).
  'sengoku-execute': {
    fight: 'duel-sengoku', seed: 8, player: 0, seconds: 24,
    keys: [[0.3, 'w', 1.2], [1.5, 'tab', 0.08]],
    // (The test's guard is held from 0.2 s of a cut whose extendUntil is 0.36 till the deflect: here from that share of his blow's own, and let
    // go once no blow of his is coming at me.)
    repeat: [
      ['guard', (ctx) => { const p = ctx.foe()?.punch; return !ctx.orders.guard && p && p.target === ctx.me().id && p.t >= (p.spec.extendUntil ?? 0.36) * (0.2 / 0.36) && p.t < (p.spec.extendUntil ?? 0.36); }, () => ({ keys: [{ key: 't', down: true }] }), 0.05],
      ['release', (ctx) => { const p = ctx.foe()?.punch; return ctx.orders.guard && !(p && p.target === ctx.me().id); }, () => ({ keys: [{ key: 't', down: false }] }), 0.05],
      ['execute', (ctx) => Boolean(finisher.executionOffered(ctx.world, ctx.me(), { locked: ctx.orders.lock })), request({ line: 'high' }), 1.0],
    ],
  },
  // Watch and Play switched mid-bout (the page's segmented modes): watched from 3 s, played again from 5 s.
  'sengoku-watch-play': {
    fight: 'duel-sengoku', seed: 8, player: 0, seconds: 8,
    keys: [[0.3, 'w', 2.0], [5.4, 'w', 1.5]],
    at: [[3.0, () => ({ play: { player: null } })], [5.0, () => ({ play: { player: 0 } })]],
  },
  // B5r: a side's orders by the order bar's keys (command.js COMMAND_ORDERS), the samurai commanding his band (not Battle Mode: anyone
  // leads a side of four or more): To me as he walks off (the march keeping the formation), Advance, Hold, the four shapes and Original,
  // Fall back, Free, a Charge the way the camera looks, Hold fire and Fire at will.
  'band-orders': {
    band: 'band-sengoku', seed: 3, battleMode: false, player: 0, seconds: 22,
    keys: [[0.4, '7', 0.05], [0.8, 'w', 1.6], [3.0, '6', 0.05], [5.0, '9', 0.05], [6.4, 'z', 0.05], [7.8, 'x', 0.05], [9.2, 'b', 0.05],
      [10.6, ';', 0.05], [12.0, '=', 0.05], [13.6, '5', 0.05], [15.4, '0', 0.05], [16.2, 'h', 0.05], [17.0, '8', 0.05], [19.0, 'h', 0.05], [20.0, '9', 0.05]],
  },
  // B5r: the arms and the last charge in Battle Mode (battlegeneral.js armGenerals: the samurai his side's general, his guard, the rally
  // gesture with each order): the arm chosen with ] and [ (the foot, the shot, all), an arm's Hold and Advance, Hold fire, To me to all, the
  // last charge (') and an order refused after it.
  'band-general': {
    band: 'band-sengoku-ten', seed: 5, battleMode: true, player: 0, seconds: 20,
    keys: [[0.5, ']', 0.05], [0.9, '9', 0.05], [2.0, ']', 0.05], [2.4, '6', 0.05], [4.2, 'h', 0.05], [5.0, '[', 0.05], [5.3, '[', 0.05],
      [5.8, '7', 0.05], [6.2, 'w', 1.2], [9.0, ']', 0.05], [9.4, '8', 0.05], [11.0, '[', 0.05], [11.5, 'b', 0.05], [13.0, "'", 0.05], [14.5, '9', 0.05],
      [15.0, "'", 0.05]],
  },
};

// ---- The rehearsal: livesim.mjs's start and tick, here ------------------------------------------------------------------------------------

function mulberry(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

const commandPatch = (patch) => {
  if (!patch) return {};
  const fields = structuredClone(patch);
  if ('detailShare' in fields && fields.detailShare === null) fields.detailShare = undefined;
  return fields;
};

/** The camera behind the man played, looking past him at his man (or the way he faces): main.js cameraView's { eye, at, half }, JS axes. */
function viewOf(world, id) {
  const me = id === null || id === undefined ? null : world.fighters[id];
  if (!me) return null;
  const at = pelvisOf(me);
  const foe = physics.opponentFor(world, me);
  let dir = [Math.cos(me.yaw), -Math.sin(me.yaw)];
  if (foe) {
    const to = [foe.x[P.pelvis * 3] - at[0], foe.x[P.pelvis * 3 + 2] - at[2]];
    const length = Math.hypot(to[0], to[1]);
    if (length > 1e-3) dir = [to[0] / length, to[1] / length];
  }
  return { eye: [at[0] - dir[0] * 3.5, at[2] - dir[1] * 3.5], at: [at[0] + dir[0] * 0.5, at[2] + dir[1] * 0.5], half: 0.6 };
}

function startOf(session) {
  const command = { player: session.player, ...(session.command ?? {}) };
  // (B5r: a band's start gives livesim the setup itself, and keeps its roster keys as a record)
  if (session.band) return { setup: bandSetup(session.band, session.seed, session.battleMode), cast: { band: session.band, ...BANDS[session.band] }, command, hashEvery: 1 };
  return { fight: session.fight, seed: session.seed, command, hashEvery: 1 };
}

/** The setup a start makes (livesim.mjs boutOf): a named fight's, or the start's own (a copy, its `seed` over the setup's where given). */
function setupOf(start) {
  if (start.fight) return NAMED[start.fight](start.seed);
  const setup = structuredClone(start.setup);
  if (start.seed !== undefined) setup.seed = start.seed;
  return setup;
}

function rehearse(session) {
  const start = startOf(session);
  const setup = setupOf(start);
  const world = sim.createSim(setup);
  const orders = control.newOrders();
  const command = Object.assign(sim.newCommand(), { mode: setup.mode ?? null }, commandPatch(start.command));
  const recorder = sim.createRecorder(setup, { orders: () => orders, world, hashEvery: 1 });
  const errors = [];
  const act = (action) => {
    recorder.action(action);
    try {
      sim.applyAction(world, action, orders);
    } catch (error) {
      errors.push(`${JSON.stringify(action)}: ${error?.message ?? error}`);
    }
    recorder.actionDone();
  };
  const pad = createPad({ world, orders, player: () => command.player, act });
  const random = mulberry(session.tickSeed ?? 11);
  const keys = (session.keys ?? []).flatMap(([t, key, held]) => [{ key, down: true, t }, { key, down: false, t: t + held }]).sort((a, b) => a.t - b.t);
  const once = new Set();
  const at = {};
  const last = {};
  const ctx = { world, orders, command, once, at, me: () => world.fighters[command.player ?? session.player], foe: () => physics.opponentFor(world, world.fighters[command.player ?? session.player]) };
  const ticks = [];
  let accumulator = 0;
  let clock = 0;
  let next = 0;
  const merge = (json, more) => {
    if (!more) return;
    for (const [key, value] of Object.entries(more)) {
      if (key === 'keys' || key === 'actions') json[key] = [...(json[key] ?? []), ...value];
      else if (key === 'orders' || key === 'command') json[key] = { ...(json[key] ?? {}), ...value };
      else json[key] = value;
    }
  };
  while (clock < session.seconds) {
    const dt = 0.008 + random() * 0.04;
    clock += dt;
    const json = {};
    const view = viewOf(world, command.player);
    if (view) json.view = view;
    const pressed = [];
    while (next < keys.length && keys[next].t <= clock) pressed.push(keys[next++]);
    if (pressed.length) json.keys = pressed;
    for (const [t, make] of session.at ?? []) if (t <= clock && !once.has(`at${t}`)) { once.add(`at${t}`); merge(json, make(ctx)); }
    for (const [name, when, make] of session.react ?? []) if (!once.has(name) && when(ctx)) { once.add(name); at[name] = world.time; merge(json, make(ctx)); }
    for (const [name, when, make, every] of session.repeat ?? []) {
      if (world.time - (last[name] ?? -Infinity) < every || !when(ctx)) continue;
      last[name] = world.time;
      once.add(name);
      const made = make(ctx);
      if (made.keys) made.keys = made.keys.map((k) => ({ ...k, t: clock }));
      merge(json, made);
    }
    ticks.push({ dt, realNow: clock, json });
    // livesim.mjs tick: the command, the orders, the actions, then the keys form, then the steps and the verdict.
    if (json.command) Object.assign(command, commandPatch(json.command));
    // (A copy, as the sidecar parses its own from the tick's JSON: the step's control shifts requests off the orders, which must not
    // reach the tick kept for the file.)
    if (json.orders) for (const key of Object.keys(json.orders)) orders[key] = structuredClone(json.orders[key]);
    for (const action of json.actions ?? []) act(action);
    if (json.play !== undefined) pad.mode((id) => { command.player = id; }, json.play?.player ?? null);
    if (json.view) pad.setView(json.view);
    for (const key of json.keys ?? []) pad.key(key);
    if (json.blur) pad.blur();
    if (pad.engaged) Object.assign(command, pad.command(clock) ?? { view: null, stick: null, walk: null });
    accumulator += Math.min(SIM_HOST.mostOwed, Math.max(0, dt));
    const due = Math.min(SIM_WORKER.mostSteps, Math.floor(accumulator / sim.SIM_STEP));
    for (let s = 0; s < due; s += 1) {
      recorder.step(command);
      sim.stepSim(world, command, orders);
      recorder.stepDone(world);
      accumulator -= sim.SIM_STEP;
    }
    if (!world.stage) judgeBattle(world);
  }
  return { start, ticks, recording: recorder.finish(world), errors, reached: [...once] };
}

// ---- The sidecar ------------------------------------------------------------------------------------------------------------------------

class Sidecar {
  constructor() {
    this.child = spawn(process.execPath, [join(HERE, 'livesim.mjs'), '--clock-free'], { stdio: ['pipe', 'pipe', 'inherit'] });
    this.queue = [];
    this.waiting = null;
    const reader = packetReader((kind, payload) => { this.queue.push({ kind, payload: payload.slice() }); this.wake(); });
    this.child.stdout.on('data', (chunk) => reader.push(chunk));
    this.child.on('exit', () => this.wake());
  }
  wake() { const w = this.waiting; this.waiting = null; w?.(); }
  async next() {
    while (!this.queue.length) {
      if (this.child.exitCode !== null) throw new Error(`sessions: the sidecar exited (${this.child.exitCode})`);
      await new Promise((done) => { this.waiting = done; });
    }
    return this.queue.shift();
  }
  async ask(bytes, until) {
    this.child.stdin.write(Buffer.from(bytes));
    const got = [];
    for (;;) {
      const packet = await this.next();
      got.push(packet);
      if (packet.kind === until) return got;
    }
  }
  close() { this.child.stdin.end(); }
}

const writer = new Writer(1 << 12);
const startBytes = (request) => { writer.reset(); textPacket(writer, IN.start, JSON.stringify(request)); return writer.done().slice(); };
const tickBytes = (tick) => { writer.reset(); tickPacket(writer, tick); return writer.done().slice(); };
const stopBytes = () => { writer.reset(); const at = writer.at; writer.u32(1); writer.u8(IN.stop); return writer.done().slice(at); };

/** A session's ticks fought by the sidecar: its recording (text), the errors it sent, and the ticks its budget cut. */
async function fight(sidecar, start, ticks) {
  const errors = [];
  let cut = 0;
  const take = (packets) => {
    for (const { kind, payload } of packets) {
      if (kind === OUT.error) errors.push(textOf(payload).split('\n')[0]);
      // status: frames u32, steps u16, flags u8 (STATUS_FLAG.cut)
      if (kind === OUT.status && new Cursor(payload, 6).u8() & STATUS_FLAG.cut) cut += 1;
    }
  };
  take(await sidecar.ask(startBytes(start), OUT.status));
  for (const tick of ticks) take(await sidecar.ask(tickBytes({ dt: tick.dt, speed: 1, realNow: tick.realNow, json: tick.json }), OUT.status));
  const packets = await sidecar.ask(stopBytes(), OUT.recording);
  take(packets);
  return { recording: textOf(packets.at(-1).payload), errors, cut };
}

// ---- The recording replayed here, a hash after each half ---------------------------------------------------------------------------------

function restoreOrders(orders, from) {
  for (const key of Object.keys(orders)) if (!(key in from)) delete orders[key];
  Object.assign(orders, structuredClone(from));
}

/** sim.js replayRecording with thinkStep and the step apart: the hash after each think and after each step (the world as made first). */
function replaySplit(recording, onAction = null) {
  const world = sim.createSim(recording.setup);
  const orders = control.newOrders();
  let command = sim.newCommand();
  const thinks = [];
  const hashes = [sim.worldHash(world)];
  for (const entry of recording.stream) {
    if (entry.o) restoreOrders(orders, entry.o);
    else if (entry.a) {
      onAction?.(entry.a);
      sim.applyAction(world, entry.a, orders);
    } else if (entry.s) {
      command = { ...command, ...structuredClone(entry.s) };
      if (command.detailShare === null) command.detailShare = undefined;
      sim.thinkStep(world, command, orders, sim.SIM_STEP);
      thinks.push(sim.worldHash(world));
      physics.step(world, sim.SIM_STEP);
      hashes.push(sim.worldHash(world));
    }
  }
  return { world, thinks, hashes };
}

const expectOf = (recording) => ({ steps: recording.steps, hash: recording.hash, hashes: recording.stream.filter((e) => e.h).map((e) => e.h) });

// ---- Main ---------------------------------------------------------------------------------------------------------------------------------

const names = process.argv.slice(3).filter((a) => !a.startsWith('--'));
const mode = process.argv[2];
let failed = 0;
const verdict = (ok, line) => { if (!ok) failed += 1; console.log(`${ok ? 'PASS' : 'FAIL'} ${line}`); };
const fileOf = (name) => join(DIR, `${name}.json`);
const sessionFiles = () => readdirSync(DIR).filter((f) => f.endsWith('.json') && f !== 'knight-closes.json').map((f) => f.slice(0, -5)).sort();

if (mode === '--write') {
  const sidecar = new Sidecar();
  if ((await sidecar.next()).kind !== OUT.hello) throw new Error('sessions: no hello');
  for (const name of names.length ? names : Object.keys(SESSIONS)) {
    const session = SESSIONS[name];
    if (!session) throw new Error(`sessions: no session '${name}' (${Object.keys(SESSIONS).join(', ')})`);
    const made = rehearse(session);
    const fought = await fight(sidecar, made.start, made.ticks);
    const same = fought.recording === JSON.stringify(made.recording);
    const recording = JSON.parse(fought.recording);
    const split = replaySplit(recording);
    const expect = expectOf(recording);
    const agrees = JSON.stringify(split.hashes) === JSON.stringify(expect.hashes) && split.hashes.at(-1) === expect.hash;
    const ok = same && agrees && !fought.cut && !fought.errors.length && !made.errors.length;
    verdict(ok, `${name}: ${made.ticks.length} ticks, ${expect.steps} steps, hash ${expect.hash}; the sidecar's recording ${same ? 'is' : 'is NOT'} the rehearsal's; replayed (think, step) ${agrees ? 'agrees' : 'DIFFERS'}; cut ${fought.cut}; errors ${[...made.errors, ...fought.errors].join(' | ') || 'none'}; reached ${made.reached.join(' ') || '-'}`);
    if (!ok) continue;
    writeFileSync(fileOf(name), `${JSON.stringify({ version: 1, about: name, start: made.start, ticks: made.ticks, expect: { ...expect, thinks: split.thinks }, recording })}\n`);
  }
  sidecar.close();
} else if (mode === '--check') {
  const sidecar = new Sidecar();
  if ((await sidecar.next()).kind !== OUT.hello) throw new Error('sessions: no hello');
  for (const name of names.length ? names : sessionFiles()) {
    const file = JSON.parse(readFileSync(fileOf(name), 'utf8'));
    const fought = await fight(sidecar, file.start, file.ticks);
    const recording = JSON.parse(fought.recording);
    const got = expectOf(recording);
    const same = got.steps === file.expect.steps && got.hash === file.expect.hash && JSON.stringify(got.hashes) === JSON.stringify(file.expect.hashes);
    const split = replaySplit(file.recording);
    const halves = JSON.stringify(split.thinks) === JSON.stringify(file.expect.thinks) && JSON.stringify(split.hashes) === JSON.stringify(file.expect.hashes);
    let first = '';
    if (!same) {
      const at = got.hashes.findIndex((h, i) => h !== file.expect.hashes[i]);
      first = ` (first at step ${at}: ${got.hashes[at]} against ${file.expect.hashes[at]})`;
    }
    verdict(same && halves && !fought.cut, `${name}: fought again ${got.steps} steps, hash ${got.hash}: ${same ? 'the file\'s' : 'DIFFERENT'}${first}; its recording replayed (think, step): ${halves ? 'the file\'s' : 'DIFFERENT'}; cut ${fought.cut}`);
  }
  sidecar.close();
} else if (mode === '--coverage') {
  if (!('__hacsCount' in globalThis) && !process.execArgv.join(' ').includes('count-register')) throw new Error('sessions --coverage: run with node --import ./unity/Tools~/live/count-register.mjs');
  const FILES = ['control.js', 'lowstrike.js', 'weaponarts.js', 'runsteer.js'];
  const functions = [];
  for (const file of FILES) {
    const text = readFileSync(join(HERE, '..', '..', '..', 'src', file), 'utf8');
    for (const m of text.matchAll(/^(?:export )?function (\w+)\(/gm)) functions.push(`${file}:${m[1]}`);
  }
  for (const name of ['newCommand', 'walkAbout', 'walkMode', 'thinkStep', 'stepSim', 'applyAction']) functions.push(`sim.js:${name}`);
  const files = names.length ? names : sessionFiles();
  const counts = {};
  const kinds = {};
  for (const name of files) {
    const file = JSON.parse(readFileSync(fileOf(name), 'utf8'));
    const mine = {};
    globalThis.__hacsCount = (key) => { mine[key] = (mine[key] ?? 0) + 1; };
    replaySplit(file.recording, (action) => { (kinds[action.kind] ??= {})[name] = ((kinds[action.kind] ??= {})[name] ?? 0) + 1; });
    globalThis.__hacsCount = undefined;
    for (const [key, n] of Object.entries(mine)) (counts[key] ??= {})[name] = n;
  }
  let md = '# The session corpus\' coverage (slice B1b)\n\nMade by `node --import ./unity/Tools~/live/count-register.mjs unity/Tools~/live/sessions.mjs --coverage` from the committed '
    + 'sessions\' recordings, replayed headless with a call counter on each top-level function (count-hooks.mjs). "ported, unverified": no session calls it.\n\n'
    + '| function | sessions | calls |\n|---|---|---:|\n';
  let reached = 0;
  for (const key of functions) {
    const by = counts[key] ?? {};
    const total = Object.values(by).reduce((a, b) => a + b, 0);
    if (total) reached += 1;
    md += `| ${key} | ${total ? Object.keys(by).join(', ') : 'ported, unverified'} | ${total} |\n`;
  }
  md += '\n| SIM_ACTIONS kind | sessions | calls |\n|---|---|---:|\n';
  for (const [kind, by] of Object.entries(kinds).sort()) md += `| ${kind} | ${Object.keys(by).join(', ')} | ${Object.values(by).reduce((a, b) => a + b, 0)} |\n`;
  md += `\n${reached} of ${functions.length} functions reached by ${files.length} sessions.\n`;
  writeFileSync(join(DIR, 'COVERAGE.md'), md);
  console.log(`coverage: ${reached} of ${functions.length} functions reached by ${files.length} sessions (sessions/COVERAGE.md)`);
} else {
  console.log('sessions.mjs: --write [name...] | --check [name...] | --coverage (with the count hook registered)');
  process.exit(2);
}
process.exit(failed ? 1 : 0);
