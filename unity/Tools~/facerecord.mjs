// What the Unity port's heads (slice G5a, unity/Assets/Hacs/Viewer/Face) need of a man that the C# cannot derive: HRPL's FACE block.
// One module, used by the recorder (replay.mjs) and the golden tool (golden/head.mjs), so the two can never disagree. Node 22, no
// change to src/.
//
// The photo face is the page's default head (photoface.js photoFacesOn). Which face a man wears is a CAST: photoFaceFor(inputs,
// faceRegion) deals it from a generator seeded by his name and his place in the fight's casting (photoCastCount), so it depends on
// the ORDER the page builds the men in. main.js rebuildViews: resetPhotoCasting(), then the men with the leads (each side's first
// man, muster.js leadOf) first, the rest in the fighters' order; every one of them is cast (render.js lookOf, called by detailedView
// and by crowdView alike, gives his body the cast's skin). The recorder runs that, with the page's own functions on threelite's
// r128 Color, and the manifest read from disk (a `fetch` stub). A crowd man's HEAD is his template's (BODY `template`: the man
// whose crowd body he is drawn with); his own cast gives his skin.
//
// What is recorded per man (the order of write()):
//   helm: the headgear's kind ('' none) and its flags (closed: render.js CLOSED_HELMS, no head is drawn; hidesHair, showsBeard,
//         openFace: what wardrobe.js buildHeadgear says of it);
//   morph: faceMorphWeights' inputs (facemorph.js :42: bmi, smi, bodyFat, exercise, frame -1/0/1, age): the weights are computed
//          in C# (FaceMorph.cs), as the JS does;
//   with a cast: its face (the index in the manifest), its skin and hair, the hair his look gives (the painted scalp's colour), his
//          jitter and detail, age, the hair style (hairStyleFor), its length class, shaved pate and stubble (hairmass.js HAIR_SHAPES:
//          photoScalp reads them), and the facial hair (look.facialHair, 'stubble' read as 'none': face.js :414).

import { readFileSync } from 'node:fs';
import { join } from 'node:path';

const ROOT = join(import.meta.dirname, '..', '..');
/** render.js :2986. */
export const CLOSED_HELMS = ['greatHelm', 'stechhelm', 'bascinet', 'proximityHood'];
export const HELM_FLAGS = { closed: 1, hidesHair: 2, showsBeard: 4, openFace: 8 };
const FRAME_CODES = { small: -1, medium: 0, large: 1 };

const argb = (hex) => (0xff000000 | hex) >>> 0;

/** The modules the record reads (`load`: path under the repository, as bodyrecord.mjs's). THREE and `document` must be the page's globals while this runs. */
export async function faceRecordSource(load) {
  const manifestPath = join(ROOT, 'assets', 'faces', 'manifest.json');
  globalThis.fetch = async (url) => {
    if (!String(url).endsWith('manifest.json')) return { ok: false, json: async () => null };
    return { ok: true, json: async () => JSON.parse(readFileSync(manifestPath, 'utf8')) };
  };
  // (threelite has no bounding boxes; wardrobe.js hangingSwing asks for one after buildHeadgear has settled hidesHair and showsBeard,
  // the two things read here. Its box is the points' own.)
  const geometry = THREE.BufferGeometry.prototype;
  geometry.computeBoundingBox ??= function computeBoundingBox() {
    const array = this.attributes.position.array;
    const min = { x: Infinity, y: Infinity, z: Infinity };
    const max = { x: -Infinity, y: -Infinity, z: -Infinity };
    for (let at = 0; at < array.length; at += 3) {
      for (const [axis, name] of [[0, 'x'], [1, 'y'], [2, 'z']]) {
        min[name] = Math.min(min[name], array[at + axis]);
        max[name] = Math.max(max[name], array[at + axis]);
      }
    }
    this.boundingBox = { min, max };
  };
  // (And a canvas that paints nothing reads back as black: the China helmets' sheets, chinahelmview.js, read their pixels back.)
  if (!document.createElement.readsBack) {
    const make = document.createElement;
    document.createElement = (...args) => {
      const canvas = make(...args);
      const open = canvas.getContext;
      canvas.getContext = (...kind) => new Proxy(open(...kind), {
        get: (target, name) => {
          if (name === 'getImageData') return (x, y, w, h) => ({ width: w, height: h, data: new Uint8ClampedArray(w * h * 4) });
          if (name === 'createImageData') return (w, h) => ({ width: w, height: h, data: new Uint8ClampedArray(w * h * 4) });
          return target[name];
        },
        set: (target, name, value) => { target[name] = value; return true; },
      });
      return canvas;
    };
    document.createElement.readsBack = true;
  }
  const photo = await load('src/photoface.js');
  const wardrobe = await load('src/wardrobe.js');
  const outfits = await load('src/outfits.js');
  const hair = await load('src/haircustoms.js');
  const hairmass = await load('src/hairmass.js');
  const faces = await photo.loadPhotoFaces();
  if (!faces) throw new Error('facerecord: the faces manifest did not load');
  const manifest = JSON.parse(readFileSync(manifestPath, 'utf8'));
  return {
    photo, wardrobe, outfitOf: outfits.outfitOf, hairStyleFor: hair.hairStyleFor, hairShapeOf: hairmass.hairShapeOf,
    faceKeys: Object.keys(manifest.faces),
  };
}

