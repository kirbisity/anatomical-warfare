// GV-UNITS N1: the headgear of every look the custom battle can dress a man in, baked by look, not by man (the replays' hacs-helmets.bytes is
// keyed "<replay>/<index>", so a custom battle's men never matched it and were drawn with G1's grey ellipsoid). Node 22, no change to src/ or
// unity/Tools~: the hub's helmetbake.mjs (bakeMan, encode) and the page's builders (src/wardrobe.js buildHeadgear, buildHeadProp) run unchanged.
//
//   node unity/Assets/Hacs/Viewer/Editor/Bake~/helmlooks.mjs           writes Resources/hacs-helmlooks.bytes, hacs-helmlooks-paint.bytes and
//                                                                      hacs-helmlooks-sheets.bytes (the helmet sheets they wear the replays' file has not)
//   node unity/Assets/Hacs/Viewer/Editor/Bake~/helmlooks.mjs --list    prints the looks and their roles, writes nothing
//
// The men: every unit of every faction's custombattle.js customUnitsOf, its first MEN men (unit.make(i): a rank's men are drawn at random from its
// kits and designs, a card's are varied). A man's head piece is his kit's design's `head` (outfits.js outfitOf: or `outfit.helm`'s, another kit's
// helm; none with `outfit.bareHead`, or an `optionalHead` he has not put on); its shape is fixed by that source alone (a theme's paint, a side's
// tint and a steel finish change only colour strings: the script checks it for every man), so the look key is
//   "look=<kind>.<design>"            the headgear of OUTFITS[kind].designs[design] (the source of the head, clamped as outfitOf clamps it)
//   "prop=<accessory>@<kind>.<design>" a head prop (buildHeadProp: plume, crest, hat, kasa ...), on that head ("@none" on a bare head)
// which the viewer makes from the man's recorded inputs (HelmetLooks.cs). Each look is baked once, on its first man's body with his outfit cut to
// { kind, design, helm } (no paint, tint, colours), in the red corner, and his head radius the default man's (every look on one head: a man's helm and
// props are several looks). The viewer scales it to a man's head by his head radius over the bake's.
//
// Colour as a parameter (no bake per theme): every colour the builders read is a role, named by where the viewer finds it in the man's dress:
//   "head.<path>"   a colour string of dress.head (color, lace, plume, gold, decor.gold, ...: every colour path any man of the look has, and the
//                   tint's color and lace)
//   "armor.color"   the steel's colour (render.js plainSteel: roleColors steel, the armour's colour), "armor.gold" (a crest's gilt)
//   "top.color"     the top's colour (a cap's cloth)
//   "corner"        the corner's colour (an ostrich plume's feathers)
// For each role the look is baked again with that colour black and with it white (the page's tables changed for the bake and put back); a vertex
// whose albedo moves is that role's, and its albedo for a colour c is A + (W - A) c / 255 per channel (a material's colour times the geometry's
// vertex colour, or a lerp: affine in c, checked against the base bake). A vertex several roles move takes the first in the order above. A role
// that changes anything but albedo (shape, roughness, a sheet) is refused (the script stops).
//
// hacs-helmlooks.bytes: helmetbake.mjs's own format (HHMB v2, read by HelmetMeshFile), the pieces of the looks as of their base bake.
// hacs-helmlooks-paint.bytes (gzip, little endian): "HLKP" u16 version(1) u16 roles, roles: str (u8 length, UTF-8); u16 looks, each: str key,
//   f64 head radius of the bake; u16 empties, each str key (a look the builders draw nothing for: a crest on a helmet that takes none); then for every piece of hacs-helmlooks.bytes in its order: u32 vertices, u8 the role of a war mask's lacquer (255: none), u8 role[n] (255: none), i16 A[3n], i16 W[3n].
// Deterministic: a rerun writes the same bytes.

