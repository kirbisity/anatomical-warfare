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

        /// <summary>The modules probe/identity.mjs TABLE_MODULES walks, in its order: the source file and the Tables member holding its tables.</summary>
        private object[] Modules() => new object[]
        {
            "weapons.js", _tables.Weapons, "loadout.js", _tables.Loadout, "outfits.js", _tables.Outfits, "body.js", _tables.Body,
            "pose.js", _tables.Pose, "outfitsets.js", _tables.OutfitSets, "peoples.js", _tables.Peoples,
        };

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
                }
                else if (parent is Array array && path[path.Length - 1] == ']')
                {
                    string digits = path.Substring(cut + 1, path.Length - cut - 2);
                    int index = 0;
                    bool ok = digits.Length > 0;
                    for (int i = 0; i < digits.Length && ok; i++)
                    {
                        if (digits[i] < '0' || digits[i] > '9') ok = false;
                        else index = index * 10 + (digits[i] - '0');
                    }
                    if (ok && index < array.Length) value = Unwrap(array.GetValue(index));
                }
            }
            // Only objects are table objects (a number or a string at a path is not a row).
            if (value != null && !(value is TableRecord) && !(value is Array)) value = null;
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
