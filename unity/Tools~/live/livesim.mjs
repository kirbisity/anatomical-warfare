// The live simulation sidecar (slice LS1, route B: the lead's call, 2026-12-05): the game's own JS simulation, stepped live for the Unity
// viewer in a Node 22 child process, exact by construction (it is the engine every golden is pinned to). Node 22, no change to src/.
//
//   node unity/Tools~/live/livesim.mjs        packets on stdin and stdout (protocol.mjs; PROTOCOL.md says every field); exits on stdin's end
//
// A bout is the source's own boundary (src/sim.js): made from a setup (createSim: plain data), stepped with a command and the player's
// orders (stepSim), the player's actions applied between steps (applyAction), recorded as it goes (createRecorder: what replayRecording
// fights again headless). A tick is stepped as src/simworker.js steps one (workerTick): the orders patched, the actions applied, the seconds
// added to the accumulator, fixed SIM_STEP steps of it, at most SIM_WORKER.mostSteps, and past SIM_WORKER.budgetMs the rest dropped; then the
// fight judged as the page judges it after a tick (battleend.js judgeBattle). The seconds a tick may add are capped as simhost.js caps what
// the page owes the worker (SIM_HOST.mostOwed). Every step is written as an HRPL frame by the replay's own encoder (hrpl.mjs), so a live
// fight is read as a replay is, frame for frame: a watch of duel-sengoku is byte for byte unity/Assets/Hacs/Viewer/Replays/duel-sengoku.bytes
// (live-check.mjs).
//
// One tick in flight: Unity sends the next tick when the last one's status has come back, the seconds between summed into it (simhost.js).
// Logs go to stderr; stdout is the packets only.
//
// Play (slice LS4): a tick may carry the player's raw keys and the camera's view instead of a command made by hand ({ keys, view }: the keys
// form); pad.mjs makes them into the command, the orders and the actions as the page's keyboard does, and a player packet goes back with each
// status (what the follow camera and the HUD read of the man played).

import { performance } from 'node:perf_hooks';
import { createEncoder, HRPL_VERSION, loadSource, STATES, Writer, woundLog, writeEventRecord, writePieceStatic, writeShieldEntry, writeWeaponEntry, writeWoundEvent } from '../hrpl.mjs';
import { writeImpacts } from '../impactrecord.mjs';
import { begin, end, FRAME_FLAG, IN, MAN_FLAG, OUT, packetReader, PLAYER_FLAG, PLAYER_MORE, PROTOCOL_VERSION, STATUS_FLAG, TABLE, textOf, textPacket, TICK_FLAG, WINNER, WOUNDS_FLAG, Cursor } from './protocol.mjs';
import { loadPad } from './pad.mjs';
import { feelRecord } from './feel.mjs';
import { lookBlow, lookPlayer } from './look.mjs';
import { createLiveSound } from '../audio/livesound.mjs';
import { BATTLES, namedBattle } from './battles.mjs';

// (slice V1: the sound's feed for Unity, V1-audio's: the ear in, packet 0x8d out; inert to the sim)
const sound = createLiveSound();

const loading = performance.now();
const S = await loadSource();
const sim = await import('../../../src/sim.js');
const { newOrders } = await import('../../../src/control.js');
const { judgeBattle } = await import('../../../src/battleend.js');
const { SIM_WORKER } = await import('../../../src/simworker.js');
const { SIM_HOST } = await import('../../../src/simhost.js');
const { tableOn } = await import('../../../src/tableduel.js');
const { bloodMl, bleedingFast } = await import('../../../src/maiming.js');
const { hurtShare, hurtDueShare } = await import('../../../src/ai.js');
const { collapseAt, concussionCapacity } = await import('../../../src/physics.js');
const { fights } = await import('../replay.mjs');
const { createPad, keyMap } = await loadPad();
// (slice LS3: what the page's drama, hit feel and art drama read of each new event of the world: src/drama.js momentFor, hitfeel.js hitStrength)
// (the banner's words: the page's own tables, src/i18n/words.js; in English, the Unity port's language)
const words = await import('../../../src/i18n/words.js');
words.setLangNow('en');
const loadMs = performance.now() - loading;

// ---- The fights a start may name (else it gives the setup itself) -----------------------------------------------------------------

/**
 * Named setups: the plain data createSim takes, as main.js newBoutSteps makes it. duel-sengoku is the replay's own duel (replay.mjs fights:
 * the roster's plate knight against its Tosei samurai, seed 7, in the sengoku clearing), so a watch of it at seed 7 is that replay.
 */