import { gzipSync } from 'node:zlib';
import { execFileSync } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = join(import.meta.dirname, '..', '..', '..', '..', '..', '..');
const L = (path) => import(pathToFileURL(join(ROOT, path)).href);
const HB = await L('unity/Tools~/helmetbake.mjs');
await HB.loadHelmetSource();
// What threelite.mjs (the hub's three.js r128 subset) lacks that a custom battle's helmets call, from r128's source (build/three.js), added here
// on the classes it exports (threelite.mjs is the hub's: not changed).
{
  const Curve = Object.getPrototypeOf(globalThis.THREE.CatmullRomCurve3.prototype);
  // r128 Curve.getLength: the last of getLengths()
  // (a see-through piece, a riot helmet's visor, is not carried by helmetbake.mjs, which stops on one: it is left out, hidden as it is made)
  const Mesh = globalThis.THREE.Mesh;
  globalThis.THREE.Mesh = class SeenMesh extends Mesh {
    constructor(geometry, material) {
      super(geometry, material);
      if ([].concat(material ?? []).some((m) => m && m.transparent && m.opacity < 1)) this.visible = false;
    }
  };
  if (!Curve.getLength) Curve.getLength = function getLength() { const lengths = this.getLengths(); return lengths[lengths.length - 1]; };
}
const CB = await L('src/custombattle.js');
const O = await L('src/outfits.js');
const W = await L('src/wardrobe.js');
const { buildBody } = await L('src/body.js');
const { ARMY_THEMES, themedMan } = await L('src/armythemes.js');

const MEN = 40;
const RESOURCES = join(ROOT, 'unity', 'Assets', 'Hacs', 'Viewer', 'Resources');
const LIST = process.argv.includes('--list');
const isColour = (v) => typeof v === 'string' && (v.startsWith('#') || v === 'corner');

/** The source of a man's head piece (outfitOf, wornHelm, dressFor's optionalHead), or null: { kind, design }. */
export function headSource(inputs) {
  const o = inputs.outfit ?? {};
  const kind = O.OUTFITS[o.kind] ? o.kind : 'boxing';
  if (o.bareHead) return null;
  const optional = O.OUTFITS[kind].optionalHead;
  if (optional && !(inputs.accessories ?? []).includes(optional)) return null;
  let src = { kind, design: o.design ?? 0 };
  if (o.helm && O.OUTFITS[o.helm.kind]) {
    const at = Math.max(0, Math.min(O.OUTFITS[o.helm.kind].designs.length - 1, o.helm.design ?? 0));
    if (O.OUTFITS[o.helm.kind].designs[at].head) src = { kind: o.helm.kind, design: o.helm.design ?? 0 };
  }
  const designs = O.OUTFITS[src.kind].designs;
  const design = Math.max(0, Math.min(designs.length - 1, src.design));
  return designs[design].head ? { kind: src.kind, design } : null;
}
const sourceText = (src) => (src ? `${src.kind}.${src.design}` : 'none');

/** The head's shape: its text with every colour string left out (a tint adds a lace). */
function shapeOf(head) {
  return JSON.stringify(head ?? null, (k, v) => (isColour(v) ? undefined : v));
}
function colourPaths(o, prefix, into) {
  for (const [k, v] of Object.entries(o ?? {})) {
    const path = prefix ? `${prefix}.${k}` : k;
    if (v && typeof v === 'object' && !Array.isArray(v)) colourPaths(v, path, into);
    else if (isColour(v)) into.add(path);
  }
}

// ---- the men and their looks ---------------------------------------------------------------------------------------------------------------

const looks = new Map(); // key -> { key, kind: 'look'|'prop', src, accessory, subject, shape, paths:Set, men }
const themeKeys = Object.keys(ARMY_THEMES);
function note(key, make) {
  if (!looks.has(key)) looks.set(key, make());
  return looks.get(key);
}
let men = 0;
for (const faction of CB.customFactions()) {
  for (const unit of CB.customUnitsOf(faction.key)) {
    for (let i = 0; i < MEN; i += 1) {
      const plain = unit.make(i);
      // (a theme only paints: each man is also seen in every theme that dresses his kit, so its colour paths are roles)
      const variants = [plain, ...themeKeys.map((t) => themedMan({ ...plain, polity: undefined }, [t])).filter((m) => m !== plain)];
      for (const inputs of variants) {
        men += 1;
        const src = headSource(inputs);
        const dress = W.dressFor(inputs, HB.CORNER_COLORS.red);
        if (Boolean(src) !== Boolean(dress.head)) throw new Error(`helmlooks: ${unit.id}: the head source and dressFor disagree`);
        if (src) {
          const look = note(`look=${sourceText(src)}`, () => ({ key: `look=${sourceText(src)}`, kind: 'look', src, subject: plain, shape: shapeOf(dress.head), paths: new Set(['color', 'lace']), men: 0, example: `${faction.key}:${unit.id}` }));
          if (look.shape !== shapeOf(dress.head)) throw new Error(`helmlooks: ${look.key}: two shapes (${unit.id})\n${look.shape}\n${shapeOf(dress.head)}`);
          colourPaths(dress.head, '', look.paths);
          look.men += 1;
        }
        for (const accessory of inputs.accessories ?? []) {
          if (accessory === O.OUTFITS[inputs.outfit?.kind]?.optionalHead) continue;
          const key = `prop=${accessory}@${sourceText(src)}`;
          const prop = note(key, () => ({ key, kind: 'prop', src, accessory, subject: plain, shape: shapeOf(dress.head), paths: new Set(['color', 'lace']), men: 0, example: `${faction.key}:${unit.id}` }));
          if (dress.head) colourPaths(dress.head, '', prop.paths);
          prop.men += 1;
        }
      }
    }
  }
}

