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
    /// The functions of src/detailmaps.js the armour's build calls, over a run of its rings (the tiles' texture coordinates, a patch's place in
    /// the plate tile, the cloth atlas's): each is <see cref="DetailMaps"/>'s, the one port of them (W1c's, checked against the page's own by
    /// Tests/Golden/loftpaint.json), handed the run's rings; a loft asks a tile's coordinates of its ring by its index in the run.
    /// </summary>
    internal static class ArmourDetail
    {
        public static DressValue DetailArmour(string kind) => PaintTables.Table("DETAIL_ARMOUR").Get(kind);

        /// <summary>The run's rings as the detail maps read them (centre, depth, width).</summary>
        private static UvRing[] UvRings(IList<ArmourRing> rings)
        {
            var uv = new UvRing[rings.Count];
            for (int i = 0; i < uv.Length; i++) uv[i] = new UvRing(rings[i].Center, rings[i].Depth, rings[i].Width);
            return uv;
        }

        /// <summary>measureRings.</summary>
        public static RingMeasure MeasureRings(IList<ArmourRing> rings, double inflate) => DetailMaps.MeasureRings(UvRings(rings), inflate);

        private static UvMaker Maker(DetailMaps.RunUv run) => new UvMaker((ring, share, index, step) =>
        {
            run.At(index, share, out double u, out double v);
            return new[] { u, v };
        });

        /// <summary>tileUv: a square tile's texture coordinates over a run of rings.</summary>
        public static UvMaker TileUv(IList<ArmourRing> rings, double inflate, string kind = "mail") => Maker(DetailMaps.TileUv(UvRings(rings), inflate, kind));

        /// <summary>wholeUv: a whole-piece tile's coordinates (the picture is the piece unrolled).</summary>
        public static UvMaker WholeUv(IList<ArmourRing> rings, double inflate, string kind) => Maker(DetailMaps.WholeUv(UvRings(rings), inflate, kind));

        /// <summary>stripUv: a strip tile's coordinates over the band of two rings a loft runs over, <paramref name="edge"/> the edge ring's index in it (0 or 1).</summary>
        public static UvMaker StripUv(IList<ArmourRing> run, int edge, double inflate, string kind = "harnessEdge") => Maker(DetailMaps.StripUv(UvRings(run), edge, 1 - edge, inflate, kind));

        public static UvMaker MailUv(IList<ArmourRing> rings, double inflate) => TileUv(rings, inflate, "mail");

        /// <summary>plateUvAt: where on a run of rings a flat patch's corner falls in the plate tile.</summary>
        public static double[] PlateUvAt(RingMeasure m, double place, double angle, string kind = "plate")
        {
            DetailMaps.PlateUvAt(m, place, angle, kind, out double u, out double v);
            return new[] { u, v };
        }

        /// <summary>clothUvAt: cloth's texture coordinates for a vertex of a material.</summary>
        public static double[] ClothUvAt(RingMeasure m, string material, double share, double along)
        {
            DetailMaps.ClothUvAt(m, material, share, along, out double u, out double v);
            return new[] { u, v };
        }
    }
}
