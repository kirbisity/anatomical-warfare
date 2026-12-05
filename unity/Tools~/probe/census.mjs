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
      this.visit(value[key], keySlot, label ? `${label}.${key}` : key, seen);
    }
    return undefined;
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
