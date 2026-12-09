// The field census (unity/ENGINE-DESIGN.md 5.1): what the source's state is made of, found by walking the probe root
// `{ world, engine, memo }` as the corpus fights run. Every object, array, typed array, Set and Map met is given a class; two
// places that ever hold the same object (identity, over the whole run) hold one class (`fighter.seenPunch` is the other man's
// `punch`: both are one Punch). A class records, per key (or per element, per Map key and value), what was seen there: the
// primitive kinds (number, integer-only or not, string, boolean, null, undefined, function, absent) and the class of each kind of
// container. Classes and slots are union-find nodes, so a merge found late re-merges everything below it.

/** A place values are seen: a key of an object class, the elements of an array or Set, a Map's keys or values. */
class Slot {
  constructor() {
    this.parent = null;
    this.prims = new Set();
    this.integer = true;
    this.cls = {};
    this.present = 0;
  }
}

/** A class: one kind of container ('o' object, 'a' array, 't' typed array, 's' Set, 'm' Map). */
class Cls {
  constructor(census, kind, label) {
    this.id = census.nextId++;
    this.parent = null;
    this.kind = kind;
    this.labels = [label];
    this.visits = 0;
    this.keys = new Map();
    this.elem = null;
    this.mkey = null;
    this.mval = null;
    this.typed = new Set();
    this.lengthChanged = false;
    this.lengths = [Infinity, -Infinity];
  }
}

const rowKind = (value) => (ArrayBuffer.isView(value) ? 't' : Array.isArray(value) ? 'a' : value instanceof Set ? 's' : value instanceof Map ? 'm' : 'o');

/**
 * The by-identity places (the lead's ruling on SRC-MOVE-4's stop, 2026-12-08): a place where the source only holds an object, tests it
 * for null and compares it by identity, and never reads through it. There the census records only that an object is held (the slot's
 * prim 'held'): it does not union the object's class into the place's class and does not walk into it. Everywhere else the identity
 * rule stands (unity/ENGINE-DESIGN.md 5.1); gen-shape types such a place by shape-overrides PLACE_TYPES and fails if it is not listed.
 * - `world.fighters[].aiPunished`: every use in src at 515af919 (git grep aiPunished): physics.js:224 `aiPunished: undefined` (the
 *   fighter's creation), ai.js:5191 `fighter.aiPunished !== opened` (identity), ai.js:5192 `fighter.aiPunished = opened` (assignment).
 *   `opened` is a whiff's punch or the other man's `jump` (ai.js:5190), so a census fight that holds a jump there (scenario:wokou step
 *   1715) would union JumpState into Punch (SRC-MOVE-4 needs).
 * A place is the path of its owners in the root and a key; the owners are matched by identity (each object of root.world.fighters,
 * whatever path the walk meets it by: `aiBeat.striker` is a fighter too).
 */
export const IDENTITY_PLACES = ['world.fighters[].aiPunished'];

/** The objects an owner path names in the root (`world.fighters[]`: each element of root.world.fighters). */
function ownersAt(root, path) {
  let values = [root];
  for (const part of path.split('.')) {
    const list = part.endsWith('[]');
    const key = list ? part.slice(0, -2) : part;
    values = values.flatMap((v) => (v !== null && typeof v === 'object' && v[key] != null ? (list ? [...v[key]] : [v[key]]) : []));
  }
  return values;
}

export class Census {
  constructor() {
    this.nextId = 0;
    this.root = new Slot();
    this.classOf = new WeakMap();
    this.lengthOf = new WeakMap();
    this.walks = 0;
    this.shared = new Map();
    this.objectsPerWalk = 0;
    this.merges = 0;
  }

  find(c) {
    while (c.parent) {
      if (c.parent.parent) c.parent = c.parent.parent;
      c = c.parent;
    }
    return c;
  }

  slot(s) {
    while (s.parent) {
      if (s.parent.parent) s.parent = s.parent.parent;
      s = s.parent;
    }
    return s;
  }

