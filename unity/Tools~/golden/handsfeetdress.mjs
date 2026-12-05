// The golden of slice G4-W3 phase 2 (what the hands and feet of each man are made of and wear: unity/Assets/Hacs/Viewer/Kit/HandsFeetDress.cs, the
// resolver from W0's dress record). Node 22, no change to src/.
//
//   node unity/Tools~/golden/handsfeetdress.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/handsfeetdress.json
//   node unity/Tools~/golden/handsfeetdress.mjs --check   builds it again and compares it with the file (ignoring line endings; exit 1 if it differs)
//
// What is run (the source's own functions, unchanged): for every man of every pilot fight (replay.mjs `fights`: duel, staff, 2v2, mounted, sarhu60),
//   wardrobe.js dressFor, handKind, roleColors, and what buildHand and buildFootwear take from them:
//   - the hand: handKind (with glovedFists), handWear's cover, the design's glove colour, handBuild's girth and relief, the heel, the knuckles' face and
//     the size (buildHand :358-361), the foot's ground and size (buildFootwear :500, :506);
//   - the foot: the design's kind, its figures (`point`, `lames`, `rivets`, `laced`, `socks`), its heels, the palette (boot, accent, skin, gold, trim) as
//     buildFootwear makes it, and the cloth tile its upper is drawn with (wornMaterial);
//   - the steel's colour (roleColors' `steel`: the plain steel the hands' and feet's metal is drawn in), and whether the armour is lacquer (render.js :2714).
// wardrobe.js is imported on unity/Tools~/threelite.mjs (it needs THREE at import); the few of its expressions that are private (handBuild, handWear,
// wornMaterial's call) are cut from its text and run, as golden/handsfeet.mjs does. The skin is the recorder's (lookSkinHex of the man's look) and the
// corner's colour the recorder's. A double is "<text> <bits>" (golden/run.mjs f64). Deterministic: a rerun writes the same bytes.

import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { f64, load, root } from './run.mjs';
import { makeThree, makeDocument, restoreNodeMath, R128Color } from '../threelite.mjs';
import { PILOTS, fights, loadSource } from '../replay.mjs';

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'handsfeetdress.json');

// (r128's own Color, the arithmetic roleColors needs: multiplyScalar, lerp, setStyle; as golden/loftpaint.mjs has it)
globalThis.THREE = { ...makeThree(), Color: R128Color };
globalThis.document = makeDocument();
const S = await loadSource();
const W = await load('src/wardrobe.js');
const O = await load('src/outfits.js');
const F = await load('src/footwear.js');
const bodyJs = await load('src/body.js');
const config = await load('src/physics/config.js');
const detail = await load('src/detailmaps.js');
// (the bodies are made on Node's own sin and cos, as the recorder makes them: replay.mjs)
restoreNodeMath();

const CORNER = { red: 0xc8262c, blue: 0x2457c5 }; // replay.mjs CORNER_COLOURS

const wardrobeText = readFileSync(join(root, 'src', 'wardrobe.js'), 'utf8').replace(/\r\n/g, '\n');
function cut(name, startMark, endMark = '\n}\n') {
  const start = wardrobeText.indexOf(startMark);
  const end = wardrobeText.indexOf(endMark, start);
  if (start < 0 || end < 0) throw new Error(`wardrobe.js: no ${name}`);
  return wardrobeText.slice(start, end + endMark.length);
}
const HAND_BUILD = new Function(`return ${/^const HAND_BUILD = (\{.*\});$/m.exec(wardrobeText)[1]};`)();
const handBuild = new Function('FRAMES', 'HAND_BUILD', `${cut('handBuild', 'function handBuild(body) {')}\nreturn handBuild;`)(bodyJs.FRAMES, HAND_BUILD);
const handWear = new Function('gauntletOf', `${cut('handWear', 'function handWear(kind, glove, dress) {')}\nreturn handWear;`)(O.gauntletOf);
const HAND_BUILT_FOR = Number(/^const HAND_BUILT_FOR = ([\d.]+);$/m.exec(wardrobeText)[1]);
const FOOT_BUILT_FOR = Number(/^const FOOT_BUILT_FOR = ([\d.]+);$/m.exec(wardrobeText)[1]);

const hexOf = (value, fallback) => (value === undefined || value === null ? fallback : new THREE.Color(value).getHex());
const heelsOf = (heels) => (heels ? { point: f64(heels.point ?? 0.28), platform: f64(heels.platform ?? 0), pitch: f64(heels.pitch ?? 0), straps: heels.straps ?? 0, round: heels.round ? 1 : 0, block: heels.block ? 1 : 0 } : null);