// ---- baking ----------------------------------------------------------------------------------------------------------------------------------

function subjectOf(look) {
  const o = look.subject.outfit ?? {};
  const optional = O.OUTFITS[o.kind]?.optionalHead;
  const accessories = look.kind === 'prop' ? [look.accessory] : optional ? [optional] : [];
  const outfit = { kind: o.kind, design: o.design ?? 0, ...(o.helm ? { helm: o.helm } : {}) };
  return { ...look.subject, outfit, accessories };
}

const bodies = new Map();
const HEAD_RADIUS = buildBody({}).lengths.headRadius;
async function bake(look, corner = 'red') {
  const inputs = subjectOf(look);
  let body = bodies.get(look.key);
  // (every look on one head, the default man's (body.js buildBody of no inputs): a man wears his helm and his props, each another look, at one scale)
  if (!body) { const built = buildBody(inputs); bodies.set(look.key, (body = { ...built, lengths: { ...built.lengths, headRadius: HEAD_RADIUS } })); }
  const want = look.kind === 'look' ? (g) => g === 'headgear' : (g) => g === `prop:${look.accessory}`;
  const man = await HB.bakeMan(look.key, { body, corner });
  return { radius: man.headRadius, pieces: man.pieces.filter((p) => want(p.group)) };
}

/** Set a colour role for the bake, run `fn`, put it back. */
async function withRole(look, role, value, fn) {
  const inputs = subjectOf(look);
  const outfit = O.outfitOf(inputs);
  const design = O.OUTFITS[outfit.kind].designs[outfit.design];
  const head = look.src ? O.OUTFITS[look.src.kind].designs[look.src.design].head : null;
  const undo = [];
  const set = (obj, path, v) => {
    const keys = path.split('.');
    let at = obj;
    for (const k of keys.slice(0, -1)) {
      if (!at[k] || typeof at[k] !== 'object') return false;
      at = at[k];
    }
    const last = keys[keys.length - 1];
    const had = Object.prototype.hasOwnProperty.call(at, last);
    const old = at[last];
    at[last] = v;
    undo.push(() => { if (had) at[last] = old; else delete at[last]; });
    return true;
  };
  const hex = `#${value.toString(16).padStart(6, '0')}`;
  let ok = true;
  if (role.startsWith('head.')) ok = head ? set(head, role.slice(5), hex) : false;
  else if (role === 'armor.color' || role === 'armor.gold') ok = design.armor ? set(design.armor, role.slice(6), hex) : false;
  else if (role === 'top.color') ok = design.top ? set(design.top, 'color', hex) : false;
  else if (role === 'corner') HB.CORNER_COLORS.probe = value;
  try {
    return ok ? await fn(role === 'corner' ? 'probe' : 'red') : null;
  } finally {
    for (const u of undo.reverse()) u();
    delete HB.CORNER_COLORS.probe;
  }
}

const ROLES_FIXED = ['armor.color', 'armor.gold', 'top.color', 'corner'];
const roleNames = [];
const roleIndex = (name) => { let at = roleNames.indexOf(name); if (at < 0) { at = roleNames.length; roleNames.push(name); } return at; };

