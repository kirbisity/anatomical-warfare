// What a world holds that its fight has not shown yet (slice E4a): a cheap look at the world between the census' walks, so the census
// walks the whole probe root where a new state first shows (a dive roll, a net in the air, a ladder raised, a clinch's first lock) and not
// only every Nth step. A look goes down to a depth from the world's own keys, each man's, each horse's (a man's body only when asked: it is
// large and seldom new) and each new event's, and says how many (place, kind) pairs it met first: a place is a key of a key ... from one
// of those roots (an array's or Set's elements one place, the first few and the last looked at; a Map's keys one and its values one), a
// kind what typeof and the container tell apart (undefined, null, boolean, number, string, function, object, array, typed array, Set,
// Map). An event's key order is new where its kind has not been seen written so (gen-shape's [JsKeyOrders]). Reads only.

const UNDEFINED = 1;
const NULL = 2;
const BOOLEAN = 4;
const NUMBER = 8;
const STRING = 16;
const FUNCTION = 32;
const OBJECT = 64;
const ARRAY = 128;
const SET = 256;
const MAP = 512;
const TYPED = 1024;

const kindOf = (value) => {
  if (value === undefined) return UNDEFINED;
  if (value === null) return NULL;
  switch (typeof value) {
    case 'boolean': return BOOLEAN;
    case 'number': return NUMBER;
    case 'string': return STRING;
    case 'function': return FUNCTION;
    default: break;
  }
  if (Array.isArray(value)) return ARRAY;
  if (ArrayBuffer.isView(value)) return TYPED;
  if (value instanceof Set) return SET;
  if (value instanceof Map) return MAP;
  return OBJECT;
};

/** A place: the kinds met there, and the places below it (by key; an array's or Set's elements; a Map's keys and values). */
class Place {
  constructor() {
    this.kinds = 0;
    this.keys = null;
    this.elem = null;
    this.mkey = null;
    this.mval = null;
    this.orders = null;
  }

  key(key) {
    this.keys ??= new Map();
    let place = this.keys.get(key);
    if (!place) this.keys.set(key, (place = new Place()));
    return place;
  }
}

/** The array elements looked at: the first few and the last (an array's elements are one place). */
const SAMPLE = 4;

export class Novelty {
  constructor() {
    this.fresh = 0;
    this.world = new Place();
    this.fighter = new Place();
    this.horse = new Place();
    this.events = new Place();
    this.met = new Set();
  }

  visit(value, place, depth) {
    const kind = kindOf(value);
    if (!(place.kinds & kind)) {
      place.kinds |= kind;
      this.fresh += 1;
    }
    if (depth <= 0 || kind < OBJECT || kind === TYPED) return;
    // (An object met again in this look is the one met first, as the census walks it: `capsuleCache.body` is the man's body.)
    if (this.met.has(value)) return;
    this.met.add(value);
    if (kind === ARRAY) {
      place.elem ??= new Place();
      const last = value.length - 1;
      for (let at = 0; at <= last; at += 1) {
        if (at >= SAMPLE && at !== last) at = last;
        this.visit(value[at], place.elem, depth - 1);
      }
      return;
    }
    if (kind === SET) {
      place.elem ??= new Place();
      let n = 0;
      for (const entry of value) {
        if (n++ >= SAMPLE) break;
        this.visit(entry, place.elem, depth - 1);
      }
      return;
    }
    if (kind === MAP) {
      place.mkey ??= new Place();
      place.mval ??= new Place();
      let n = 0;
      for (const [key, entry] of value) {
        if (n++ >= SAMPLE) break;
        this.visit(key, place.mkey, depth - 1);
        this.visit(entry, place.mval, depth - 1);
      }
      return;
    }
    for (const key in value) this.visit(value[key], place.key(key), depth - 1);
  }

  /**
   * One look at `world`: its own keys to `depth`, each man's and horse's to `depth` (a man's body to `bodyDepth`), the events from
   * `fromEvent` on. Returns how many (place, kind) pairs and event key orders were new.
   */
  look(world, { depth = 3, bodyDepth = 0, fromEvent = 0 } = {}) {
    const before = this.fresh;
    this.met.clear();
    this.met.add(world);
    for (const fighter of world.fighters) this.met.add(fighter);
    for (const horse of world.horses ?? []) this.met.add(horse);
    // (The men's bodies, unless looked into, are not looked into from elsewhere either.)
    if (bodyDepth <= 0) for (const fighter of world.fighters) if (fighter.body) this.met.add(fighter.body);
    for (const key in world) {
      if (key === 'fighters' || key === 'horses' || key === 'events') continue;
      this.visit(world[key], this.world.key(key), depth - 1);
    }
    for (const fighter of world.fighters) {
      for (const key in fighter) {
        if (key !== 'body') this.visit(fighter[key], this.fighter.key(key), depth - 1);
        else if (bodyDepth > 0) this.visit(fighter.body, this.fighter.key(key), bodyDepth - 1);
      }
    }
    for (const horse of world.horses ?? []) for (const key in horse) this.visit(horse[key], this.horse.key(key), depth - 1);
    const events = world.events ?? [];
    for (let at = fromEvent; at < events.length; at += 1) {
      const event = events[at];
      const place = this.events.key(typeof event?.kind === 'string' ? event.kind : '');
      place.orders ??= new Set();
      const order = Object.keys(event).join(',');
      if (!place.orders.has(order)) {
        place.orders.add(order);
        this.fresh += 1;
      }
      for (const key in event) this.visit(event[key], place.key(key), 1);
    }
    return this.fresh - before;
  }

  /** A look at one key of the world only (a transient list where it holds something), to `depth`; how many pairs were new. */
  lookAt(world, key, depth) {
    const before = this.fresh;
    this.met.clear();
    this.visit(world[key], this.world.key(key), depth);
    return this.fresh - before;
  }
}
