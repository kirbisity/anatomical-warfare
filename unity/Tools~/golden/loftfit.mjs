// The golden of slice G4-W1b (the lofted armour's fit and finish: unity/Assets/Hacs/Viewer/Armour/Loft/Fit*.cs): what src/loftbody.js's
// addBaseSkin, fitClothToBase and clearBoards, then the finish (relax, normals, looseness, hideCovered, the skin weights) need of the pieces
// already lofted, for the two men of the `duel` pilot (the Noble Knight in plate, the One-Eyed Dragon in tosei-do). Node 22, no change to src/.
//
//   node unity/Tools~/golden/loftfit.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/loftfit.json
//   node unity/Tools~/golden/loftfit.mjs --check   builds it again and compares it with the file (ignoring line endings; exit 1 if it differs)
//
// The expected outputs are loftarmour.json's (stages `pre` -> `fit` -> `final`, written by loftarmour.mjs); this file holds what the
// source's `mesh` object carries into the fit that loftarmour.json does not: the rings the pieces were lofted on (and which point lies on
// which), the things the loft noted for the fit (riders, caps, boards, hung and held points, the covers), the numbers of LOFT the stages
// read (flattened to name -> doubles), and an ORACLE for what the source holds as closures: each skin part's depth, width, offset and
// bulged at the t the fit asked, the bones the trunk's `abdomen` gave a base point, each garment's cut (garmentCut) by role and part.
// Until the ring and part builders are in C# (slice W1a) the oracle stands in for them: the C# asks the same questions, in the same
// order, and a question the oracle has no answer to is a port error (it throws), so the fit's calls are checked as well as its results.
// For the finish (`finish`, the hooks 'covered', before `yield 'lofted'`, 'heat', after clothHeat, and 'relaxed', after relax): the bones'
// frames and the joints the loft was built on, the stiff bodies' kinds, the coordinates retile measured again, the hung bags' falls, a digest
// of clothHeat's answer for each worn point (its count of bones and sum((bone + 1) * weight), in its order) and of the skin's own heat, a
// digest of relax's answer (with the welds; the base style puts every point back after it), and each fighter's clothContext.
// The loft is the source's own, loaded from a temporary copy with six read-only hooks (as loftarmour.mjs does), the code unchanged.
// Doubles are base64 of little-endian f64; the numbers of LOFT are exact (the shortest text that parses back, JSON).

import { existsSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { load, root } from './run.mjs';
import { makeDocument, makeThree, R128Color } from '../threelite.mjs';

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'loftfit.json');

const { loadSource } = await import('../probe/corpus.mjs');
const S = await loadSource();
globalThis.THREE = { ...makeThree(), Color: R128Color };
globalThis.document = makeDocument();

const detail = await load('src/detailmaps.js');

