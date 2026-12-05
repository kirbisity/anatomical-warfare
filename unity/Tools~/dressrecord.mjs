// What the Unity port's dress (slice G4: armour, garments, helmets, hands, feet) needs of a man, as the JS dress code reads it: HRPL
// v7's OUTFIT block. One record, written by the recorder (replay.mjs) and by the golden tool (golden/dress.mjs), so the two can never
// disagree. Node 22, no change to src/.
//
// The JS dress is a pure function of the man's `inputs` (a seed or a preset id is not read): wardrobe.js dressFor (:66, outfitOf, the
// outfit's colors / tint / banner / crest / badge / sash, `accessories`, the second weapon for the sheath :90-97), buildHand (:304-311
// frame, bodyFat, sex, age), render.js detailedView (:2676 look, :2711 build.rigid, :2650 simple), outfits.js factionOf (:3745),
// glovedFists (:4544 gloves), loftbody.js (outfit, sex), loadout.js resolveArms (arms, sidearm, style). A man's inputs are small
// (at most about 600 bytes as JSON in the pilots), so the whole object is recorded, in the JS's own key order, rather than a list of
// the keys read today that a later slice's reading would find short: a key the dress code reads can't be missing from the record.
// Beside it, the two results of JS code the C# has not ported and the dress needs by name:
//   faction  outfits.js factionOf(inputs): the lamellar cord and the cloth atlas family (`inputs.faction`, else the outfit's, else 'ring')
//   second   loadout.js resolveArms(inputs).second: the weapon at his belt (the sheath's), '' for none
// The encoding (self-delimiting, little-endian), one block a fighter, after his HORSE block:
//   str faction, str second   (str: u8 length, UTF-8)
//   value inputs              value: u8 tag, then
//     0 null | 1 false | 2 true | 3 f64 | 4 string: u16 length, UTF-8 | 5 array: u16 count, values | 6 object: u16 count, each: str key, value
//   An object's keys are in the JS's insertion order; a key whose value is undefined (or a function) is left out, as JSON.stringify
//   does; an array's undefined is null. Numbers are doubles, as the JS has them (an integer is an integer double).
// The dress events (replay.mjs KEPT): 'accessory' (a plume or crest or helmet knocked off) and 'severed' (a limb or the trunk cut):
// their events' `a` is the man it happened to, `b` is -1, and `text` the piece (dressEventText).

/** The modules the record reads (loaded once by the caller). */
export async function dressRecordSource(load) {
  const outfits = await load('src/outfits.js');
  const loadout = await load('src/loadout.js');
  return { factionOf: outfits.factionOf, resolveArms: loadout.resolveArms };
}

/** A man's dress record: { faction, second, inputs } (inputs is the man's own object: the encoder reads it, nothing copies it). */
export function dressRecord(D, body) {
  const inputs = body.inputs;
  return { faction: D.factionOf(inputs), second: D.resolveArms(inputs).second ?? '', inputs };
}

/** The kinds of event the dress draws (the page's world.events: physics.js :7858 launchProp, :10076 and :10209 severed). */
export const DRESS_EVENTS = new Set(['accessory', 'severed']);

/**
 * The piece a dress event names, `text` in the replay (the ticker shows it):
 *   accessory  the prop's item: 'plume', 'crest', ...; 'helmet:<name>' for a helmet knocked off (the event's `helmet` flag, its item the name)
 *   severed    'joint:side' ('elbow:l', 'neck:'), or 'trunk:<joint>' for the trunk cut through at a joint
 */
export function dressEventText(event) {
  if (event.kind === 'accessory') return event.helmet ? `helmet:${event.item ?? ''}` : String(event.item ?? '');
  return event.trunk ? `trunk:${event.joint ?? ''}` : `${event.joint ?? ''}:${event.side ?? ''}`;
}

// ---- The encoding ---------------------------------------------------------------------------------------------------------------

const TAG = { null: 0, false: 1, true: 2, number: 3, string: 4, array: 5, object: 6 };

function utf8(text, limit, what) {
  const bytes = Buffer.from(text, 'utf8');
  if (bytes.length > limit) throw new Error(`dressrecord: ${what} is ${bytes.length} bytes, over ${limit}`);
  return bytes;
}