/**
 * Which headgear kinds leave the hair showing (wardrobe.js buildHeadgear's `hidesHair`, true unless its case says `hidesHair = false`):
 * read out of the source's text, case by case (every such statement is at the case's own level, none under a condition). Running
 * buildHeadgear itself would say the same, but the China helmets' builders want a canvas, and others geometry, threelite does not have.
 * (Exported for gen-facecast.mjs, which writes it as the C# producer's table.)
 */
export function hairShowingKinds() {
  const lines = readFileSync(join(ROOT, 'src', 'wardrobe.js'), 'utf8').split(/\r?\n/);
  const from = lines.findIndex((line) => line.startsWith('export function buildHeadgear('));
  const shows = new Set();
  let labels = [];
  let body = [];
  const close = () => {
    if (body.some((line) => /^ {6}hidesHair = false;/.test(line))) for (const label of labels) shows.add(label);
  };
  for (let at = from + 1; at < lines.length; at += 1) {
    const line = lines[at];
    if (/^ {4}default[: ]/.test(line) || /^\}/.test(line)) break;
    const found = [...line.matchAll(/^ {4}case '(\w+)':/g)].map((m) => m[1]);
    if (found.length) {
      if (body.length) {
        close();
        labels = [];
        body = [];
      }
      labels.push(...found);
      // (`case 'a': case 'b': {` on one line: the rest of it is the body.)
      body.push(line.replace(/^ {4}(case '\w+': ?)+/, ''));
    } else body.push(line);
  }
  close();
  return shows;
}
let hairShowing = null;

/** The headgear's flags (see above). `hidesHair` from the source's cases, checked against buildHeadgear's own where threelite can run it. */
function helmOf(F, fighter, dress, simple) {
  const head = dress.head;
  if (!head) return { kind: '', flags: 0 };
  hairShowing ??= hairShowingKinds();
  const closed = CLOSED_HELMS.includes(head.kind);
  const hidesHair = !hairShowing.has(head.kind);
  const showsBeard = Boolean(head.openFace && !head.maskDesign);
  try {
    const made = F.wardrobe.buildHeadgear(fighter.body, head, {}, new THREE.MeshStandardMaterial({}), 0xc8262c, { lowDetail: simple });
    if (Boolean(made.hidesHair) !== hidesHair || Boolean(made.showsBeard) !== showsBeard) throw new Error(`facerecord: ${head.kind}: buildHeadgear says hidesHair ${made.hidesHair}, showsBeard ${made.showsBeard}; the source's text says ${hidesHair}, ${showsBeard}`);
  } catch (error) {
    if (/^facerecord:/.test(error.message)) throw error;
    // (A builder threelite cannot run: the source's text stands.)
  }
  return { kind: head.kind, flags: (closed ? HELM_FLAGS.closed : 0) | (hidesHair ? HELM_FLAGS.hidesHair : 0) | (showsBeard ? HELM_FLAGS.showsBeard : 0) | (head.openFace ? HELM_FLAGS.openFace : 0) };
}