  union(a, b) {
    a = this.find(a);
    b = this.find(b);
    if (a === b) return a;
    if (a.kind !== b.kind) throw new Error(`census: union of a ${a.kind} and a ${b.kind} (${a.labels[0]}, ${b.labels[0]})`);
    if (b.id < a.id) [a, b] = [b, a];
    b.parent = a;
    this.merges += 1;
    for (const label of b.labels) if (!a.labels.includes(label)) a.labels.push(label);
    a.visits += b.visits;
    a.lengthChanged ||= b.lengthChanged;
    a.lengths = [Math.min(a.lengths[0], b.lengths[0]), Math.max(a.lengths[1], b.lengths[1])];
    for (const name of b.typed) a.typed.add(name);
    if (b.orders) {
      a.orders ??= new Map();
      for (const [kind, theirs] of b.orders) {
        const mine = a.orders.get(kind);
        if (!mine) {
          a.orders.set(kind, theirs);
          continue;
        }
        for (const [order, count] of theirs.orders) mine.orders.set(order, (mine.orders.get(order) ?? 0) + count);
        for (const [key, seenAs] of Object.entries(theirs.nullish)) mine.nullish[key] = mine.nullish[key] && mine.nullish[key] !== seenAs ? 'both' : seenAs;
      }
    }
    for (const [key, slot] of b.keys) {
      if (a.keys.has(key)) this.mergeSlots(a.keys.get(key), slot);
      else a.keys.set(key, slot);
    }
    for (const part of ['elem', 'mkey', 'mval']) {
      if (!b[part]) continue;
      if (a[part]) this.mergeSlots(a[part], b[part]);
      else a[part] = b[part];
    }
    return a;
  }

  mergeSlots(a, b) {
    a = this.slot(a);
    b = this.slot(b);
    if (a === b) return a;
    b.parent = a;
    this.merges += 1;
    for (const prim of b.prims) a.prims.add(prim);
    a.integer &&= b.integer;
    a.present += b.present;
    for (const [kind, cls] of Object.entries(b.cls)) {
      if (a.cls[kind]) this.union(a.cls[kind], cls);
      else a.cls[kind] = cls;
    }
    return a;
  }

  /** One walk of the root (a probe record's `{ world, engine, memo }`). */
  walk(root) {
    this.walks += 1;
    // The by-identity places' owners in this record: owner object -> the keys held only (IDENTITY_PLACES).
    this.heldOnly = new Map();
    for (const place of IDENTITY_PLACES) {
      const at = place.lastIndexOf('.');
      for (const owner of ownersAt(root, place.slice(0, at))) {
        if (!this.heldOnly.has(owner)) this.heldOnly.set(owner, new Set());
        this.heldOnly.get(owner).add(place.slice(at + 1));
      }
    }
    const seen = new Map();
    this.visit(root, this.root, "", seen);
    let objects = 0;
    for (const [, info] of seen) {
      objects += 1;
      if (info.refs < 2) continue;
      const key = info.labels.join(' = ');
      this.shared.set(key, Math.max(this.shared.get(key) ?? 0, info.refs));
    }
    this.objectsPerWalk = Math.max(this.objectsPerWalk, objects);
  }

  visit(value, slotIn, label, seen) {
    const slot = this.slot(slotIn);
    if (value === undefined) return slot.prims.add('undefined');
    if (value === null) return slot.prims.add('null');
    switch (typeof value) {
      case 'number':
        slot.prims.add('number');
        if (!Number.isInteger(value)) slot.integer = false;
        return undefined;
      case 'string': return slot.prims.add('string');
      case 'boolean': return slot.prims.add('boolean');
      case 'function': return slot.prims.add('function');
      case 'object': break;
      default: throw new Error(`census: a ${typeof value} at ${label}`);
    }
    const kind = rowKind(value);
    let cls = this.classOf.get(value);
    if (cls) {
      if (slot.cls[kind]) this.union(slot.cls[kind], cls);
      else slot.cls[kind] = cls;
    } else {
      cls = slot.cls[kind] ?? (slot.cls[kind] = new Cls(this, kind, label));
      this.classOf.set(value, cls);
    }
    const met = seen.get(value);
    if (met) {
      met.refs += 1;
      if (met.labels.length < 2 && !met.labels.includes(label)) met.labels.push(label);
      return undefined;
    }
    seen.set(value, { refs: 1, labels: [label] });
    cls = this.find(cls);
    cls.visits += 1;
    if (kind === 't' || kind === 'a') {
      const before = this.lengthOf.get(value);
      if (before !== undefined && before !== value.length) cls.lengthChanged = true;
      this.lengthOf.set(value, value.length);
      cls.lengths = [Math.min(cls.lengths[0], value.length), Math.max(cls.lengths[1], value.length)];
    }
    if (kind === 't') {
      cls.typed.add(value.constructor.name);
      return undefined;
    }
    if (kind === 'a' || kind === 's') {
      for (const entry of value) {
        const root = this.find(cls);
        root.elem ??= new Slot();
        this.slot(root.elem).present += 1;
        this.visit(entry, root.elem, `${label}${kind === 'a' ? '[]' : '{}'}`, seen);
      }
      return undefined;
    }
    if (kind === 'm') {
      for (const [key, entry] of value) {
        let root = this.find(cls);
        root.mkey ??= new Slot();
        this.visit(key, root.mkey, `${label}<key>`, seen);
        root = this.find(cls);
        root.mval ??= new Slot();
        this.visit(entry, root.mval, `${label}<>`, seen);
      }
      return undefined;
    }
    const prototype = Object.getPrototypeOf(value);
    if (prototype !== Object.prototype && prototype !== null) throw new Error(`census: an object of class ${prototype?.constructor?.name} at ${label}`);
    // E1: an object with a string `kind` (an event, a move ...): the key orders seen per kind, and per kind which keys were present
    // holding null or undefined (gen-shape KEY_ORDERS: how the source writes a kind's keys). E2: every other object too, under the
    // kind '' (gen-shape sourceOrder: a declaration order that holds every order the class was seen in, where one does).
    {
      const root = this.find(cls);
      root.orders ??= new Map();
      const by = typeof value.kind === 'string' ? value.kind : '';
      let byKind = root.orders.get(by);
      if (!byKind) root.orders.set(by, (byKind = { orders: new Map(), nullish: {} }));
      const order = Object.keys(value).join(',');
      byKind.orders.set(order, (byKind.orders.get(order) ?? 0) + 1);
      for (const key of Object.keys(value)) {
        if (value[key] !== null && value[key] !== undefined) continue;
        const seenAs = value[key] === null ? 'null' : 'undefined';
        byKind.nullish[key] = byKind.nullish[key] && byKind.nullish[key] !== seenAs ? 'both' : seenAs;
      }
    }
    for (const key of Object.keys(value)) {
      const root = this.find(cls);
      let keySlot = root.keys.get(key);
      if (!keySlot) root.keys.set(key, (keySlot = new Slot()));
      this.slot(keySlot).present += 1;
      // A by-identity place holding an object: held, not unioned, not walked (IDENTITY_PLACES).
      if (value[key] !== null && typeof value[key] === 'object' && this.heldOnly?.get(value)?.has(key)) {
        this.slot(keySlot).prims.add('held');
        continue;
      }
      this.visit(value[key], keySlot, label ? `${label}.${key}` : key, seen);
    }
    return undefined;
  }