/** Why two bakes of a look differ in more than albedo ('' : they do not). */
function shapeDiff(a, b) {
  if (a.length !== b.length) return `pieces ${a.length} / ${b.length}`;
  for (let i = 0; i < a.length; i += 1) {
    const p = a[i], q = b[i];
    if (p.positions.length !== q.positions.length || p.indices.length !== q.indices.length) return `piece ${i} counts`;
    if (p.sheet !== q.sheet || p.mode !== q.mode) return `piece ${i} sheet`;
    for (let k = 0; k < p.positions.length; k += 1) if (Math.abs(p.positions[k] - q.positions[k]) > 1e-9) return `piece ${i} positions`;
    for (let k = 0; k < p.rough.length; k += 1) if (p.rough[k] !== q.rough[k] || p.metal[k] !== q.metal[k]) return `piece ${i} rough/metal ${p.rough[k]}/${q.rough[k]} ${p.metal[k]}/${q.metal[k]}`;
  }
  return '';
}

const baked = [];
const paints = [];
const report = [];
let nonlinear = 0, shared = 0, failed = 0;
const classRoles = [];
const empty = [];
/** Whether the line through the two probes gives the base bake's albedo at the base's colour, wherever the probes move it. */
function affineHolds({ pair, lo, hi }, at) {
  const c = channels(at);
  for (let n = 0; n < lo.pieces.length; n += 1) {
    const lp = lo.pieces[n].colours, hp = hi.pieces[n].colours, bp = currentBase.pieces[n].colours;
    for (let v = 0; v < lp.length; v += 4) {
      for (let k = 0; k < 3; k += 1) {
        if (lp[v + k] === hp[v + k]) continue;
        const want = lp[v + k] + ((hp[v + k] - lp[v + k]) * (c[k] - pair[0][k])) / (pair[1][k] - pair[0][k]);
        if (Math.abs(want - bp[v + k]) > 4) return false;
      }
    }
  }
  return true;
}
let currentBase = null;
const channels = (hex) => [(hex >> 16) & 255, (hex >> 8) & 255, hex & 255];
const hexOf = ([r, g, b]) => (r << 16) | (g << 8) | b;
for (const look of [...looks.values()].sort((a, b) => (a.key < b.key ? -1 : a.key > b.key ? 1 : 0))) {
  let base;
  try { base = await bake(look); } catch (e) { report.push(`${look.key}: FAILED ${e.message} (${look.example})`); failed += 1; continue; }
  if (!base.pieces.length) { empty.push(look.key); report.push(`${look.key}: no pieces (${look.example})`); continue; }
  currentBase = base;
  const roles = [...[...look.paths].sort().map((p) => `head.${p}`), ...ROLES_FIXED];
  const head = look.src ? O.OUTFITS[look.src.kind].designs[look.src.design].head : null;
  const design = O.OUTFITS[O.outfitOf(subjectOf(look)).kind].designs[O.outfitOf(subjectOf(look)).design];
  const baseValue = (role) => {
    let v = null;
    if (role.startsWith('head.')) v = role.slice(5).split('.').reduce((at, k) => (at && typeof at === 'object' ? at[k] : undefined), head);
    else if (role === 'armor.color' || role === 'armor.gold') v = design.armor?.[role.slice(6)];
    else if (role === 'top.color') v = design.top?.color;
    if (role === 'corner' || v === 'corner') return HB.CORNER_COLORS.red;
    return typeof v === 'string' && v.startsWith('#') ? parseInt(v.slice(1), 16) : typeof v === 'number' ? v : null;
  };
  const paint = base.pieces.map((p) => ({ tintRole: 255, role: new Uint8Array(p.positions.length / 3).fill(255), a: new Int16Array(p.positions.length), w: new Int16Array(p.positions.length) }));
  const used = [];
  for (const role of roles) {
    // Two colours of the role, as far apart as keeps every other property as the base bake has it (a helmet's finish may follow its colour:
    // chinahelms.js kitFinish, black lacquer under a lightness, gilt where red outweighs blue): black and white, else two near the base's colour.
    const at = baseValue(role);
    const near = at === null ? [[0x40, 0x40, 0x40], [0xa0, 0xa0, 0xa0]] : [channels(at).map((c) => Math.round(c * 0.85)), channels(at).map((c) => Math.round(c * 0.85) + 38)];
    let probe = null;
    for (const pair of [[[0, 0, 0], [255, 255, 255]], near]) {
      const lo = await withRole(look, role, hexOf(pair[0]), (corner) => bake(look, corner));
      if (!lo) break;
      const hi = await withRole(look, role, hexOf(pair[1]), (corner) => bake(look, corner));
      if (!shapeDiff(base.pieces, lo.pieces) && !shapeDiff(base.pieces, hi.pieces)) {
        const found = { pair, lo, hi };
        // (a colour drawn not quite affinely, a haguma's locks lit by their own lightness: black and white miss the base's colour, so the two
        // near it are taken, which hold for the colours a theme puts near it)
        if (pair !== near && at !== null && !affineHolds(found, at)) { probe = found; continue; }
        probe = found;
        break;
      }
      if (probe === null) probe = false;
    }
    if (probe === false) { classRoles.push(`${look.key} ${role}`); continue; }
    if (!probe) continue;
    let moved = 0;
    base.pieces.forEach((piece, n) => {
      const lp = probe.lo.pieces[n], hp = probe.hi.pieces[n];
      const pt = paint[n];
      // a war mask's lacquer (helmetbake.mjs mode 2: the material's crowdColor) that is the role's colour itself
      if (lp.tint !== piece.tint || hp.tint !== piece.tint) {
        if (lp.tint !== hexOf(probe.pair[0]) || hp.tint !== hexOf(probe.pair[1])) throw new Error(`helmlooks: ${look.key}: role ${role} moves a war mask's lacquer, not to its colour`);
        if (pt.tintRole === 255) pt.tintRole = roleIndex(role);
      }
      for (let v = 0; v < pt.role.length; v += 1) {
        let differs = false;
        for (let c = 0; c < 3; c += 1) if (lp.colours[v * 4 + c] !== hp.colours[v * 4 + c]) differs = true;
        if (!differs) continue;
        if (pt.role[v] !== 255) { shared += 1; continue; }
        pt.role[v] = roleIndex(role);
        // albedo = A + (W - A) c / 255 per channel, from the two probes (a channel the probes do not move keeps its value)
        for (let c = 0; c < 3; c += 1) {
          const [x0, x1] = [probe.pair[0][c], probe.pair[1][c]];
          const [y0, y1] = [lp.colours[v * 4 + c], hp.colours[v * 4 + c]];
          const slope = x1 === x0 ? 0 : (y1 - y0) / (x1 - x0);
          const a = y0 - slope * x0;
          pt.a[v * 3 + c] = Math.round(a);
          pt.w[v * 3 + c] = Math.round(a + slope * 255);
        }
        moved += 1;
      }
    });
    if (moved) used.push(`${role}:${moved}`);
  }
  // the affine model against the base bake, where the base's colour is known
  const offBefore = nonlinear;
  base.pieces.forEach((piece, n) => {
    const pt = paint[n];
    for (let v = 0; v < pt.role.length; v += 1) {
      if (pt.role[v] === 255) continue;
      const c = baseValue(roleNames[pt.role[v]]);
      if (c === null) continue;
      for (let k = 0; k < 3; k += 1) {
        const ch = (c >> (16 - 8 * k)) & 255;
        const want = pt.a[v * 3 + k] + ((pt.w[v * 3 + k] - pt.a[v * 3 + k]) * ch) / 255;
        if (Math.abs(want - piece.colours[v * 4 + k]) > 4) { nonlinear += 1; break; }
      }
    }
  });
  baked.push({ key: look.key, radius: base.radius, pieces: base.pieces });
  paints.push(...paint);
  const verts = base.pieces.reduce((s, p) => s + p.positions.length / 3, 0);
  report.push(`${look.key}: ${base.pieces.length} pieces, ${verts} vertices, ${look.men} men, roles ${used.join(' ') || '-'}${nonlinear > offBefore ? `, ${nonlinear - offBefore} off the model` : ''} (${look.example})`);
}

