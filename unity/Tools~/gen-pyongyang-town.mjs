// What each solid of Pyongyang is: node unity/Tools~/gen-pyongyang-town.mjs [--check] -> Viewer/Showcase/Places/PyongyangKinds.g.cs.
// The sim holds the town as 931 bare solids (PyongyangTables.g.cs, SOLIDS: places/pyongyang.js:842 pyongyangSolids()). They have no names, and a shape does not
// tell a shop from a cottage. The live plan does: this script walks pyongyangSolids()'s own order over the plan's own items and says which run of solids each item
// made, with the few numbers a drawing needs that the solid does not hold (a wall's drawn height under its 6 m collision top, a gate pavilion's upper storey).
// Every run is made again from its item with the town kit's own solid makers and must equal the solids it claims, number for number, and the runs must cover all
// of them once: a changed plan fails here, not in a picture. Things with no solid (yard gates, paving, yard trees, bells, the far town) follow with their places.
import { fileURLToPath } from 'node:url';

import { writeGeneratedFile } from './genfile.mjs';

const at = (file) => new URL(`../../src/${file}`, import.meta.url);
const place = await import(at('places/pyongyang.js'));
const cityJs = await import(at('places/pyongyang-city.js'));
const works = await import(at('townkit/works.js'));
const hanok = await import(at('townkit/hanok.js'));
const build = await import(at('townkit/build.js'));
const { tkgFrame } = await import(at('townkit/geo.js'));

const solids = place.pyongyangSolids();
const plan = place.pyongyangPlan();
const { city, wall } = plan;
const P = place.PYONGYANG_PLACE;
const rows = [];
let next = 0;
const n = (v) => String(Math.round(v * 1000) / 1000 + 0);
const row = (kind, count, ...numbers) => { rows.push([kind, count ? next : -1, count, ...numbers.map(n)].join(' ')); next += count; };
const same = (a, b) => JSON.stringify(a) === JSON.stringify(b);
/** The next solids are `made` (the item's own, made again). */
const claim = (kind, made, ...numbers) => {
  made.forEach((solid, k) => { if (!same(solid, solids[next + k])) throw new Error(`gen-pyongyang-town: ${kind}: solid ${next + k} is ${JSON.stringify(solids[next + k])}, the item makes ${JSON.stringify(solid)}`); });
  row(kind, made.length, ...numbers);
};
/** The next `count` solids are taken by their shape (their makers are not exported). */
const take = (kind, count, test, ...numbers) => {
  for (let k = 0; k < count; k += 1) if (!test(solids[next + k], k)) throw new Error(`gen-pyongyang-town: ${kind}: solid ${next + k} is ${JSON.stringify(solids[next + k])}`);
  row(kind, count, ...numbers);
};
const is = (kind) => (solid) => solid.kind === kind;
const run = (kind, segments, ends) => take(kind, segments * 2 + ends, (s, k) => (k >= segments * 2 || k % 2 === 0 ? s.kind === 'wall' : s.kind === 'slab' || s.kind === 'ramp'), segments);