  /**
   * E4a: another census (another process's: each corpus fight runs in a process of its own) taken into this one, place by place from the
   * root: what each of its slots saw is added to the slot at the same place here, and each of its classes becomes the class at the first
   * place it is met; a class met at a second place unions the classes there (as one object met at two places does in a walk). Deterministic:
   * the same two censuses merge to the same one (classes made here are numbered in the order they are met, depth first from the root).
   */
  merge(other) {
    const classMap = new Map();
    const slotMap = new Map();
    const stack = [[other.root, this.root]];
    while (stack.length) {
      const [rawTheirs, rawMine] = stack.pop();
      const theirs = other.slot(rawTheirs);
      let mine = this.slot(rawMine);
      const known = slotMap.get(theirs);
      if (known) {
        // One slot of theirs met at two places here: the two are one place.
        this.mergeSlots(known, mine);
        continue;
      }
      slotMap.set(theirs, mine);
      for (const prim of theirs.prims) mine.prims.add(prim);
      mine.integer &&= theirs.integer;
      mine.present += theirs.present;
      for (const [kind, rawCls] of Object.entries(theirs.cls)) {
        const cls = other.find(rawCls);
        mine = this.slot(mine);
        const mapped = classMap.get(cls);
        if (mapped) {
          mine.cls[kind] = mine.cls[kind] ? this.union(mine.cls[kind], mapped) : this.find(mapped);
          continue;
        }
        let into = mine.cls[kind] ? this.find(mine.cls[kind]) : null;
        if (!into) into = mine.cls[kind] = new Cls(this, cls.kind, cls.labels[0]);
        classMap.set(cls, into);
        for (const label of cls.labels) if (!into.labels.includes(label)) into.labels.push(label);
        into.visits += cls.visits;
        into.lengthChanged ||= cls.lengthChanged;
        into.lengths = [Math.min(into.lengths[0], cls.lengths[0]), Math.max(into.lengths[1], cls.lengths[1])];
        for (const name of cls.typed) into.typed.add(name);
        if (cls.orders) {
          into.orders ??= new Map();
          for (const [by, byKind] of cls.orders) {
            const have = into.orders.get(by);
            if (!have) {
              into.orders.set(by, { orders: new Map(byKind.orders), nullish: { ...byKind.nullish } });
              continue;
            }
            for (const [order, count] of byKind.orders) have.orders.set(order, (have.orders.get(order) ?? 0) + count);
            for (const [key, seenAs] of Object.entries(byKind.nullish)) have.nullish[key] = have.nullish[key] && have.nullish[key] !== seenAs ? 'both' : seenAs;
          }
        }
        // Children last pushed are met first: push in reverse, so their keys are met in their order.
        const children = [];
        for (const [key, slot] of cls.keys) {
          if (!into.keys.has(key)) into.keys.set(key, new Slot());
          children.push([slot, into.keys.get(key)]);
        }
        for (const part of ['elem', 'mkey', 'mval']) {
          if (!cls[part]) continue;
          into[part] ??= new Slot();
          children.push([cls[part], into[part]]);
        }
        for (let at = children.length - 1; at >= 0; at -= 1) stack.push(children[at]);
      }
    }
    this.walks += other.walks;
    this.objectsPerWalk = Math.max(this.objectsPerWalk, other.objectsPerWalk);
    for (const [key, refs] of other.shared) this.shared.set(key, Math.max(this.shared.get(key) ?? 0, refs));
  }

