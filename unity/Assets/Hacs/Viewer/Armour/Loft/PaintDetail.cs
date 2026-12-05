using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>A ring of a loft as the detail maps' uv functions read it (src/loftbody.js ring: its centre, depth and width).</summary>
    public struct UvRing
    {
        public D3 Center;
        public double Depth, Width;
        public UvRing(D3 center, double depth, double width) { Center = center; Depth = depth; Width = width; }
    }

    /// <summary>A run of rings measured (src/detailmaps.js measureRings): the mean girth (m), each ring's slant distance from the first, the length.</summary>
    public sealed class RingMeasure
    {
        public double Girth, Length;
        public double[] Along;
        public bool Rising;
    }

    /// <summary>
    /// The plain part of src/detailmaps.js that decides which tile a lofted piece wears and where in it: the armour tile bands (u of a vertex's
    /// coordinates says the kind), the uv functions over a run of rings, the cloth atlas's cells and their materials. The tables are the page's
    /// own (PaintTables.g.cs); the arithmetic is the source's, in its order, checked against Tests/Golden/loftpaint.json.
    /// </summary>
    public static class DetailMaps
    {
        public const double ClothBand = 1000;
        public const int ClothGrid = 8;
        public const int ClothFlatCell = 63;

        private static DressValue Armour => PaintTables.Table("DETAIL_ARMOUR");

        // detailmaps.js DEFAULT_TILES (not exported by the source)
        private static string DefaultTile(string material)
        {
            switch (material)
            {
                case "steel": return "plate";
                case "mail": return "mail";
                case "lamellae": return "lamellae";
                case "kozane": return "kozane";
                case "scales": return "scale";
                case "studded": return "brigandine";
                case "boned": return "corsetSatin";
                default: return null;
            }
        }

        /// <summary>Math.round (Js.Round: halves go up, as the JS has it to the last bit).</summary>
        public static double JsRound(double x) => Js.Round(x);

        private static Dictionary<double, string> _bands;
        private static readonly object BandsLock = new object();
        private static Dictionary<double, string> Bands
        {
            get
            {
                // (slice T1: made under a lock and published whole; read only after)
                lock (BandsLock)
                {
                    if (_bands != null) return _bands;
                    var bands = new Dictionary<double, string>();
                    DressValue table = Armour;
                    for (int i = 0; i < table.Count; i++) bands[table.Items[i].Get("band").AsNumber()] = table.Keys[i];
                    return _bands = bands;
                }
            }
        }

        /// <summary>The kind of detail map a vertex's u says it carries ('mail', 'plate', 'kozane', ...), or null (detailKindOf).</summary>
        public static string DetailKindOf(double u)
        {
            if (!(u >= 50)) return null;
            return Bands.TryGetValue(JsRound(u / 100) * 100, out string kind) ? kind : null;
        }

        public static bool HasKind(string kind) => Armour.Has(kind);

        /// <summary>A tile's size (m): [round, up]; a laced tile's its plates across by its rows up (tileSize).</summary>
        public static double[] TileSize(string kind)
        {
            DressValue spec = Armour.Get(kind);
            if (Js2.Truthy(spec.Get("columns"))) return new[] { spec.Get("columns").AsNumber() * spec.Get("pitch").AsNumber(), spec.Get("rows").AsNumber() * spec.Get("row").AsNumber() };
            DressValue tile = spec.Get("tile");
            return tile.IsArray ? new[] { tile[0].AsNumber(), tile[1].AsNumber() } : new[] { tile.AsNumber(), tile.AsNumber() };
        }

        /// <summary>Whether a tile counts laced plates (isLacedTile).</summary>
        public static bool IsLacedTile(string kind) => kind != null && Js2.Truthy(Armour.Get(kind).Get("columns"));

        /// <summary>The tile an armour kind's piece of a material wears (in <paramref name="slot"/> if given), or null (armourTileOf).</summary>
        public static string ArmourTileOf(string kind, string material, string slot = null)
        {
            if (string.IsNullOrEmpty(material)) return null;
            DressValue own = PaintTables.Table("ARMOUR_TILES").Get(kind);
            if (slot != null)
            {
                DressValue named = own.Get(slot + "." + material);
                if (named.IsString) return named.Text;
            }
            DressValue plain = own.Get(material);
            if (plain.IsString) return plain.Text;
            return DefaultTile(material);
        }

        // ---- the uv functions over a run of rings

        private static double EllipsePerimeter(double a, double b)
        {
            double q = (a - b) / (a + b);
            double h = JsMath.Pow(q, 2);
            return Math.PI * (a + b) * (1 + (3 * h) / (10 + Math.Sqrt(4 - 3 * h)));
        }

        /// <summary>measureRings: a run of rings measured (its mean girth at <paramref name="inflate"/>, each ring's slant distance from the first).</summary>
        public static RingMeasure MeasureRings(UvRing[] rings, double inflate)
        {
            double sum = 0;
            for (int i = 0; i < rings.Length; i++) sum += EllipsePerimeter(rings[i].Depth * inflate, rings[i].Width * inflate);
            var along = new double[rings.Length];
            for (int index = 1; index < rings.Length; index++)
            {
                UvRing ring = rings[index], last = rings[index - 1];
                double step = JsMath.Hypot(ring.Center.X - last.Center.X, ring.Center.Y - last.Center.Y, ring.Center.Z - last.Center.Z);
                double swell = (ring.Depth + ring.Width - last.Depth - last.Width) * inflate * 0.5;
                along[index] = along[index - 1] + JsMath.Hypot(step, swell);
            }
            return new RingMeasure
            {
                Girth = sum / rings.Length, Along = along, Length = along[along.Length - 1],
                Rising = rings[rings.Length - 1].Center.Y >= rings[0].Center.Y,
            };
        }

        /// <summary>The coordinates of a ring and the share of the way round on it: a closure of the JS (ring, share) -> [u, v], by the ring's index in the run.</summary>
        public sealed class RunUv
        {
            internal double Band, Across, Up, Length;
            internal bool Rising, Whole, Strip;
            internal int Edge;
            internal double[] Along;

            public void At(int ring, double share, out double u, out double v)
            {
                double along = ring >= 0 && ring < Along.Length ? Along[ring] : 0;
                if (Strip)
                {
                    u = Band + share * Across;
                    v = ring == Edge ? 0 : 1;
                }
                else if (Whole)
                {
                    u = Band + share;
                    v = (Rising ? along : Length - along) / (Length != 0 ? Length : 1);
                }
                else
                {
                    u = Band + share * Across;
                    v = (Rising ? along : Length - along) / Up;
                }
            }
        }

        /// <summary>tileUv: a square or oblong field tile's coordinates over a run of rings, a whole number of tiles round it.</summary>
        public static RunUv TileUv(UvRing[] rings, double inflate, string kind = "mail")
        {
            double band = Armour.Get(kind).Get("band").AsNumber();
            double[] size = TileSize(kind);
            RingMeasure m = MeasureRings(rings, inflate);
            double across = Math.Max(1, JsRound(m.Girth / size[0]));
            return new RunUv { Band = band, Across = across, Up = size[1], Rising = m.Rising, Length = m.Length, Along = m.Along };
        }

        /// <summary>wholeUv: a whole-piece tile's coordinates (the picture is the piece unrolled).</summary>
        public static RunUv WholeUv(UvRing[] rings, double inflate, string kind)
        {
            double band = Armour.Get(kind).Get("band").AsNumber();
            RingMeasure m = MeasureRings(rings, inflate);
            return new RunUv { Band = band, Whole = true, Rising = m.Rising, Length = m.Length, Along = m.Along };
        }

        /// <summary>stripUv: a strip tile over a band of two rings at a piece's edge (<paramref name="edge"/> the edge ring's index in the run, <paramref name="inner"/> the inner's).</summary>
        public static RunUv StripUv(UvRing[] rings, int edge, int inner, double inflate, string kind = "harnessEdge")
        {
            double band = Armour.Get(kind).Get("band").AsNumber();
            double[] size = TileSize(kind);
            RingMeasure m = MeasureRings(new[] { rings[edge], rings[inner] }, inflate);
            double across = Math.Max(1, JsRound(m.Girth / size[0]));
            return new RunUv { Band = band, Strip = true, Across = across, Edge = edge, Along = new double[rings.Length] };
        }

        /// <summary>plateUvAt: where on a run of rings a flat patch's corner falls in the plate tile (u by the angle round, v up the run, in tiles).</summary>
        public static void PlateUvAt(RingMeasure measure, double place, double angle, string kind, out double u, out double v)
        {
            double band = Armour.Get(kind).Get("band").AsNumber();
            double tile = TileSize(kind)[0];
            double across = Math.Max(1, JsRound(measure.Girth / tile));
            int index = (int)Math.Max(0, Math.Min(measure.Along.Length - 2, Math.Floor(place)));
            double share = place - index;
            double run = measure.Along[index] + (measure.Along[index + 1] - measure.Along[index]) * share;
            u = band + 0.5 * across + (angle / (Math.PI * 2)) * across;
            v = (measure.Rising ? run : measure.Length - run) / tile;
        }

        // ---- the cloth atlas

        /// <summary>The atlas cell (0..63) a vertex's texture coordinates put it in, or -1 where they are not cloth's (clothCellOf: null).</summary>
        public static int ClothCellOf(double u, double v)
        {
            if (!(u < 0)) return -1;
            return (int)(-Math.Floor(u / ClothBand) - 1 + ClothGrid * Math.Floor(v / ClothBand));
        }

        /// <summary>Whether the atlas cell is a metal family's (aluminized cloth).</summary>
        public static bool MetalClothCell(int cell)
        {
            DressValue families = PaintTables.Table("CLOTH_FAMILIES");
            for (int i = 0; i < families.Count; i++)
                if (families.Items[i].Get("metal").AsBool() && families.Items[i].Get("cell").AsNumber() == cell) return true;
            return false;
        }

        /// <summary>The cloth family of a material: its cell, tile metres and scale (clothFamilyOf), false for no tile.</summary>
        public static bool ClothFamilyOf(string material, out int cell, out double metres, out double scale)
        {
            cell = 0; metres = 0; scale = 0;
            DressValue spec = PaintTables.Table("CLOTH_MATERIALS").Get(material);
            if (!spec.IsObject) return false;
            DressValue family = PaintTables.Table("CLOTH_FAMILIES").Get(spec.Get("family").AsString());
            cell = (int)family.Get("cell").AsNumber();
            metres = family.Get("metres").AsNumber();
            scale = spec.Get("scale").AsNumber();
            return true;
        }

        /// <summary>clothUvAt: cloth's coordinates over a measured run for a material, offset into the family's cell of the atlas.</summary>
        public static void ClothUvAt(RingMeasure measure, string material, double share, double along, out double u, out double v)
        {
            bool has = ClothFamilyOf(material, out int cell, out double metres, out double scale);
            if (!has) cell = ClothFlatCell;
            double tile = has ? metres * scale : 0.05;
            double across = Math.Max(1, JsRound(measure.Girth / tile));
            double up = measure.Rising ? along : measure.Length - along;
            u = -ClothBand * (1 + (cell % ClothGrid)) + share * across;
            v = ClothBand * Math.Floor(cell / (double)ClothGrid) + up / tile;
        }

        /// <summary>
        /// The material (a CLOTH_MATERIALS key) a role is drawn in on a fighter (clothMaterialOf): <paramref name="look"/> his outfit's design
        /// (outfits.js outfitOf .look: top, bottom, armor.kind, feet), its people and kind. 'none' where it has no tile; null where no table says.
        /// </summary>
        public static string ClothMaterialOf(DressValue look, string role, string faction = null, string outfit = null)
        {
            DressValue sourceValue = PaintTables.Table("CLOTH_ROLES").Get(role);
            if (!sourceValue.IsString) return null;
            string source = sourceValue.Text;
            DressValue garments = PaintTables.Table("CLOTH_GARMENTS");
            string armourKind = look.Get("armor").Get("kind").AsString();
            DressValue byKind = armourKind != null ? garments.Get("armor").Get(armourKind) : DressValue.Null;
            DressValue named = byKind.Get(role);
            if (named.IsString && named.Text.Length > 0) return named.Text;
            DressValue byOutfit = PaintTables.Table("CLOTH_BY_OUTFIT").Get(outfit ?? "");
            DressValue byFaction = PaintTables.Table("CLOTH_BY_FACTION").Get(faction ?? "");
            if (source == "armor")
            {
                if (armourKind == null || armourKind.Length == 0) return "none";
                string whole = "armor." + armourKind;
                return First(byOutfit.Get(whole), byFaction.Get(whole), byKind.Get("*"));
            }
            DressValue own = look.Get("top").Get("stuffs").Get(role);
            if (own.IsNull) own = look.Get("bottom").Get("stuffs").Get(role);
            if (!own.IsNull && own.IsString && own.Text.Length > 0) return own.Text;
            if (PaintTables.Table("CLOTH_MATERIALS").Has(source)) return source;
            string kind = look.Get(source).Get("kind").AsString();
            if (string.IsNullOrEmpty(kind)) return source == "feet" ? "leather" : "cotton";
            DressValue stuff = look.Get(source).Get("stuff");
            if (stuff.IsString && stuff.Text.Length > 0) return stuff.Text;
            string key = source + "." + kind;
            return First(byOutfit.Get(key), byFaction.Get(key), garments.Get(source).Get(kind));
        }

        private static string First(DressValue a, DressValue b, DressValue c) => a.IsString ? a.Text : b.IsString ? b.Text : c.IsString ? c.Text : null;
    }
}
