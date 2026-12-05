// THE RULES, JS kind -> C# type (unity/ENGINE-DESIGN.md 4.2, 5.2-5.3), one module for every generator that declares what the codec binds:
// gen-shape.mjs (the state, from the census), gen-tables-lib.mjs and its users and gen-moves.mjs (the tables, from the live modules). Each
// asks here, so a JS kind is one C# type whoever writes it (slice E1). `owner` is 'table' (a module's tables: immutable after load) or
// 'state' (the world's objects: the census of a running fight).
//
//   number    -> double (double? where the value may be null, undefined or absent); int / int? only where a reviewed list says an integer by
//                meaning (ids, steps: shape-overrides INTS); a table's number always there starts NaN (absent reads NaN, as undefined does);
//   string    -> string (null for null, undefined or absent);  boolean -> bool, bool? where it may be nullish;  function -> JsFunction;
//   object    -> its record class; a dictionary (read by a key in a variable, or walked whole) is TableMap<V> in a table (D13: read-only, key
//                order kept) and OrderedMap<string, V> in the state; an object with keys `l` and `r` only is Sided<V> (state);
//   array     -> THE T[] vs List RULE: a table's array is T[] (tables never change length). A state array is List<T> (the source pushes,
//                splices, empties), except an array of numbers the census never saw change length, which is a vector: double[] (design 1.1:
//                `root`, `knock`, `dir`). Typed arrays are their C# element arrays (Float64Array double[] [F64], Float32Array float[] [F32] ...);
//   Set / Map -> OrderedSet<T> / OrderedMap<K, V> (insertion order);
//   several kinds (null and undefined aside), or none but null/undefined -> JsValue (lossless): its [JsAny] lists the C# types an object or
//                an array it holds is made as (a record class, a TableMap, an array type), so a codec-loaded value is the type the tables hold;
//   nullish   -> [Js(Optional = true)] where an object lacks the key; [Js(Undefined = true)] where the value was seen undefined and never null
//                (a null then writes `{u:1}`); a table record's own key list says which of its keys hold undefined (TableRecord).
// gen-shape.mjs enforces the array rule on the census (a state double[] seen changing length is refused) and ArchitectureTests on the code
// (no List<> in a table record).

export const MIXED = 'JsValue';
export const FUNCTION = 'JsFunction';

/** number: `{ cs, init }`. */
export function numberType({ owner, nullable, int }) {
  if (int) return { cs: nullable ? 'int?' : 'int', init: '' };
  if (nullable) return { cs: 'double?', init: '' };
  return { cs: 'double', init: owner === 'table' ? ' = double.NaN' : '' };
}

export const stringType = () => ({ cs: 'string', init: '' });

export const boolType = ({ nullable }) => ({ cs: nullable ? 'bool?' : 'bool', init: '' });

/** An array of `element` (a C# type). */
export function arrayType(element, { owner, lengthChanged = false, path = '' }) {
  if (owner === 'table') return `${element}[]`;
  if (owner !== 'state') throw new Error(`jskinds: owner ${owner}`);
  if (element === 'double' && !lengthChanged) return 'double[]';
  return `List<${element}>`;
}

/** A state array typed double[] must never change length (the T[] rule); gen-shape calls this on every such census class. */
export function assertFixedLength(cs, lengthChanged, path) {
  if (cs.endsWith('[]') && lengthChanged && !TYPED_CS.has(cs)) throw new Error(`jskinds: ${path} is ${cs} but the census saw its length change (the T[] rule: List<T>)`);
}

/** An object used as a dictionary of `value`. */
export const dictType = (value, { owner }) => (owner === 'table' ? `TableMap<${value}>` : `OrderedMap<string, ${value}>`);

export const sidedType = (value) => `Sided<${value}>`;
export const setType = (element) => `OrderedSet<${element}>`;
export const mapType = (key, value) => `OrderedMap<${key}, ${value}>`;

/** A typed array's C# type, by its constructor's name. */
export const TYPED = { Float64Array: 'double[]', Float32Array: 'float[]', Uint8Array: 'byte[]', Uint8ClampedArray: 'byte[]', Int32Array: 'int[]', Uint32Array: 'uint[]', Int16Array: 'short[]', Uint16Array: 'ushort[]', Int8Array: 'sbyte[]' };
const TYPED_CS = new Set(Object.values(TYPED));

/**
 * The kinds seen at a place (null and undefined left out) -> 'mixed' (a JsValue) or the one kind. `kinds`: any of 'number', 'string',
 * 'boolean', 'function', 'object', 'array' (and a state's 'typed', 'set', 'map').
 */
export const oneKind = (kinds) => (kinds.length === 1 ? kinds[0] : 'mixed');

/** The codec attribute's flags: `absent` (an object lacked the key), `nulls` (which of 'null' / 'undefined' were seen there). */
export function nullishFlags({ absent, nulls }) {
  return { optional: Boolean(absent), undefined: nulls.includes('undefined') && !nulls.includes('null') };
}

/** `[JsAny(...)]` for a JsValue: the C# types an object or array it holds is made as (sorted, so a rerun is byte-identical). */
export const anyAttribute = (types) => (types.length ? `JsAny(${[...new Set(types)].sort().map((t) => `typeof(${t})`).join(', ')})` : '');