  /** Every root class, in id order. */
  /** The census as plain data (gen-shape --save-census): every root slot and class reachable from the root, ids kept. */
  toJSON() {
    const slots = new Map();
    const classes = new Map();
    const slotId = (slot) => {
      slot = this.slot(slot);
      if (!slots.has(slot)) {
        slots.set(slot, slots.size);
        stack.push(slot);
      }
      return slots.get(slot);
    };
    const stack = [];
    const root = slotId(this.root);
    const slotData = [];
    while (stack.length) {
      const slot = stack.shift();
      const cls = {};
      for (const [kind, c] of Object.entries(slot.cls)) {
        const found = this.find(c);
        cls[kind] = found.id;
        if (!classes.has(found)) {
          classes.set(found, null);
          classes.set(found, {
            id: found.id, kind: found.kind, labels: found.labels, visits: found.visits, typed: [...found.typed], lengthChanged: found.lengthChanged, lengths: found.lengths,
            keys: [...found.keys].map(([key, child]) => [key, slotId(child)]),
            elem: found.elem && slotId(found.elem), mkey: found.mkey && slotId(found.mkey), mval: found.mval && slotId(found.mval),
            orders: found.orders ? [...found.orders].map(([kind, byKind]) => [kind, [...byKind.orders], byKind.nullish]) : null,
          });
        }
      }
      slotData[slots.get(slot)] = { prims: [...slot.prims], integer: slot.integer, present: slot.present, cls };
    }
    return { root, nextId: this.nextId, walks: this.walks, objectsPerWalk: this.objectsPerWalk, shared: [...this.shared], slots: slotData, classes: [...classes.values()] };
  }

  /** A census from toJSON's data: the same classes, slots and ids. */
  static fromJSON(data) {
    const census = new Census();
    census.nextId = data.nextId;
    census.walks = data.walks;
    census.objectsPerWalk = data.objectsPerWalk;
    census.shared = new Map(data.shared);
    const slots = data.slots.map((s) => Object.assign(new Slot(), { prims: new Set(s.prims), integer: s.integer, present: s.present }));
    const classes = new Map();
    for (const c of data.classes) {
      const cls = Object.assign(Object.create(Cls.prototype), { id: c.id, parent: null, kind: c.kind, labels: c.labels, visits: c.visits, typed: new Set(c.typed), lengthChanged: c.lengthChanged, lengths: c.lengths.map((n, i) => (n === null ? (i === 0 ? Infinity : -Infinity) : n)) });
      cls.keys = new Map(c.keys.map(([key, slot]) => [key, slots[slot]]));
      cls.elem = c.elem === null ? null : slots[c.elem];
      cls.mkey = c.mkey === null ? null : slots[c.mkey];
      cls.mval = c.mval === null ? null : slots[c.mval];
      if (c.orders) cls.orders = new Map(c.orders.map(([kind, orders, nullish]) => [kind, { orders: new Map(orders), nullish }]));
      classes.set(c.id, cls);
    }
    data.slots.forEach((s, at) => { for (const [kind, id] of Object.entries(s.cls)) slots[at].cls[kind] = classes.get(id); });
    census.root = slots[data.root];
    return census;
  }

  classes() {
    const out = new Set();
    const add = (slot) => {
      for (const cls of Object.values(this.slot(slot).cls)) out.add(this.find(cls));
    };
    const stack = [this.root];
    const done = new Set();
    while (stack.length) {
      const slot = this.slot(stack.pop());
      if (done.has(slot)) continue;
      done.add(slot);
      for (const cls of Object.values(slot.cls)) {
        const root = this.find(cls);
        out.add(root);
        for (const child of root.keys.values()) stack.push(child);
        for (const part of ['elem', 'mkey', 'mval']) if (root[part]) stack.push(root[part]);
      }
    }
    add(this.root);
    return [...out].sort((a, b) => a.id - b.id);
  }
}