const NAMED = {
  'duel-sengoku': (seed) => ({
    setup: {
      mode: 'sandbox', scenario: null, muster: null,
      entries: [{ inputs: structuredClone(S.cases.WARRIOR.get('plate')), corner: 'red' }, { inputs: structuredClone(S.cases.WARRIOR.get('tosei')), corner: 'blue' }],
      seed: seed ?? 7, place: 'sengoku', general: null, battleMode: false, simQuality: 'high',
    },
    title: fights(S)['duel-sengoku'].title,
    key: 'duel-sengoku',
    place: 'sengoku',
  }),
  // (Slice C1: the Colosseum flagship's duel, replay.mjs fights 'duel-colosseum': a watch of it at seed 152 is that replay.)
  'duel-colosseum': (seed) => ({
    setup: {
      mode: 'sandbox', scenario: null, muster: null,
      entries: [{ inputs: structuredClone(S.cases.WARRIOR.get('murmillo')), corner: 'red' }, { inputs: structuredClone(S.cases.WARRIOR.get('retiarius')), corner: 'blue' }],
      seed: seed ?? 152, place: 'colosseum', general: null, battleMode: false, simQuality: 'high',
    },
    title: fights(S)['duel-colosseum'].title,
    key: 'duel-colosseum',
    place: 'colosseum',
  }),
};
// (Slice P1: the set battles, battles.mjs: the page's Battle Mode setup of the battle, its cast drawn from the seed.)
for (const [name, battle] of Object.entries(BATTLES)) {
  NAMED[name] = (seed) => {
    const made = namedBattle(name, seed);
    return { setup: made.setup, title: made.title, key: name, place: made.place };
  };
}

// ---- Output: a tick's packets gathered and written at once -------------------------------------------------------------------------

const out = new Writer(1 << 20);
const frameBytes = new Writer(1 << 16);
let stdoutBroken = false;
process.stdout.on('error', () => { stdoutBroken = true; process.exit(0); });

function flush() {
  if (!out.at || stdoutBroken) return out.reset();
  // (a copy: the write may complete later, and `out` is filled again by the next packet)
  process.stdout.write(Buffer.from(out.done()));
  out.reset();
}

const hashWord = (hex) => Number.parseInt(hex, 16) >>> 0;

// ---- The bout ---------------------------------------------------------------------------------------------------------------------

let bout = null;
let bouts = 0;

/** The setup, the header's title and key and the place a start asks for. */
function boutOf(request) {
  if (request.fight) {
    const named = NAMED[request.fight];
    if (!named) throw new Error(`livesim: no fight '${request.fight}' (${Object.keys(NAMED).join(', ')})`);
    const made = named(request.seed);
    return { ...made, title: request.title ?? made.title, key: request.key ?? made.key };
  }
  if (!request.setup) throw new Error('livesim: a start needs `fight` or `setup`');
  const setup = structuredClone(request.setup);
  if (request.seed !== undefined) setup.seed = request.seed;
  return { setup, title: request.title ?? `Live: ${setup.scenario ?? setup.place ?? setup.mode ?? 'a bout'}`, key: request.key ?? 'live', place: request.place ?? setup.place ?? undefined };
}

function start(request) {
  if (bout) finish();
  const { setup, title, key, place } = boutOf(request);
  const world = sim.createSim(setup);
  const orders = Object.assign(newOrders(), request.orders ?? {});
  const command = Object.assign(sim.newCommand(), { mode: setup.mode ?? null }, commandPatch(request.command));
  const recorder = sim.createRecorder(setup, { orders: () => orders, world, hashEvery: request.hashEvery ?? 60 });
  // (slice P1b: a battle's crowd colourings carry a base record each, for their kit: hrpl.mjs `kit`; a duel's men are all drawn in full, so it changes nothing there)
  const encoder = createEncoder(S, world, { title, key, place, live: true, kit: true });
  const wounds = woundLog(world, bloodMl, { keep: false });
  bouts += 1;
  bout = { number: bouts, setup, world, orders, command, recorder, encoder, wounds, accumulator: 0, frames: 0, feelSeen: 0, key: false, sent: { weapons: 0, shields: 0, kinds: 0, texts: 1 }, lost: world.fighters.map(() => NaN), ticks: [] };
  // (the page's keyboard on this bout: pad.mjs, its actions recorded as the tick's are)
  bout.pad = createPad({ world, orders, player: () => bout.command.player, act });
  // ready: the bout's number, the world's hash as made (sim.js worldHash), its men, the step
  let at = begin(out, OUT.ready);
  out.u32(bout.number);
  out.u32(hashWord(sim.worldHash(world)));
  out.u16(world.fighters.length);
  out.f64(sim.SIM_STEP);
  end(out, at);
  // header: the HRPL header to the end of FIGHTERS, its frame count 0 and its tables empty (they come as table packets); `tablesAt` the
  // offset of WEAPONS' count in it, so a reader can splice the tables in to make a file
  frameBytes.reset();
  const tablesAt = encoder.writeHeader(frameBytes, 0);
  at = begin(out, OUT.header);
  out.u32(tablesAt);
  out.bytes(frameBytes.done());
  end(out, at);
  // frame 0: the world as made (what happened as it was made is shown with it)
  const started = performance.now();
  emitFrame();
  status(0, false, started, 0, performance.now() - started);
}

