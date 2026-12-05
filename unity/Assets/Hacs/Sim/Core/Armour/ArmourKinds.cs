// src/armourkinds.js (slice C4a): ARMOR_KINDS, the table of each armour kind's pieces slot by slot ([from, to, inflate, paint] along the part), and pieceMaterial.
// ARMOR_KINDS is loaded from Sim/Data/armourkinds.json as the tree it is (its slots are numbers, lists of pieces, `{ l, r }` per side, strings, and the paints
// are free-form objects), read by the simulation only through coverage.js and pieceMaterial: kept as DataNodes (key order and every number as the file has it).
// Not ported: MAIL, SPLINTED_SHIN, SPLINTED_SLEEVE (exported constants only loftbody.js, the drawing, imports; not in the data export).
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Armour
{
    /// <summary>ARMOR_KINDS: each kind's slots, by the kind's name, in the table's order. Immutable once read.</summary>
    public sealed class ArmourKindTable
    {
        private readonly OrderedMap<string, DataNode> _kinds = new OrderedMap<string, DataNode>();

        private ArmourKindTable() { }

        /// <summary>`ARMOR_KINDS` itself, the node every kind's sits under (the snapshot codec's table paths, E4a: SnapshotTables.cs).</summary>
        public DataNode Node { get; private set; }

        /// <summary>Reads the `ARMOR_KINDS` table of the parsed armourkinds.json.</summary>
        public static ArmourKindTable Read(DataNode file)
        {
            var table = new ArmourKindTable();
            DataNode kinds = file["tables"]["ARMOR_KINDS"];
            table.Node = kinds;
            foreach (var pair in kinds.Members) table._kinds[pair.Key] = pair.Value; // js-for-of
            return table;
        }

        public int Count => _kinds.Count;

        /// <summary>The kind's names, in the table's order.</summary>
        public string[] Names()
        {
            var names = new string[_kinds.Count];
            int i = 0;
            foreach (var pair in _kinds) names[i++] = pair.Key; // js-for-of
            return names;
        }

        /// <summary>`ARMOR_KINDS[name]`: the kind's object node, or null (undefined) for a name that is not in the table.</summary>
        public DataNode Kind(string name) => name != null && _kinds.TryGetValue(name, out DataNode kind) ? kind : null;
    }

    public static class ArmourKinds
    {
        // JS truthiness of a table value: absent and null, false, 0, NaN, "" are falsy; any object or array is truthy.
        internal static bool Truthy(DataNode n)
        {
            if (n == null || n.IsNull) return false;
            if (n.IsBool) return n.Bool();
            if (n.IsNumber) { double x = n.Number(); return x != 0 && !double.IsNaN(x); }
            if (n.IsString) return n.Text().Length != 0;
            return true;
        }

        // `object.key` of an object node (undefined, null here, for a key that is not there).
        internal static DataNode Prop(DataNode obj, string key) => obj.IsObject && obj.Has(key) ? obj[key] : null;

        /// <summary>What an armour piece's paint (loftbody.js ARMOR_KINDS) says it is made of (see ARMOUR_TILES), or null. A null paint is `undefined` or `null`.</summary>
        public static string PieceMaterial(DataNode paint)
        {
            if (!Truthy(paint)) return null;
            if (paint.IsString)
            {
                string name = paint.Text();
                return name == "steel" || name == "steel2" || name == "gold" ? "steel" : name == "mail" || name == "armor" || name == "pad" ? name : null;
            }
            if (!paint.IsObject && !paint.IsArray) return null;
            if (!paint.IsObject) return null; // an array has none of the keys below, and no roles
            if (Truthy(Prop(paint, "mail"))) return "mail";
            if (Truthy(Prop(paint, "lamellae"))) return Truthy(Prop(paint, "pointDown")) ? "scales" : "lamellae";
            if (Truthy(Prop(paint, "scales"))) return "scales";
            if (Truthy(Prop(paint, "kozane"))) return "kozane";
            DataNode bas = Prop(paint, "base");
            if (Truthy(Prop(paint, "studded")) || (Truthy(Prop(paint, "rivets")) && bas != null && bas.IsString && bas.Text() == "cloth")) return "studded";
            if (Truthy(Prop(paint, "lames"))) return "steel";
            // Cloth over bones (a corset: whalebone or steel in stitched channels).
            if (Truthy(Prop(paint, "boning"))) return "boned";
            // roles: [...(paint.rows ?? []), ...(paint.base ? [paint.base] : []), ...(paint.mon ? [paint.mon[2]] : [])]
            var roles = new System.Collections.Generic.List<string>();
            DataNode rows = Prop(paint, "rows");
            if (rows != null && !rows.IsNull)
            {
                for (int i = 0; i < rows.Count; i++) roles.Add(RoleOf(rows[i]));
            }
            if (Truthy(bas)) roles.Add(RoleOf(bas));
            DataNode mon = Prop(paint, "mon");
            if (Truthy(mon)) roles.Add(mon.IsArray && mon.Count > 2 ? RoleOf(mon[2]) : null);
            if (roles.Count == 0) return null;
            // (Plates set in mail, rows of each, are steel: the mail and plate tile has both.)
            bool allMetal = true, anyNotMail = false, allArmor = true;
            for (int i = 0; i < roles.Count; i++)
            {
                string role = roles[i];
                if (!(role == "steel" || role == "steel2" || role == "gold" || role == "mail")) allMetal = false;
                if (role != "mail") anyNotMail = true;
                if (!(role == "armor" || role == "gold")) allArmor = false;
            }
            if (allMetal && anyNotMail) return "steel";
            if (allArmor) return "armor";
            return null;
        }

        // A role is a string; anything else never equals one of the roles the source compares to (null stands for it).
        private static string RoleOf(DataNode n) => n != null && n.IsString ? n.Text() : null;
    }
}
