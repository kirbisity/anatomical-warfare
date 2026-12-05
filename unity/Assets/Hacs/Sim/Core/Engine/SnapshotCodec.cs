// Snapshot rows to typed objects and back, by field name (unity/ENGINE-DESIGN.md 4.1-4.3). Source: src/simsnapshot.js.
// Reflection over public instance fields, cached per codec instance (no static state); used at load and save only, never in a step.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Engine
{
    /// <summary>The probe root (design 4.1): `{ world, engine, memo }` in one row table, so what they share stays shared.</summary>
    public sealed class ProbeRecord
    {
        public World World;
        public EngineState Engine;
        public MemoTables Memo;
    }

    /// <summary>
    /// Snapshot rows to typed objects and back. Load makes one C# object per row (memoised by row, so shared rows stay shared and
    /// cycles close, as simsnapshot.js `made` does) and throws, naming the path, on a key no field binds, a value a field's type cannot
    /// hold, or a function anywhere but a JsFunction field. Save reads every value from the typed fields as they are now; of a loaded
    /// object the codec remembers only its row's key order and which of its null values were `undefined` (and of a loaded array its
    /// row kind: a `double[]` is a Float64Array or a plain array). An object made since writes its fields in declaration order.
    /// Keep one codec for a load and the saves of what it loaded.
    /// </summary>
    public sealed class SnapshotCodec
    {
        private readonly OrderedMap<Type, TypeBinding> _bindings = new OrderedMap<Type, TypeBinding>();
        private readonly OrderedMap<object, Memory> _memory = new OrderedMap<object, Memory>(new ReferenceComparer());
        private readonly Tables _tables;

        /// <summary>A codec whose loaded worlds get <paramref name="tables"/> (World.Tables: not in a snapshot); null leaves it null.</summary>
        public SnapshotCodec(Tables tables = null) { _tables = tables; }

        private TableObjects _tableObjects;

        /// <summary>The Tables' objects by type (SnapshotTables.cs), walked at the first load that meets a table-typed row.</summary>
        private TableObjects TableObjectsOf() => _tableObjects ??= new TableObjects(_tables);

        /// <summary>The World of a snapshot in the source's own format (the root row is `world`). Engine and Memo are fresh, as in a fresh process.</summary>
        public World Load(SnapshotDoc doc)
        {
            var reader = new Reader(this, doc);
            var world = (World)reader.Root(typeof(World), "world");
            reader.AfterLoad(world);
            return world;
        }

        /// <summary>The world as the source's snapshot (`snapshotWorld(world)`).</summary>
        public SnapshotDoc Save(World world) => new Writer(this, Lifetime.Carried).Document(world);

        /// <summary>
        /// A probe record: `{ world, engine, memo }`. Returns the world with its Engine and Memo set from the record; module values a
        /// record does not carry (a lifetime it does not dump) keep their fresh defaults.
        /// </summary>
        public World LoadProbe(SnapshotDoc doc)
        {
            var reader = new Reader(this, doc);
            var record = (ProbeRecord)reader.Root(typeof(ProbeRecord), "");
            if (record.World == null) throw new FormatException("probe record: no world");
            if (record.Engine != null) record.World.Engine = record.Engine;
            if (record.Memo != null) record.World.Memo = record.Memo;
            reader.AfterLoad(record.World);
            return record.World;
        }

        /// <summary>The world with its Engine (the fields whose lifetime is at least `from`; a stepWorld local only once set) and identity memos, as a probe record.</summary>
        public SnapshotDoc SaveProbe(World world, Lifetime from) =>
            new Writer(this, from).Document(new ProbeRecord { World = world, Engine = world.Engine, Memo = world.Memo });

        // ---- bindings ------------------------------------------------------------------------------------------------------

        private sealed class FieldBinding
        {
            public FieldInfo Field;
            public string Key;
            public bool Optional;
            public bool Undefined;
            public bool F64;
            public Type[] Any;
            public LivesAttribute Lives;
            public bool Memo;
        }

        private sealed class TypeBinding
        {
            public Type Type;
            public readonly List<FieldBinding> Fields = new List<FieldBinding>();
            public readonly OrderedMap<string, FieldBinding> ByKey = new OrderedMap<string, FieldBinding>();
            /// <summary>Engine module state: written by lifetime, in declaration order (the probe's own order).</summary>
            public bool ByLifetime;
            /// <summary>[JsKeyOrders]: the key that picks the orders, and each of its values' orders (most seen first).</summary>
            public FieldBinding Discriminator;
            public OrderedMap<string, List<KeyOrder>> Orders;
            /// <summary>A bound field is not readonly (a table record made and changed in code: BodyInputs).</summary>
            public bool Mutable;
        }

        /// <summary>One order of [JsKeyOrders]: its keys, and per key how the source wrote it nullish ('u' undefined, 'n' null, 'b' either, ' ' never).</summary>
        private sealed class KeyOrder
        {
            public string[] Keys;
            public char[] Nullish;
        }

        /// <summary>The binding of a value no field holds (the root; a JsValue's object): no attributes.</summary>
        private readonly FieldBinding _noContext = new FieldBinding();

        private TypeBinding Bind(Type type)
        {
            if (_bindings.TryGetValue(type, out TypeBinding found)) return found;
            var binding = new TypeBinding { Type = type };
            var fields = new List<FieldInfo>(type.GetFields(BindingFlags.Public | BindingFlags.Instance));
            Js.StableSort(fields, (a, b) => a.MetadataToken - b.MetadataToken);
            for (int i = 0; i < fields.Count; i++)
            {
                FieldInfo field = fields[i];
                // Every public instance field binds, readonly ones too (C6a's table records: SetValue sets them on load); only
                // [NotInSnapshot] is left out. A field of a type no row or value can hold fails here, never silently later.
                if (field.IsDefined(typeof(NotInSnapshotAttribute), false)) continue;
                if (!Encodable(field.FieldType)) throw new InvalidOperationException(type.Name + "." + field.Name + ": a " + field.FieldType.Name + " no snapshot row or value holds (mark it [NotInSnapshot] if it is not the source's)");
                var js = (JsAttribute)field.GetCustomAttribute(typeof(JsAttribute), false);
                var any = (JsAnyAttribute)field.GetCustomAttribute(typeof(JsAnyAttribute), false);
                var fb = new FieldBinding
                {
                    Field = field,
                    Key = js != null && js.Key != null ? js.Key : char.ToLowerInvariant(field.Name[0]) + field.Name.Substring(1),
                    Optional = js != null && js.Optional,
                    Undefined = js != null && js.Undefined,
                    F64 = field.IsDefined(typeof(F64Attribute), false),
                    Any = any != null ? any.Types : null,
                    Lives = (LivesAttribute)field.GetCustomAttribute(typeof(LivesAttribute), false),
                    Memo = field.IsDefined(typeof(MemoAttribute), false),
                };
                if (field.IsDefined(typeof(F32Attribute), false) && !field.Name.EndsWith("F32", StringComparison.Ordinal)) throw new InvalidOperationException(type.Name + "." + field.Name + ": an [F32] field's name ends F32");
                if (binding.ByKey.ContainsKey(fb.Key)) throw new InvalidOperationException(type.Name + ": two fields bind the key " + fb.Key);
                if (fb.Lives != null) binding.ByLifetime = true;
                if (!field.IsInitOnly) binding.Mutable = true;
                binding.Fields.Add(fb);
                binding.ByKey[fb.Key] = fb;
            }
            // A generated class's key order is the census' ([JsKeys]); the declaration order (MetadataToken) of partials in several
            // files is not defined, so it only orders the hand-written fields left over, after the listed ones.
            var order = (JsKeysAttribute)type.GetCustomAttribute(typeof(JsKeysAttribute), false);
            if (order != null)
            {
                string[] keys = order.Keys.Split(',');
                var ordered = new List<FieldBinding>(binding.Fields.Count);
                var listed = new OrderedSet<string>();
                for (int k = 0; k < keys.Length; k++)
                {
                    if (!binding.ByKey.TryGetValue(keys[k], out FieldBinding listedField)) throw new InvalidOperationException(type.Name + ": [JsKeys] lists " + keys[k] + ", which no field binds");
                    ordered.Add(listedField);
                    listed.Add(keys[k]);
                }
                for (int f = 0; f < binding.Fields.Count; f++) if (!listed.Contains(binding.Fields[f].Key)) ordered.Add(binding.Fields[f]);
                binding.Fields.Clear();
                binding.Fields.AddRange(ordered);
            }
            var orders = (JsKeyOrdersAttribute)type.GetCustomAttribute(typeof(JsKeyOrdersAttribute), false);
            if (orders != null)
            {
                if (!binding.ByKey.TryGetValue(orders.Discriminator, out binding.Discriminator)) throw new InvalidOperationException(type.Name + ": [JsKeyOrders] by " + orders.Discriminator + ", which no field binds");
                binding.Orders = new OrderedMap<string, List<KeyOrder>>();
                for (int i = 0; i + 1 < orders.KindsAndOrders.Length; i += 2)
                {
                    string[] parts = orders.KindsAndOrders[i + 1].Split(',');
                    var keyOrder = new KeyOrder { Keys = new string[parts.Length], Nullish = new char[parts.Length] };
                    for (int k = 0; k < parts.Length; k++)
                    {
                        int colon = parts[k].IndexOf(':');
                        keyOrder.Keys[k] = colon < 0 ? parts[k] : parts[k].Substring(0, colon);
                        keyOrder.Nullish[k] = colon < 0 ? ' ' : parts[k][colon + 1];
                        if (!binding.ByKey.ContainsKey(keyOrder.Keys[k])) throw new InvalidOperationException(type.Name + ": [JsKeyOrders] lists " + keyOrder.Keys[k] + ", which no field binds");
                    }
                    if (!binding.Orders.TryGetValue(orders.KindsAndOrders[i], out List<KeyOrder> list)) binding.Orders[orders.KindsAndOrders[i]] = list = new List<KeyOrder>();
                    list.Add(keyOrder);
                }
            }
            _bindings[type] = binding;
            return binding;
        }

        /// <summary>What a bound field may be: a number, bool, string, JsValue, JsFunction, an array or a collection of those, a class.</summary>
        private static bool Encodable(Type type)
        {
            Type plain = Nullable.GetUnderlyingType(type) ?? type;
            if (IsNumeric(plain) || plain == typeof(bool) || plain == typeof(string) || plain == typeof(JsValue) || plain == typeof(JsFunction)) return true;
            if (plain.IsArray) return Encodable(plain.GetElementType());
            if (IsGeneric(plain, typeof(List<>)) || IsGeneric(plain, typeof(OrderedSet<>)) || IsGeneric(plain, typeof(TableMap<>))) return Encodable(plain.GetGenericArguments()[0]);
            if (IsGeneric(plain, typeof(OrderedMap<,>))) return Encodable(plain.GetGenericArguments()[0]) && Encodable(plain.GetGenericArguments()[1]);
            if (plain.IsValueType || plain.IsInterface || plain.IsAbstract || typeof(Delegate).IsAssignableFrom(plain) || typeof(IEnumerable).IsAssignableFrom(plain)) return false;
            return plain.IsClass;
        }

        // ---- what is remembered of a loaded object --------------------------------------------------------------------------

        private sealed class Memory
        {
            /// <summary>An object row's keys, in order.</summary>
            public List<string> Keys;
            /// <summary>Per key (object rows) or per entry (arrays, Sets; Maps: per value), whether a nullish value was `undefined`.</summary>
            public List<bool> Undefined;
            /// <summary>A typed row's class name; "Array" for a plain array row (so a double[] goes back as it came).</summary>
            public string Kind;
        }

        // ---- shapes of C# types ----------------------------------------------------------------------------------------------

        private static bool IsGeneric(Type type, Type definition) => type.IsGenericType && type.GetGenericTypeDefinition() == definition;

        private static Type TypedElement(string name)
        {
            switch (name)
            {
                case "Float64Array": return typeof(double);
                case "Float32Array": return Type.GetType("System.Single");
                case "Int32Array": return typeof(int);
                case "Uint32Array": return typeof(uint);
                case "Int16Array": return typeof(short);
                case "Uint16Array": return typeof(ushort);
                case "Int8Array": return typeof(sbyte);
                case "Uint8Array":
                case "Uint8ClampedArray": return typeof(byte);
                default: throw new FormatException("unknown typed array " + name);
            }
        }

        private static string TypedName(Type element)
        {
            if (element == typeof(double)) return "Float64Array";
            if (element == Type.GetType("System.Single")) return "Float32Array";
            if (element == typeof(int)) return "Int32Array";
            if (element == typeof(uint)) return "Uint32Array";
            if (element == typeof(short)) return "Int16Array";
            if (element == typeof(ushort)) return "Uint16Array";
            if (element == typeof(sbyte)) return "Int8Array";
            if (element == typeof(byte)) return "Uint8Array";
            return null;
        }

        private static bool IsNumeric(Type type) => type == typeof(double) || type == typeof(int) || type == typeof(uint) || type == typeof(byte) || type == typeof(short)
            || type == typeof(ushort) || type == typeof(sbyte) || type == typeof(long) || type == Type.GetType("System.Single");

        // ---- reading -------------------------------------------------------------------------------------------------------

        private sealed class Reader
        {
            private readonly SnapshotCodec _codec;
            private readonly SnapshotDoc _doc;
            private readonly object[] _made;
            private readonly List<string> _path = new List<string>();

            public Reader(SnapshotCodec codec, SnapshotDoc doc)
            {
                if (doc.Version != SnapshotDoc.FormatVersion) throw new FormatException("snapshot version " + doc.Version + ", this reads " + SnapshotDoc.FormatVersion);
                _codec = codec;
                _doc = doc;
                _made = new object[doc.Rows.Count];
            }

            private string Path()
            {
                var sink = new TextSink(64);
                for (int i = 0; i < _path.Count; i++)
                {
                    string part = _path[i];
                    if (i > 0 && part.Length > 0 && part[0] != '[' && part[0] != '{' && part[0] != '<') sink.Append('.');
                    sink.Append(part);
                }
                return sink.Text();
            }

            private FormatException Fail(string why) => new FormatException("snapshot: " + Path() + ": " + why);

            public object Root(Type type, string name)
            {
                if (name.Length > 0) _path.Add(name);
                return Make(_doc.Root, type, _codec._noContext);
            }

            private object Make(int index, Type type, FieldBinding context)
            {
                if (index < 0 || index >= _made.Length) throw Fail("a reference to row " + index + " of " + _made.Length);
                object made = _made[index];
                SnapshotRow row = _doc.Rows[index];
                if (made != null)
                {
                    if (type != typeof(object) && !type.IsInstanceOfType(made)) throw Fail("row " + index + " is a " + made.GetType().Name + " here and a " + type.Name + " where it was first met");
                    return made;
                }
                switch (row.Kind)
                {
                    case SnapshotRowKind.Typed: return MakeTyped(index, row, type);
                    case SnapshotRowKind.Array: return MakeArray(index, row, type, context);
                    case SnapshotRowKind.Set: return MakeSet(index, row, type, context);
                    case SnapshotRowKind.Map: return MakeMap(index, row, type, context);
                    default: return MakeObject(index, row, type, context);
                }
            }

            private object MakeTyped(int index, SnapshotRow row, Type type)
            {
                Type element = TypedElement(row.TypedName);
                if (type != typeof(object) && (!type.IsArray || type.GetElementType() != element)) throw Fail("a " + row.TypedName + " where a " + type.Name + " is declared");
                List<SnapshotValue> values = row.Values;
                object array;
                if (element == typeof(double))
                {
                    var doubles = new double[values.Count];
                    for (int i = 0; i < doubles.Length; i++) doubles[i] = Number(values[i], i);
                    array = doubles;
                }
                else
                {
                    var typed = Array.CreateInstance(element, values.Count);
                    for (int i = 0; i < values.Count; i++)
                    {
                        _path.Add("[" + i + "]");
                        double n = Number(values[i], i);
                        typed.SetValue(element == Type.GetType("System.Single") ? Float32Element(n) : NumberAs(n, element, element), i);
                        _path.RemoveAt(_path.Count - 1);
                    }
                    array = typed;
                }
                _made[index] = array;
                _codec._memory[array] = new Memory { Kind = row.TypedName };
                return array;
            }

            private double Number(SnapshotValue value, int at)
            {
                if (value.Kind != SnapshotValueKind.Number) throw Fail("[" + at + "] of a typed array is not a number");
                return value.Number;
            }

            private object MakeArray(int index, SnapshotRow row, Type type, FieldBinding context)
            {
                List<SnapshotValue> values = row.Values;
                var memory = new Memory { Kind = "Array" };
                if (type == typeof(object)) type = typeof(List<JsValue>);
                if (type.IsArray)
                {
                    Type element = type.GetElementType();
                    // A float[] is an [F32] field: only a Float32Array goes there (a plain array of doubles would be rounded silently).
                    if (element == Type.GetType("System.Single")) throw Fail("a plain array where a Float32Array (float[], [F32]) is declared");
                    var array = Array.CreateInstance(element, values.Count);
                    _made[index] = array;
                    _codec._memory[array] = memory;
                    for (int i = 0; i < values.Count; i++) array.SetValue(Element(values[i], element, context, i, memory), i);
                    return array;
                }
                if (!IsGeneric(type, typeof(List<>))) throw Fail("an array where a " + type.Name + " is declared");
                Type item = type.GetGenericArguments()[0];
                var list = (IList)Activator.CreateInstance(type, values.Count);
                _made[index] = list;
                _codec._memory[list] = memory;
                for (int i = 0; i < values.Count; i++) list.Add(Element(values[i], item, context, i, memory));
                return list;
            }

            private object Element(SnapshotValue value, Type type, FieldBinding context, int at, Memory memory)
            {
                _path.Add("[" + at + "]");
                object made = Value(value, type, context);
                _path.RemoveAt(_path.Count - 1);
                Remember(memory, at, value);
                return made;
            }

            private static void Remember(Memory memory, int at, SnapshotValue value)
            {
                if (value.Kind != SnapshotValueKind.Undefined && memory.Undefined == null) return;
                if (memory.Undefined == null) memory.Undefined = new List<bool>();
                while (memory.Undefined.Count < at) memory.Undefined.Add(false);
                memory.Undefined.Add(value.Kind == SnapshotValueKind.Undefined);
            }

            private object MakeSet(int index, SnapshotRow row, Type type, FieldBinding context)
            {
                if (type == typeof(object)) type = typeof(OrderedSet<JsValue>);
                if (!IsGeneric(type, typeof(OrderedSet<>))) throw Fail("a Set where a " + type.Name + " is declared");
                Type item = type.GetGenericArguments()[0];
                object set = Activator.CreateInstance(type);
                MethodInfo add = type.GetMethod("Add");
                var memory = new Memory { Kind = "Set" };
                _made[index] = set;
                _codec._memory[set] = memory;
                var args = new object[1];
                for (int i = 0; i < row.Values.Count; i++)
                {
                    args[0] = Element(row.Values[i], item, context, i, memory);
                    add.Invoke(set, args);
                }
                return set;
            }

            private object MakeMap(int index, SnapshotRow row, Type type, FieldBinding context)
            {
                if (type == typeof(object)) type = typeof(OrderedMap<JsValue, JsValue>);
                if (!IsGeneric(type, typeof(OrderedMap<,>))) throw Fail("a Map where a " + type.Name + " is declared");
                Type[] kv = type.GetGenericArguments();
                object map = Activator.CreateInstance(type, new object[] { false }); // a Map's insertion order
                PropertyInfo item = type.GetProperty("Item");
                var memory = new Memory { Kind = "Map" };
                _made[index] = map;
                _codec._memory[map] = memory;
                var key = new object[1];
                for (int i = 0; i < row.Values.Count; i += 2)
                {
                    _path.Add("<key>");
                    key[0] = Value(row.Values[i], kv[0], context);
                    _path.RemoveAt(_path.Count - 1);
                    if (key[0] == null) throw Fail("a null Map key");
                    if ((bool)type.GetMethod("ContainsKey").Invoke(map, key)) throw Fail("a Map key twice");
                    _path.Add("<" + i / 2 + ">");
                    object value = Value(row.Values[i + 1], kv[1], context);
                    _path.RemoveAt(_path.Count - 1);
                    Remember(memory, i / 2, row.Values[i + 1]);
                    item.SetValue(map, value, key);
                }
                return map;
            }

            private object MakeObject(int index, SnapshotRow row, Type type, FieldBinding context)
            {
                if (type == typeof(object)) type = typeof(OrderedMap<string, JsValue>);
                var memory = new Memory { Keys = row.Keys, Kind = "Object" };
                if (IsGeneric(type, typeof(OrderedMap<,>)))
                {
                    Type[] kv = type.GetGenericArguments();
                    if (kv[0] != typeof(string)) throw Fail("an object where a Map keyed by " + kv[0].Name + " is declared");
                    object dict = Activator.CreateInstance(type, new object[] { true }); // jsObjectKeys: an object's key order
                    PropertyInfo item = type.GetProperty("Item");
                    _made[index] = dict;
                    _codec._memory[dict] = memory;
                    var key = new object[1];
                    for (int i = 0; i < row.Keys.Count; i++)
                    {
                        _path.Add(row.Keys[i]);
                        key[0] = row.Keys[i];
                        item.SetValue(dict, Value(row.Values[i], kv[1], context), key);
                        _path.RemoveAt(_path.Count - 1);
                        Remember(memory, i, row.Values[i]);
                    }
                    return dict;
                }
                if (type.IsValueType || type.IsArray || typeof(IEnumerable).IsAssignableFrom(type) || type == typeof(string)) throw Fail("an object where a " + type.Name + " is declared");
                bool record = typeof(TableRecord).IsAssignableFrom(type);
                // A row that is a table object loads as that object (SnapshotTables.cs); any other loads as a new one. Not a mutable
                // record's (body inputs): the source copies those before it changes them (normaliseInputs), so none in a world is the
                // table's own, and binding one would let the world's changes reach the tables.
                if (record && _codec._tables != null && !_codec.Bind(type).Mutable)
                {
                    object table = BindTable(index, type);
                    if (table != null) return table;
                }
                if (IsGeneric(type, typeof(TableMap<>))) return MakeTableMap(index, row, type, context, memory);
                // Foundation's Rng has no parameterless constructor; its state is the row's `state`, set below. A table record (C6a's
                // generated kinds) has a private one for the codec, and its key list is the row's (SetKeysFromRow), then what its reader
                // sets besides the fields (AfterRow).
                object obj = type == typeof(Rng) ? new Rng(0u) : type == typeof(World) ? new World(_codec._tables) : record ? Activator.CreateInstance(type, true) : Activator.CreateInstance(type);
                TypeBinding binding = _codec.Bind(type);
                _made[index] = obj;
                _codec._memory[obj] = memory;
                List<string> undefinedKeys = null;
                for (int i = 0; i < row.Keys.Count; i++)
                {
                    string key = row.Keys[i];
                    _path.Add(key);
                    if (!binding.ByKey.TryGetValue(key, out FieldBinding field)) throw Fail("no field of " + type.Name + " binds this key");
                    // (A readonly field too: FieldInfo.SetValue sets an instance readonly field.)
                    field.Field.SetValue(obj, Value(row.Values[i], field.Field.FieldType, field));
                    _path.RemoveAt(_path.Count - 1);
                    Remember(memory, i, row.Values[i]);
                    if (row.Values[i].Kind == SnapshotValueKind.Undefined) (undefinedKeys ??= new List<string>()).Add(key);
                }
                if (record)
                {
                    ((TableRecord)obj).SetKeysFromRow(row.Keys.ToArray(), undefinedKeys?.ToArray());
                    ((TableRecord)obj).AfterRow();
                }
                if (obj is IRemadeAfterLoad remade) _afterLoad.Add(remade);
                return obj;
            }

            /// <summary>
            /// A table dictionary that is not a table object (D13): a new TableMap, keys in the row's order, each value read as V. A key holding
            /// undefined fails (a TableMap holds none), naming the path.
            /// </summary>
            private object MakeTableMap(int index, SnapshotRow row, Type type, FieldBinding context, Memory memory)
            {
                Type v = type.GetGenericArguments()[0];
                for (int i = 0; i < row.Values.Count; i++)
                    if (row.Values[i].Kind == SnapshotValueKind.Undefined) { _path.Add(row.Keys[i]); throw Fail("undefined in a TableMap row (a table dictionary holds none)"); }
                var values = Array.CreateInstance(v, row.Values.Count);
                ConstructorInfo ctor = type.GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(string[]), v.MakeArrayType(), typeof(string[]) }, null);
                if (ctor == null) throw Fail("TableMap has no row constructor");
                // The map holds the values array itself, so it is made (and memoised, for a row met again below it) before the values are read.
                object map = ctor.Invoke(new object[] { row.Keys.ToArray(), values, null });
                _made[index] = map;
                _codec._memory[map] = memory;
                for (int i = 0; i < row.Keys.Count; i++)
                {
                    _path.Add(row.Keys[i]);
                    values.SetValue(Value(row.Values[i], v, context), i);
                    _path.RemoveAt(_path.Count - 1);
                }
                return map;
            }

            // ---- table objects by reference (SnapshotTables.cs) ----

            /// <summary>Each table object a row has loaded as, and its row (so no two rows are one object).</summary>
            private readonly OrderedMap<object, int> _tableRow = new OrderedMap<object, int>(new ReferenceComparer());

            /// <summary>The first table object of the row's type, in the tables' order, that the row is (and no other row is); null if none.</summary>
            private object BindTable(int index, Type type)
            {
                List<object> candidates = _codec.TableObjectsOf().Of(type);
                if (candidates == null) return null;
                for (int c = 0; c < candidates.Count; c++)
                {
                    object table = candidates[c];
                    if (_tableRow.ContainsKey(table)) continue;
                    var pairing = new TablePairing();
                    if (!Match(index, table, pairing)) continue;
                    for (int r = 0; r < pairing.Rows.Count; r++)
                    {
                        int at = pairing.Rows[r];
                        object paired = pairing.ObjectOf[at];
                        _made[at] = paired;
                        _tableRow[paired] = at;
                    }
                    return table;
                }
                return null;
            }

            /// <summary>Whether row <paramref name="index"/> is <paramref name="obj"/> key for key and value for value, through the rows below it, with the sharing the same.</summary>
            private bool Match(int index, object obj, TablePairing pairing)
            {
                if (index < 0 || index >= _made.Length) return false;
                if (pairing.ObjectOf.TryGetValue(index, out object paired)) return ReferenceEquals(paired, obj);
                if (pairing.RowOf.ContainsKey(obj)) return false;
                if (_made[index] != null) return ReferenceEquals(_made[index], obj);
                if (_tableRow.ContainsKey(obj)) return false;
                SnapshotRow row = _doc.Rows[index];
                pairing.Add(index, obj);
                if (obj is Array array)
                {
                    if (row.Kind != SnapshotRowKind.Array || row.Values.Count != array.Length) return false;
                    for (int i = 0; i < array.Length; i++) if (!MatchValue(row.Values[i], array.GetValue(i), pairing)) return false;
                    return true;
                }
                if (!(obj is TableRecord record) || row.Kind != SnapshotRowKind.Object || row.Keys.Count != record.Keys.Count) return false;
                Type type = obj.GetType();
                if (IsGeneric(type, typeof(TableMap<>)))
                {
                    MethodInfo valueAt = type.GetMethod("ValueAt");
                    var args = new object[1];
                    for (int i = 0; i < row.Keys.Count; i++)
                    {
                        if (row.Keys[i] != record.Keys[i]) return false;
                        args[0] = i;
                        if (!MatchValue(row.Values[i], valueAt.Invoke(obj, args), pairing)) return false;
                    }
                    return true;
                }
                TypeBinding binding = _codec.Bind(type);
                for (int i = 0; i < row.Keys.Count; i++)
                {
                    string key = row.Keys[i];
                    if (key != record.Keys[i] || !binding.ByKey.TryGetValue(key, out FieldBinding field)) return false;
                    bool undefined = row.Values[i].Kind == SnapshotValueKind.Undefined;
                    if (undefined != record.IsUndefined(key)) return false;
                    if (!undefined && !MatchValue(row.Values[i], field.Field.GetValue(obj), pairing)) return false;
                }
                return true;
            }

            private bool MatchValue(SnapshotValue value, object held, TablePairing pairing)
            {
                if (held is JsValue any)
                {
                    switch (any.Kind)
                    {
                        case JsKind.Undefined: return value.Kind == SnapshotValueKind.Undefined;
                        case JsKind.Null: return value.Kind == SnapshotValueKind.Null;
                        case JsKind.Function: return value.Kind == SnapshotValueKind.Function;
                        case JsKind.Object: return value.Kind == SnapshotValueKind.Ref && Match(value.Row, any.Object, pairing);
                        case JsKind.Bool: held = any.Bool; break;
                        case JsKind.Number: held = any.Number; break;
                        default: held = any.Text; break;
                    }
                }
                switch (held)
                {
                    case null: return value.Kind == SnapshotValueKind.Null;
                    case string s: return value.Kind == SnapshotValueKind.String && value.Text == s;
                    case bool b: return value.Kind == SnapshotValueKind.Bool && (value.Row != 0) == b;
                    case JsFunction _: return value.Kind == SnapshotValueKind.Function;
                }
                if (held.GetType().IsValueType)
                {
                    if (value.Kind != SnapshotValueKind.Number) return false;
                    double n = Convert.ToDouble(held, System.Globalization.CultureInfo.InvariantCulture);
                    return BitConverter.DoubleToInt64Bits(n) == BitConverter.DoubleToInt64Bits(value.Number) || double.IsNaN(n) && double.IsNaN(value.Number);
                }
                return value.Kind == SnapshotValueKind.Ref && Match(value.Row, held, pairing);
            }

            private readonly List<IRemadeAfterLoad> _afterLoad = new List<IRemadeAfterLoad>();

            /// <summary>Each loaded object that holds code remakes it from its data (design 4.1).</summary>
            public void AfterLoad(World world)
            {
                for (int i = 0; i < _afterLoad.Count; i++) _afterLoad[i].AfterLoad(world);
            }

            /// <summary>One value into the declared type.</summary>
            private object Value(SnapshotValue value, Type type, FieldBinding context)
            {
                if (type == typeof(JsValue)) return Any(value, context);
                Type nullable = Nullable.GetUnderlyingType(type);
                Type plain = nullable ?? type;
                switch (value.Kind)
                {
                    case SnapshotValueKind.Null:
                    case SnapshotValueKind.Undefined:
                        if (type.IsValueType && nullable == null) throw Fail((value.Kind == SnapshotValueKind.Null ? "null" : "undefined") + " where a " + type.Name + " is declared");
                        return null;
                    case SnapshotValueKind.Bool:
                        if (plain != typeof(bool)) throw Fail("a boolean where a " + type.Name + " is declared");
                        return value.Row != 0;
                    case SnapshotValueKind.String:
                        if (type != typeof(string)) throw Fail("a string where a " + type.Name + " is declared");
                        return value.Text;
                    case SnapshotValueKind.Function:
                        if (type != typeof(JsFunction)) throw Fail("a function where a " + type.Name + " is declared (only a JsFunction field holds one)");
                        return JsFunction.Held;
                    case SnapshotValueKind.Number:
                        return NumberAs(value.Number, plain, type);
                    default:
                        return Make(value.Row, type, context);
                }
            }

            private object NumberAs(double n, Type plain, Type declared)
            {
                if (plain == typeof(double)) return n;
                if (!IsNumeric(plain)) throw Fail("a number where a " + declared.Name + " is declared");
                if (plain == Type.GetType("System.Single")) return Float32Element(n);
                if (double.IsNaN(n) || double.IsInfinity(n) || n != Math.Floor(n) || (n == 0 && double.IsNegative(n))) throw Fail(Js.NumberToString(n) + (n == 0 ? " (-0)" : "") + " where an integer " + declared.Name + " is declared");
                try { return Convert.ChangeType(n, plain, System.Globalization.CultureInfo.InvariantCulture); }
                catch (OverflowException) { throw Fail(Js.NumberToString(n) + " is outside " + plain.Name); }
            }

            /// <summary>A Float32Array's element: a number single precision holds exactly (the JS array rounded it when stored), else this is not one.</summary>
            private object Float32Element(double n)
            {
                object single = Convert.ChangeType(n, Type.GetType("System.Single"), System.Globalization.CultureInfo.InvariantCulture);
                double back = Convert.ToDouble(single, System.Globalization.CultureInfo.InvariantCulture);
                if (back != n && !(double.IsNaN(n) && double.IsNaN(back))) throw Fail(Js.NumberToString(n) + " is not a single-precision value (a Float32Array holds only those)");
                return single;
            }

            private JsValue Any(SnapshotValue value, FieldBinding context)
            {
                switch (value.Kind)
                {
                    case SnapshotValueKind.Null: return JsValue.Null;
                    case SnapshotValueKind.Undefined: return JsValue.Undefined;
                    case SnapshotValueKind.Bool: return JsValue.Of(value.Row != 0);
                    case SnapshotValueKind.String: return JsValue.Of(value.Text);
                    case SnapshotValueKind.Number: return JsValue.Of(value.Number);
                    case SnapshotValueKind.Function: return JsValue.Function;
                }
                // The field's [JsAny] types say what its objects and arrays are (as the tables read them): the first that takes the row's
                // kind, an object row a class or a TableMap, an array row an array or a List; none, an object row is a string-keyed map and an
                // array row a List<JsValue>.
                SnapshotRow row = _doc.Rows[value.Row];
                Type type = typeof(object);
                if (row.Kind == SnapshotRowKind.Array) type = typeof(List<JsValue>);
                if (context.Any != null)
                    for (int i = 0; i < context.Any.Length; i++)
                    {
                        Type hint = context.Any[i];
                        bool arrayHint = hint.IsArray || IsGeneric(hint, typeof(List<>));
                        bool objectHint = !arrayHint && !IsGeneric(hint, typeof(OrderedMap<,>)) && !IsGeneric(hint, typeof(OrderedSet<>));
                        if (row.Kind == SnapshotRowKind.Object && objectHint || row.Kind == SnapshotRowKind.Array && arrayHint)
                        {
                            type = hint;
                            break;
                        }
                    }
                return JsValue.OfObject(Make(value.Row, type, _codec._noContext));
            }
        }

        // ---- writing -------------------------------------------------------------------------------------------------------

        private sealed class Writer
        {
            private readonly SnapshotCodec _codec;
            private readonly Lifetime _from;
            private readonly SnapshotDoc _doc = new SnapshotDoc();
            private readonly OrderedMap<object, int> _rowOf = new OrderedMap<object, int>(new ReferenceComparer());

            public Writer(SnapshotCodec codec, Lifetime from)
            {
                _codec = codec;
                _from = from;
            }

            public SnapshotDoc Document(object root)
            {
                _doc.Root = Encode(root, _codec._noContext, false).Row;
                return _doc;
            }

            private SnapshotValue Null(bool undefined) => undefined ? SnapshotValue.Undefined : SnapshotValue.Null;

            private SnapshotValue Encode(object value, FieldBinding context, bool undefined)
            {
                if (value == null) return Null(undefined);
                switch (value)
                {
                    case double d: return SnapshotValue.Of(d);
                    case string s: return SnapshotValue.Of(s);
                    case bool b: return SnapshotValue.Of(b);
                    case JsFunction _: return SnapshotValue.Function;
                    case JsValue any: return EncodeAny(any, context);
                }
                Type type = value.GetType();
                if (type.IsValueType)
                {
                    if (!IsNumeric(type)) throw new InvalidOperationException("snapshot: cannot write a " + type.Name);
                    return SnapshotValue.Of(Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture));
                }
                if (_rowOf.TryGetValue(value, out int row)) return SnapshotValue.Ref(row);
                int index = _doc.Rows.Count;
                _rowOf[value] = index;
                _doc.Rows.Add(null);
                _doc.Rows[index] = Row(value, type, context);
                return SnapshotValue.Ref(index);
            }

            private SnapshotValue EncodeAny(JsValue any, FieldBinding context)
            {
                switch (any.Kind)
                {
                    case JsKind.Undefined: return SnapshotValue.Undefined;
                    case JsKind.Null: return SnapshotValue.Null;
                    case JsKind.Bool: return SnapshotValue.Of(any.Bool);
                    case JsKind.Number: return SnapshotValue.Of(any.Number);
                    case JsKind.String: return SnapshotValue.Of(any.Text);
                    case JsKind.Function: return SnapshotValue.Function;
                    default: return Encode(any.Object, context, false);
                }
            }

            private Memory Remembered(object value) => _codec._memory.TryGetValue(value, out Memory memory) ? memory : null;

            private SnapshotRow Row(object value, Type type, FieldBinding context)
            {
                Memory memory = Remembered(value);
                if (type.IsArray)
                {
                    Type element = type.GetElementType();
                    string typed = TypedName(element);
                    bool asTyped = typed != null && (memory != null ? memory.Kind != "Array" : element != typeof(double) || context.F64);
                    var array = (Array)value;
                    if (asTyped)
                    {
                        var row = new SnapshotRow { Kind = SnapshotRowKind.Typed, TypedName = memory != null && memory.Kind != "Array" ? memory.Kind : typed };
                        for (int i = 0; i < array.Length; i++) row.Values.Add(SnapshotValue.Of(Convert.ToDouble(array.GetValue(i), System.Globalization.CultureInfo.InvariantCulture)));
                        return row;
                    }
                    var plain = new SnapshotRow { Kind = SnapshotRowKind.Array };
                    for (int i = 0; i < array.Length; i++) plain.Values.Add(Encode(array.GetValue(i), context, ElementUndefined(memory, i, context)));
                    return plain;
                }
                if (value is IList list)
                {
                    var row = new SnapshotRow { Kind = SnapshotRowKind.Array };
                    for (int i = 0; i < list.Count; i++) row.Values.Add(Encode(list[i], context, ElementUndefined(memory, i, context)));
                    return row;
                }
                if (IsGeneric(type, typeof(OrderedSet<>)))
                {
                    var row = new SnapshotRow { Kind = SnapshotRowKind.Set };
                    int at = 0;
                    foreach (object entry in (IEnumerable)value) row.Values.Add(Encode(entry, context, ElementUndefined(memory, at++, context))); // js-for-of
                    return row;
                }
                if (IsGeneric(type, typeof(OrderedMap<,>)))
                {
                    bool objectRow = (bool)type.GetProperty("JsObjectKeys").GetValue(value);
                    Type pair = typeof(KeyValuePair<,>).MakeGenericType(type.GetGenericArguments());
                    PropertyInfo keyOf = pair.GetProperty("Key");
                    PropertyInfo valueOf = pair.GetProperty("Value");
                    var row = new SnapshotRow { Kind = objectRow ? SnapshotRowKind.Object : SnapshotRowKind.Map };
                    if (objectRow) row.Keys = new List<string>();
                    int at = 0;
                    foreach (object entry in (IEnumerable)value) // js-for-of
                    {
                        object key = keyOf.GetValue(entry);
                        bool undefined = ElementUndefined(memory, at++, context);
                        if (objectRow)
                        {
                            row.Keys.Add((string)key);
                            row.Values.Add(Encode(valueOf.GetValue(entry), context, undefined));
                        }
                        else
                        {
                            row.Values.Add(Encode(key, context, false));
                            row.Values.Add(Encode(valueOf.GetValue(entry), context, undefined));
                        }
                    }
                    return row;
                }
                if (IsGeneric(type, typeof(TableMap<>)))
                {
                    // A table dictionary (D13): an object row, its keys in the source's order, its values as they are.
                    var map = (TableRecord)value;
                    MethodInfo valueAt = type.GetMethod("ValueAt");
                    var row = new SnapshotRow { Kind = SnapshotRowKind.Object, Keys = new List<string>() };
                    var args = new object[1];
                    for (int i = 0; i < map.Keys.Count; i++)
                    {
                        args[0] = i;
                        row.Keys.Add(map.Keys[i]);
                        row.Values.Add(Encode(valueAt.Invoke(value, args), context, false));
                    }
                    return row;
                }
                if (value is TableRecord record) return RecordRow(record, type);
                return ObjectRow(value, type, memory);
            }

            /// <summary>A table record (C6a's kinds): its own key list (Object.keys, as read or spread), each key's field, undefined where it holds undefined.</summary>
            private SnapshotRow RecordRow(TableRecord record, Type type)
            {
                TypeBinding binding = _codec.Bind(type);
                var row = new SnapshotRow { Kind = SnapshotRowKind.Object, Keys = new List<string>() };
                for (int i = 0; i < record.Keys.Count; i++)
                {
                    string key = record.Keys[i];
                    if (!binding.ByKey.TryGetValue(key, out FieldBinding field)) throw new InvalidOperationException("snapshot: " + type.Name + " has the key " + key + ", which no field binds");
                    Put(row, field, field.Field.GetValue(record), record.IsUndefined(key));
                }
                // A mutable record (body inputs): a field C# assigned without SetKey is JS's `o.k = v` on a key the object lacks, so it is
                // written last, as ObjectRow writes a key set since the load (a non-nullable double's NaN is its absent value).
                for (int f = 0; f < binding.Fields.Count; f++)
                {
                    FieldBinding field = binding.Fields[f];
                    if (field.Field.IsInitOnly || record.Has(field.Key)) continue;
                    object held = field.Field.GetValue(record);
                    if (held == null || held is JsValue any && any.Kind == JsKind.Undefined || held is double d && double.IsNaN(d) && field.Field.FieldType == typeof(double)) continue;
                    Put(row, field, held, false);
                }
                return row;
            }

            private static bool ElementUndefined(Memory memory, int at, FieldBinding context) =>
                memory != null && memory.Undefined != null && at < memory.Undefined.Count ? memory.Undefined[at] : context.Undefined;

            private SnapshotRow ObjectRow(object value, Type type, Memory memory)
            {
                TypeBinding binding = _codec.Bind(type);
                var row = new SnapshotRow { Kind = SnapshotRowKind.Object, Keys = new List<string>() };
                List<FieldBinding> fields = binding.Fields;
                if (binding.ByLifetime)
                {
                    for (int i = 0; i < fields.Count; i++)
                    {
                        FieldBinding field = fields[i];
                        if (field.Lives == null || field.Lives.Lifetime < _from) continue;
                        object held = field.Field.GetValue(value);
                        if (field.Lives.Local != null && held == null) continue;
                        Put(row, field, held, false);
                    }
                    return row;
                }
                if (memory != null && memory.Keys != null)
                {
                    var written = new OrderedSet<string>();
                    for (int i = 0; i < memory.Keys.Count; i++)
                    {
                        FieldBinding field = binding.ByKey[memory.Keys[i]];
                        written.Add(field.Key);
                        object held = field.Field.GetValue(value);
                        bool undefined = memory.Undefined != null && i < memory.Undefined.Count ? memory.Undefined[i] : field.Undefined;
                        // A key loaded as undefined that now holds a value has been written: from now on its null is the null C# set.
                        // KNOWN GAP: a key loaded undefined, set to a value and back to null between two saves (no save saw the value)
                        // is still written undefined where the JS has null: a C# null cannot say it was assigned. A strict SnapshotDiff
                        // (the default) shows it loudly; E1 decides whether such fields become JsValue.
                        if (undefined && held != null && !(held is JsValue now && now.IsNullish) && memory.Undefined != null && i < memory.Undefined.Count)
                        {
                            memory.Undefined[i] = false;
                            undefined = false;
                        }
                        Put(row, field, held, undefined);
                    }
                    // Keys set since the load: a JS object takes a new key last.
                    for (int i = 0; i < fields.Count; i++)
                    {
                        FieldBinding field = fields[i];
                        if (written.Contains(field.Key)) continue;
                        object held = field.Field.GetValue(value);
                        if (held == null || held is JsValue any && any.Kind == JsKind.Undefined) continue;
                        Put(row, field, held, field.Undefined);
                    }
                    return row;
                }
                if (binding.Orders != null && KindOrderRow(row, value, binding)) return row;
                for (int i = 0; i < fields.Count; i++)
                {
                    FieldBinding field = fields[i];
                    object held = field.Field.GetValue(value);
                    if ((held == null || held is JsValue any && any.Kind == JsKind.Undefined) && field.Optional) continue;
                    Put(row, field, held, field.Undefined);
                }
                return row;
            }

            private static bool Nullish(object held) => held == null || held is JsValue any && any.IsNullish;

            /// <summary>
            /// A new object of a [JsKeyOrders] class: the fewest-keyed order of its kind (most seen first among equals) that holds every
            /// key it has a value for, its nullish keys written as the source writes them there. False (declaration order) if none does.
            /// </summary>
            private bool KindOrderRow(SnapshotRow row, object value, TypeBinding binding)
            {
                if (!(binding.Discriminator.Field.GetValue(value) is string kind) || !binding.Orders.TryGetValue(kind, out List<KeyOrder> orders)) return false;
                KeyOrder best = null;
                for (int o = 0; o < orders.Count; o++)
                {
                    KeyOrder order = orders[o];
                    if (best != null && order.Keys.Length >= best.Keys.Length) continue;
                    bool holdsAll = true;
                    for (int f = 0; f < binding.Fields.Count && holdsAll; f++)
                        if (!Nullish(binding.Fields[f].Field.GetValue(value)) && Array.IndexOf(order.Keys, binding.Fields[f].Key) < 0) holdsAll = false;
                    if (holdsAll) best = order;
                }
                if (best == null) return false;
                for (int k = 0; k < best.Keys.Length; k++)
                {
                    FieldBinding field = binding.ByKey[best.Keys[k]];
                    object held = field.Field.GetValue(value);
                    char seen = best.Nullish[k];
                    Put(row, field, held, seen == 'u' || seen == 'b' && field.Undefined);
                }
                return true;
            }

            private void Put(SnapshotRow row, FieldBinding field, object held, bool undefined)
            {
                row.Keys.Add(field.Key);
                row.Values.Add(Encode(held, field, undefined));
            }
        }
    }
}
