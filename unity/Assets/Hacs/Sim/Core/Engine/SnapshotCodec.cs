// Snapshot rows to typed objects and back, by field name (unity/ENGINE-DESIGN.md 4.1-4.3). Source: src/simsnapshot.js.
// Reflection over public instance fields, cached per codec instance (no static state); used at load and save only, never in a step.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Engine
{
    /// <summary>
    /// The probe root (design 4.1): `{ world, engine, memo }` in one row table, so what they share stays shared; and `tables`, last, the rows
    /// that are table objects with their paths (E2, SnapshotTables.cs): read and written by the codec itself, not a field.
    /// </summary>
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
    /// A value no row can hold (a data file's DataNode; a class with no constructor the codec can call, at load) throws, naming the path,
    /// when saved and when loaded, never written as a lossy {}. Keep one codec for a load and the saves of what it loaded.
    /// </summary>
    public sealed class SnapshotCodec
    {
        private readonly OrderedMap<Type, TypeBinding> _bindings = new OrderedMap<Type, TypeBinding>();
        private readonly OrderedMap<object, Memory> _memory = new OrderedMap<object, Memory>(new ReferenceComparer());
        private readonly Tables _tables;

        /// <summary>A codec whose loaded worlds get <paramref name="tables"/> (World.Tables: not in a snapshot); null leaves it null.</summary>
        public SnapshotCodec(Tables tables = null) { _tables = tables; }

        private TableObjects _tableObjects;

        /// <summary>The Tables' objects by path and by type (SnapshotTables.cs), walked when first needed.</summary>
        private TableObjects TableObjectsOf() => _tableObjects ??= new TableObjects(_tables);

        /// <summary>
        /// Listed rows that loaded as new objects because the Tables hold that JS object as another C# class than its place declares (one JS
        /// kind, two generated classes): where, the path, the two classes. A known gap, for the report; empty where every listed row bound.
        /// </summary>
        public readonly List<string> UnfitTableRows = new List<string>();

        /// <summary>
        /// A5a-null-2b: the keys saves wrote after a key-logged object's log because C# gave them a value with no log entry (LoggedRow's
        /// append, in the census' order: JS would have each where the source added it), as `Class.key` (" (null)" for a JsValue null), each
        /// with how many times. With setter-logged fields (gen-shape, DECISION-SETTER-LOG) a value first write logs itself: the invariant
        /// test holds this empty.
        /// </summary>
        public readonly OrderedMap<string, int> ValuedUnlogged = new OrderedMap<string, int>();

        /// <summary>The path each object loaded from a listed row was listed at (a probe record's `tables`), so a save lists it again.</summary>
        private readonly OrderedMap<object, string> _tablePath = new OrderedMap<object, string>(new ReferenceComparer());

        /// <summary>
        /// Each object the loads took from a listed row (a probe record's `tables`), with the path it was listed at: the Tables' own object there, or
        /// a new object where the place's class is not the Tables' (UnfitTableRows). E4b: the corpus test checks each against its path.
        /// </summary>
        public IEnumerable<KeyValuePair<object, string>> ListedObjects => _tablePath;

        /// <summary>
        /// The modules this codec resolves a probe record's table paths in, as their source files in the walk's order (SnapshotTables.cs: the
        /// engine's own, then the ones the Tables' pack registered); none without Tables. E4b: kept in step with probe/identity.mjs TABLE_MODULES.
        /// </summary>
        public List<string> TableModuleFiles() => _tables == null ? new List<string>() : TableObjectsOf().ModuleFiles();

        /// <summary>A4: the modules of <see cref="TableModuleFiles"/> registered with no C# table yet (NoTableYet), whose listed rows load unfit.</summary>
        public List<string> TableModulesWithNoTableYet() => _tables == null ? new List<string>() : TableObjectsOf().NoTableYetFiles();

        /// <summary>The object these Tables hold at a probe record's table path (`horses.js:HORSES.arab`); null where they hold none, or without Tables.</summary>
        public object TableObjectAt(string path) => _tables == null ? null : TableObjectsOf().Resolve(path);

        /// <summary>The path a probe record's `tables` lists <paramref name="value"/> at: as loaded, else (with Tables) where the Tables hold it; null if not a table object.</summary>
        private string TablePathOf(object value)
        {
            if (_tablePath.TryGetValue(value, out string path)) return path;
            return _tables != null ? TableObjectsOf().PathOf(value) : null;
        }

        /// <summary>The node a snapshot writes and binds for <paramref name="node"/> (one per JS object: TableObjects.Canonical); itself without Tables.</summary>
        private DataNode CanonicalNode(DataNode node) => _tables != null ? TableObjectsOf().Canonical(node) : node;

        /// <summary>The World of a snapshot in the source's own format (the root row is `world`). Engine and Memo are fresh, as in a fresh process.</summary>
        public World Load(SnapshotDoc doc)
        {
            var reader = new Reader(this, doc);
            var world = (World)reader.Root(typeof(World), "world");
            reader.AfterLoad(world);
            return world;
        }

        /// <summary>The world as the source's snapshot (`snapshotWorld(world)`).</summary>
        public SnapshotDoc Save(World world) => new Writer(this, Lifetime.Carried).Document(world, "world");

        /// <summary>
        /// The world's events alone, its root the events' array (the ledger's: unity/Tools~/oracle2/ledger.mjs writes `world.events`, not
        /// the world's snapshot; a world with a man cut through the trunk has events and no snapshot, simsnapshot.js:60).
        /// </summary>
        public SnapshotDoc SaveEvents(World world) => new Writer(this, Lifetime.Carried).Document(world.Events, "world.events");

        /// <summary>
        /// A probe record: `{ world, engine, memo, tables }`. Returns the world with its Engine and Memo set from the record; module values a
        /// record does not carry (a lifetime it does not dump) keep their fresh defaults. The rows `tables` lists are the Tables' objects
        /// (bound by path); a record without the list binds by deep equality (SnapshotTables.cs, the fallback).
        /// </summary>
        public World LoadProbe(SnapshotDoc doc)
        {
            var reader = new Reader(this, doc);
            reader.ReadTableList();
            var record = (ProbeRecord)reader.Root(typeof(ProbeRecord), "");
            if (record.World == null) throw new FormatException("probe record: no world");
            if (record.Engine != null) record.World.Engine = record.Engine;
            if (record.Memo != null) record.World.Memo = record.Memo;
            reader.AfterLoad(record.World);
            return record.World;
        }

        /// <summary>
        /// The world with its Engine (the fields whose lifetime is at least `from`; a stepWorld local only once set) and identity memos, as a probe
        /// record, with `tables` listing the table objects it holds (each at the path it was loaded at, or where these Tables hold it).
        /// </summary>
        public SnapshotDoc SaveProbe(World world, Lifetime from) =>
            new Writer(this, from).Document(new ProbeRecord { World = world, Engine = world.Engine, Memo = world.Memo }, "");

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
            /// <summary>The reader can make one from a row (<see cref="Makeable(Type)"/>, asked once per type).</summary>
            public bool Makeable;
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
            // A data file's node (Foundation's DataNode) is written and made as the JSON value it is (Writer.EncodeNode, Reader.MakeNode),
            // never bound as a class of fields (E4a; E3 refused it: its row was {}).
            if (type == typeof(DataNode)) throw new InvalidOperationException("DataNode: a data file's node is written as its value, not bound by its fields");
            var binding = new TypeBinding { Type = type, Makeable = Makeable(type) };
            var fields = new List<FieldInfo>(type.GetFields(BindingFlags.Public | BindingFlags.Instance));
            Js.StableSort(fields, (a, b) => a.MetadataToken - b.MetadataToken);
            for (int i = 0; i < fields.Count; i++)
            {
                FieldInfo field = fields[i];
                // Every public instance field binds, readonly ones too (C6a's table records: SetValue sets them on load); only
                // [NotInSnapshot] is left out, and (E4a) module state that lives [Lives(Lifetime.Scratch)]: written before it is read within
                // one call, never dumped (design 1.3), so never written and never read (a record holding its key fails as any unbound key).
                // A field of a type no row or value can hold fails here, never silently later.
                if (field.IsDefined(typeof(NotInSnapshotAttribute), false)) continue;
                if (field.GetCustomAttribute(typeof(LivesAttribute), false) is LivesAttribute scratch && scratch.Lifetime == Lifetime.Scratch) continue;
                var js = (JsAttribute)field.GetCustomAttribute(typeof(JsAttribute), false);
                var any = (JsAnyAttribute)field.GetCustomAttribute(typeof(JsAnyAttribute), false);
                if (!Encodable(field.FieldType) && !IsFace(field.FieldType, any)) throw new InvalidOperationException(type.Name + "." + field.Name + ": a " + field.FieldType.Name + " no snapshot row or value holds (mark it [NotInSnapshot] if it is not the source's)");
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
                // By a key's value (an event's kind), or by none ("": the orders of every object of the class, under the kind "").
                if (orders.Discriminator.Length > 0 && !binding.ByKey.TryGetValue(orders.Discriminator, out binding.Discriminator)) throw new InvalidOperationException(type.Name + ": [JsKeyOrders] by " + orders.Discriminator + ", which no field binds");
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
            if (IsNumeric(plain) || plain == typeof(bool) || plain == typeof(string) || plain == typeof(JsValue) || plain == typeof(JsFunction) || plain == typeof(DataNode) || plain.IsEnum) return true;
            if (plain.IsArray) return Encodable(plain.GetElementType());
            if (IsGeneric(plain, typeof(List<>)) || IsGeneric(plain, typeof(OrderedSet<>)) || IsGeneric(plain, typeof(TableMap<>))) return Encodable(plain.GetGenericArguments()[0]);
            if (IsGeneric(plain, typeof(OrderedMap<,>))) return Encodable(plain.GetGenericArguments()[0]) && Encodable(plain.GetGenericArguments()[1]);
            if (plain.IsValueType || plain.IsInterface || plain.IsAbstract || typeof(Delegate).IsAssignableFrom(plain) || typeof(IEnumerable).IsAssignableFrom(plain)) return false;
            return plain.IsClass;
        }

        /// <summary>
        /// E4a: a field typed as a face of several classes (an interface: IBreed, a HORSES or a ROBOT_DOGS row, two JS tables of one kind of
        /// object) whose [JsAny] lists them: the reader makes the first of them that binds every key of the row (Reader.Implementation).
        /// </summary>
        private static bool IsFace(Type type, JsAnyAttribute any)
        {
            if (!type.IsInterface || any == null || any.Types.Length == 0) return false;
            for (int i = 0; i < any.Types.Length; i++)
                if (!type.IsAssignableFrom(any.Types[i]) || !any.Types[i].IsClass || any.Types[i].IsAbstract) return false;
            return true;
        }

        /// <summary>
        /// Whether the reader can make an object of a class from its row: Rng and World it makes itself; any other by its parameterless
        /// constructor, a table record's (C6a's generated kinds) private. A hand-written KitRecord made in code has none (ArmTable, armPieceOf's
        /// table): the writer refuses it as the reader would, so no save is one that cannot load.
        /// </summary>
        private static bool Makeable(Type type) =>
            type == typeof(Rng) || type == typeof(World)
            || type.GetConstructor(BindingFlags.Public | BindingFlags.Instance | (typeof(TableRecord).IsAssignableFrom(type) ? BindingFlags.NonPublic : BindingFlags.Default), null, Type.EmptyTypes, null) != null;

        private static string Unmakeable(Type type) => type.Name + " has no parameterless constructor: the codec cannot make one from a row (not snapshot-loadable)";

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

        /// <summary>An enum member's JS string (E2): its name, first letter small (SolidShape.Slab is `slab`, terrain.js's `shape`).</summary>
        private static string EnumText(Type type, object value)
        {
            string name = Enum.GetName(type, value);
            if (name == null) throw new InvalidOperationException("snapshot: " + type.Name + " has no member for this value");
            return char.ToLowerInvariant(name[0]) + name.Substring(1);
        }

        /// <summary>The member of <paramref name="type"/> whose JS string is <paramref name="text"/>, or null.</summary>
        private static object EnumOf(Type type, string text)
        {
            string[] names = Enum.GetNames(type);
            for (int i = 0; i < names.Length; i++)
                if (char.ToLowerInvariant(names[i][0]) + names[i].Substring(1) == text) return Enum.Parse(type, names[i]);
            return null;
        }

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

            /// <summary>The type's binding; one Bind refuses (it names only the class and field) fails naming the place being read.</summary>
            private TypeBinding BindHere(Type type)
            {
                try { return _codec.Bind(type); }
                catch (InvalidOperationException e) { throw Fail(e.Message); }
            }

            /// <summary>
            /// The class an object row of a face field (IsFace: an interface and its [JsAny] classes) is made as: the first of the classes
            /// that binds every key of the row (a HORSES row's keys are all a RobotDog's too, so HorseBreed is listed first).
            /// </summary>
            private Type Implementation(Type face, SnapshotRow row, FieldBinding context)
            {
                Type[] classes = context.Any;
                if (classes == null) throw Fail("an object where the interface " + face.Name + " is declared, with no [JsAny] classes to make it as");
                for (int i = 0; i < classes.Length; i++)
                {
                    if (!face.IsAssignableFrom(classes[i])) continue;
                    TypeBinding binding = BindHere(classes[i]);
                    bool bindsAll = true;
                    for (int k = 0; k < row.Keys.Count && bindsAll; k++) if (!binding.ByKey.ContainsKey(row.Keys[k])) bindsAll = false;
                    if (bindsAll) return classes[i];
                }
                throw Fail("no class of " + face.Name + "'s [JsAny] binds every key of this object");
            }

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
                string tablePath = null;
                if (_listed != null && _listed.TryGetValue(index, out tablePath) && _codec._tables != null)
                {
                    object table = _codec.TableObjectsOf().Resolve(tablePath);
                    if (table == null)
                    {
                        // A4: a module registered with no C# table yet (NoTableYet) loads its listed rows unfit, reported; any other path these
                        // Tables do not hold fails.
                        string why = _codec.TableObjectsOf().NoTableYetFor(tablePath);
                        if (why == null) throw Fail("row " + index + " is listed as the table object " + tablePath + ", which these Tables do not hold");
                        _codec.UnfitTableRows.Add(Path() + " = " + tablePath + ": no table on these Tables yet (" + why + ")");
                    }
                    else if (type == typeof(object) || type.IsInstanceOfType(table))
                    {
                        object bound = BindListed(index, table, tablePath);
                        if (bound != null) return bound;
                        // A4, KNOWN GAP: the Tables' object equals the row, but the C# table lacks the source's sharing (one JS object at two of
                        // its paths, two C# objects: gen-moves' MOVES), so binding it would part what the world shares. It loads as a new object.
                        _codec.UnfitTableRows.Add(Path() + " = " + tablePath + ": the Tables' " + table.GetType().Name + " lacks the source's sharing below it");
                    }
                    // KNOWN GAP (E2): the Tables hold this JS object as another C# class than the place declares (two generators' classes
                    // for one JS kind). It loads as a new object, as without Tables; listed, so a save lists it again.
                    else _codec.UnfitTableRows.Add(Path() + " = " + tablePath + ": the Tables' " + table.GetType().Name + " where a " + type.Name + " is declared");
                }
                if (type == typeof(DataNode)) made = MakeNode(index, row);
                else switch (row.Kind)
                {
                    case SnapshotRowKind.Typed: made = MakeTyped(index, row, type); break;
                    case SnapshotRowKind.Array: made = MakeArray(index, row, type, context); break;
                    case SnapshotRowKind.Set: made = MakeSet(index, row, type, context); break;
                    case SnapshotRowKind.Map: made = MakeMap(index, row, type, context); break;
                    default: made = MakeObject(index, row, type, context); break;
                }
                // Without Tables a listed row is a new object, still listed (at its path) when saved.
                if (tablePath != null) _codec._tablePath[made] = tablePath;
                return made;
            }

            // ---- the recorded table rows (a probe record's `tables`, SnapshotTables.cs) ----

            /// <summary>Row -> table path, from the record's `tables`; null for a record without one (the fallback binds).</summary>
            private OrderedMap<int, string> _listed;

            /// <summary>Reads the root's `tables` list, if it has one, before any row is made.</summary>
            public void ReadTableList()
            {
                SnapshotRow root = _doc.Rows[_doc.Root];
                if (root.Kind != SnapshotRowKind.Object) return;
                int at = root.Keys.IndexOf("tables");
                if (at < 0) return;
                SnapshotValue list = root.Values[at];
                _path.Add("tables");
                if (list.Kind != SnapshotValueKind.Ref || list.Row < 0 || list.Row >= _made.Length || _doc.Rows[list.Row].Kind != SnapshotRowKind.Array) throw Fail("not a list");
                List<SnapshotValue> values = _doc.Rows[list.Row].Values;
                if (values.Count % 2 != 0) throw Fail("an odd length (it is [row, path, row, path ...])");
                _listed = new OrderedMap<int, string>();
                for (int i = 0; i < values.Count; i += 2)
                {
                    if (values[i].Kind != SnapshotValueKind.Ref || values[i + 1].Kind != SnapshotValueKind.String) throw Fail("[" + i + "] is not a row and its path");
                    if (_listed.ContainsKey(values[i].Row)) throw Fail("row " + values[i].Row + " listed twice");
                    _listed[values[i].Row] = values[i + 1].Text;
                }
                _path.RemoveAt(_path.Count - 1);
            }

            /// <summary>
            /// A listed row: the table object at its path, which must fit the place and equal the row through every row below it, each of those
            /// listed as the object at its own path. Throws, naming the row's place, where the content differs or a row below is not listed.
            /// A4: null (the caller loads the row unfit) where the content is equal but the sharing is not: the C# table holds two objects where
            /// the JS holds one (a row below matched to another C# object than its own path's, or already loaded as one).
            /// </summary>
            private object BindListed(int index, object table, string path)
            {
                TableObjects tables = _codec.TableObjectsOf();
                var pairing = new TablePairing();
                if (!Match(index, table, pairing))
                {
                    if (SameContent(index, table)) return null;
                    throw Fail("row " + index + " is listed as the table object " + path + " but differs from it");
                }
                OrderedSet<int> plain = null;
                for (int r = 0; r < pairing.Rows.Count; r++)
                {
                    int at = pairing.Rows[r];
                    if (!_listed.TryGetValue(at, out string own))
                    {
                        // B7: a JS Map, and what only a Map reaches, is never listed (probe/identity.mjs walks no Map: isPlain): it is paired as
                        // the table object's own part (pyongyangTownTerrain's `grid`, a Map of cells to their solids). Which rows those are is
                        // where the walk goes (PlainReach), not where the pairing first met a row: one a Map meets first and a plain path later
                        // is listed in the JS, and must be here.
                        plain = plain ?? PlainReach(index);
                        if (plain.Contains(at)) throw Fail("row " + at + ", below the table object " + path + ", is not listed");
                        // A Map's own row is the JS's own object: paired to one the Tables hold elsewhere, the C# shares what the JS does not.
                        if (tables.PathOf(pairing.ObjectOf[at]) != null) return null;
                        continue;
                    }
                    object ownObject = tables.Resolve(own);
                    if (ownObject == null && tables.NoTableYetFor(own) == null) throw Fail("row " + at + ", below the table object " + path + ", is listed as " + own + ", which these Tables do not hold");
                    if (!ReferenceEquals(ownObject, pairing.ObjectOf[at])) return null;
                }
                for (int r = 0; r < pairing.Rows.Count; r++)
                {
                    int at = pairing.Rows[r];
                    object paired = pairing.ObjectOf[at];
                    _made[at] = paired;
                    _tableRow[paired] = at;
                    if (_listed.TryGetValue(at, out string listedAt)) _codec._tablePath[paired] = listedAt;
                    // A4: a plain class (gen-moves' MoveSpec, a census class) holds no key order of its own, as a table record does: a save
                    // writes it in its row's, which is the source object's (the JS's table object is this row).
                    if (IsPlainObject(paired)) _codec._memory[paired] = RowMemory(_doc.Rows[at]);
                }
                return table;
            }

            /// <summary>
            /// B7: the rows probe/identity.mjs's walk lists from row <paramref name="index"/>: every row reached from it through plain objects and
            /// arrays, never into or through a Map row (isPlain: a Map is not walked).
            /// </summary>
            private OrderedSet<int> PlainReach(int index)
            {
                var reached = new OrderedSet<int>();
                var next = new List<int> { index };
                while (next.Count > 0)
                {
                    int at = next[next.Count - 1];
                    next.RemoveAt(next.Count - 1);
                    if (at < 0 || at >= _doc.Rows.Count || reached.Contains(at)) continue;
                    SnapshotRow row = _doc.Rows[at];
                    if (row.Kind == SnapshotRowKind.Map) continue;
                    reached.Add(at);
                    for (int v = 0; v < row.Values.Count; v++) if (row.Values[v].Kind == SnapshotValueKind.Ref) next.Add(row.Values[v].Row);
                }
                return reached;
            }

            /// <summary>A4: an object that is neither a table record, a data node, an array, a list nor a map: a class of fields.</summary>
            private static bool IsPlainObject(object value) => !(value is TableRecord) && !(value is DataNode) && !(value is IEnumerable) && !value.GetType().IsValueType;

            /// <summary>What a load remembers of an object row (MakeObject's memory): its keys in order and which held undefined.</summary>
            private static Memory RowMemory(SnapshotRow row)
            {
                var memory = new Memory { Keys = row.Keys, Kind = "Object" };
                for (int i = 0; i < row.Values.Count; i++) Remember(memory, i, row.Values[i]);
                return memory;
            }

            /// <summary>
            /// A data node made from a row no table holds (E4a: armPieceOf's `[piece]`, a lone piece wrapped in a new array): a node of no file
            /// (its Path null), its members as the row's, each a node in turn (a listed one the Tables' own).
            /// </summary>
            private DataNode MakeNode(int index, SnapshotRow row)
            {
                DataNode node;
                if (row.Kind == SnapshotRowKind.Object)
                {
                    var members = new OrderedMap<string, DataNode>();
                    _made[index] = node = new DataNode(null, members);
                    for (int i = 0; i < row.Keys.Count; i++)
                    {
                        _path.Add(row.Keys[i]);
                        members[row.Keys[i]] = Member(row.Values[i]);
                        _path.RemoveAt(_path.Count - 1);
                    }
                    return node;
                }
                if (row.Kind != SnapshotRowKind.Array && row.Kind != SnapshotRowKind.Set) throw Fail("a " + row.Kind + " row where a data node is declared");
                var items = new List<DataNode>(row.Values.Count);
                _made[index] = node = new DataNode(null, items, row.Kind == SnapshotRowKind.Set);
                for (int i = 0; i < row.Values.Count; i++)
                {
                    _path.Add("[" + i + "]");
                    items.Add(Member(row.Values[i]));
                    _path.RemoveAt(_path.Count - 1);
                }
                return node;
            }

            /// <summary>A member of a data node: a node for every value, null's too (JSON has no undefined).</summary>
            private DataNode Member(SnapshotValue value)
            {
                if (value.Kind == SnapshotValueKind.Undefined) throw Fail("undefined in a data node");
                if (value.Kind == SnapshotValueKind.Null) return new DataNode(null, (object)null);
                return (DataNode)Value(value, typeof(DataNode), _codec._noContext);
            }

            private DataNode NodeValue(SnapshotValue value)
            {
                switch (value.Kind)
                {
                    case SnapshotValueKind.Number: return new DataNode(null, value.Number);
                    case SnapshotValueKind.String: return new DataNode(null, value.Text);
                    case SnapshotValueKind.Bool: return new DataNode(null, value.Row != 0);
                    default: throw Fail("a " + value.Kind + " where a data node is declared");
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
                if (type.IsInterface) type = Implementation(type, row, context);
                if (type.IsValueType || type.IsArray || typeof(IEnumerable).IsAssignableFrom(type) || type == typeof(string)) throw Fail("an object where a " + type.Name + " is declared");
                bool record = typeof(TableRecord).IsAssignableFrom(type);
                // A row that is a table object loads as that object (SnapshotTables.cs); any other loads as a new one. With the record's
                // list, that was decided in Make. Without it (a world.json), the fallback: by deep equality, never a mutable record's (body
                // inputs): the source copies those before it changes them (normaliseInputs), so none in a world is the table's own, and
                // binding one would let the world's changes reach the tables.
                if (record && _listed == null && _codec._tables != null && !BindHere(type).Mutable)
                {
                    object table = BindTable(index, type);
                    if (table != null) return table;
                }
                if (IsGeneric(type, typeof(TableMap<>))) return MakeTableMap(index, row, type, context, memory);
                TypeBinding binding = BindHere(type);
                // Foundation's Rng has no parameterless constructor; its state is the row's `state`, set below. A table record (C6a's
                // generated kinds) has a private one for the codec, and its key list is the row's (SetKeysFromRow), then what its reader
                // sets besides the fields (AfterRow). A class with none (a hand-written KitRecord, made in code: ArmTable, armPieceOf's
                // table) cannot be made from a row: it fails here, naming the place.
                if (!binding.Makeable) throw Fail(Unmakeable(type));
                object obj = type == typeof(Rng) ? new Rng(0u) : type == typeof(World) ? new World(_codec._tables) : record ? Activator.CreateInstance(type, true) : Activator.CreateInstance(type);
                _made[index] = obj;
                _codec._memory[obj] = memory;
                List<string> undefinedKeys = null;
                for (int i = 0; i < row.Keys.Count; i++)
                {
                    string key = row.Keys[i];
                    // The probe root's `tables`: read by ReadTableList; the codec writes it again (Writer.ProbeRow).
                    if (type == typeof(ProbeRecord) && key == "tables" && _listed != null) continue;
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
                // E4b: a class whose key order the fight's history decides carries its key log, from here on the porting code's to append to.
                if (obj is IJsKeyLogged logged) logged.KeyLog = JsKeyLog.FromRow(row.Keys, memory.Undefined);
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

            /// <summary>
            /// Whether row <paramref name="index"/> is <paramref name="obj"/> key for key and value for value, through the rows below it, with the
            /// sharing the same (A4: or, for a ContentOnly pairing, by content alone: SameContent).
            /// </summary>
            private bool Match(int index, object obj, TablePairing pairing)
            {
                if (index < 0 || index >= _made.Length) return false;
                // (A data node: the one a snapshot takes for its JS object, which the record lists at its own path.)
                if (obj is DataNode table) obj = _codec.CanonicalNode(table);
                if (pairing.ContentOnly)
                {
                    if (!pairing.Seen.TryGetValue(obj, out OrderedSet<int> rows)) pairing.Seen[obj] = rows = new OrderedSet<int>();
                    if (rows.Contains(index)) return true;
                    rows.Add(index);
                }
                else
                {
                    if (pairing.ObjectOf.TryGetValue(index, out object paired)) return ReferenceEquals(paired, obj);
                    if (pairing.RowOf.ContainsKey(obj)) return false;
                    if (_made[index] != null) return ReferenceEquals(_made[index], obj);
                    if (_tableRow.ContainsKey(obj)) return false;
                    pairing.Add(index, obj);
                }
                SnapshotRow row = _doc.Rows[index];
                if (obj is DataNode node)
                {
                    if (node.IsObject)
                    {
                        if (row.Kind != SnapshotRowKind.Object || row.Keys.Count != node.Count) return false;
                        int at = 0;
                        foreach (KeyValuePair<string, DataNode> member in node.Members) // js-for-of
                        {
                            if (row.Keys[at] != member.Key || !MatchValue(row.Values[at], member.Value, pairing)) return false;
                            at++;
                        }
                        return true;
                    }
                    if (!node.IsArray || row.Kind != SnapshotRowKind.Array || row.Values.Count != node.Count) return false;
                    for (int i = 0; i < node.Count; i++) if (!MatchValue(row.Values[i], node.Items[i], pairing)) return false;
                    return true;
                }
                if (obj is Array array)
                {
                    if (row.Kind != SnapshotRowKind.Array || row.Values.Count != array.Length) return false;
                    for (int i = 0; i < array.Length; i++) if (!MatchValue(row.Values[i], array.GetValue(i), pairing)) return false;
                    return true;
                }
                if (obj is IList items)
                {
                    if (row.Kind != SnapshotRowKind.Array || row.Values.Count != items.Count) return false;
                    for (int i = 0; i < items.Count; i++) if (!MatchValue(row.Values[i], items[i], pairing)) return false;
                    return true;
                }
                if (row.Kind == SnapshotRowKind.Map) return MatchMap(row, obj, pairing);
                if (!(obj is TableRecord record)) return row.Kind == SnapshotRowKind.Object && MatchFields(row, obj, pairing);
                if (row.Kind != SnapshotRowKind.Object || row.Keys.Count != record.Keys.Count) return false;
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
                TypeBinding binding = BindHere(type);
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

            /// <summary>
            /// A4: an object row against a table object that keeps no key list of its own: an OrderedMap keyed by string that is a JS object
            /// (its entries the row's keys, in order), or a plain class (gen-moves' MoveSpec, a census class), whose fields the row's keys bind
            /// in any order (the class holds none; a bound one is written in its row's, BindListed), every field the row lacks absent.
            /// </summary>
            private bool MatchFields(SnapshotRow row, object obj, TablePairing pairing)
            {
                Type type = obj.GetType();
                if (IsGeneric(type, typeof(OrderedMap<,>)))
                {
                    if (type.GetGenericArguments()[0] != typeof(string) || !(bool)type.GetProperty("JsObjectKeys").GetValue(obj)) return false;
                    int at = 0;
                    foreach (object entry in (IEnumerable)obj) // js-for-of
                    {
                        Type pair = entry.GetType();
                        if (at >= row.Keys.Count || row.Keys[at] != (string)pair.GetProperty("Key").GetValue(entry)) return false;
                        if (!MatchValue(row.Values[at], pair.GetProperty("Value").GetValue(entry), pairing)) return false;
                        at++;
                    }
                    return at == row.Keys.Count;
                }
                if (!IsPlainObject(obj)) return false;
                TypeBinding binding = BindHere(type);
                if (binding.ByLifetime) return false;
                var present = new OrderedSet<string>();
                for (int i = 0; i < row.Keys.Count; i++)
                {
                    if (!binding.ByKey.TryGetValue(row.Keys[i], out FieldBinding field)) return false;
                    object held = field.Field.GetValue(obj);
                    if (row.Values[i].Kind == SnapshotValueKind.Undefined ? !Absent(held) : !MatchValue(row.Values[i], held, pairing)) return false;
                    present.Add(row.Keys[i]);
                }
                for (int f = 0; f < binding.Fields.Count; f++)
                    if (!present.Contains(binding.Fields[f].Key) && !Absent(binding.Fields[f].Field.GetValue(obj))) return false;
                return true;
            }

            /// <summary>
            /// B7: a Map row (key, value, key, value ...) against a JS Map, an OrderedMap not keyed by string (a JS object's keys are strings: an
            /// OrderedMap keyed by string is an object, MatchFields), entry for entry in insertion order, as strictly as an array (the count both
            /// ways). Which of the rows paired here a record lists is BindListed's (PlainReach): the JS's walk lists none a Map alone reaches.
            /// </summary>
            private bool MatchMap(SnapshotRow row, object obj, TablePairing pairing)
            {
                Type type = obj.GetType();
                if (!IsGeneric(type, typeof(OrderedMap<,>)) || type.GetGenericArguments()[0] == typeof(string)) return false;
                Type pair = typeof(KeyValuePair<,>).MakeGenericType(type.GetGenericArguments());
                PropertyInfo key = pair.GetProperty("Key"), value = pair.GetProperty("Value");
                int at = 0;
                foreach (object entry in (IEnumerable)obj) // js-for-of (the Map's insertion order)
                {
                    if (at + 1 >= row.Values.Count) return false;
                    if (!MatchValue(row.Values[at], key.GetValue(entry), pairing)) return false;
                    if (!MatchValue(row.Values[at + 1], value.GetValue(entry), pairing)) return false;
                    at += 2;
                }
                return at == row.Values.Count;
            }

            /// <summary>A field holding no value: null, or a JsValue holding undefined.</summary>
            private static bool Absent(object held) => held == null || held is JsValue any && any.Kind == JsKind.Undefined;

            /// <summary>A4: whether row <paramref name="index"/> equals <paramref name="obj"/> through the rows below it by content alone, sharing aside.</summary>
            private bool SameContent(int index, object obj) => Match(index, obj, new TablePairing { ContentOnly = true });

            private bool MatchValue(SnapshotValue value, object held, TablePairing pairing)
            {
                if (held is DataNode node && !node.IsObject && !node.IsArray && !node.IsSet)
                {
                    if (node.IsNull) return value.Kind == SnapshotValueKind.Null;
                    held = node.IsNumber ? (object)node.Number() : node.IsString ? (object)node.Text() : node.Bool();
                }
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
                    case Enum member: return value.Kind == SnapshotValueKind.String && value.Text == EnumText(member.GetType(), member);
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
                if (type == typeof(DataNode) && value.Kind != SnapshotValueKind.Ref && !value.IsNullish) return NodeValue(value);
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
                        if (plain.IsEnum)
                        {
                            object member = EnumOf(plain, value.Text);
                            if (member == null) throw Fail("\"" + value.Text + "\" is no member of " + plain.Name);
                            return member;
                        }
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
                // A listed table object is the Tables' own, of whatever class they hold it as.
                if (_listed != null && _codec._tables != null && _listed.ContainsKey(value.Row)) type = typeof(object);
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

            public SnapshotDoc Document(object root, string name)
            {
                if (name.Length > 0) Enter(name);
                _doc.Root = Encode(root, _codec._noContext, false).Row;
                return _doc;
            }

            // ---- the place being written, named as the Reader names one (`world.fighters[0].body`), for a failure ----

            /// <summary>
            /// One part of the place: a key, or (Key null) an index; a Map's entry as `&lt;i&gt;`. (Not named Step: gen-shape names its census
            /// classes apart from every C# type under Core, and the state has a Step.)
            /// </summary>
            private readonly struct PathPart
            {
                public readonly string Key;
                public readonly int Index;
                public readonly bool Entry;

                public PathPart(string key, int index, bool entry)
                {
                    Key = key;
                    Index = index;
                    Entry = entry;
                }
            }

            private readonly List<PathPart> _path = new List<PathPart>();

            private void Enter(string key) => _path.Add(new PathPart(key, 0, false));

            private void EnterAt(int index, bool entry) => _path.Add(new PathPart(null, index, entry));

            private void Leave() => _path.RemoveAt(_path.Count - 1);

            private string Path()
            {
                var sink = new TextSink(64);
                for (int i = 0; i < _path.Count; i++)
                {
                    PathPart part = _path[i];
                    if (part.Key == null)
                    {
                        sink.Append(part.Entry ? "<" + part.Index + ">" : "[" + part.Index + "]");
                        continue;
                    }
                    if (i > 0) sink.Append('.');
                    sink.Append(part.Key);
                }
                return sink.Text();
            }

            private InvalidOperationException Fail(string why) => new InvalidOperationException("snapshot: " + Path() + ": " + why);

            /// <summary>The type's binding; one Bind refuses (it names only the class and field) fails naming the place being written.</summary>
            private TypeBinding BindHere(Type type)
            {
                try { return _codec.Bind(type); }
                catch (InvalidOperationException e) { throw Fail(e.Message); }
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
                    case DataNode node: return EncodeNode(node);
                }
                Type type = value.GetType();
                if (type.IsEnum) return SnapshotValue.Of(EnumText(type, value));
                if (type.IsValueType)
                {
                    if (!IsNumeric(type)) throw Fail("cannot write a " + type.Name);
                    return SnapshotValue.Of(Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture));
                }
                if (_rowOf.TryGetValue(value, out int row)) return SnapshotValue.Ref(row);
                // simsnapshot.js:58-60: an object whose prototype is neither Object.prototype nor null is thrown on. The sim makes one kind:
                // a part of a man cut through the trunk (fighter.halves, physics.js:10074 `Object.create(defender)`, whose prototype's
                // constructor is Object): a Fighter with a Part here.
                if (value is Fighter half && half.Part != null)
                    throw Fail("an object of class Object in the world (simsnapshot.js:60: a part of a man cut through the trunk, physics.js:10074 Object.create(defender))");
                int index = _doc.Rows.Count;
                _rowOf[value] = index;
                _doc.Rows.Add(null);
                _objects.Add(value);
                _doc.Rows[index] = value is ProbeRecord probe ? ProbeRow(probe) : Row(value, type, context);
                return SnapshotValue.Ref(index);
            }

            /// <summary>Each row's object, by row (null for a row the codec writes itself: the `tables` list).</summary>
            private readonly List<object> _objects = new List<object>();

            /// <summary>
            /// The probe root: world, engine, memo, then `tables` (SnapshotTables.cs), the table objects those rows hold, `[row, path ...]`
            /// in row order, as probe/identity.mjs lists them.
            /// </summary>
            private SnapshotRow ProbeRow(ProbeRecord probe)
            {
                SnapshotRow row = ObjectRow(probe, typeof(ProbeRecord), null);
                var list = new SnapshotRow { Kind = SnapshotRowKind.Array };
                int written = _doc.Rows.Count;
                for (int i = 0; i < written; i++)
                {
                    object held = _objects[i];
                    string path = held == null || held is ProbeRecord ? null : _codec.TablePathOf(held);
                    if (path == null) continue;
                    list.Values.Add(SnapshotValue.Ref(i));
                    list.Values.Add(SnapshotValue.Of(path));
                }
                _doc.Rows.Add(list);
                _objects.Add(null);
                row.Keys.Add("tables");
                row.Values.Add(SnapshotValue.Ref(written));
                return row;
            }

            /// <summary>
            /// A data file's node as the JSON value it is (E4a: ARMOR_KINDS' pieces in cover.arms): a primitive as a value, an object, array
            /// or Set as a row of its members, written once per JS object (TableObjects.Canonical: the source's one object at two paths of
            /// the table is one row), listed in `tables` where the Tables hold it.
            /// </summary>
            private SnapshotValue EncodeNode(DataNode node)
            {
                if (node.IsNull) return SnapshotValue.Null;
                if (node.IsNumber) return SnapshotValue.Of(node.Number());
                if (node.IsString) return SnapshotValue.Of(node.Text());
                if (node.IsBool) return SnapshotValue.Of(node.Bool());
                node = _codec.CanonicalNode(node);
                if (_rowOf.TryGetValue(node, out int known)) return SnapshotValue.Ref(known);
                int index = _doc.Rows.Count;
                _rowOf[node] = index;
                _doc.Rows.Add(null);
                _objects.Add(node);
                var row = new SnapshotRow { Kind = node.IsObject ? SnapshotRowKind.Object : node.IsSet ? SnapshotRowKind.Set : SnapshotRowKind.Array };
                if (node.IsObject)
                {
                    row.Keys = new List<string>();
                    foreach (KeyValuePair<string, DataNode> member in node.Members) // js-for-of
                    {
                        row.Keys.Add(member.Key);
                        Enter(member.Key);
                        row.Values.Add(EncodeNode(member.Value));
                        Leave();
                    }
                }
                else
                {
                    for (int i = 0; i < node.Count; i++)
                    {
                        EnterAt(i, false);
                        row.Values.Add(EncodeNode(node.Items[i]));
                        Leave();
                    }
                }
                _doc.Rows[index] = row;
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
                    for (int i = 0; i < array.Length; i++)
                    {
                        EnterAt(i, false);
                        plain.Values.Add(Encode(array.GetValue(i), context, ElementUndefined(memory, i, context)));
                        Leave();
                    }
                    return plain;
                }
                if (value is IList list)
                {
                    var row = new SnapshotRow { Kind = SnapshotRowKind.Array };
                    for (int i = 0; i < list.Count; i++)
                    {
                        EnterAt(i, false);
                        row.Values.Add(Encode(list[i], context, ElementUndefined(memory, i, context)));
                        Leave();
                    }
                    return row;
                }
                if (IsGeneric(type, typeof(OrderedSet<>)))
                {
                    var row = new SnapshotRow { Kind = SnapshotRowKind.Set };
                    int at = 0;
                    foreach (object entry in (IEnumerable)value) // js-for-of
                    {
                        EnterAt(at, false);
                        row.Values.Add(Encode(entry, context, ElementUndefined(memory, at++, context)));
                        Leave();
                    }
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
                        if (objectRow) Enter((string)key);
                        else EnterAt(at, true);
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
                        Leave();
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
                        Enter(map.Keys[i]);
                        row.Values.Add(Encode(valueAt.Invoke(value, args), context, false));
                        Leave();
                    }
                    return row;
                }
                SnapshotRow written = value is TableRecord record ? RecordRow(record, type) : ObjectRow(value, type, memory);
                // (After its fields: a refused field below, a DataNode, names its own place first.)
                if (!BindHere(type).Makeable) throw Fail(Unmakeable(type));
                return written;
            }

            /// <summary>A table record (C6a's kinds): its own key list (Object.keys, as read or spread), each key's field, undefined where it holds undefined.</summary>
            private SnapshotRow RecordRow(TableRecord record, Type type)
            {
                TypeBinding binding = BindHere(type);
                var row = new SnapshotRow { Kind = SnapshotRowKind.Object, Keys = new List<string>() };
                for (int i = 0; i < record.Keys.Count; i++)
                {
                    string key = record.Keys[i];
                    if (!binding.ByKey.TryGetValue(key, out FieldBinding field)) throw Fail(type.Name + " has the key " + key + ", which no field binds");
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
                TypeBinding binding = BindHere(type);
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
                if (value is IJsKeyLogged logged && logged.KeyLog != null) return LoggedRow(row, value, binding, logged.KeyLog);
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

            /// <summary>
            /// E4b: an object with a key log: its keys in the log's order, a nullish one undefined where the log says so (a key logged undefined
            /// that now holds a value was given it without a log entry: from now on its null is the null C# set, as for a loaded object
            /// before E4b); then every key C# gave a value without logging it, in the census' order (JS takes a new key last).
            /// </summary>
            private SnapshotRow LoggedRow(SnapshotRow row, object value, TypeBinding binding, JsKeyLog log)
            {
                var written = new OrderedSet<string>();
                for (int i = 0; i < log.Count; i++)
                {
                    string key = log.KeyAt(i);
                    if (!binding.ByKey.TryGetValue(key, out FieldBinding field)) throw Fail(binding.Type.Name + "'s key log has the key " + key + ", which no field binds");
                    written.Add(key);
                    object held = field.Field.GetValue(value);
                    bool undefined = log.UndefinedAt(i);
                    if (undefined && !Nullish(held))
                    {
                        log.Assigned(i);
                        undefined = false;
                    }
                    Put(row, field, held, undefined);
                }
                List<FieldBinding> fields = binding.Fields;
                for (int i = 0; i < fields.Count; i++)
                {
                    FieldBinding field = fields[i];
                    if (written.Contains(field.Key)) continue;
                    object held = field.Field.GetValue(value);
                    if (held == null || held is JsValue any && any.Kind == JsKind.Undefined) continue;
                    string unlogged = binding.Type.Name + "." + field.Key + (Nullish(held) ? " (null)" : "");
                    _codec.ValuedUnlogged[unlogged] = (_codec.ValuedUnlogged.TryGetValue(unlogged, out int times) ? times : 0) + 1;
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
                string kind = binding.Discriminator == null ? "" : binding.Discriminator.Field.GetValue(value) as string;
                if (kind == null || !binding.Orders.TryGetValue(kind, out List<KeyOrder> orders)) return false;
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
                Enter(field.Key);
                row.Values.Add(Encode(held, field, undefined));
                Leave();
            }
        }
    }
}
