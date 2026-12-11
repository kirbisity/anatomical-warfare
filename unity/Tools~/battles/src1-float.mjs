// SRC-1: the legion floater. Runs the JS legion scenario (corpus-scenario-legion, seed 1) as G10 fought it (thinkAll, step 1/60 s,
// judged after each step; --keep-jumpers: the fix emulated through world.keepFull) and prints, for man --man (default 9), his state, pelvis height and every contact that holds him up.
//   node unity/Tools~/battles/src1-float.mjs [--man 9] [--from 1880] [--to 1960] [--every 1]
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
const HERE = dirname(fileURLToPath(import.meta.url));
const arg = (n, d) => { const i = process.argv.indexOf(n); return i >= 0 ? Number(process.argv[i + 1]) : d; };
await import('../probe/register.mjs');
const { loadSource } = await import('../hrpl.mjs');
const { corpus } = await import('../probe/corpus.mjs');
const S = await loadSource();
const [fight] = corpus(S, 'scenario:legion').filter((c) => c.key === 'scenario:legion');
S.TABLE_DUEL.enabled = Boolean(fight.table);
const world = fight.make();
const man = arg('--man', 9), from = arg('--from', 1880), to = arg('--to', 1960), every = arg('--every', 1);
const judge = S.e4c.battleend.judgeBattle;
const P = S.P;
const pelvisOf = (f) => [f.x[P.pelvis * 3], f.x[P.pelvis * 3 + 1], f.x[P.pelvis * 3 + 2]];
const dump = (step) => {
  const f = world.fighters[man];
  const [x, y, z] = pelvisOf(f);
  let lo = Infinity, hi = -Infinity;
  for (let i = 0; i < f.x.length / 3; i += 1) { lo = Math.min(lo, f.x[i * 3 + 1]); hi = Math.max(hi, f.x[i * 3 + 1]); }
  const floor = S.floorUnder(world.arena, z, x, y);
  const near = world.horses.filter((h) => Math.hypot(h.at[0] - x, h.at[1] - z) < 3).map((h) => ({ id: h.id, rider: h.rider, state: h.state, dist: +Math.hypot(h.at[0] - x, h.at[1] - z).toFixed(2), corner: h.corner, air: !!h.air }));
  const men = world.fighters.filter((o) => o !== f && o.state !== 'out' && Math.hypot(o.x[P.pelvis * 3] - x, o.x[P.pelvis * 3 + 2] - z) < 1.2).map((o) => ({ id: o.id, st: o.state, mount: !!o.mount, y: +o.x[P.pelvis * 3 + 1].toFixed(2) }));
  const vy = (y - (f.prev ? f.prev[P.pelvis * 3 + 1] : y)) * 60;
  const extra = { id: f.id, detail: f.detail, jumpT: f.jump ? +f.jump.t.toFixed(3) : null, jumpApex: f.jump ? +f.jump.apex.toFixed(2) : null, carrier: f.carrier ? f.carrier.map((v) => +v.toFixed(2)) : null, lift: +(f.lift ?? 0).toFixed(3), air: f.air, vPelvisY: +f.v[P.pelvis * 3 + 1].toFixed(2), vLowestFoot: +f.v[P.lFoot * 3 + 1].toFixed(2), seated: !!f.seated, ride: !!f.ride, pin: !!f.pin, crawling: !!f.crawling, jump: f.jump?.phase ?? null, diveRoll: !!f.diveRoll, rush: !!f.rush, clinch: !!f.clinch, knock: f.knock, limp: [...(f.limp ?? [])].length, pend: world.pendingImpulses.filter((q) => q.fighter === f).map((q) => ({ i: +q.impulse.toFixed(1), d: q.direction.map((v) => +v.toFixed(2)) })), ev: world.events.filter((e) => e.time >= (world.time - 1 / 30) && (e.fighter === f.id || e.target === f.id || e.attacker === f.id)).map((e) => `${e.kind}:${(e.effects ?? []).join('|')}`) };
  console.log(JSON.stringify({ step, ...extra, state: f.state, corner: f.corner, ladder: !!f.ladder, mount: !!f.mount, at: [x, z].map((v) => +v.toFixed(2)), pelvisY: +y.toFixed(3), floor: +floor.toFixed(3), over: +(y - floor).toFixed(3), lowest: +lo.toFixed(3), highest: +hi.toFixed(3), vy: +vy.toFixed(2), horses: near, men }));
};
for (let step = 1; step <= to; step += 1) {
  // --keep-jumpers emulates the fix: a man in a jump is kept in full (chooseDetail's own hook, world.keepFull)
  if (process.argv.includes('--keep-jumpers')) world.keepFull = new Set(world.fighters.filter((q) => q.jump).map((q) => q.id));
  S.thinkAll(world, 1 / 60); S.step(world, 1 / 60);
  if (!world.stage) judge(world);
  if (step >= from && (step - from) % every === 0) dump(step);
}
