// The snapshot codec's view of the Tables (slice E1): a row that IS a table object (WEAPONS.longsword, OUTFITS.plate.protection ...) loads as
// that object, by reference, so the identity the source compares (`weapon.spec === WEAPONS[kind]`, polegrip.js:34 `weapon.spec !==
// weapon.gripSpec`, the identity memos' keys) holds after a load; a row that is not one (a derived spec, `{ ...spec, ...own }`) loads as a new
// object of the table's type, keyed by its row. The snapshot does not say which rows are table objects (simsnapshot.js writes every object
// alike), so a row is one where it is the table object key for key and value for value, through every row below it, with the sharing the
// same (two rows never one object, one row never two). Among table objects equal to one another (none of the WEAPONS, but small leaves can
// be), a row takes the first in the tables' order that no other row holds: which of two equal objects a row is cannot be told from the
// record, and nothing compares those by reference that a load could change (a known limit, PARITY E1). A mutable record's rows (body
// inputs) are never bound: the source copies a table's inputs before it changes them, so the world holds none of the tables' own.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Engine
{
    /// <summary>Every table object of a Tables, by its C# type, in the order the tables hold them (built once per codec, at its first load).</summary>
    internal sealed class TableObjects
    {
        private readonly OrderedMap<Type, List<object>> _byType = new OrderedMap<Type, List<object>>();
        private readonly OrderedMap<object, bool> _seen = new OrderedMap<object, bool>(new ReferenceComparer());

        public TableObjects(Tables tables)
        {
            FieldInfo[] modules = typeof(Tables).GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < modules.Length; i++)
            {
                object module = modules[i].GetValue(tables);
                // The cycle's and the peoples' generated tables (TableRecord kinds); Config, the leaf tables and ballistics hold none.
                if (module == null || !modules[i].FieldType.Name.EndsWith("Tables", StringComparison.Ordinal)) continue;
                FieldInfo[] fields = module.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance);
                for (int f = 0; f < fields.Length; f++) Walk(fields[f].GetValue(module));
            }
        }

        public List<object> Of(Type type) => _byType.TryGetValue(type, out List<object> list) ? list : null;

        private void Walk(object value)
        {
            if (value is JsValue any)
            {
                if (any.Kind == JsKind.Object) Walk(any.Object);
                return;
            }
            if (value == null || value is string || value.GetType().IsValueType) return;
            if (_seen.ContainsKey(value)) return;
            _seen[value] = true;
            if (value is Array array)
            {
                if (array.GetType().GetElementType().IsValueType && array.GetType().GetElementType() != typeof(JsValue)) return;
                for (int i = 0; i < array.Length; i++) Walk(array.GetValue(i));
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
                    Walk(valueAt.Invoke(value, args));
                }
                return;
            }
            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int f = 0; f < fields.Length; f++) Walk(fields[f].GetValue(value));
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