/** faceMorphWeights' inputs of a body (facemorph.js :42), in the record's order. */
export const morphInputs = (body) => [body.bodyMassKg / body.statureM ** 2, body.muscleKg / body.statureM ** 2, body.inputs.bodyFat, body.inputs.exercise ?? 0, FRAME_CODES[body.inputs.frame] ?? 0, body.inputs.age ?? 30];

/**
 * Every fighter's FACE record, cast in the page's order. `R`: bodyrecord.mjs's source (leadOf), `fighters`: world.fighters,
 * `crowd`: more than CROWD_DRAWING of them, `leads`: Set of the leads' ids (main.js :746).
 */
export function faceRecords(F, fighters, { crowd, leads }) {
  const records = new Array(fighters.length);
  const order = fighters.map((fighter, index) => ({ fighter, index })).sort((a, b) => Number(leads.has(b.fighter.id)) - Number(leads.has(a.fighter.id)));
  F.photo.resetPhotoCasting();
  for (const { fighter, index } of order) {
    const simple = crowd && !leads.has(fighter.id);
    const { body } = fighter;
    const inputs = body.inputs;
    const outfit = F.outfitOf(inputs);
    const face = outfit.look.face;
    const look = face ? { ...(inputs.look ?? {}), ...face } : inputs.look ?? {};
    const dress = F.wardrobe.dressFor(inputs, 0xc8262c);
    const helm = helmOf(F, fighter, dress, simple);
    const record = {
      helm,
      morph: morphInputs(body),
      cast: null,
    };
    // (A copy of his inputs: photoFaceFor keeps its cast by the inputs object, and a fresh run must deal as a first one does.)
    const cast = look.faceColor ? null : F.photo.photoFaceFor(structuredClone(inputs), outfit.faceRegion);
    if (cast) {
      const hairStyle = F.hairStyleFor(inputs, outfit.look.hair ?? null);
      const shape = F.hairShapeOf(hairStyle);
      const facialHair = look.facialHair === 'stubble' ? 'none' : look.facialHair ?? 'none';
      record.cast = {
        face: F.faceKeys.indexOf(cast.faceId),
        faceId: cast.faceId,
        skin: argb(new THREE.Color(cast.skin).getHex()),
        hair: argb(new THREE.Color(cast.hair).getHex()),
        paint: argb(new THREE.Color(look.hairColor ?? cast.hair).getHex()),
        jitter: [cast.jitter.width, cast.jitter.eyeRow, cast.jitter.mouthRow],
        detail: [cast.detail.seed, cast.detail.stubble, cast.detail.freckles, cast.detail.moles, cast.detail.redness, cast.detail.wrinkles],
        age: cast.age,
        hairStyle,
        facialHair,
        hairLength: shape?.length ?? 'short',
        hairScalp: shape?.scalp ?? '',
        hairStubble: shape?.stubble ?? -1,
      };
    }
    records[index] = record;
  }
  return records;
}

/**
 * Where a v9 FACE block ends: `at` is its start in `raw` (a Buffer), the result the byte after it. For the golden tools whose own readers walk a
 * replay's fighter blocks (they want the fighter after, not the face).
 */
export function skipFace(raw, at) {
  const str = () => { at += 1 + raw[at]; };
  str();
  at += 1 + 6 * 8;
  if (!raw[at++]) return at;
  at += 2 + 3 * 4 + (3 + 6 + 1) * 8;
  str(); str(); str(); str();
  return at + 8;
}

/** Write one record (`out`: the recorder's Writer). */
export function writeFace(out, record) {
  out.str(record.helm.kind);
  out.u8(record.helm.flags);
  for (const v of record.morph) out.f64(v);
  const c = record.cast;
  out.u8(c ? 1 : 0);
  if (!c) return;
  out.u16(c.face);
  out.u32(c.skin);
  out.u32(c.hair);
  out.u32(c.paint);
  for (const v of c.jitter) out.f64(v);
  for (const v of c.detail) out.f64(v);
  out.f64(c.age);
  out.str(c.hairStyle);
  out.str(c.facialHair);
  out.str(c.hairLength);
  out.str(c.hairScalp);
  out.f64(c.hairStubble);
}