/** src/loftbody.js with six hooks, from a temporary copy (src/ is not touched); it throws if the text a hook goes before has changed. */
async function loftWithHooks() {
  const here = fileURLToPath(import.meta.url);
  const src = join(here, '..', '..', '..', '..', 'src');
  let text = readFileSync(join(src, 'loftbody.js'), 'utf8').replace(/\r\n/g, '\n');
  const hooks = [
    ['  if (base?.measure) return { baseParts };\n', "  globalThis.__fit?.('pre', { mesh, baseParts, armoured, chestOnly, tight, look, clothContext, ribBand: Boolean(ribBand), faceted, lowDetail, hideCovered });\n"],
    ['    fitClothToBase(mesh, baseParts, armoured);\n', "    globalThis.__fit?.('base', { mesh });\n"],
    ['  retile(mesh);\n  // What the armour covers', "  globalThis.__fit?.('fit', { mesh });\n"],
    ['  yield \'lofted\';\n', "  globalThis.__fit?.('covered', { covered, mesh, frames, points });\n"],
    ['  if (faceted) ({ positions, indices, colors, bones, weightPositions, stiff } = facet(', "  globalThis.__fit?.('heat', { heat, mesh });\n"],
    ["    yield 'relaxed';\n", "    globalThis.__fit?.('relaxed', { relaxed: positionArray, loose, mesh });\n"],
  ];
  for (const [before, hook] of hooks) {
    if (text.split(before).length !== 2) throw new Error(`src/loftbody.js: the text the hook goes before is not there once: ${before.trim()}`);
    text = text.replace(before, hook + before);
  }
  text = text.replaceAll(/from '\.\//g, `from '${pathToFileURL(src).href}/`);
  const file = join(mkdtempSync(join(tmpdir(), 'hacs-loftfit-')), 'loftbody-fit.mjs');
  writeFileSync(file, text, 'utf8');
  return import(pathToFileURL(file).href);
}
const L = await loftWithHooks();

const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');
const f64s = (values) => b64(Float64Array.from(values));
const i32 = (values) => b64(Int32Array.from(values));
const u8 = (values) => b64(Uint8Array.from(values));
const jsonOf = (value) => JSON.stringify(value, (key, v) => (typeof v === 'number' && !Number.isFinite(v) ? String(v) : v));

/** LOFT flattened to `path` -> numbers (a number, or an array of numbers, nested arrays flattened) or strings; what is a function or a Set is not data. */
function flatten(value, path, into) {
  if (typeof value === 'number') into.numbers.push([path, [value]]);
  else if (typeof value === 'boolean') into.numbers.push([path, [value ? 1 : 0]]);
  else if (typeof value === 'string') into.strings.push([path, [value]]);
  else if (Array.isArray(value)) {
    const flat = value.flat(Infinity);
    if (flat.every((x) => typeof x === 'number')) into.numbers.push([path, flat]);
    else if (flat.every((x) => typeof x === 'string')) into.strings.push([path, flat]);
    else value.forEach((item, index) => flatten(item, `${path}.${index}`, into));
  } else if (value && typeof value === 'object') for (const [key, item] of Object.entries(value)) flatten(item, path ? `${path}.${key}` : key, into);
}

const BONE_MASK = (list) => (list === null || list === undefined ? -1 : list.reduce((mask, bone) => mask | (1 << bone), 0));
const FNS = ['depth', 'width', 'offset', 'bulged', 'swell', 'bones'];

function make() {
  const world = S.cases.duel('plate', 'tosei', 7);
  const flat = { numbers: [], strings: [] };
  flatten(L.LOFT, '', flat);
  const bodies = [];
  for (const [key, fighter] of [['duel/0', 0], ['duel/1', 1]]) {
    const body = world.fighters[fighter].body;
    const rings = [];
    const ringId = new Map();
    const idOf = (ring) => {
      if (!ringId.has(ring)) {
        ringId.set(ring, rings.length);
        rings.push(ring);
      }
      return ringId.get(ring);
    };
    const state = { oracle: [], recording: false, cuts: new Map(), partNames: [] };
    let pre = null;
    let baseStage = null;
    let fitStage = null;
    let coveredStage = null;
    let finishStage = null;
    globalThis.__fit = (name, data) => {
      if (!data.mesh.ringOf) return; // (the reference body baseRigOf measures: no fit)
      if (name === 'pre') {
        const { mesh, baseParts, armoured, chestOnly } = data;
        state.partNames = Object.keys(baseParts);
        // Record what the skin parts' functions are asked from now on (addBaseSkin, then the fit).
        state.partNames.forEach((part, partIndex) => {
          for (const fn of FNS) {
            const original = baseParts[part][fn];
            if (typeof original !== 'function') continue;
            baseParts[part][fn] = (...args) => {
              const value = original(...args);
              if (state.recording) {
                const asked = fn === 'bones' ? [args[0], args[1]] : fn === 'swell' ? [args[0], args[1]] : [args[0], 0];
                state.oracle.push([partIndex, FNS.indexOf(fn), asked[0], asked[1], fn === 'bones' ? BONE_MASK(value) * 2 + (value === chestOnly ? 1 : 0) : Array.isArray(value) ? value[0] : value]);
              }
              return value;
            };
          }
        });
        state.recording = true; // (from addBaseSkin on: it asks the trunk's bones)
        const cutAt = mesh.cutAt;
        mesh.cutAt = (vertex, part) => {
          const result = cutAt(vertex, part);
          state.cuts.set(`${mesh.colors[vertex]}|${part}`, result);
          return result;
        };
        const count = mesh.positions.length / 3;
        const ringIds = Array.from({ length: count }, (_, vertex) => (mesh.ringOf.has(vertex) ? idOf(mesh.ringOf.get(vertex)) : -1));
        // (Insertion order of ringOf is the vertex order: checked.)
        let last = -1;
        for (const vertex of mesh.ringOf.keys()) { if (vertex <= last) throw new Error('ringOf is not in vertex order'); last = vertex; }
        const gridRing = [...(mesh.gridRing ?? [])].map(([vertex, ring]) => [vertex, idOf(ring)]);
        const caps = (mesh.caps ?? []).map((cap) => ({ ...cap }));
        const boards = (mesh.boards ?? []).map((board) => {
          const bow = (board.stand(0) - board.stand(1));
          if (board.stand(0.5) !== board.stand(0) - bow * 0.25 && Math.abs(board.stand(0.5) - (board.stand(0) - bow * 0.25)) > 1e-15) throw new Error('a board stand is not clear - bow * share ** 2');
          return board;
        });
        for (const rider of mesh.riders ?? []) for (const u of rider.under) if (u.points !== mesh.ringPoints.get(u.ring)) throw new Error('a rider notes points that are not its ring last');
        const riders = (mesh.riders ?? []).map((rider) => ({ vertex: rider.vertex, angle: rider.angle, centre: rider.centre, under: rider.under.map((u) => ({ ring: idOf(u.ring), points: [...u.points], weight: u.weight, was: u.was })) }));
        const ringPoints = [...(mesh.ringPoints ?? [])].map(([ring, points]) => [idOf(ring), [...points]]);
        pre = { mesh, armoured, chestOnly, gridRing, caps, boards, riders, ringPoints, ringIds, count, tight: data.tight, ribBand: data.ribBand, look: data.look, clothContext: data.clothContext, hung: [...(mesh.hung ?? [])], held: [...(mesh.held ?? [])], bodyFall: [...(mesh.bodyFall ?? [])], wornTiles: mesh.wornTiles ?? [], cover: Object.entries(mesh.cover ?? {}), kindsOf: [...mesh.kinds], stiffens: mesh.stiffens, steelUv: Boolean(mesh.steelUv),
          decals: (mesh.decals ?? []).length, decalPieces: (mesh.decalPieces ?? []).length, decalLoose: mesh.decalLoose?.size ?? 0, decalHosts: mesh.decalHosts?.size ?? 0,
          boneMasks: mesh.bones.map(BONE_MASK), boneChest: mesh.bones.map((list) => list === chestOnly), faceted: data.faceted, lowDetail: data.lowDetail, hideCovered: data.hideCovered,
          welds: mesh.welds.map((pair) => [...pair]),
          partsGiven: baseParts };
        void armoured;
      } else if (name === 'base') {
        const { mesh } = data;
        baseStage = { start: mesh.base.start, count: mesh.base.count, source: [...mesh.base.source], sources: mesh.base.sources, own: [...mesh.base.own], swell: [...mesh.base.swell], armSkin: [...mesh.base.armSkin], herShare: mesh.base.herShare, family: mesh.base.family, neckNormals: [...(mesh.base.neckNormals ?? [])], positions: mesh.positions.slice(mesh.base.start * 3), triangles: [...mesh.base.triangles], heatCount: mesh.heat.size, boneMasks: mesh.bones.slice(mesh.base.start).map(BONE_MASK), boneChest: mesh.bones.slice(mesh.base.start).map((list) => list === pre.chestOnly) };
      } else if (name === 'fit') {
        state.recording = false;
        const { mesh } = data;
        const names = Object.keys(mesh.parts);
        fitStage = {
          wornPart: [...mesh.wornPart].map(([vertex, part]) => [vertex, part]),
          onSkin: [...(mesh.onSkin ?? [])],
          underLayer: [...(mesh.underLayer ?? [])],
          collarBare: [...(mesh.collarBare ?? [])],
          collarUnder: [...(mesh.collarUnder ?? [])],
          armFlesh: [...mesh.base.armFlesh],
          positions: mesh.positions.slice(),
          weightPositions: mesh.weightPositions.slice(),
          parts: names.map((part) => [part, ...mesh.parts[part]]),
          cover: Object.entries(mesh.cover ?? {}),
        };
      } else if (name === 'covered') {
        const { mesh } = data;
        coveredStage = data.covered;
        // What the finish reads that the fit stage lacks: the bones' frames and the joints the loft was built on, the stiff bodies' kinds,
        // the tiles measured again as worn (retile: only those points' coordinates change), the hung bags' falls.
        const retiled = (mesh.wornTiles ?? []).flatMap(({ start, rows, stride }) => Array.from({ length: rows * stride * 2 }, (_, at) => mesh.uvs.get(start + Math.floor(at / 2))[at % 2]));
        const falls = [...(mesh.falls ?? [])].map(([vertex, fall]) => ({ vertex, fall }));
        finishStage = {
          frames: data.frames.flatMap((frame) => [...frame.origin, ...frame.x, ...frame.y, ...frame.z, ...frame.end]),
          points: data.points.flat(),
          kinds: [...mesh.kinds],
          retiled,
          falls: { vertices: falls.map((f) => f.vertex), rings: falls.map((f) => idOf(f.fall.ring)), angles: falls.map((f) => f.fall.angle), points: falls.map((f) => f.fall.points), hang: falls.map((f) => f.fall.ring.hang ?? Number.NaN), fall: falls.map((f) => f.fall.ring.fall ?? Number.NaN) },
        };
      } else if (name === 'heat') {
        // clothHeat's answer for each worn point (the skin's own are the rig's): how many bones, and sum((bone + 1) * weight) in its Map's order.
        const { heat, mesh } = data;
        const worn = heat.slice(0, mesh.base.start);
        let skinSum = 0;
        for (const [, weights] of mesh.heat) for (const [bone, w] of weights) skinSum += (bone + 1) * w;
        finishStage.heat = { counts: worn.map((weights) => (weights ? weights.size : 255)), sums: worn.map((weights) => { let sum = 0; if (weights) for (const [bone, w] of weights) sum += (bone + 1) * w; return sum; }), skinCount: mesh.heat.size, skinSum };
      } else if (name === 'relaxed') {
        // The relax's own answer (bodymesh.js relax, with the welds), before every point but the lofted skin is put back: in the base style no
        // lofted point is skin, so the arrays never show it; its digest (sum of x * (index % 13 + 1), in order) and how many coordinates it moved.
        const { relaxed, loose } = data;
        let digest = 0;
        let moved = 0;
        relaxed.forEach((x, at) => {
          digest += x * ((at % 13) + 1);
          if (x !== loose[at]) moved += 1;
        });
        finishStage.relax = { digest, moved };
      }
    };
    const built = L.buildLoftBody(body, { ...L.baseLoftOptions(false), base: true });
    globalThis.__fit = null;

    // The oracle, sorted as asked and de-duplicated by (part, fn, args): the same question has the same answer.
    const seen = new Map();
    for (const entry of state.oracle) {
      const k = `${entry[0]}|${entry[1]}|${entry[2]}|${entry[3]}`;
      if (seen.has(k) && !Object.is(seen.get(k)[4], entry[4])) throw new Error(`the oracle was answered two ways: ${k}`);
      if (!seen.has(k)) seen.set(k, entry);
    }
    const oracle = [...seen.values()];
    const m = pre.mesh;
    const parts = state.partNames.map((part) => ({ name: part, a: pre.partsGiven[part].a, b: pre.partsGiven[part].b, forward: pre.partsGiven[part].forward, hasSwell: typeof pre.partsGiven[part].swell === 'function', hasBulged: typeof pre.partsGiven[part].bulged === 'function', hasBones: typeof pre.partsGiven[part].bones === 'function' }));
    // The rings the pieces stand on: only the fields the fit reads.
    const kinds = [];
    const kindIndex = (kind) => { if (kind === undefined) return -1; let at = kinds.indexOf(kind); if (at < 0) at = kinds.push(kind) - 1; return at; };
    for (const ring of rings) void ring;
    const ringData = {
      count: rings.length,
      center: f64s(rings.flatMap((ring) => ring.center)),
      depthAxis: f64s(rings.flatMap((ring) => ring.depthAxis)),
      widthAxis: f64s(rings.flatMap((ring) => ring.widthAxis)),
      alongRings: i32(rings.flatMap((ring, index) => (ring.along ? [index] : []))), along: f64s(rings.flatMap((ring) => ring.along ?? [])),
      scalars: f64s(rings.flatMap((ring) => [ring.depth, ring.width, ring.t])),
      piece: i32(rings.map((ring) => ring.piece ?? -1)),
      kind: i32(rings.map((ring) => kindIndex(ring.kind))),
      // bit 0 free, 1 collar, 2 band, 3 over, 4 torn
      flags: i32(rings.map((ring) => (ring.free ? 1 : 0) | (ring.collar ? 2 : 0) | (ring.band ? 4 : 0) | (ring.over ? 8 : 0) | (ring.torn ? 16 : 0))),
      kindNames: kinds,
    };
    if (pre.decals || pre.decalPieces || pre.decalLoose || pre.decalHosts) throw new Error('decals: not ported (the duel men have none)');
    const roles = [...new Set(built.regions)];
    const clothDrape = roles.map((role) => {
      const drape = detail.drapeOf(detail.clothMaterialOf(pre.look, role, pre.clothContext) ?? 'default', role);
      return { role, swing: drape.swing, air: drape.air };
    });
    bodies.push({
      key,
      armoured: pre.armoured,
      tight: Boolean(pre.tight),
      ribBand: pre.ribBand,
      faceted: pre.faceted,
      lowDetail: pre.lowDetail,
      hideCovered: pre.hideCovered,
      sex: body.inputs.sex === 'female' ? 'female' : 'male',
      bodyHeightM: body.heightM,
      vertices: pre.count,
      rings: ringData,
      ringIds: i32(pre.ringIds),
      boneMasks: i32(pre.boneMasks),
      boneChest: u8(pre.boneChest.map(Number)),
      welds: i32(pre.welds.flat()),
      hung: { vertices: i32(pre.hung.map(([v]) => v)), values: f64s(pre.hung.map(([, v]) => v)) },
      held: i32(pre.held),
      bodyFall: { bodies: i32(pre.bodyFall.map(([b]) => b)), values: f64s(pre.bodyFall.flatMap(([, f]) => [f.give ?? Number.NaN, f.bend ?? Number.NaN, f.share ?? Number.NaN])) },
      wornTiles: pre.wornTiles.map((w) => ({ start: w.start, rows: w.rows, stride: w.stride, tile: w.tile })),
      coverNames: pre.cover.map(([name]) => name),
      coverCounts: pre.cover.map(([, list]) => list.length),
      cover: f64s(pre.cover.flatMap(([, list]) => list.flat())),
      gridRing: { vertices: i32(pre.gridRing.map(([v]) => v)), rings: i32(pre.gridRing.map(([, r]) => r)) },
      caps: { center: i32(pre.caps.map((c) => c.center)), from: i32(pre.caps.map((c) => c.from)), count: i32(pre.caps.map((c) => c.count)), away: f64s(pre.caps.flatMap((c) => c.away)) },
      boards: { from: i32(pre.boards.map((b) => b.from)), to: i32(pre.boards.map((b) => b.to)), vectors: f64s(pre.boards.flatMap((b) => [...b.origin, ...b.axis, ...b.fore, ...b.out])), scalars: f64s(pre.boards.flatMap((b) => [b.length, b.half, b.stand(0), b.stand(1), b.over, b.give])) },
      ringPoints: { rings: i32(pre.ringPoints.map(([r]) => r)), counts: i32(pre.ringPoints.map(([, p]) => p.length)), points: i32(pre.ringPoints.flatMap(([, p]) => p)) },
      riders: { vertices: i32(pre.riders.map((r) => r.vertex)), angles: f64s(pre.riders.map((r) => r.angle)), centres: f64s(pre.riders.flatMap((r) => r.centre)),
        underCounts: i32(pre.riders.map((r) => r.under.length)), underRings: i32(pre.riders.flatMap((r) => r.under.map((u) => u.ring))), underWeights: f64s(pre.riders.flatMap((r) => r.under.flatMap((u) => [u.weight, u.was]))),
        // (A rider's points are its rings' last: ringPoints.)
      },
      parts: parts.map((p) => ({ name: p.name, a: f64s(p.a), b: f64s(p.b), forward: f64s(p.forward), hasSwell: p.hasSwell, hasBulged: p.hasBulged, hasBones: p.hasBones })),
      oracle: { part: i32(oracle.map((e) => e[0])), fn: i32(oracle.map((e) => e[1])), a: f64s(oracle.map((e) => e[2])), b: f64s(oracle.map((e) => e[3])), value: f64s(oracle.map((e) => e[4])), count: oracle.length },
      cuts: [...state.cuts].map(([cutKey, cut]) => ({ key: cutKey, cut: cut ?? '' })),
      // (base64 f64 like every double here: Unity's JsonUtility reads a JSON number's last bit wrong, 1.3627702877384937 one ulp low.)
      clothDrape: clothDrape.map((d) => ({ role: d.role, swing: f64s([d.swing]), air: f64s([d.air]) })),
      base: { start: baseStage.start, count: baseStage.count, sources: baseStage.sources, herShare: baseStage.herShare ?? 0, family: baseStage.family, neckSources: i32(baseStage.neckNormals.map(([s]) => s)), neckShares: f64s(baseStage.neckNormals.map(([, n]) => n.share)), neckNormals: f64s(baseStage.neckNormals.flatMap(([, n]) => n.normal)), positions: f64s(baseStage.positions), heatCount: baseStage.heatCount, triangles: baseStage.triangles,
        own: u8(baseStage.own), armSkin: u8(baseStage.armSkin), swell: f64s(baseStage.swell), boneMasks: i32(baseStage.boneMasks), boneChest: u8(baseStage.boneChest.map(Number)) },
      fit: {
        wornPartVertices: i32(fitStage.wornPart.map(([v]) => v)), wornPartNames: fitStage.wornPart.map(([, p]) => p),
        onSkin: i32(fitStage.onSkin), underLayer: i32(fitStage.underLayer), collarBare: i32(fitStage.collarBare), collarUnder: i32(fitStage.collarUnder),
        armFlesh: fitStage.armFlesh.map((a) => a ?? ''),
        parts: fitStage.parts.map(([name, from, to]) => ({ name, from, to })),
      },
      covered: coveredStage ? Object.entries(coveredStage).map(([name, list]) => ({ name, values: f64s(list.flat()) })) : [],
      clothContext: { faction: pre.clothContext.faction ?? '', outfit: pre.clothContext.outfit ?? '' },
      finish: {
        frames: f64s(finishStage.frames), points: f64s(finishStage.points),
        kindBodies: i32(finishStage.kinds.map(([b]) => b)), kindNames: finishStage.kinds.map(([, k]) => k),
        retiled: f64s(finishStage.retiled),
        falls: { vertices: i32(finishStage.falls.vertices), rings: i32(finishStage.falls.rings), angles: f64s(finishStage.falls.angles), points: i32(finishStage.falls.points), hang: f64s(finishStage.falls.hang), fall: f64s(finishStage.falls.fall) },
        heatCounts: u8(finishStage.heat.counts), heatSums: f64s(finishStage.heat.sums), skinHeatCount: finishStage.heat.skinCount, skinHeatSum: f64s([finishStage.heat.skinSum]),
        relaxDigest: f64s([finishStage.relax.digest]), relaxMoved: finishStage.relax.moved,
      },
      finalVertices: built.positions.length / 3,
    });
  }
  const tileNames = ['mail', 'plate', 'kozane', 'lamellae'];
  const tileSizes = tileNames.flatMap((tile) => { try { return detail.tileSize(tile); } catch { return [Number.NaN, Number.NaN]; } });
  const loft = { tileNames, tileSizes: f64s(tileSizes),  numberPaths: flat.numbers.map(([path]) => path), numberCounts: flat.numbers.map(([, v]) => v.length), numbers: f64s(flat.numbers.flatMap(([, v]) => v)), stringPaths: flat.strings.map(([path]) => path), stringCounts: flat.strings.map(([, v]) => v.length), strings: flat.strings.flatMap(([, v]) => v) };
  return `${JSON.stringify({ version: 1, source: 'unity/Tools~/golden/loftfit.mjs', loft, bodies }, null, 1)}\n`;
}

void jsonOf;
const text = make();
if (process.argv.includes('--check')) {
  const same = existsSync(OUT) && readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n') === text.replace(/\r\n/g, '\n');
  console.log(`loftfit.json: ${text.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
  process.exit(same ? 0 : 1);
}
writeFileSync(OUT, text, 'utf8');
console.log(`loftfit.json: ${text.length} bytes`);