for (const name of ['outside', 'inside', 'south']) take('field', 1, is('field'));
run('rampart', 2, 2);
for (const nodes of plan.runs) claim('rampart', works.tkRampartSolids(nodes, wall), nodes.length - 1);
const storeysOf = (list) => list.flatMap((s) => [s.width, s.depth, s.high]);
claim('gate', works.tkGatehouseSolids(plan.gateFrame, P.gate), P.gate.way, P.gate.spring, P.gate.rise, 1);
take('passage', 1, is('slab'));
take('gatestair', 1, is('stairs')); take('gatestair', 1, is('stairs'));
const south = place.PY_SOUTH_WALL;
{
  const cuts = [south.x[0], ...south.gates.flatMap((g) => [g.x - g.wide / 2, g.x + g.wide / 2]), south.x[1]];
  for (let k = 0; k + 1 < cuts.length; k += 2) run('rampart', Math.max(1, Math.round((cuts[k + 1] - cuts[k]) / P.cell)), 0);
}
for (const g of south.gates) {
  take('gate', 5, (s, k) => (k < 3 ? s.kind === 'slab' : s.kind === 'wall'), g.way, g.spring, g.rise, g.name ? 1 : 0);
  if ((g.high - wall.high) * 2 > 0.2) for (let k = 0; k < 2; k += 1) take('gatestair', 1, is('stairs'));
  take('pavilion', works.tkPavilionSolids(tkgFrame(0, 0, 0, 0), g).length, (s) => s.kind === 'wall' && s.size[0] === 0.42, 0, 0, g.storeys.length > 1 ? 1 : 0, ...storeysOf(g.storeys));
}
for (const points of place.PY_BARRICADE.runs) take('barricade', 1, is('wall'));
take('barricadegate', 2, is('wall'), place.PY_BARRICADE.gate.way, place.PY_BARRICADE.gate.high);
take('watchstand', 1, is('wall'));
take('pavilion', works.tkPavilionSolids(tkgFrame(0, 0, 0, 0), { storeys: P.pavilion }).length, (s) => s.kind === 'wall' && s.size[0] === 0.42, -Math.PI / 2, 0, 1, ...storeysOf(P.pavilion));
take('terraceend', 4, is('wall'));
for (const house of city.houses) {
  const frame = tkgFrame(house.at[0], 0, house.at[1], house.yaw);
  const made = house.footing ? hanok.tkTerraceSolids(frame, { width: house.width + 0.9, depth: house.depth + 0.9, high: house.footing, steps: [{ side: 'front', at: 0, wide: 1.8 }] }, house.base - house.footing) : [];
  claim(house.kind, [...made, build.tkHouseSolid(house)], house.heights[0], house.seed % 1000);
}
for (const hall of city.halls) claim('hall', hanok.tkHallSolids(tkgFrame(hall.at[0], 0, hall.at[1], hall.yaw), hall, hall.base), hall.width > 12 ? 1 : 0);
for (const p of city.pavilions) claim('pavilion', hanok.tkTerracePavilionSolids(tkgFrame(p.at[0], 0, p.at[1], p.yaw), p, p.base), p.yaw, 1 + p.steps.length, p.storeys.length > 1 ? 1 : 0, ...storeysOf(p.storeys));
for (const t of city.terraces) claim('terrace', hanok.tkTerraceSolids(tkgFrame(t.at[0], 0, t.at[1], t.yaw), t, t.base));
for (const w of city.walls) claim(w.low ? 'fieldwall' : 'yardwall', [build.tkYardWallSolid(w.run[0], w.run[1], { base: w.base, thick: w.low ? 0.5 : hanok.TK_HANOK.yard.thick })], w.high);
for (const p of city.pagodas) claim('pagoda', [hanok.tkStonePagodaSolid(p.at[0], p.y, p.at[1], p)], p.tiers, p.size);
for (const l of city.lanterns) claim('lantern', [hanok.tkStoneLanternSolid(l.at[0], l.y, l.at[1], l)], l.high);
for (const j of city.jars) {
  take('jars', 1, is('slab'), j.count, j.seed);
}
for (const tree of plan.trees) if (!tree.yard) take(`${tree.kind}tree`, 1, (s) => s.kind === 'wall' && s.at[0] === tree.at[0] && s.at[1] === tree.at[1], tree.y, tree.high, tree.seed);
for (const rock of plan.rocks) if (rock.size > 1.1) take('rock', 1, (s) => s.at[0] === rock.at[0] && s.at[1] === rock.at[1], rock.y, rock.size, rock.size, rock.seed);
if (plan.fore.ruin) take('ruin', 1, is('wall'));
if (plan.fore.stele) take('stele', 1, is('wall'));
const lying = [];
for (const stone of plan.outcrops) {
  if (stone.old) continue;
  const solid = solids[next];
  if (solid.at[0] === stone.at[0] && solid.at[1] === stone.at[1]) take('rock', 1, is('wall'), stone.y, stone.size, stone.size * stone.squat, stone.seed ?? next);
  else lying.push(stone);
}
take('bound', solids.length - next, (s) => s.kind === 'wall' && s.bottom === -20 && s.top === 60);
if (next !== solids.length) throw new Error(`gen-pyongyang-town: ${next} of ${solids.length} solids named`);

// ---- without a solid
for (const stone of lying) row('rock', 0, stone.y, stone.size, stone.size * stone.squat, stone.seed ?? 1, ...stone.at);
for (const g of city.gates) row('yardgate', 0, ...g.at, g.yaw, g.base, g.temple ? 3.4 : hanok.TK_HANOK.gate.way, g.temple ? 4.2 : hanok.TK_HANOK.gate.high);
for (const tree of plan.trees) if (tree.yard) row(`${tree.kind}tree`, 0, tree.y, tree.high, tree.seed, ...tree.at);
for (const b of city.bells) row('bell', 0, ...b.at, b.y, b.high);
for (const p of city.paving) row(p.material === 'flags' ? 'flags' : 'street', 0, ...p.x, ...p.z);
for (const w of city.ways) for (let k = 0; k + 1 < w.line.length; k += 1) row('way', 0, ...w.line[k], ...w.line[k + 1], w.half, w.strength);
// The town beyond the walked streets (pyongyang-city.js PY_FAR_TOWN), a skyline only: its houses.
const far = cityJs.pyFarTownPlan(place.pyongyangGround);
for (const h of far.houses) row('farhouse', 0, ...h.at, h.width, h.depth, h.yaw, h.kind === 'thatch' ? 1 : 0, h.heights[0]);
for (const h of far.halls) row('farhall', 0, ...h.at, h.width, h.depth, h.yaw, h.terrace, h.high);

const kinds = [...new Set(rows.map((r) => r.split(' ')[0]))];
const out = fileURLToPath(new URL('../Assets/Hacs/Viewer/Showcase/Places/PyongyangKinds.g.cs', import.meta.url));
const ok = writeGeneratedFile(out, `// <auto-generated> by unity/Tools~/gen-pyongyang-town.mjs from the live src/places/pyongyang.js and pyongyang-city.js (frozen source commit): do not edit; rerun the script.
// Each line: kind, the first of its solids in PyongyangTown.Solids() (-1: it has none), how many, then the kind's own numbers (KoreaTown.cs reads them). ${solids.length} solids, ${rows.length} lines.
// </auto-generated>
namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>What each solid of Pyongyang is (the sim's own list has no names), and the things of its plan that have no solid.</summary>
    public static class PyongyangKinds
    {
        public const int Solids = ${solids.length};
        public const string Rows = @"
${rows.join('\n')}
";
    }
}
`, { generator: 'gen-pyongyang-town.mjs', label: 'PyongyangKinds.g.cs' });
if (!ok) process.exitCode = 1;
console.log(kinds.map((k) => `${k} ${rows.filter((r) => r.startsWith(`${k} `)).length}`).join(', '));