/** The camera's view from where it stands and what it looks at (main.js cameraView and floorAxes). */
function watchView(given) {
  const look = [given.at[0] - given.eye[0], given.at[1] - given.eye[1]];
  const length = Math.hypot(look[0], look[1]) || 1;
  return { eye: [given.eye[0], given.eye[1]], ahead: [look[0] / length, look[1] / length], half: given.half, at: [given.at[0], given.at[1]] };
}

/** A tick's command patch: its fields over the command (`detailShare: null` is undefined, as replayRecording reads a recording's). */
function commandPatch(patch) {
  if (!patch) return {};
  const fields = structuredClone(patch);
  if ('detailShare' in fields && fields.detailShare === null) fields.detailShare = undefined;
  return fields;
}

/**
 * One of the player's actions applied between steps and recorded (sim.js applyAction, as main.js act). One that throws is answered with its error and
 * the tick goes on, as simworker.js does (its recording would throw there on replay).
 */
function act(action) {
  const { world, orders, recorder } = bout;
  recorder.action(action);
  try {
    sim.applyAction(world, action, orders);
  } catch (error) {
    textPacket(out, OUT.error, `livesim: action ${JSON.stringify(action)}: ${error?.stack ?? error}`);
  }
  recorder.actionDone();
}

/** The orders patched key by key, a whole value a key (simworker.js patchOrders). */
function patchOrders(orders, patch) {
  if (!patch) return;
  for (const key of Object.keys(patch)) orders[key] = patch[key];
}

function tick(payload) {
  if (!bout) throw new Error('livesim: a tick with no bout (start one first)');
  const c = new Cursor(payload);
  const dt = c.f64();
  const speed = c.f64();
  const realNow = c.f64(); // the player's clock: the keys' times are on it (a tap of the guard, the run's throttle)
  const flags = c.u8();
  const json = c.left ? JSON.parse(textOf(c.rest())) : {};
  const started = performance.now();
  const { world, orders, recorder, pad } = bout;
  sound.ear(world, json.ear);
  if (json.command) Object.assign(bout.command, commandPatch(json.command));
  patchOrders(orders, json.orders);
  for (const action of json.actions ?? []) act(action);
  // The keys form (LS4): Watch or Play switched, the camera's view, the keys in the order they came, the window's focus lost (pad.mjs).
  if (json.play !== undefined) pad.mode((id) => { bout.command.player = id; }, json.play?.player ?? null);
  if (json.view) pad.setView(json.view);
  for (const key of json.keys ?? []) pad.key(key);
  if (json.blur) pad.blur();
  // (the command as main.js boutCommand makes it for this tick's steps: the view, the stick and the walk from the keys, with a man played)
  if (pad.engaged) Object.assign(bout.command, pad.command(realNow) ?? { view: null, stick: null, walk: null });
  // (Slice P1b: a watched large battle is handed the camera's view too, as main.js boutCommand hands it (`me || tableOn(world) ? cameraView() : null`):
  // its far tiers go by what is watched, tableduel.js watchPlace. `watch` is { eye: [x, z], at: [x, z], half }, the way it looks made as main.js floorAxes.)
  if (json.watch && !pad.engaged && tableOn(world)) bout.command.view = watchView(json.watch);
  if (flags & TICK_FLAG.keyframe) bout.key = true;
  // (Slice P1b: `steps` is a tick of exactly so many steps, whatever the seconds, the budget or the pace: the proof's lockstep (one step a tick is the
  // page at a steady 60 frames a second, judged after each step) and a recording's own schedule fought again (battle-check.mjs --replay).)
  const exact = Number.isInteger(json.steps) && json.steps >= 0;
  if (!exact) bout.accumulator += Math.min(SIM_HOST.mostOwed, Math.max(0, dt * speed));
  const due = exact ? json.steps : Math.min(SIM_WORKER.mostSteps, Math.floor(bout.accumulator / sim.SIM_STEP));
  let steps = 0;
  let cut = false;
  let simMs = 0;
  let recMs = 0;
  for (; steps < due; steps += 1) {
    const before = performance.now();
    recorder.step(bout.command);
    sim.stepSim(world, bout.command, orders);
    recorder.stepDone(world);
    if (!exact) bout.accumulator -= sim.SIM_STEP;
    const stepped = performance.now();
    emitFrame();
    simMs += stepped - before;
    recMs += performance.now() - stepped;
    // (simworker.js: past the budget the time left is dropped, so a fight that cannot keep up runs slower than real time)
    if (!exact && performance.now() - started > SIM_WORKER.budgetMs) {
      steps += 1;
      cut = true;
      bout.accumulator = Math.min(bout.accumulator, sim.SIM_STEP * 0.999);
      break;
    }
  }
  // (A battle decided as the page decides it after a tick: battleend.js, the verdict then the world's.)
  if (!world.stage) judgeBattle(world);
  bout.ticks.push(steps);
  feelPacket(world);
  lookPacket(world);
  textPacket(out, sound.kind, sound.packet(world));
  if (world.verdict && !bout.bannered) bannerPacket(world);
  status(steps, cut, started, simMs, recMs);
}

