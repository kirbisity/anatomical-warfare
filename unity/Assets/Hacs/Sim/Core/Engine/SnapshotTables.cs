// The snapshot codec's view of the Tables (slices E1, E2): a row that IS a table object (WEAPONS.longsword, OUTFITS.plate.gaps ...) loads as that
// object, by reference, so the identity the source compares (`weapon.spec === WEAPONS[kind]`, polegrip.js:34 `weapon.spec !== weapon.gripSpec`, the
// identity memos' keys) holds after a load; a row that is not one (a derived spec, `{ ...spec, ...own }`, gearTraits' `{ ...NO_PROTECTION,
// ...spec.protection }`, an animal's copied build) loads as a new object of its class, even where it equals a table object key for key.
//
// Which rows are table objects is the live run's answer, recorded (E2): a probe record's root carries `tables`, `[row, path, row, path ...]`
// (unity/Tools~/probe/identity.mjs), every row that is (===) an object of the modules' exported tables, with its path, `<module>.js:<EXPORT>`
// then `.key` and `[index]` (the first path a walk of the tables meets it at). The codec binds exactly those rows, by path: the path is resolved
// in these Tables, the object checked to fit the place and to equal the row through every row below it (a table the run changed would fail
// loudly), and every row below it must be listed as the object at its own path. The record says nothing of a row it does not list: that row is
// a new object. A save of a probe record lists the table objects it writes again (the path each was loaded at; one C# put there since, the
// path a walk of these Tables meets it at first, which resolves to it: JS's choice among two paths to one object can differ).
//
// DATA NODES (E4a): a module the Tables hold as its data file's nodes (armourkinds.js: ArmourKinds.Node, read by armPieceOf as it is) is walked
// node by node, an object or array node a table object at its path. The data file has no sharing where the JS module does (ARMOR_KINDS'
// pieces share MAIL, SPLINTED_STEEL ...: one JS object at many paths, a node at each), so TableAliases.g.cs (gen-tablealiases.mjs, from
// identity.mjs tableAliases) groups the paths of one JS object: every node of a group is the group's first (Canonical), which the writer
// keys its row by, so the rows JS shares are shared in a save as well. A loaded node is the node at its path, read by content (a C#
// DataNode tree is never compared by reference).
//
// MODULES (E4b part 2): the engine's own (EngineModules: E2's seven, armourkinds, and a mount's robotdogs, horses and physics/mounted), then a
// game's pack's, which the pack registers with the Tables at Load (Tables.Pack.cs ITablesPack: HACS's registers scenarios.js), walked in that
// order as probe/identity.mjs TABLE_MODULES walks the JS; the engine names no module of the pack.
//
// FALLBACK, only for a record without the list (the source's own world.json, simsnapshot.js format, which has no room for one): a row is bound
// where it is the table object key for key and value for value through every row below it, with the sharing the same, the first such in the
// tables' order that no other row holds, and never a mutable record's (body inputs). That is a guess, wrong where a derived row equals a table
// object (PARITY E1's known limit: it can take a table object from the row that really is it), and O(rows x candidates of the row's type).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Engine
{
    /// <summary>The Tables' objects: by path (both ways) for the recorded list, by C# type for the fallback (built once per codec, when first needed).</summary>
    internal sealed class TableObjects
    {
        private readonly Tables _tables;
        private OrderedMap<Type, List<object>> _byType;
        private OrderedMap<object, string> _pathOf;
        private readonly OrderedMap<string, object> _resolved = new OrderedMap<string, object>();

        public TableObjects(Tables tables) { _tables = tables; }

        /// <summary>
        /// The engine's own modules of probe/identity.mjs TABLE_MODULES, in its order: the source file and the Tables member holding its tables.
        /// TABLE_MODULES lists them first, then the pack's (E4b part 2: Tables.PackModules, as the pack registered them).
        /// </summary>
        private object[] EngineModules() => new object[]
        {
            "weapons.js", _tables.Weapons, "loadout.js", _tables.Loadout, "outfits.js", _tables.Outfits, "body.js", _tables.Body,
            "pose.js", _tables.Pose, "outfitsets.js", _tables.OutfitSets, "peoples.js", _tables.Peoples,
            "armourkinds.js", _tables.LeafBody?.ArmorKinds == null ? null : new ArmourKindsModule(_tables.LeafBody.ArmorKinds.Node),
            "robotdogs.js", _tables.RobotDogs, "horses.js", _tables.Horses, "physics/mounted.js", new MountedModule(_tables.HorseShape),
        };

        private object[] _modules;

        /// <summary>Every module the walk takes, in its order: the engine's own (EngineModules), then the pack's (file, holder, file, holder ...).</summary>
        private object[] Modules()
        {
            if (_modules != null) return _modules;
            object[] engine = EngineModules();
            object[] pack = _tables.PackModules;
            var all = new object[engine.Length + pack.Length];
            Array.Copy(engine, all, engine.Length);
            Array.Copy(pack, 0, all, engine.Length, pack.Length);
            return _modules = all;
        }

        /// <summary>The files of every module the walk takes, in its order (the test that keeps it in step with identity.mjs TABLE_MODULES reads it).</summary>
        internal List<string> ModuleFiles()
        {
            object[] modules = Modules();
            var files = new List<string>(modules.Length / 2);
            for (int m = 0; m < modules.Length; m += 2) files.Add((string)modules[m]);
            return files;
        }

        /// <summary>Whether <paramref name="file"/> is one of the engine's own modules (a pack may not register it again).</summary>
        internal static bool IsEngineModule(Tables tables, string file)
        {
            object[] engine = new TableObjects(tables).EngineModules();
            for (int m = 0; m < engine.Length; m += 2) if ((string)engine[m] == file) return true;
            return false;
        }

        /// <summary>
        /// E4b: physics/mounted.js's exported table the Tables hold, HORSE_SHAPE (Tables.HorseShape, a horse's `shape`: mounted.js:136
        /// `breed.shape ?? HORSE_SHAPE`). Its other plain export, HORSE_HEALTH (:1640), no world holds; GAITS (:67) is not exported, so the walk
        /// never meets it.
        /// </summary>
        private sealed class MountedModule
        {
            public readonly DogShape HorseShape;

            public MountedModule(DogShape horseShape) { HorseShape = horseShape; }
        }

        /// <summary>
        /// E4a: armourkinds.js's export the Tables hold, ARMOR_KINDS, as the data nodes of its JSON (Armour.ArmourKindTable). Its other
        /// exports (MAIL, SPLINTED_SHIN, SPLINTED_SLEEVE) are not in the data: each is reached at a path under ARMOR_KINDS (TableAliases).
        /// </summary>
        private sealed class ArmourKindsModule
        {
            public readonly DataNode ArmorKinds;

            public ArmourKindsModule(DataNode armorKinds) { ArmorKinds = armorKinds; }
        }

        // ---- data nodes (E4a) -------------------------------------------------------------------------------------------------

        /// <summary>Each path of TableAliases.Groups -> its group (the paths of one JS object; the first the one a record lists).</summary>
        private OrderedMap<string, string[]> _groupOf;

        private string[] GroupOf(string path)
        {
            if (_groupOf == null)
            {
                _groupOf = new OrderedMap<string, string[]>();
                string[] lines = TableAliases.Groups.Split('\n');
                for (int g = 0; g < lines.Length; g++)
                {
                    if (lines[g].Length == 0) continue;
                    string[] paths = lines[g].Split('\t');
                    for (int p = 0; p < paths.Length; p++) _groupOf[paths[p]] = paths;
                }
            }
            return _groupOf.TryGetValue(path, out string[] group) ? group : null;
        }

        /// <summary>
        /// The node a snapshot takes for <paramref name="node"/>: where the JS table holds one object at several paths (TableAliases), the C#
        /// tree a node at each, the one at the first of them that resolves; any other node itself (a node made in code too).
        /// </summary>
        public DataNode Canonical(DataNode node)
        {
            if (PathOf(node) == null) return node;
            string[] group = GroupOf(_ownPath[node]);
            return group == null ? node : (DataNode)Resolve(group[0]);
        }

        /// <summary>A data node's own path in the C# tree (PathOf gives a shared one its group's first).</summary>
        private readonly OrderedMap<object, string> _ownPath = new OrderedMap<object, string>(new ReferenceComparer());

        // ---- by path --------------------------------------------------------------------------------------------------------

        /// <summary>The table object at <paramref name="path"/>, or null where these Tables hold none there (cached; each step from its parent's).</summary>
        public object Resolve(string path)
        {
            if (_resolved.TryGetValue(path, out object found)) return found;
            object value = null;
            int dot = path.LastIndexOf('.');
            int bracket = path.LastIndexOf('[');
            int cut = dot > bracket ? dot : bracket;
            int colon = path.IndexOf(':');
            if (colon > 0 && cut < colon)
            {
                // `<module>.js:<EXPORT>`: the export's field (gen-tables-lib.mjs names it camel(EXPORT)).
                string file = path.Substring(0, colon);
                object[] modules = Modules();
                for (int m = 0; m < modules.Length; m += 2)
                {
                    if ((string)modules[m] != file || modules[m + 1] == null) continue;
                    FieldInfo field = modules[m + 1].GetType().GetField(FieldOfExport(path.Substring(colon + 1)), BindingFlags.Public | BindingFlags.Instance);
                    if (field != null) value = Unwrap(field.GetValue(modules[m + 1]));
                }
            }
            else if (cut > colon)
            {
                object parent = Resolve(path.Substring(0, cut));
                if (path[cut] == '.')
                {
                    string key = path.Substring(cut + 1);
                    if (parent is TableRecord record && record.Has(key)) value = Unwrap(record.Get(key));
                    else if (parent is DataNode node && node.IsObject && node.Has(key)) value = node[key];
                }
                else if ((parent is Array || parent is DataNode) && path[path.Length - 1] == ']')
                {
                    string digits = path.Substring(cut + 1, path.Length - cut - 2);
                    int index = 0;
                    bool ok = digits.Length > 0;
                    for (int i = 0; i < digits.Length && ok; i++)
                    {
                        if (digits[i] < '0' || digits[i] > '9') ok = false;
                        else index = index * 10 + (digits[i] - '0');
                    }
                    if (ok && parent is Array array && index < array.Length) value = Unwrap(array.GetValue(index));
                    else if (ok && parent is DataNode list && list.IsArray && index < list.Count) value = list[index];
                }
            }
            // Only objects are table objects (a number or a string at a path is not a row; nor a data file's Set, which the JS walk passes by).
            if (value != null && !(value is TableRecord) && !(value is Array) && !(value is DataNode n && (n.IsObject || n.IsArray))) value = null;
            // E4a: a JS object at several paths of a data-node table, listed at one the C# tree has no node at (an export the data leaves out,
            // armourkinds.js MAIL): the node at the first of its other paths that resolves.
            string[] group = value == null ? GroupOf(path) : null;
            if (group != null && group[0] == path)
                for (int g = 1; g < group.Length && value == null; g++) value = Resolve(group[g]);
            _resolved[path] = value;
            return value;
        }

        /// <summary>A path that resolves to <paramref name="table"/> (the first a walk of the Tables meets it at, as identity.mjs walks the JS), or null.</summary>
        public string PathOf(object table)
        {
            if (_pathOf == null)
            {
                _pathOf = new OrderedMap<object, string>(new ReferenceComparer());
                object[] modules = Modules();
                for (int m = 0; m < modules.Length; m += 2)
                {
                    object module = modules[m + 1];
                    if (module == null) continue;
                    var fields = new List<FieldInfo>(module.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance));
                    Js.StableSort(fields, (a, b) => a.MetadataToken - b.MetadataToken);
                    for (int f = 0; f < fields.Count; f++)
                    {
                        string root = (string)modules[m] + ":" + ExportOfField(fields[f].Name);
                        object value = Unwrap(fields[f].GetValue(module));
                        // A field whose name does not give back its export (a hand-written member) is not walked from.
                        if (value != null && ReferenceEquals(Resolve(root), value)) WalkPaths(value, root);
                    }
                }
            }
            return _pathOf.TryGetValue(table, out string path) ? path : null;
        }

        private void WalkPaths(object value, string path)
        {
            value = Unwrap(value);
            if (value is DataNode node)
            {
                // E4a: a data node is at one path of its tree (it has no sharing); listed at its JS object's first (TableAliases).
                if (!(node.IsObject || node.IsArray) || _ownPath.ContainsKey(node)) return;
                _ownPath[node] = path;
                string[] group = GroupOf(path);
                _pathOf[node] = group == null ? path : group[0];
                if (node.IsArray) for (int i = 0; i < node.Count; i++) WalkPaths(node[i], path + "[" + i + "]");
                else foreach (KeyValuePair<string, DataNode> member in node.Members) WalkPaths(member.Value, path + "." + member.Key); // js-for-of
                return;
            }
            if (!(value is TableRecord) && !(value is Array) || _pathOf.ContainsKey(value)) return;
            _pathOf[value] = path;
            if (value is Array array)
            {
                if (array.GetType().GetElementType().IsValueType && array.GetType().GetElementType() != typeof(JsValue)) return;
                for (int i = 0; i < array.Length; i++) WalkPaths(array.GetValue(i), path + "[" + i + "]");
                return;
            }
            var record = (TableRecord)value;
            for (int k = 0; k < record.Keys.Count; k++) WalkPaths(record.Get(record.Keys[k]), path + "." + record.Keys[k]);
        }

        private static object Unwrap(object value) => value is JsValue any ? (any.Kind == JsKind.Object ? any.Object : null) : value;

        /// <summary>gen-tables-lib.mjs `camel`: PLUMB_ARQUEBUS -> PlumbArquebus.</summary>
        internal static string FieldOfExport(string export)
        {
            var sink = new TextSink(export.Length);
            string lower = export.ToLowerInvariant();
            for (int i = 0; i < lower.Length; i++)
            {
                if (lower[i] == '_' && i + 1 < lower.Length)
                {
                    sink.Append(char.ToUpperInvariant(lower[i + 1]));
                    i++;
                }
                else sink.Append(i == 0 ? char.ToUpperInvariant(lower[i]) : lower[i]);
            }
            return sink.Text();
        }

        /// <summary>The export a module field is named after (PlumbArquebus -> PLUMB_ARQUEBUS); checked by resolving it back.</summary>
        internal static string ExportOfField(string field)
        {
            var sink = new TextSink(field.Length + 8);
            for (int i = 0; i < field.Length; i++)
            {
                if (i > 0 && char.IsUpper(field[i])) sink.Append('_');
                sink.Append(char.ToUpperInvariant(field[i]));
            }
            return sink.Text();
        }

        // ---- by type (the fallback) -----------------------------------------------------------------------------------------

        public List<object> Of(Type type)
        {
            if (_byType == null)
            {
                _byType = new OrderedMap<Type, List<object>>();
                var seen = new OrderedMap<object, bool>(new ReferenceComparer());
                FieldInfo[] modules = typeof(Tables).GetFields(BindingFlags.Public | BindingFlags.Instance);
                for (int i = 0; i < modules.Length; i++)
                {
                    object module = modules[i].GetValue(_tables);
                    // The cycle's and the peoples' generated tables (TableRecord kinds); Config, the leaf tables and ballistics hold none.
                    if (module == null || !modules[i].FieldType.Name.EndsWith("Tables", StringComparison.Ordinal)) continue;
                    FieldInfo[] fields = module.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance);
                    for (int f = 0; f < fields.Length; f++) WalkTypes(fields[f].GetValue(module), seen);
                }
            }
            return _byType.TryGetValue(type, out List<object> list) ? list : null;
        }

        private void WalkTypes(object value, OrderedMap<object, bool> seen)
        {
            if (value is JsValue any)
            {
                if (any.Kind == JsKind.Object) WalkTypes(any.Object, seen);
                return;
            }
            if (value == null || value is string || value.GetType().IsValueType) return;
            if (seen.ContainsKey(value)) return;
            seen[value] = true;
            if (value is Array array)
            {
                if (array.GetType().GetElementType().IsValueType && array.GetType().GetElementType() != typeof(JsValue)) return;
                for (int i = 0; i < array.Length; i++) WalkTypes(array.GetValue(i), seen);
                return;
            }
            if (!(value is TableRecord record)) return;
            Type type = value.GetType();
            if (!_byType.TryGetValue(type, out List<object> list)) _byType[type] = list = new List<object>();
            list.Add(value);
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(TableMap<>))
            {
                MethodInfo valueAt = type.GetMethod("ValueAt");
                var args = new object[1];
                for (int i = 0; i < record.Keys.Count; i++)
                {
                    args[0] = i;
                    WalkTypes(valueAt.Invoke(value, args), seen);
                }
                return;
            }
            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int f = 0; f < fields.Length; f++) WalkTypes(fields[f].GetValue(value), seen);
        }
    }

    /// <summary>A trial pairing of rows with table objects, kept only if the whole of it matches.</summary>
    internal sealed class TablePairing
    {
        public readonly OrderedMap<int, object> ObjectOf = new OrderedMap<int, object>();
        public readonly OrderedMap<object, int> RowOf = new OrderedMap<object, int>(new ReferenceComparer());
        public readonly List<int> Rows = new List<int>();

        public void Add(int row, object table)
        {
            ObjectOf[row] = table;
            RowOf[table] = row;
            Rows.Add(row);
        }
    }
}