function manOf(fight, index, fighter) {
  const body = fighter.body;
  const inputs = body.inputs;
  const corner = CORNER[fighter.corner] ?? 0x888888;
  const skinHex = S.lookSkinHex(inputs.look);
  const dress = W.dressFor(inputs, corner);
  const kind = W.handKind(inputs, O.glovedFists(inputs));
  const { cover } = handWear(kind, dress.look?.gloves ?? null, dress);
  const scale = body.heightM / HAND_BUILT_FOR;
  const heel = Math.round(((body.lengths?.wristToFist ?? bodyJs.ARM_LENGTHS.male.wristToFist * body.heightM) / scale) * 500) / 500;
  const face = Math.round((config.WORLD.fists.bare.radius / scale) * 500) / 500;
  const { girth, relief } = handBuild(body);
  const footScale = body.heightM / FOOT_BUILT_FOR;
  const ground = Math.round(((body.lengths?.ankle ?? F.FOOT.ankle * body.heightM) / footScale) * 1000) / 1000;
  const colors = { ...W.roleColors(dress, new THREE.Color(skinHex)), accent: dress.feet.accent };
  const feet = dress.feet;
  return {
    fight,
    index,
    name: inputs.name ?? '',
    corner: corner,
    skin: skinHex,
    handKind: kind,
    cover,
    glove: dress.look?.gloves ? hexOf(dress.look.gloves, -1) : -1,
    girth: f64(girth),
    relief: f64(relief),
    heel: f64(heel),
    face: f64(face),
    handScale: f64(scale),
    ground: f64(ground),
    footScale: f64(footScale),
    feetKind: feet.kind,
    design: { point: feet.point === undefined ? '' : f64(feet.point), lames: feet.lames ?? -1, rivets: feet.rivets ? 1 : 0, laced: feet.laced ? 1 : 0, socks: feet.socks ? 1 : 0 },
    heels: heelsOf(feet.heels ?? null),
    palette: { upper: colors.boot.getHex(), accent: hexOf(colors.accent, -1), skin: skinHex, gold: hexOf(colors.gold, 0xd6a743), trim: hexOf(feet.trim, -1) },
    stuff: detail.clothMaterialOf({ feet: { kind: feet.kind } }, 'boot', { faction: O.factionOf(inputs), outfit: O.outfitOf(inputs).kind }) ?? '',
    steel: W.roleColors(dress, new THREE.Color(skinHex)).steel.getHex(),
    lacquer: dress.armor?.kind === 'lamellar' || dress.armor?.kind === 'okegawa' ? 1 : 0,
  };
}