/** The world now as the bout's next frame: its new table entries, its events, the frame (a keyframe if one was asked for), its wounds. */
function emitFrame() {
  const { encoder, wounds, sent } = bout;
  const frame = bout.frames;
  const from = encoder.collect(frame);
  frameBytes.reset();
  const keyframe = encoder.writeFrame(frame, frameBytes, { key: bout.key });
  bout.key = false;
  const w = wounds.frame(frame);
  // table entries first seen in this frame, before what uses them
  for (; sent.kinds < encoder.kinds.length; sent.kinds += 1) tableEntry(TABLE.kind, sent.kinds, frame, () => out.str(encoder.kinds[sent.kinds]));
  for (; sent.texts < encoder.texts.length; sent.texts += 1) tableEntry(TABLE.text, sent.texts, frame, () => out.str(encoder.texts[sent.texts]));
  for (; sent.weapons < encoder.weapons.length; sent.weapons += 1) tableEntry(TABLE.weapon, sent.weapons, frame, () => writeWeaponEntry(out, encoder.weapons[sent.weapons]));
  for (; sent.shields < encoder.shields.length; sent.shields += 1) tableEntry(TABLE.shield, sent.shields, frame, () => writeShieldEntry(out, encoder.shields[sent.shields]));
  if (encoder.events.length > from) {
    const at = begin(out, OUT.events);
    out.u16(encoder.events.length - from);
    for (let i = from; i < encoder.events.length; i += 1) writeEventRecord(out, encoder.events[i]);
    writeImpacts(out, encoder.impacts.slice(from));
    end(out, at);
  }
  let at = begin(out, OUT.frame);
  out.u32(frame);
  out.u8(keyframe ? FRAME_FLAG.keyframe : 0);
  out.bytes(frameBytes.done());
  end(out, at);
  // wounds: what this frame changed (frame 0: everything, and each man's blood)
  const changed = [];
  w.lost.forEach((value, index) => { if (frame === 0 || !Object.is(value, bout.lost[index])) changed.push(index); });
  if (frame === 0 || changed.length || w.events.length || w.pieces.length) {
    at = begin(out, OUT.wounds);
    out.u32(frame);
    out.u8(frame === 0 ? WOUNDS_FLAG.start : 0);
    if (frame === 0) {
      out.u16(wounds.fighters.length);
      for (const fighter of wounds.fighters) out.f64(fighter.ml);
    }
    out.u16(changed.length);
    for (const index of changed) {
      out.u16(index);
      out.f64(w.lost[index]);
      bout.lost[index] = w.lost[index];
    }
    out.u16(w.events.length);
    for (const detail of w.events) writeWoundEvent(out, detail);
    out.u16(w.pieces.length);
    for (const { piece, row, fresh } of w.pieces) {
      out.u8(fresh ? 1 : 0);
      if (fresh) writePieceStatic(out, piece);
      else out.u16(piece.id);
      for (const value of row) out.f64(value);
    }
    end(out, at);
  }
  bout.frames += 1;
}