console.log(`men ${men}, looks ${looks.size}, baked ${baked.length}, failed ${failed}, roles ${roleNames.length}; vertices off the affine model ${nonlinear}, moved by two roles ${shared}; roles left unpainted (the finish follows the colour) ${classRoles.length}: ${classRoles.join(', ')}`);
if (LIST) { console.log(report.join('\n')); process.exit(0); }

// ---- the files -------------------------------------------------------------------------------------------------------------------------------

const meshes = HB.encode(baked);
const parts = [];
const str = (text) => { const b = Buffer.from(text, 'utf8'); if (b.length > 255) throw new Error(`helmlooks: too long: ${text}`); return Buffer.concat([Buffer.from([b.length]), b]); };
const head = Buffer.alloc(8);
head.write('HLKP', 0, 'latin1');
head.writeUInt16LE(1, 4);
head.writeUInt16LE(roleNames.length, 6);
parts.push(head, ...roleNames.map(str));
const count = Buffer.alloc(2);
count.writeUInt16LE(baked.length);
parts.push(count);
for (const look of baked) parts.push(str(look.key), Buffer.from(Float64Array.of(look.radius).buffer));
const none = Buffer.alloc(2);
none.writeUInt16LE(empty.length);
parts.push(none, ...empty.map(str));
for (const p of paints) {
  const n = Buffer.alloc(5);
  n.writeUInt32LE(p.role.length);
  n.writeUInt8(p.tintRole, 4);
  parts.push(n, Buffer.from(p.role), Buffer.from(p.a.buffer), Buffer.from(p.w.buffer));
}
const paintFile = gzipSync(Buffer.concat(parts), { level: 9 });
// ---- the sheets the looks wear that hacs-helmsheets.bytes (the replays', convert-helmsheets.mjs SHEETS) does not hold -------------------------
// (convert-helmsheets.mjs decodes the page's WebP with Windows' codec; on the Mac ffmpeg decodes them (FFMPEG, default Homebrew's), into the same
// file format, written by its encodeSheets: a pixel may differ from the page's in its last bits, a look difference)
const FFMPEG = process.env.FFMPEG ?? '/opt/homebrew/bin/ffmpeg';
const CS = await L('unity/Tools~/convert-helmsheets.mjs');
const { HELM_MAP_DATA } = await L('src/helmmaps-data.js');
const wanted = [...new Set(baked.flatMap((look) => look.pieces.map((p) => p.sheet)).filter((name) => name && !CS.SHEETS.includes(name)))].sort();
const images = [];
const dir = mkdtempSync(join(tmpdir(), 'hacs-helmlooks-'));
try {
  for (const name of wanted) {
    const data = HELM_MAP_DATA[name];
    if (!data) throw new Error(`helmlooks: no helmet sheet ${name}`);
    CS.KINDS.forEach((kind, k) => {
      const webp = join(dir, `${name}-${kind}.webp`);
      writeFileSync(webp, Buffer.from(data[kind], 'base64'));
      const probe = execFileSync(FFMPEG.replace(/ffmpeg$/, 'ffprobe'), ['-v', 'error', '-select_streams', 'v:0', '-show_entries', 'stream=width,height', '-of', 'csv=p=0', webp]).toString().trim().split(',').map(Number);
      const rgba = execFileSync(FFMPEG, ['-v', 'error', '-i', webp, '-f', 'rawvideo', '-pix_fmt', 'rgba', '-'], { maxBuffer: 1 << 28 });
      if (rgba.length !== probe[0] * probe[1] * 4) throw new Error(`helmlooks: ${name} ${kind}: ${rgba.length} bytes for ${probe}`);
      images.push({ name, kind: k, width: probe[0], height: probe[1], rgba });
    });
  }
} finally {
  rmSync(dir, { recursive: true, force: true });
}
const sheetFile = CS.encodeSheets(images);
writeFileSync(join(RESOURCES, 'hacs-helmlooks-sheets.bytes'), sheetFile);
console.log(`hacs-helmlooks-sheets.bytes: ${sheetFile.length} bytes, ${wanted.length} sheets (${wanted.join(', ')})`);
writeFileSync(join(RESOURCES, 'hacs-helmlooks.bytes'), meshes);
writeFileSync(join(RESOURCES, 'hacs-helmlooks-paint.bytes'), paintFile);
console.log(report.join('\n'));
console.log(`hacs-helmlooks.bytes: ${meshes.length} bytes; hacs-helmlooks-paint.bytes: ${paintFile.length} bytes`);
