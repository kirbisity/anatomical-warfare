using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>JS's value rules over the table values (<see cref="DressValue"/>): truthiness, numbers, a copy with a key changed.</summary>
    internal static class Js2
    {
        /// <summary>JS truthiness (null/undefined, false, 0, NaN and '' are falsy; objects and arrays truthy).</summary>
        public static bool Truthy(DressValue v)
        {
            if (v == null) return false;
            switch (v.Kind)
            {
                case DressKind.Null: case DressKind.False: return false;
                case DressKind.True: return true;
                case DressKind.Number: return v.Number != 0 && !double.IsNaN(v.Number);
                case DressKind.String: return v.Text.Length > 0;
                default: return true;
            }
        }

        /// <summary>`value ?? fallback` for a number.</summary>
        public static double Num(DressValue v, double fallback) => v != null && v.IsNumber ? v.Number : fallback;

        /// <summary>`{ ...object, key: value }`: a copy with the key set (in place if it is there, else last).</summary>
        public static DressValue With(DressValue obj, string key, DressValue value)
        {
            var keys = new List<string>();
            var items = new List<DressValue>();
            bool set = false;
            if (obj != null && obj.IsObject)
                for (int i = 0; i < obj.Keys.Length; i++)
                {
                    keys.Add(obj.Keys[i]);
                    if (obj.Keys[i] == key) { items.Add(value); set = true; }
                    else items.Add(obj.Items[i]);
                }
            if (!set) { keys.Add(key); items.Add(value); }
            return new DressValue(DressKind.Object) { Keys = keys.ToArray(), Items = items.ToArray() };
        }

        public static DressValue Number(double x) => new DressValue(DressKind.Number) { Number = x };
        public static DressValue Text(string s) => new DressValue(DressKind.String) { Text = s };
        public static DressValue Bool(bool b) => new DressValue(b ? DressKind.True : DressKind.False);
    }

    /// <summary>
    /// The functions of src/detailmaps.js the armour's build calls (the tiles and their texture coordinates, the cloth atlas's materials and
    /// cells), over the tables of Resources/hacs-loftdata.bytes.
    /// </summary>
    internal static class ArmourDetail
    {
        private static DressValue Table(string name) => LoftData.Shared.Tables.Get(name);
        public static DressValue DetailArmour(string kind) => Table("DETAIL_ARMOUR").Get(kind);
        public static double ClothGrid => Table("CLOTH_GRID").Number;
        public static double ClothBand => Table("CLOTH_BAND").Number;
        public static double ClothFlatCell => Table("CLOTH_FLAT_CELL").Number;

        private static Dictionary<long, string> _bands;

        /// <summary>detailKindOf: the kind of detail map a vertex's u says it carries, or null.</summary>
        public static string DetailKindOf(double u)
        {
            if (!(u >= 50)) return null;
            if (_bands == null)
            {
                _bands = new Dictionary<long, string>();
                DressValue all = Table("DETAIL_ARMOUR");
                for (int i = 0; i < all.Keys.Length; i++) _bands[(long)all.Items[i].Get("band").Number] = all.Keys[i];
            }
            double key = Js.Round(u / 100) * 100;
            return _bands.TryGetValue((long)key, out string kind) ? kind : null;
        }

        /// <summary>tileSize: a tile's [round, up] (m).</summary>
        public static void TileSize(string kind, out double round, out double up)
        {
            DressValue spec = DetailArmour(kind);
            DressValue columns = spec.Get("columns");
            if (Js2.Truthy(columns))
            {
                round = columns.Number * spec.Get("pitch").Number;
                up = spec.Get("rows").Number * spec.Get("row").Number;
                return;
            }
            DressValue tile = spec.Get("tile");
            if (tile.IsArray) { round = tile[0].Number; up = tile[1].Number; }
            else { round = tile.Number; up = tile.Number; }
        }

        public static bool IsLacedTile(string kind) => kind != null && Js2.Truthy(DetailArmour(kind).Get("columns"));

        // detailmaps.js DEFAULT_TILES (:138; not exported, so not in the data file).
        private static readonly string[] DefaultMaterials = { "steel", "mail", "lamellae", "kozane", "scales", "studded", "boned" };
        private static readonly string[] DefaultTiles = { "plate", "mail", "lamellae", "kozane", "scale", "brigandine", "corsetSatin" };

        /// <summary>armourTileOf: the tile an armour kind's piece of a material wears (in `slot`, if given), or null.</summary>
        public static string ArmourTileOf(string kind, string material, string slot = null)
        {
            if (material == null) return null;
            DressValue own = kind == null ? DressValue.Null : Table("ARMOUR_TILES").Get(kind);
            // (`${slot}.${material}`: a slot not given reads 'null.steel'.)
            DressValue hit = own.Get((slot ?? "null") + "." + material);
            if (!hit.IsNull) return hit.Text;
            hit = own.Get(material);
            if (!hit.IsNull) return hit.Text;
            int at = Array.IndexOf(DefaultMaterials, material);
            return at >= 0 ? DefaultTiles[at] : null;
        }

        /// <summary>The perimeter of an ellipse of semi-axes a and b (Ramanujan's).</summary>
        private static double EllipsePerimeter(double a, double b)
        {
            double h = JsMath.Pow((a - b) / (a + b), 2);
            return Math.PI * (a + b) * (1 + (3 * h) / (10 + Math.Sqrt(4 - 3 * h)));
        }

        /// <summary>measureRings: a run of rings measured: its mean girth (m, at `inflate`), and each ring's slant distance from the first.</summary>
        public static RingMeasure MeasureRings(IList<ArmourRing> rings, double inflate)
        {
            double sum = 0;
            for (int i = 0; i < rings.Count; i++) sum += EllipsePerimeter(rings[i].Depth * inflate, rings[i].Width * inflate);
            var along = new double[rings.Count];
            along[0] = 0;
            for (int index = 1; index < rings.Count; index++)
            {
                ArmourRing ring = rings[index], last = rings[index - 1];
                double step = JsMath.Hypot(ring.Center.X - last.Center.X, ring.Center.Y - last.Center.Y, ring.Center.Z - last.Center.Z);
                double swell = (ring.Depth + ring.Width - last.Depth - last.Width) * inflate * 0.5;
                along[index] = along[index - 1] + JsMath.Hypot(step, swell);
            }
            return new RingMeasure { Girth = sum / rings.Count, Along = along, Length = along[along.Length - 1], Rising = rings[rings.Count - 1].Center.Y >= rings[0].Center.Y };
        }

        private static Dictionary<ArmourRing, double> AlongOf(IList<ArmourRing> rings, RingMeasure m)
        {
            var at = new Dictionary<ArmourRing, double>();
            for (int i = 0; i < rings.Count; i++) at[rings[i]] = m.Along[i];
            return at;
        }

        /// <summary>tileUv: a square tile's texture coordinates over a run of rings.</summary>
        public static UvMaker TileUv(IList<ArmourRing> rings, double inflate, string kind = "mail")
        {
            double band = DetailArmour(kind).Get("band").Number;
            TileSize(kind, out double round, out double up);
            RingMeasure m = MeasureRings(rings, inflate);
            double across = Math.Max(1, Js.Round(m.Girth / round));
            var at = AlongOf(rings, m);
            return new UvMaker((ring, share, index, step) =>
            {
                double a = at.TryGetValue(ring, out double v) ? v : 0;
                return new[] { band + share * across, (m.Rising ? a : m.Length - a) / up };
            });
        }

        /// <summary>wholeUv: a whole-piece tile's coordinates (the picture is the piece unrolled).</summary>
        public static UvMaker WholeUv(IList<ArmourRing> rings, double inflate, string kind)
        {
            double band = DetailArmour(kind).Get("band").Number;
            RingMeasure m = MeasureRings(rings, inflate);
            var at = AlongOf(rings, m);
            return new UvMaker((ring, share, index, step) =>
            {
                double a = at.TryGetValue(ring, out double v) ? v : 0;
                double length = m.Length == 0 ? 1 : m.Length;
                return new[] { band + share, (m.Rising ? a : m.Length - a) / length };
            });
        }

        /// <summary>stripUv: a strip tile's coordinates over a band of two rings at a piece's edge.</summary>
        public static UvMaker StripUv(ArmourRing edge, ArmourRing inner, double inflate, string kind = "harnessEdge")
        {
            double band = DetailArmour(kind).Get("band").Number;
            TileSize(kind, out double round, out _);
            double across = Math.Max(1, Js.Round(MeasureRings(new[] { edge, inner }, inflate).Girth / round));
            return new UvMaker((ring, share, index, step) => new[] { band + share * across, ReferenceEquals(ring, edge) ? 0 : 1 });
        }

        public static UvMaker MailUv(IList<ArmourRing> rings, double inflate) => TileUv(rings, inflate, "mail");

        /// <summary>plateUvAt: where on a run of rings a flat patch's corner falls in the plate tile.</summary>
        public static double[] PlateUvAt(RingMeasure m, double place, double angle, string kind = "plate")
        {
            double band = DetailArmour(kind).Get("band").Number;
            TileSize(kind, out double tile, out _);
            double across = Math.Max(1, Js.Round(m.Girth / tile));
            int index = (int)Math.Max(0, Math.Min(m.Along.Length - 2, Math.Floor(place)));
            double share = place - index;
            double run = m.Along[index] + (m.Along[index + 1] - m.Along[index]) * share;
            return new[] { band + 0.5 * across + (angle / (Math.PI * 2)) * across, (m.Rising ? run : m.Length - run) / tile };
        }

        // ---- cloth: the atlas's materials

        /// <summary>clothMaterialOf: the material (a CLOTH_MATERIALS key) a role is drawn in on a fighter, 'none' where it has no tile, null where no table says.</summary>
        public static string ClothMaterialOf(DressValue look, string role, string faction, string outfit)
        {
            DressValue source = Table("CLOTH_ROLES").Get(role);
            if (!source.IsString) return null;
            string src = source.Text;
            DressValue armourKind = look.Get("armor").Get("kind");
            DressValue byKind = armourKind.IsString ? Table("CLOTH_GARMENTS").Get("armor").Get(armourKind.Text) : DressValue.Null;
            DressValue got = byKind.Get(role);
            if (Js2.Truthy(got)) return got.Text;
            DressValue byOutfit = outfit == null ? DressValue.Null : Table("CLOTH_BY_OUTFIT").Get(outfit);
            DressValue byFaction = faction == null ? DressValue.Null : Table("CLOTH_BY_FACTION").Get(faction);
            if (src == "armor")
            {
                if (!armourKind.IsString) return "none";
                string whole = "armor." + armourKind.Text;
                DressValue a = byOutfit.Get(whole);
                if (!a.IsNull) return a.Text;
                a = byFaction.Get(whole);
                if (!a.IsNull) return a.Text;
                a = byKind.Get("*");
                return a.IsNull ? null : a.Text;
            }
            DressValue own = look.Get("top").Get("stuffs").Get(role);
            if (own.IsNull) own = look.Get("bottom").Get("stuffs").Get(role);
            if (Js2.Truthy(own)) return own.Text;
            if (Table("CLOTH_MATERIALS").Has(src)) return src;
            DressValue kind = look.Get(src).Get("kind");
            if (!Js2.Truthy(kind)) return src == "feet" ? "leather" : "cotton";
            DressValue stuff = look.Get(src).Get("stuff");
            if (Js2.Truthy(stuff)) return stuff.Text;
            string key = src + "." + kind.Text;
            DressValue r = byOutfit.Get(key);
            if (!r.IsNull) return r.Text;
            r = byFaction.Get(key);
            if (!r.IsNull) return r.Text;
            r = Table("CLOTH_GARMENTS").Get(src).Get(kind.Text);
            return r.IsNull ? null : r.Text;
        }

        /// <summary>clothFamilyOf's cell, metres and scale of a material, or false where it has no tile.</summary>
        public static bool ClothFamilyOf(string material, out double cell, out double metres, out double scale)
        {
            cell = metres = scale = 0;
            if (material == null) return false;
            DressValue spec = Table("CLOTH_MATERIALS").Get(material);
            if (spec.IsNull) return false;
            DressValue family = Table("CLOTH_FAMILIES").Get(spec.Get("family").Text);
            cell = family.Get("cell").Number;
            metres = family.Get("metres").Number;
            scale = spec.Get("scale").Number;
            return true;
        }

        /// <summary>clothUvAt: cloth's texture coordinates for a vertex of a material.</summary>
        public static double[] ClothUvAt(RingMeasure m, string material, double share, double along)
        {
            bool has = ClothFamilyOf(material, out double fcell, out double metres, out double scale);
            double cell = has ? fcell : ClothFlatCell;
            double tile = has ? metres * scale : 0.05;
            double across = Math.Max(1, Js.Round(m.Girth / tile));
            double up = m.Rising ? along : m.Length - along;
            double grid = ClothGrid, band = ClothBand;
            return new[] { -band * (1 + (cell % grid)) + share * across, band * Math.Floor(cell / grid) + up / tile };
        }
    }
}