function tableEntry(table, index, frame, write) {
  const at = begin(out, OUT.table);
  out.u8(table);
  out.u16(index);
  out.u32(frame);
  write();
  end(out, at);
}

const f32 = (value) => (Number.isFinite(value) ? value : 0);

/**
 * The fight's end as the page's banner says it, once, when the verdict first comes (main.js 1499-1516): a duel's "<how> — <name> wins", how it
 * ended being the last ending event of a man of the losing side; a battle (more than one man a side) has its summary instead (LS5).
 */
function bannerPacket(world) {
  bout.bannered = true;
  const winner = world.verdict.winner;
  const battle = ['red', 'blue'].some((corner) => world.fighters.filter((fighter) => fighter.corner === corner).length > 1);
  const team = world.fighters.filter((fighter) => fighter.corner === winner);
  const ends = ['severed', 'killed', 'bledOut', 'drowned', 'knockout', 'stopped', 'pinned'];
  const ending = [...world.events].reverse().find((event) => ends.includes(event.kind) && world.fighters[event.fighter]?.corner !== winner);
  const kind = ending?.kind ?? 'knockout';
  const name = team.length > 1 ? words.t(winner === 'red' ? 'fight.redTeam' : 'fight.blueTeam') : team.length ? words.tname(team[0].body.inputs.name) : '';
  const text = battle || !team.length ? '' : words.t('fight.wins', { how: words.t(`fight.end.${kind}`), name });
  textPacket(out, OUT.banner, JSON.stringify({ winner, battle, kind, name, text }));
}

/** LS3: the world's new events as the page's pace and camera read them (a feel packet, JSON, before the status; feel.mjs says which and how). */
function feelPacket(world) {
  const list = [];
  for (; bout.feelSeen < world.events.length; bout.feelSeen += 1) {
    const record = feelRecord(world.events[bout.feelSeen]);
    if (record) list.push(record);
  }
  if (list.length) textPacket(out, OUT.feel, JSON.stringify({ events: list }));
}

/** V2: what the page's small views read of the world (a look packet, JSON, before the status; look.mjs says what): the new blows, and the man played when what is said of him changed. */
function lookPacket(world) {
  const blows = [];
  for (bout.lookSeen ??= 0; bout.lookSeen < world.events.length; bout.lookSeen += 1) {
    const record = lookBlow(world.events[bout.lookSeen]);
    if (record) blows.push(record);
  }
  const player = bout.command.player !== null && bout.command.player !== undefined ? world.fighters[bout.command.player] ?? null : null;
  const me = JSON.stringify(lookPlayer(world, player));
  const changed = me !== (bout.lookMe ?? 'null');
  if (!blows.length && !changed) return;
  bout.lookMe = me;
  textPacket(out, OUT.look, `{"blows":${JSON.stringify(blows)},"has":${changed},"me":${me === 'null' ? '{"none":true}' : me}}`);
}

/** The man played, for the follow camera and the HUD (pad.mjs state: main.js followCamera's input, touch.js's buttons); nothing with nobody played. */
function playerPacket() {
  const me = bout.pad.state();
  if (!me) return;
  const at = begin(out, OUT.player);
  out.u16(me.id);
  out.u8((me.down ? PLAYER_FLAG.down : 0) | (me.running ? PLAYER_FLAG.running : 0) | (me.moving ? PLAYER_FLAG.moving : 0) | (me.foe ? PLAYER_FLAG.locked : 0) | (me.walking ? PLAYER_FLAG.walking : 0) | (me.crawling ? PLAYER_FLAG.crawling : 0) | (me.guard ? PLAYER_FLAG.guard : 0) | (me.aimBody ? PLAYER_FLAG.aimBody : 0));
  out.u8((me.artPrimed ? PLAYER_MORE.art : 0) | (me.swapReady ? PLAYER_MORE.swap : 0) | (me.canJump ? PLAYER_MORE.jump : 0) | (me.canStepOut ? PLAYER_MORE.stepOut : 0) | (me.deflects ? PLAYER_MORE.deflects : 0));
  for (const value of me.me) out.f64(value);
  out.f64(me.facing);
  out.f64(me.velocity[0]);
  out.f64(me.velocity[1]);
  out.f64(me.intent ? me.intent[0] : NaN);
  out.f64(me.intent ? me.intent[1] : NaN);
  for (let axis = 0; axis < 3; axis += 1) out.f64(me.foe ? me.foe[axis] : NaN);
  out.str(me.action);
  end(out, at);
}

