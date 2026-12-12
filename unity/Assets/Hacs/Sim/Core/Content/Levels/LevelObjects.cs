// The level modules' objects (slice B3-T): what a level world holds by reference of levelmode/awareness.js, levelmode/presets.js and the nine
// levelmode/stages/ modules, and the stage definitions the level code reads, made once per Tables from their data (StagesTables.g.cs,
// gen-stages.mjs: the live modules' exports as one snapshot, what they share kept shared).
//
// Each object is made as the engine's class of the place a world holds it at, so the codec binds a record's row listed at its path to it (the
// place's class: Engine/SnapshotCodec.cs Make, `type.IsInstanceOfType(table)`; the row checked equal to it through every row below, with the
// sharing the same: BindListed):
//   0. the objects that are another identity module's (StagesTables.Foreign: pyongyang-night.js's town weather holds places/pyongyang.js's fog
//      and mist, its town section's terrain the heights of the place's floor) are that module's own, as the Tables hold it (HacsPack: the
//      places'), each checked equal to its row; with no such module given, a copy made here (OwnCopies), which a world's record would find
//      lacking the source's sharing;
//   1. the census' places (StagesTables.Places, census-byref.json), the deepest first: each object a corpus world holds where its holder's
//      place does not lead (world.stage.level.waters[].size, a decor water's size), and each outermost one, as the class its places declare
//      (World's fields walked by their snapshot keys, World.Fields.g.cs: `world.stage.def` is a Def; a JsValue place takes any; two classes,
//      a failure), and everything below it by its class's fields;
//   2. the exports typed as a place they are not held at (StagesTables.TypedAs: AWARE as world.stage.aware.config), tried: where a key of it has
//      no field, it is left to 3 and the reason kept (Untyped);
//   3. the rest as the codec makes a row no class types (Reader.MakeObject and MakeArray with `object`): an object an OrderedMap<string, JsValue>
//      in its key order, an array a List<JsValue>. The exports made so (no place of 1 or 2 reaches them: the builders' inputs, DN_CAVE,
//      NIGHT_ROUTE, ..., which a world never holds, and LEVEL_PRESETS, STAGES) are listed (UntypedExports; LevelTablesTests names them).
// The rules of a value are the codec's own (Reader.Value, Any, MakeObject, MakeArray): a JsValue field's object is its [JsAny] class (the first
// that takes the row's kind) or untyped, and below it untyped; an array's elements and a map's values take the field's [JsAny]; a key no field
// binds, a kind the declared type cannot hold, or a row met again where another class is declared, is a failure, named with its path. A failure
// leaves the object untyped and is listed (Failures); LevelTablesTests holds the list empty.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    /// <summary>The level modules' objects, made from <see cref="StagesTables"/> (see the file's head).</summary>
    public sealed class LevelObjects
    {
        private readonly SnapshotDoc _doc;
        private readonly object[] _made;
        /// <summary>Each module's row (an object of its exports), by file.</summary>
        private readonly OrderedMap<string, SnapshotRow> _modules = new OrderedMap<string, SnapshotRow>();
        private readonly OrderedMap<Type, OrderedMap<string, FieldInfo>> _fields = new OrderedMap<Type, OrderedMap<string, FieldInfo>>();
        /// <summary>While a TypedAs export is tried: the rows made since, cleared again if it fails.</summary>
        private List<int> _trial;

        /// <summary>What could not be made as its place's class, each with why (none, LevelTablesTests holds).</summary>
        public readonly List<string> Failures = new List<string>();

        /// <summary>The exports StagesTables.TypedAs tried and could not type, each with why (kept untyped).</summary>
        public readonly List<string> Untyped = new List<string>();

        /// <summary>
        /// The object exports no census place nor TypedAs reaches (`<module>:<EXPORT>`, in the modules' order), made as step 3 of the file's
        /// head makes them: an OrderedMap&lt;string, JsValue&gt; or a List&lt;JsValue&gt; (what is below them a census class where a place reaches it).
        /// </summary>
        public readonly List<string> UntypedExports = new List<string>();

        /// <summary>The StagesTables.Foreign objects taken from their module (`<level path> = <module's path>`), in its order.</summary>
        public readonly List<string> FromTheirModules = new List<string>();

        /// <summary>The StagesTables.Foreign objects made here, no module given holding them (`<level path> = <module's path>: why`).</summary>
        public readonly List<string> OwnCopies = new List<string>();

        /// <summary>
        /// The modules' objects from the generated data, made anew each call: a pack's tables are built by its Load and live on the Tables, never
        /// in a static (EngineArchitectureTests.EveryTypeIsEngineOrContent_AndContentHoldsNoStaticState), so HacsPack makes one per Tables and
        /// LevelTables' lookups read the Tables' own (a load of their own only for Tables without the pack). With no other module given, the
        /// objects that are another module's are copies made here (<see cref="OwnCopies"/>).
        /// </summary>
        public static LevelObjects Load() => Load(null);

        /// <summary>
        /// As <see cref="Load()"/>, the objects that are another identity module's taken from <paramref name="moduleOf"/>(file): the holder the
        /// Tables hold for that module (HacsPack: the places'), walked as the codec walks a path (an export's field, then a field by its snapshot
        /// key, a string-keyed map's entry, an element).
        /// </summary>
        public static LevelObjects Load(Func<string, object> moduleOf) =>
            new LevelObjects(StagesTables.Doc, StagesTables.Places, StagesTables.TypedAs, StagesTables.Foreign, moduleOf);

        internal LevelObjects(string doc, string places, string typedAs, string foreign, Func<string, object> moduleOf)
        {
            _doc = SnapshotDoc.Parse(doc);
            _made = new object[_doc.Rows.Count];
            SnapshotRow root = _doc.Rows[_doc.Root];
            for (int i = 0; i < root.Keys.Count; i++) _modules[root.Keys[i]] = _doc.Rows[root.Values[i].Row];
            foreach (string line in Lines(foreign)) // js-for-of
            {
                string[] parts = line.Split('\t');
                string why = TakeForeign(parts[0], parts[1], moduleOf);
                if (why != null) OwnCopies.Add(parts[0] + " = " + parts[1] + ": " + why);
            }
            foreach (string line in Lines(places)) // js-for-of
            {
                string[] parts = line.Split('\t');
                string why = Try(parts[0], parts);
                if (why != null) Failures.Add(parts[0] + " at " + parts[1] + ": " + why);
            }
            foreach (string line in Lines(typedAs)) // js-for-of
            {
                string[] parts = line.Split('\t');
                string why = Try(parts[0], parts);
                if (why != null) Untyped.Add(parts[0] + " as " + parts[1] + ": " + why);
            }
            foreach (KeyValuePair<string, SnapshotRow> module in _modules) // js-for-of
                for (int i = 0; i < module.Value.Keys.Count; i++)
                    if (module.Value.Values[i].Kind == SnapshotValueKind.Ref && _made[module.Value.Values[i].Row] == null) UntypedExports.Add(module.Key + ":" + module.Value.Keys[i]);
            // (A failure is listed, never thrown: HACS's pack makes these at every Tables load, and every test of the pack's Tables would fail.)
            foreach (KeyValuePair<string, SnapshotRow> module in _modules) // js-for-of
                for (int i = 0; i < module.Value.Keys.Count; i++)
                {
                    if (module.Value.Values[i].Kind != SnapshotValueKind.Ref) continue;
                    string why = MakeUntyped(module.Value.Values[i].Row);
                    if (why != null) Failures.Add(module.Key + ":" + module.Value.Keys[i] + ": " + why);
                }
        }

        // ---- step 0: another module's objects -------------------------------------------------------------------------------------------

        /// <summary>
        /// The object at <paramref name="levelPath"/> taken from its module's holder, at <paramref name="path"/>: null where taken (or where it
        /// differs from its row, a failure, listed), else why it is made here.
        /// </summary>
        private string TakeForeign(string levelPath, string path, Func<string, object> moduleOf)
        {
            string file = path.Substring(0, path.IndexOf(':'));
            if (moduleOf == null) return "no module given";
            object holder = moduleOf(file);
            if (holder == null || holder is NoTableYet) return "no holder of " + file + " given";
            object own = WalkHolder(holder, path);
            if (own == null) return file + "'s holder (" + holder.GetType().Name + ") holds nothing there";
            try
            {
                SnapshotValue value = ValueAt(levelPath);
                if (value.Kind != SnapshotValueKind.Ref) throw new InvalidOperationException("not an object");
                string differs = Differs(value.Row, own);
                if (differs != null) throw new InvalidOperationException(differs);
                Keep(value.Row, own);
                FromTheirModules.Add(levelPath + " = " + path);
            }
            catch (InvalidOperationException e)
            {
                Failures.Add(levelPath + " = " + path + ": " + e.Message);
            }
            return null;
        }

        /// <summary>
        /// The object a module's holder holds at <paramref name="path"/> (`<module>.js:<EXPORT>.key[0]...`), walked as the codec walks a table
        /// path (Engine/SnapshotTables.cs Resolve, Member): the export's field (gen-tables-lib.mjs `camel`), then a DataNode's member, a string-keyed
        /// map's entry, a plain class's field by its snapshot key ([Js]'s, else the name with a small first letter; [NotInSnapshot] left out),
        /// an element of an array or a list; a JsValue its object. Null where it holds none.
        /// </summary>
        private static object WalkHolder(object holder, string path)
        {
            List<string> steps = Steps(path.Substring(path.IndexOf(':') + 1), false);
            FieldInfo export = holder.GetType().GetField(FieldOfExport(steps[0]), BindingFlags.Public | BindingFlags.Instance);
            object at = export == null ? null : Unwrap(export.GetValue(holder));
            for (int s = 1; s < steps.Count && at != null; s++)
            {
                string step = steps[s];
                if (step[0] == '[')
                {
                    int index = int.Parse(step.Substring(1, step.Length - 2), System.Globalization.CultureInfo.InvariantCulture);
                    if (at is DataNode items) at = items.IsArray && index < items.Count ? items[index] : null;
                    else if (at is IList list) at = index < list.Count ? Unwrap(list[index]) : null;
                    else at = null;
                    continue;
                }
                Type type = at.GetType();
                if (at is DataNode node) at = node.IsObject && node.Has(step) ? node[step] : null;
                else if (IsGeneric(type, typeof(OrderedMap<,>)) && type.GetGenericArguments()[0] == typeof(string))
                {
                    var args = new object[] { step, null };
                    at = (bool)type.GetMethod("TryGetValue").Invoke(at, args) ? Unwrap(args[1]) : null;
                }
                else if (at is IEnumerable) at = null;
                else at = Unwrap(KeyField(type, step)?.GetValue(at));
            }
            return at;
        }

        /// <summary>A class's field that binds <paramref name="key"/> in a snapshot (SnapshotTables.cs KeyFields' rule), or null.</summary>
        private static FieldInfo KeyField(Type type, string key)
        {
            var fields = new List<FieldInfo>(type.GetFields(BindingFlags.Public | BindingFlags.Instance));
            Js.StableSort(fields, (a, b) => a.MetadataToken - b.MetadataToken);
            foreach (FieldInfo field in fields) // js-for-of
            {
                if (field.IsDefined(typeof(NotInSnapshotAttribute), false)) continue;
                var js = (JsAttribute)field.GetCustomAttribute(typeof(JsAttribute), false);
                if ((js != null && js.Key != null ? js.Key : char.ToLowerInvariant(field.Name[0]) + field.Name.Substring(1)) == key) return field;
            }
            return null;
        }

        private static object Unwrap(object value) => value is JsValue any ? (any.Kind == JsKind.Object ? any.Object : null) : value;

        /// <summary>gen-tables-lib.mjs `camel` (SnapshotTables.cs FieldOfExport): PYONGYANG_PLACE -> PyongyangPlace, testVault -> Testvault.</summary>
        private static string FieldOfExport(string export)
        {
            string lower = export.ToLowerInvariant();
            var field = new char[lower.Length];
            int length = 0;
            for (int i = 0; i < lower.Length; i++)
            {
                if (lower[i] == '_' && i + 1 < lower.Length) field[length++] = char.ToUpperInvariant(lower[++i]);
                else field[length++] = i == 0 ? char.ToUpperInvariant(lower[i]) : lower[i];
            }
            return new string(field, 0, length);
        }

        /// <summary>
        /// Why another module's object is not row <paramref name="row"/>'s value, or null: the level data holds only arrays of numbers of
        /// another module (the town weather's fog and mist, the floor's heights), each checked number for number; any other is refused.
        /// </summary>
        private string Differs(int row, object own)
        {
            SnapshotRow data = _doc.Rows[row];
            if (!(own is double[] numbers)) return "a " + NameOf(own.GetType()) + " (LevelObjects takes another module's arrays of numbers only)";
            if (data.Kind != SnapshotRowKind.Array || data.Values.Count != numbers.Length) return "the module's " + numbers.Length + " numbers where the row is a " + data.Kind + " of " + data.Values.Count;
            for (int i = 0; i < numbers.Length; i++)
                if (data.Values[i].Kind != SnapshotValueKind.Number || !data.Values[i].Number.Equals(numbers[i])) return "differs at [" + i + "]";
            return null;
        }

        private string MakeUntyped(int row)
        {
            try
            {
                Make(row, typeof(object), null);
                return null;
            }
            catch (InvalidOperationException e)
            {
                return e.Message;
            }
        }

        private static string[] Lines(string text) => text.Length == 0 ? new string[0] : text.Split('\n');

        /// <summary>The object at <paramref name="path"/> made as <paramref name="place"/>'s class; where it cannot be, every row the try made is undone and why is returned.</summary>
        private string Try(string path, string[] places)
        {
            _trial = new List<int>();
            try
            {
                Place(path, places);
                return null;
            }
            catch (InvalidOperationException e)
            {
                for (int i = 0; i < _trial.Count; i++) _made[_trial[i]] = null;
                return e.Message;
            }
            finally
            {
                _trial = null;
            }
        }

        // ---- the exports ------------------------------------------------------------------------------------------------------------

        private SnapshotValue ValueOf(string module, string export)
        {
            if (!_modules.TryGetValue(module, out SnapshotRow row)) throw new ArgumentException("no module " + module + " in the level data");
            int at = row.Keys.IndexOf(export);
            if (at < 0) throw new ArgumentException(module + " exports no data " + export);
            return row.Values[at];
        }

        /// <summary>An export that is an object or an array: its object (a class of the census, or untyped: see the file's head).</summary>
        public object Export(string module, string export)
        {
            SnapshotValue value = ValueOf(module, export);
            if (value.Kind != SnapshotValueKind.Ref) throw new ArgumentException(module + " " + export + " is no object");
            return _made[value.Row];
        }

        /// <summary>Any export: its object (as <see cref="Export"/>), or its number, string or boolean, boxed.</summary>
        public object Value(string module, string export)
        {
            SnapshotValue value = ValueOf(module, export);
            switch (value.Kind)
            {
                case SnapshotValueKind.Ref: return _made[value.Row];
                case SnapshotValueKind.Number: return value.Number;
                case SnapshotValueKind.String: return value.Text;
                case SnapshotValueKind.Bool: return value.Row != 0;
                default: throw new ArgumentException(module + " " + export + " is a " + value.Kind);
            }
        }

        /// <summary>How many exports the data holds, over every module.</summary>
        public int ExportCount
        {
            get
            {
                int count = 0;
                foreach (KeyValuePair<string, SnapshotRow> module in _modules) count += module.Value.Keys.Count; // js-for-of
                return count;
            }
        }

        /// <summary>An export that is a number.</summary>
        public double Number(string module, string export)
        {
            SnapshotValue value = ValueOf(module, export);
            if (value.Kind != SnapshotValueKind.Number) throw new ArgumentException(module + " " + export + " is no number");
            return value.Number;
        }

        /// <summary>An export that is a string.</summary>
        public string Text(string module, string export)
        {
            SnapshotValue value = ValueOf(module, export);
            if (value.Kind != SnapshotValueKind.String) throw new ArgumentException(module + " " + export + " is no string");
            return value.Text;
        }

        /// <summary>An export that is a boolean.</summary>
        public bool Flag(string module, string export)
        {
            SnapshotValue value = ValueOf(module, export);
            if (value.Kind != SnapshotValueKind.Bool) throw new ArgumentException(module + " " + export + " is no boolean");
            return value.Row != 0;
        }

        // ---- a place ------------------------------------------------------------------------------------------------------------------

        /// <summary>The value at <paramref name="path"/> (`<module>.js:<EXPORT>.key[0]...`) in the level data.</summary>
        private SnapshotValue ValueAt(string path)
        {
            int colon = path.IndexOf(':');
            string module = path.Substring(0, colon);
            List<string> steps = Steps(path.Substring(colon + 1), false);
            SnapshotValue value = ValueOf(module, steps[0]);
            for (int s = 1; s < steps.Count; s++)
            {
                if (value.Kind != SnapshotValueKind.Ref) throw new InvalidOperationException(path + ": a value where an object is walked");
                SnapshotRow row = _doc.Rows[value.Row];
                string step = steps[s];
                if (step[0] == '[')
                {
                    int index = int.Parse(step.Substring(1, step.Length - 2), System.Globalization.CultureInfo.InvariantCulture);
                    if (row.Kind != SnapshotRowKind.Array || index >= row.Values.Count) throw new InvalidOperationException(path + ": no element " + step);
                    value = row.Values[index];
                }
                else
                {
                    int key = row.Kind == SnapshotRowKind.Object ? row.Keys.IndexOf(step) : -1;
                    if (key < 0) throw new InvalidOperationException(path + ": no key " + step);
                    value = row.Values[key];
                }
            }
            return value;
        }

        /// <summary>The object at <paramref name="path"/> (`<module>.js:<EXPORT>.key[0]...`) made as the class of <paramref name="place"/>.</summary>
        private void Place(string path, string[] places)
        {
            SnapshotValue value = ValueAt(path);
            if (value.Kind != SnapshotValueKind.Ref) throw new InvalidOperationException(path + ": not an object");
            // Its class: the one its places declare (a JsValue place takes any); two, it cannot be both (E2), a failure.
            Type type = typeof(JsValue);
            Type[] hints = null;
            string at = null;
            for (int p = 1; p < places.Length; p++)
            {
                (Type declared, Type[] declaredHints) = TypeAt(places[p]);
                if (declared == typeof(JsValue))
                {
                    if (at == null) hints ??= declaredHints;
                    continue;
                }
                if (at != null && declared != type) throw new InvalidOperationException(path + " is held as a " + NameOf(type) + " at " + at + " and as a " + NameOf(declared) + " at " + places[p]);
                if (at == null)
                {
                    type = declared;
                    hints = declaredHints;
                    at = places[p];
                }
            }
            if (type == typeof(JsValue)) Any(value, hints, path);
            else Make(value.Row, type, hints, path);
        }

        /// <summary>A path's steps after its export: `.key` as `key`, `[0]` as `[0]`, `[]` and `<>` kept (a place's).</summary>
        private static List<string> Steps(string path, bool place)
        {
            var steps = new List<string>();
            int start = 0;
            for (int i = 0; i <= path.Length; i++)
            {
                bool end = i == path.Length;
                char c = end ? '\0' : path[i];
                if (!end && c != '.' && c != '[' && c != '<') continue;
                if (i > start) steps.Add(path.Substring(start, i - start));
                if (end) break;
                if (c == '.') start = i + 1;
                else
                {
                    int close = path.IndexOf(c == '[' ? ']' : '>', i);
                    steps.Add(path.Substring(i, close - i + 1));
                    start = close + 1;
                    i = close;
                    if (start < path.Length && path[start] == '.') { start++; i++; }
                }
            }
            return steps;
        }

        /// <summary>
        /// The class a world's place holds (`world.stage.def.sections[].spawns[]`), walked from World by the snapshot's rules: a field by its key, a
        /// list's or an array's element (`[]`), a map's value (`<>`), a JsValue's object its [JsAny] class or untyped (an OrderedMap<string, JsValue>).
        /// JsValue with its [JsAny] classes where the place is a JsValue field's.
        /// </summary>
        public (Type Type, Type[] Hints) TypeAt(string place)
        {
            if (!place.StartsWith("world", StringComparison.Ordinal)) throw new InvalidOperationException(place + ": not a world's place");
            Type type = typeof(World);
            Type[] hints = null;
            foreach (string step in Steps(place.Substring("world".Length), true)) // js-for-of
            {
                // A JsValue's own object or array is its [JsAny] class or untyped, made with no hints below it (Reader.Any: `_noContext`); a list's
                // elements and a map's values take the hints of the field that holds them (Reader.MakeArray, MakeObject: `context`).
                if (step == "[]")
                {
                    if (type == typeof(JsValue))
                    {
                        type = ArrayHint(hints) ?? typeof(List<JsValue>);
                        hints = null;
                    }
                    if (type.IsArray) type = type.GetElementType();
                    else if (IsGeneric(type, typeof(List<>))) type = type.GetGenericArguments()[0];
                    else throw new InvalidOperationException(place + ": `[]` on a " + type.Name);
                    continue;
                }
                if (type == typeof(JsValue))
                {
                    type = step == "<>" ? typeof(OrderedMap<string, JsValue>) : ObjectHint(hints) ?? typeof(OrderedMap<string, JsValue>);
                    hints = null;
                }
                if (IsGeneric(type, typeof(OrderedMap<,>)))
                {
                    type = type.GetGenericArguments()[1];
                    continue;
                }
                if (step == "<>") throw new InvalidOperationException(place + ": `<>` on a " + type.Name);
                if (!FieldsOf(type).TryGetValue(step, out FieldInfo field)) throw new InvalidOperationException(place + ": no field of " + type.Name + " binds " + step);
                type = Nullable.GetUnderlyingType(field.FieldType) ?? field.FieldType;
                hints = ((JsAnyAttribute)field.GetCustomAttribute(typeof(JsAnyAttribute), false))?.Types;
            }
            return (type, hints);
        }

        // ---- making (SnapshotCodec.Reader's rules) ---------------------------------------------------------------------------------------

        /// <summary>A class's fields by the key each binds in a snapshot (SnapshotCodec.Bind: [Js]'s key, else the name with a small first letter).</summary>
        private OrderedMap<string, FieldInfo> FieldsOf(Type type)
        {
            if (_fields.TryGetValue(type, out OrderedMap<string, FieldInfo> known)) return known;
            var byKey = new OrderedMap<string, FieldInfo>();
            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance)) // js-for-of
            {
                if (field.IsDefined(typeof(NotInSnapshotAttribute), false)) continue;
                if (field.GetCustomAttribute(typeof(LivesAttribute), false) is LivesAttribute lives && lives.Lifetime == Lifetime.Scratch) continue;
                var js = (JsAttribute)field.GetCustomAttribute(typeof(JsAttribute), false);
                byKey[js != null && js.Key != null ? js.Key : char.ToLowerInvariant(field.Name[0]) + field.Name.Substring(1)] = field;
            }
            _fields[type] = byKey;
            return byKey;
        }

        private static bool IsGeneric(Type type, Type definition) => type.IsGenericType && type.GetGenericTypeDefinition() == definition;

        /// <summary>A type as C# writes it (List&lt;double[]&gt;), for a failure.</summary>
        private static string NameOf(Type type)
        {
            if (!type.IsGenericType) return type.Name;
            string name = type.Name.Substring(0, type.Name.IndexOf('`'));
            var args = new List<string>();
            foreach (Type arg in type.GetGenericArguments()) args.Add(NameOf(arg)); // js-for-of
            return name + "<" + string.Join(", ", args) + ">";
        }

        private static Type ObjectHint(Type[] hints)
        {
            if (hints == null) return null;
            for (int i = 0; i < hints.Length; i++)
                if (!hints[i].IsArray && !IsGeneric(hints[i], typeof(List<>)) && !IsGeneric(hints[i], typeof(OrderedMap<,>)) && !IsGeneric(hints[i], typeof(OrderedSet<>))) return hints[i];
            return null;
        }

        private static Type ArrayHint(Type[] hints)
        {
            if (hints == null) return null;
            for (int i = 0; i < hints.Length; i++) if (hints[i].IsArray || IsGeneric(hints[i], typeof(List<>))) return hints[i];
            return null;
        }

        private object Keep(int index, object made)
        {
            _made[index] = made;
            _trial?.Add(index);
            return made;
        }

        /// <summary>Row <paramref name="index"/> as <paramref name="type"/> (`object`: untyped), made once: met again, the same object.</summary>
        private object Make(int index, Type type, Type[] hints, string path = null)
        {
            object made = _made[index];
            if (made != null)
            {
                if (type != typeof(object) && !type.IsInstanceOfType(made)) throw new InvalidOperationException((path ?? "row " + index) + " is a " + NameOf(made.GetType()) + " where it was first met and a " + NameOf(type) + " here");
                return made;
            }
            SnapshotRow row = _doc.Rows[index];
            if (row.Kind == SnapshotRowKind.Array) return MakeArray(index, row, type, hints);
            if (row.Kind == SnapshotRowKind.Object) return MakeObject(index, row, type, hints);
            throw new InvalidOperationException("row " + index + ": a " + row.Kind + " row (the level data holds plain objects and arrays only)");
        }

        private object MakeArray(int index, SnapshotRow row, Type type, Type[] hints)
        {
            if (type == typeof(object)) type = typeof(List<JsValue>);
            List<SnapshotValue> values = row.Values;
            if (type.IsArray)
            {
                Type element = type.GetElementType();
                if (element.IsPrimitive && element != typeof(double) && element != typeof(bool)) throw new InvalidOperationException("a plain array where a typed array (" + NameOf(type) + ") is declared");
                var array = Array.CreateInstance(element, values.Count);
                Keep(index, array);
                for (int i = 0; i < values.Count; i++) array.SetValue(Value(values[i], element, hints), i);
                return array;
            }
            if (!IsGeneric(type, typeof(List<>))) throw new InvalidOperationException("an array where a " + NameOf(type) + " is declared");
            Type item = type.GetGenericArguments()[0];
            var list = (IList)Activator.CreateInstance(type, values.Count);
            Keep(index, list);
            for (int i = 0; i < values.Count; i++) list.Add(Value(values[i], item, hints));
            return list;
        }

        private object MakeObject(int index, SnapshotRow row, Type type, Type[] hints)
        {
            if (type == typeof(object)) type = typeof(OrderedMap<string, JsValue>);
            if (IsGeneric(type, typeof(OrderedMap<,>)))
            {
                Type[] kv = type.GetGenericArguments();
                if (kv[0] != typeof(string)) throw new InvalidOperationException("an object where a Map keyed by " + kv[0].Name + " is declared");
                object map = Activator.CreateInstance(type, new object[] { true }); // an object's key order
                PropertyInfo item = type.GetProperty("Item");
                Keep(index, map);
                var key = new object[1];
                for (int i = 0; i < row.Keys.Count; i++)
                {
                    key[0] = row.Keys[i];
                    item.SetValue(map, Value(row.Values[i], kv[1], hints), key);
                }
                return map;
            }
            if (type.IsInterface || type.IsAbstract || type.IsValueType || type.IsArray || type == typeof(string) || typeof(IEnumerable).IsAssignableFrom(type))
                throw new InvalidOperationException("an object where a " + type.Name + " is declared");
            if (typeof(TableRecord).IsAssignableFrom(type)) throw new InvalidOperationException("an object where the table record " + type.Name + " is declared (the level data holds none)");
            if (type.GetConstructor(Type.EmptyTypes) == null) throw new InvalidOperationException(type.Name + " has no parameterless constructor");
            OrderedMap<string, FieldInfo> fields = FieldsOf(type);
            for (int i = 0; i < row.Keys.Count; i++)
                if (!fields.ContainsKey(row.Keys[i])) throw new InvalidOperationException("no field of " + type.Name + " binds the key " + row.Keys[i]);
            object obj = Keep(index, Activator.CreateInstance(type));
            List<bool> undefined = null;
            for (int i = 0; i < row.Keys.Count; i++)
            {
                FieldInfo field = fields[row.Keys[i]];
                field.SetValue(obj, Value(row.Values[i], field.FieldType, ((JsAnyAttribute)field.GetCustomAttribute(typeof(JsAnyAttribute), false))?.Types));
                // (SnapshotCodec.Reader.Remember: which keys held undefined, the list made at the first.)
                if (row.Values[i].Kind == SnapshotValueKind.Undefined && undefined == null) undefined = new List<bool>();
                if (undefined != null)
                {
                    while (undefined.Count < i) undefined.Add(false);
                    undefined.Add(row.Values[i].Kind == SnapshotValueKind.Undefined);
                }
            }
            if (obj is IJsKeyLogged logged) logged.KeyLog = JsKeyLog.FromRow(row.Keys, undefined);
            return obj;
        }

        private object Value(SnapshotValue value, Type type, Type[] hints)
        {
            if (type == typeof(JsValue)) return Any(value, hints, null);
            Type nullable = Nullable.GetUnderlyingType(type);
            Type plain = nullable ?? type;
            switch (value.Kind)
            {
                case SnapshotValueKind.Null:
                case SnapshotValueKind.Undefined:
                    if (type.IsValueType && nullable == null) throw new InvalidOperationException("a nullish value where a " + NameOf(type) + " is declared");
                    return null;
                case SnapshotValueKind.Bool:
                    if (plain != typeof(bool)) throw new InvalidOperationException("a boolean where a " + type.Name + " is declared");
                    return value.Row != 0;
                case SnapshotValueKind.String:
                    if (type != typeof(string)) throw new InvalidOperationException("a string where a " + type.Name + " is declared");
                    return value.Text;
                case SnapshotValueKind.Function:
                    throw new InvalidOperationException("a function in the level data");
                case SnapshotValueKind.Number:
                    if (plain != typeof(double)) throw new InvalidOperationException("a number where a " + type.Name + " is declared");
                    return value.Number;
                default:
                    return Make(value.Row, type, hints);
            }
        }

        /// <summary>A JsValue (SnapshotCodec.Reader.Any): an object row its first object [JsAny] class, an array row its first array one, else untyped.</summary>
        private JsValue Any(SnapshotValue value, Type[] hints, string path)
        {
            switch (value.Kind)
            {
                case SnapshotValueKind.Null: return JsValue.Null;
                case SnapshotValueKind.Undefined: return JsValue.Undefined;
                case SnapshotValueKind.Bool: return JsValue.Of(value.Row != 0);
                case SnapshotValueKind.String: return JsValue.Of(value.Text);
                case SnapshotValueKind.Number: return JsValue.Of(value.Number);
                case SnapshotValueKind.Function: throw new InvalidOperationException("a function in the level data");
            }
            // Every row here is a table object, which a record lists: the codec takes a listed row at a JsValue as the Tables' own object, of
            // whatever class (Reader.Any: `type = typeof(object)`). So here: a row already made is that object.
            if (_made[value.Row] != null) return JsValue.OfObject(_made[value.Row]);
            SnapshotRow row = _doc.Rows[value.Row];
            Type type = row.Kind == SnapshotRowKind.Array ? ArrayHint(hints) ?? typeof(List<JsValue>) : ObjectHint(hints) ?? typeof(object);
            return JsValue.OfObject(Make(value.Row, type, null, path));
        }
    }
}