// ---- handview.js handHold, on made-up fighters ---------------------------------------------------------------------------------------------
// A hundred and sixty hands, each a fighter as handHold reads him (state, fainted, a broken arm, the weapon and the off weapon with their lines and
// handles, a shield, a mount, a clinch, a blow, the hands down), with a forearm frame; the golden is what handHold answers. The handle's thickness is
// the fallback the page uses with no drawing (`spec.build.shaftRadius`, at most HAND_VIEW.handleMost). Seeded: a rerun writes the same bytes.
const view = await load('src/handview.js');
const bodyP = bodyJs.P;
const f64s = (values) => Buffer.from(Float64Array.from(values).buffer).toString('base64');
function rng(seed) {
  let a = seed;
  return () => {
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}
function holds() {
  const next = rng(20260512);
  const unit = () => {
    const v = [next() * 2 - 1, next() * 2 - 1, next() * 2 - 1];
    const l = Math.hypot(...v);
    return v.map((c) => c / l);
  };
  const frameOf = () => {
    const x = unit();
    let y = unit();
    // (orthonormal: y made square to x, z = x cross y)
    const d = x[0] * y[0] + x[1] * y[1] + x[2] * y[2];
    y = y.map((c, k) => c - d * x[k]);
    const l = Math.hypot(...y);
    y = y.map((c) => c / l);
    const z = [x[1] * y[2] - x[2] * y[1], x[2] * y[0] - x[0] * y[2], x[0] * y[1] - x[1] * y[0]];
    return { x, y, z };
  };
  const out = [];
  const states = ['up', 'rising', 'down', 'out'];
  for (let n = 0; n < 160; n += 1) {
    const side = next() < 0.5 ? 'l' : 'r';
    const state = n % 40 === 0 ? 'out' : states[Math.floor(next() * 3)];
    const fainted = n % 53 === 7;
    const brokenElbow = n % 47 === 9;
    const left = [next(), next(), next()];
    // (the other hand sometimes on the weapon's line)
    const right = [next(), next(), next()];
    const weapons = [0, 1].map((slot) => {
      if (next() < 0.35 + 0.2 * (1 - slot)) return null;
      const dir = unit();
      const main = next() < 0.5 ? 'l' : 'r';
      const bow = next() < 0.12;
      return { held: next() < 0.93, main, off: bow ? (main === 'l' ? 'r' : 'l') : null, dir, radius: 0.008 + next() * 0.04, twoHanded: next() < 0.6, bow, draw: next() < 0.6 ? next() : 0, mounted: next() < 0.05 };
    });
    // some two-handed holds: the hand placed on its line from the main hand
    for (const w of weapons) {
      if (!w || !w.twoHanded || next() < 0.4) continue;
      const mainAt = w.main === 'l' ? left : right;
      const reach = (next() < 0.8 ? 1 : -1) * (0.02 + next() * 0.4);
      const wobble = next() < 0.8 ? 0.01 : 0.12;
      const target = mainAt.map((c, k) => c + w.dir[k] * reach + (next() - 0.5) * wobble);
      if (w.main === 'l') right.splice(0, 3, ...target); else left.splice(0, 3, ...target);
    }
    const hasFrame = n % 9 !== 4;
    const frame = frameOf();
    const mirrored = { shield: next() < 0.2, mount: next() < 0.15, clinch: next() < 0.1, striking: next() < 0.2, handsDown: next() < 0.2 };
    // (the fighter as handHold reads him)
    const x = new Float64Array(45);
    x.set(left, bodyP.lHand * 3);
    x.set(right, bodyP.rHand * 3);
    const fighterWeapon = (w, slot) => w && { held: w.held, main: w.main, off: w.off, kind: `case${n}.${slot}`, dir: w.dir, spec: { mounted: w.mounted, bow: w.bow, build: { shaftRadius: w.radius } }, twoHanded: w.twoHanded, draw: w.draw };
    const fighter = {
      state,
      fainted,
      broken: new Set(brokenElbow ? [`${side}Elbow`] : []),
      weapon: fighterWeapon(weapons[0], 0) ?? undefined,
      offWeapon: fighterWeapon(weapons[1], 1) ?? undefined,
      shield: mirrored.shield || undefined,
      mount: mirrored.mount || undefined,
      clinch: mirrored.clinch ? { hands: [side] } : undefined,
      punch: mirrored.striking ? { spec: { limb: `${side}Hand` } } : undefined,
      handsDown: mirrored.handsDown,
      x,
    };
    const now = view.handHold(fighter, side, hasFrame ? frame : null, null);
    const num = (v) => (v === undefined || v === null ? NaN : v);
    const w = (item) => (item ? [1, item.held ? 1 : 0, item.main === 'l' ? 0 : 1, item.off ? (item.off === 'l' ? 0 : 1) : -1, item.twoHanded ? 1 : 0, item.bow ? 1 : 0, item.mounted ? 1 : 0] : [0, 0, 0, -1, 0, 0, 0]);
    out.push({
      flags: [side === 'l' ? 0 : 1, hasFrame ? 1 : 0, states.indexOf(state), fainted ? 1 : 0, brokenElbow ? 1 : 0, mirrored.shield ? 1 : 0, mirrored.mount ? 1 : 0, mirrored.clinch ? 1 : 0, mirrored.striking ? 1 : 0, mirrored.handsDown ? 1 : 0, ...w(weapons[0]), ...w(weapons[1])],
      numbers: f64s([...left, ...right, ...(weapons[0]?.dir ?? [0, 0, 0]), ...(weapons[1]?.dir ?? [0, 0, 0]), ...frame.x, ...frame.y, ...frame.z, weapons[0]?.radius ?? 0, weapons[1]?.radius ?? 0, weapons[0]?.draw ?? 0, weapons[1]?.draw ?? 0]),
      hold: now.hold,
      want: f64s([num(now.radius), num(now.slant), num(now.turn)]),
    });
  }
  return out;
}

function make() {
  const specs = fights(S);
  const men = [];
  for (const key of PILOTS) {
    const { world } = specs[key].make();
    world.fighters.forEach((fighter, index) => men.push(manOf(key, index, fighter)));
  }
  return `${JSON.stringify({ version: 1, source: 'unity/Tools~/golden/handsfeetdress.mjs', men, holds: holds() }, null, 1)}\n`;
}

const text = make();
if (process.argv.includes('--check')) {
  const same = existsSync(OUT) && readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n') === text.replace(/\r\n/g, '\n');
  console.log(`handsfeetdress.json: ${text.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
  process.exit(same ? 0 : 1);
}
writeFileSync(OUT, text, 'utf8');
console.log(`handsfeetdress.json: ${text.length} bytes`);