/** The tick's status: the clock, the verdict, the HUD's numbers for every man (with a man played, the player packet first). */
function status(steps, cut, started, simMs, recMs) {
  const { world, orders } = bout;
  playerPacket();
  const verdict = world.verdict ?? null;
  const at = begin(out, OUT.status);
  out.u32(bout.frames);
  out.u16(steps);
  out.u8((cut ? STATUS_FLAG.cut : 0) | (verdict ? STATUS_FLAG.verdict : 0));
  out.f32(bout.accumulator / sim.SIM_STEP);
  out.f32(performance.now() - started);
  out.f32(simMs);
  out.f32(recMs);
  out.f32(process.memoryUsage.rss() / 1048576);
  out.f64(world.time ?? 0);
  out.u32(hashWord(sim.worldHash(world)));
  out.u8(!verdict ? WINNER.none : verdict.winner === 'red' ? WINNER.red : verdict.winner === 'blue' ? WINNER.blue : WINNER.draw);
  out.str(verdict?.how ?? '');
  out.f64(verdict?.since ?? 0);
  out.i16(orders.lock ?? -1);
  out.u16(world.fighters.length);
  const capacityOf = (fighter) => concussionCapacity(fighter);
  for (const fighter of world.fighters) {
    out.u8(STATES[fighter.state] ?? 2);
    out.u8((fighter.player ? MAN_FLAG.player : 0) | (fighter.panicked ? MAN_FLAG.panicked : 0) | (fighter.dazed > 0 ? MAN_FLAG.dazed : 0) | (fighter.stagger > 0 ? MAN_FLAG.reeling : 0) | (bleedingFast(fighter) ? MAN_FLAG.bleedingFast : 0));
    out.u8(Math.min(255, fighter.knockdowns ?? 0));
    out.f32(f32(1 - hurtShare(fighter)));
    out.f32(f32(1 - hurtDueShare(fighter)));
    out.f32(f32(fighter.stamina));
    out.f32(f32(fighter.concussion / capacityOf(fighter)));
    out.f32(f32((fighter.bloodLost ?? 0) / collapseAt()));
    out.f32(f32(fighter.fear ?? 0));
    out.f32(f32(fighter.adrenaline ?? 0));
    out.f32(f32(fighter.aiConfidence ?? 0));
    out.f32(f32(fighter.stats?.lastHandSpeed ?? 0));
  }
  end(out, at);
}

/** The bout ended: its recording (sim.js createRecorder's, as JSON: what replayRecording fights again). */
function finish() {
  const done = bout;
  bout = null;
  // (Slice P1b: `ticks` is the steps each tick made, in order: a battle is judged after a tick (battleend.js), so its fight is the steps and where the ticks fell;
  // battle-check.mjs --replay fights the recording again on that schedule. sim.js replayRecording does not read it.)
  textPacket(out, OUT.recording, JSON.stringify({ ...done.recorder.finish(done.world), ticks: done.ticks }));
}

// ---- The loop ---------------------------------------------------------------------------------------------------------------------

function onPacket(kind, payload) {
  try {
    if (kind === IN.start) start(JSON.parse(textOf(payload)));
    else if (kind === IN.tick) tick(payload);
    else if (kind === IN.stop) { if (bout) finish(); }
    else throw new Error(`livesim: no packet kind 0x${kind.toString(16)}`);
  } catch (error) {
    // (A bout that threw is not stepped again: its recording goes out with the error, as far as it got.)
    textPacket(out, OUT.error, String(error?.stack ?? error));
    if (bout && kind !== IN.stop) {
      try { finish(); } catch { bout = null; }
    }
  }
  flush();
}

{
  const at = begin(out, OUT.hello);
  out.u16(PROTOCOL_VERSION);
  out.u16(HRPL_VERSION);
  out.f64(loadMs);
  out.str(process.versions.node);
  out.str(process.versions.v8);
  // (LS4: the keys the page answers, for the HUD: pad.mjs keyMap, JSON to the packet's end)
  out.bytes(new TextEncoder().encode(JSON.stringify(keyMap())));
  end(out, at);
  flush();
}

const reader = packetReader(onPacket);
process.stdin.on('data', (chunk) => reader.push(chunk));
// Unity gone (stdin's end: it closed the pipe, quit or died): exit, letting what is written drain first.
process.stdin.on('end', () => {
  setTimeout(() => process.exit(0), 2000).unref();
});
process.stdin.resume();