function encodeValue(parts, value, path) {
  const tag = (t) => parts.push(Buffer.from([t]));
  const u16 = (v) => { const b = Buffer.alloc(2); b.writeUInt16LE(v, 0); parts.push(b); };
  if (value === null || value === undefined) return tag(TAG.null);
  if (value === true) return tag(TAG.true);
  if (value === false) return tag(TAG.false);
  if (typeof value === 'number') {
    tag(TAG.number);
    const b = Buffer.alloc(8);
    b.writeDoubleLE(value, 0);
    return parts.push(b);
  }
  if (typeof value === 'string') {
    const bytes = utf8(value, 65535, `the string at ${path}`);
    tag(TAG.string);
    u16(bytes.length);
    return parts.push(bytes);
  }
  if (Array.isArray(value)) {
    if (value.length > 65535) throw new Error(`dressrecord: the array at ${path} has ${value.length} items`);
    tag(TAG.array);
    u16(value.length);
    value.forEach((item, index) => encodeValue(parts, typeof item === 'function' ? null : item, `${path}[${index}]`));
    return undefined;
  }
  if (typeof value === 'object' && (Object.getPrototypeOf(value) === Object.prototype || Object.getPrototypeOf(value) === null)) {
    const entries = Object.entries(value).filter(([, v]) => v !== undefined && typeof v !== 'function');
    if (entries.length > 65535) throw new Error(`dressrecord: the object at ${path} has ${entries.length} keys`);
    tag(TAG.object);
    u16(entries.length);
    for (const [key, v] of entries) {
      const bytes = utf8(key, 255, `the key ${path}.${key}`);
      parts.push(Buffer.from([bytes.length]), bytes);
      encodeValue(parts, v, `${path}.${key}`);
    }
    return undefined;
  }
  throw new Error(`dressrecord: ${path} is a ${Object.prototype.toString.call(value)}, which the record does not hold`);
}

/** The OUTFIT block of one man, as bytes. */
export function encodeDress(record) {
  const parts = [];
  for (const text of [record.faction, record.second]) {
    const bytes = utf8(text, 255, 'a name');
    parts.push(Buffer.from([bytes.length]), bytes);
  }
  encodeValue(parts, record.inputs, 'inputs');
  return Buffer.concat(parts);
}

/**
 * Where a v7 OUTFIT block ends: `at` is its start in `raw` (a Buffer), the result the byte after it. For the golden tools whose own
 * readers walk a replay's fighter blocks (they want the fighter after, not the dress).
 */
export function skipDress(raw, at) {
  at += 1 + raw[at];
  at += 1 + raw[at];
  const value = () => {
    const tag = raw[at++];
    if (tag === TAG.number) at += 8;
    else if (tag === TAG.string) at += 2 + raw.readUInt16LE(at);
    else if (tag === TAG.array || tag === TAG.object) {
      const count = raw.readUInt16LE(at);
      at += 2;
      for (let i = 0; i < count; i += 1) {
        if (tag === TAG.object) at += 1 + raw[at];
        value();
      }
    } else if (tag > TAG.object) throw new Error(`dressrecord: a value tagged ${tag}`);
  };
  value();
  return at;
}

/**
 * The record's inputs as a flat list of leaves, in the encoding's order: `path` (the C# DressValue.Path's way: keys joined by '.',
 * an index as '[i]'), `kind` ('null', 'bool', 'number', 'string', 'array', 'object'), and `text` (a number as "<text> <hex bits>",
 * a string as it is, a bool as 'true' or 'false', an array's or object's length as a number; null: ''). For the golden.
 */
export function dressLeaves(inputs, bits) {
  const out = [];
  const walk = (value, path) => {
    if (value === null || value === undefined) out.push({ path, kind: 'null', text: '' });
    else if (typeof value === 'boolean') out.push({ path, kind: 'bool', text: String(value) });
    else if (typeof value === 'number') out.push({ path, kind: 'number', text: bits(value) });
    else if (typeof value === 'string') out.push({ path, kind: 'string', text: value });
    else if (Array.isArray(value)) {
      out.push({ path, kind: 'array', text: String(value.length) });
      value.forEach((item, index) => walk(typeof item === 'function' ? null : item, `${path}[${index}]`));
    } else {
      const entries = Object.entries(value).filter(([, v]) => v !== undefined && typeof v !== 'function');
      out.push({ path, kind: 'object', text: String(entries.length) });
      for (const [key, v] of entries) walk(v, path ? `${path}.${key}` : key);
    }
  };
  walk(inputs, '');
  return out;
}
