using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// Whole-garment wear (src/clothwear.js): what use does to a garment at the scale of the garment, painted into the body's vertex colours once
    /// when the body is built. The same arithmetic, in the source's order; colours are float as the JS's Float32Array holds them, the sums doubles.
    /// </summary>
    public static class ClothWear
    {
        // clothwear.js WORN_REGIONS (not exported by the source): the garment regions that are cloth; leather, steel, mail, skin and fur keep theirs.
        private static readonly HashSet<string> WornRegions = new HashSet<string>
        {
            "kit", "top", "top2", "trim", "trim2", "stripe", "shirt", "tie", "pattern", "lapel", "collar", "vest", "square", "seam", "block", "under",
            "mawashi", "cloth", "cloth2", "pad", "sock", "band", "rope",
        };

        /// <summary>The marks at full wear (CLOTH_WEAR), read from the page's table.</summary>
        public sealed class Spec
        {
            public double[] Stain = new double[3], Mud = new double[3];
            public double MudCover, Ground, GroundHeight, Knees, KneeRadius, HemBand, Fray, Hem, HemHeight, HemReach, Sweat, SweatYellow,
                ArmpitRadius, CollarRadius, BackHalfWidth, BackDepth, Fade, FadeAll, Grime, BlotchSize, Blotch;

            public static Spec Page()
            {
                DressValue t = PaintTables.Table("CLOTH_WEAR");
                var s = new Spec();
                for (int i = 0; i < 3; i++) { s.Stain[i] = t.Get("stain")[i].AsNumber(); s.Mud[i] = t.Get("mud")[i].AsNumber(); }
                s.MudCover = t.Get("mudCover").AsNumber(); s.Ground = t.Get("ground").AsNumber(); s.GroundHeight = t.Get("groundHeight").AsNumber();
                s.Knees = t.Get("knees").AsNumber(); s.KneeRadius = t.Get("kneeRadius").AsNumber(); s.HemBand = t.Get("hemBand").AsNumber();
                s.Fray = t.Get("fray").AsNumber(); s.Hem = t.Get("hem").AsNumber(); s.HemHeight = t.Get("hemHeight").AsNumber();
                s.HemReach = t.Get("hemReach").AsNumber(); s.Sweat = t.Get("sweat").AsNumber(); s.SweatYellow = t.Get("sweatYellow").AsNumber();
                s.ArmpitRadius = t.Get("armpitRadius").AsNumber(); s.CollarRadius = t.Get("collarRadius").AsNumber();
                s.BackHalfWidth = t.Get("backHalfWidth").AsNumber(); s.BackDepth = t.Get("backDepth").AsNumber(); s.Fade = t.Get("fade").AsNumber();
                s.FadeAll = t.Get("fadeAll").AsNumber(); s.Grime = t.Get("grime").AsNumber(); s.BlotchSize = t.Get("blotchSize").AsNumber();
                s.Blotch = t.Get("blotch").AsNumber();
                return s;
            }
        }

        private static Spec _page;
        private static readonly object PageLock = new object();
        public static Spec PageSpec { get { lock (PageLock) return _page ??= Spec.Page(); } }

        /// <summary>An outfit's wear amount (0 to 1): its station's (clothWearOf). <paramref name="outfit"/>: the man's `inputs.outfit` (kind, design), or Null.</summary>
        public static double AmountOf(DressValue outfit)
        {
            DressValue station = PaintTables.Table("OUTFIT_STATION").Get(outfit.Get("kind").AsString() ?? "");
            DressValue wear = PaintTables.Table("STATION_WEAR");
            DressValue named = station;
            if (station.IsArray)
            {
                double design = outfit.Get("design").AsNumber(0);
                double at = Math.Min(design, station.Count - 1);
                named = at >= 0 && at == Math.Floor(at) ? station[(int)at] : DressValue.Null;
            }
            DressValue amount = named.IsString ? wear.Get(named.Text) : DressValue.Null;
            return amount.IsNumber ? amount.Number : wear.Get("soldier").AsNumber();
        }

        private static double Fract(double value) => value - Math.Floor(value);
        private static double Grain(double x, double y, double z) => Fract(PageMath.Sin(x * 127.1 + y * 311.7 + z * 74.7) * 43758.5453);

        private static double Blotches(double x, double y, double z, double size)
        {
            double k = (2 * Math.PI) / size;
            double value = PageMath.Sin(x * k + 1.3 * PageMath.Sin(y * k * 0.7)) * PageMath.Sin(y * k * 0.83 + 2.1) + PageMath.Sin(z * k * 1.1 + y * k * 0.4 + 0.7);
            return Math.Min(1, Math.Max(0, 0.5 + value * 0.3));
        }

        private static double Smooth(double edge0, double edge1, double value)
        {
            double t = Math.Min(1, Math.Max(0, (value - edge0) / (edge1 - edge0)));
            return t * t * (3 - 2 * t);
        }

        /// <summary>heightsAboveHem: for each cloth vertex the height above the lowest point of its own region within `reach` across.</summary>
        private static float[] HeightsAboveHem(float[] positions, string[] regions, double reach)
        {
            int count = regions.Length;
            var cells = new Dictionary<string, double>();
            string Key(string region, double i, double k) => region + "|" + (i + 0.0).ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" + (k + 0.0).ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            for (int vertex = 0; vertex < count; vertex++)
            {
                if (!WornRegions.Contains(regions[vertex])) continue;
                string key = Key(regions[vertex], Math.Floor(positions[vertex * 3] / reach), Math.Floor(positions[vertex * 3 + 2] / reach));
                double y = positions[vertex * 3 + 1];
                // `!(cells.get(key) <= y)`: an unseen cell, or one above y, is set to y
                if (!(cells.TryGetValue(key, out double have) && have <= y)) cells[key] = y;
            }
            var above = new float[count];
            for (int vertex = 0; vertex < count; vertex++)
            {
                if (!WornRegions.Contains(regions[vertex])) continue;
                double i = Math.Floor(positions[vertex * 3] / reach), k = Math.Floor(positions[vertex * 3 + 2] / reach);
                double y = positions[vertex * 3 + 1];
                double lowest = y;
                for (int di = -1; di <= 1; di++)
                    for (int dk = -1; dk <= 1; dk++)
                        if (cells.TryGetValue(Key(regions[vertex], i + di, k + dk), out double low) && low < lowest) lowest = low;
                above[vertex] = (float)(y - lowest);
            }
            return above;
        }

        /// <summary>
        /// wearCloth: the body's cloth worn, <paramref name="colors"/> (RGB per vertex) changed in place, of a body mesh in its bind pose
        /// (<paramref name="positions"/>, <paramref name="normals"/>, <paramref name="regions"/>, <paramref name="bindPoints"/> its joints by <see cref="P"/>),
        /// by <paramref name="amount"/> (<see cref="AmountOf"/>).
        /// </summary>
        public static void Wear(float[] colors, float[] positions, float[] normals, string[] regions, D3[] bindPoints, double amount, Spec spec = null)
        {
            if (!(amount > 0) || regions == null || bindPoints == null) return;
            spec = spec ?? PageSpec;
            Marks(positions, normals, regions, bindPoints, amount, spec, (vertex, mud, grime, fray, sweat, sun) => WornColour(colors, vertex * 3, mud, grime, fray, sweat, sun, spec));
        }

        /// <summary>
        /// (crowd dress) <see cref="Wear"/>'s marks of each worn vertex, kept: a build painted in several colourings wears the same marks, worked out once.
        /// Null where Wear does nothing.
        /// </summary>
        public sealed class WearMarks
        {
            public double Amount;
            public readonly List<int> Vertices = new List<int>();
            public readonly List<double> Values = new List<double>();
        }

        public static WearMarks MarksOf(float[] positions, float[] normals, string[] regions, D3[] bindPoints, double amount, Spec spec = null)
        {
            if (!(amount > 0) || regions == null || bindPoints == null) return null;
            spec = spec ?? PageSpec;
            var marks = new WearMarks { Amount = amount };
            Marks(positions, normals, regions, bindPoints, amount, spec, (vertex, mud, grime, fray, sweat, sun) =>
            {
                marks.Vertices.Add(vertex);
                marks.Values.Add(mud); marks.Values.Add(grime); marks.Values.Add(fray); marks.Values.Add(sweat); marks.Values.Add(sun);
            });
            return marks;
        }

        /// <summary>(crowd dress) The kept marks laid on <paramref name="colors"/>: what <see cref="Wear"/> would do with the same marks.</summary>
        public static void Apply(float[] colors, WearMarks marks, Spec spec = null)
        {
            if (marks == null) return;
            spec = spec ?? PageSpec;
            for (int k = 0; k < marks.Vertices.Count; k++)
                WornColour(colors, marks.Vertices[k] * 3, marks.Values[k * 5], marks.Values[k * 5 + 1], marks.Values[k * 5 + 2], marks.Values[k * 5 + 3], marks.Values[k * 5 + 4], spec);
        }

        private delegate void MarkOf(int vertex, double mud, double grime, double fray, double sweat, double sun);

        // (wearCloth's sums, each worn vertex's marks handed on in the vertices' order)
        private static void Marks(float[] positions, float[] normals, string[] regions, D3[] bindPoints, double amount, Spec spec, MarkOf mark)
        {
            float[] above = HeightsAboveHem(positions, regions, spec.HemReach);
            D3 neck = bindPoints[P.Neck];
            D3[] shoulders = { bindPoints[P.LShoulder], bindPoints[P.RShoulder] };
            D3[] knees = { bindPoints[P.LKnee], bindPoints[P.RKnee] };
            double shoulderY = (shoulders[0].Y + shoulders[1].Y) / 2;
            // The armpit: below the shoulder joint and in toward the chest.
            D3[] armpits = new D3[2];
            for (int s = 0; s < 2; s++) armpits[s] = new D3(shoulders[s].X, shoulders[s].Y - 0.1, shoulders[s].Z * 0.75);
            double log3 = JsMath.Log(3);
            for (int vertex = 0; vertex < regions.Length; vertex++)
            {
                if (!WornRegions.Contains(regions[vertex])) continue;
                double x = positions[vertex * 3], y = positions[vertex * 3 + 1], z = positions[vertex * 3 + 2];
                double nx = normals[vertex * 3], ny = normals[vertex * 3 + 1];
                double blotch = 1 - spec.Blotch + spec.Blotch * 2 * Blotches(x, y, z, spec.BlotchSize);
                double grain = Grain(x, y, z);
                // Mud: from the ground, at the knees, and at a hem (dragged, handled).
                double fromGround = spec.Ground * JsMath.Exp((-y / spec.GroundHeight) * log3);
                double kneel0 = 1 - Smooth(spec.KneeRadius * 0.4, spec.KneeRadius, Distance(positions, vertex, knees[0]));
                double kneel1 = 1 - Smooth(spec.KneeRadius * 0.4, spec.KneeRadius, Distance(positions, vertex, knees[1]));
                double kneeling = spec.Knees * Math.Max(kneel0, kneel1) * Smooth(-0.1, -0.5, nx);
                double nearHem = above[vertex];
                double hemGrime = spec.Hem * JsMath.Exp((-nearHem / spec.HemHeight) * log3);
                double mud = Math.Min(0.85, amount * blotch * (fromGround + kneeling + hemGrime));
                // Fray: ragged threads along the edge (every other vertex or so, by its grain).
                double fray = amount * spec.Fray * (1 - Smooth(spec.HemBand * 0.3, spec.HemBand, nearHem)) * (grain > 0.35 ? 1 : 0.3);
                // Sweat: armpits, collar, the upper back.
                double pit0 = 1 - Smooth(spec.ArmpitRadius * 0.35, spec.ArmpitRadius, Distance(positions, vertex, armpits[0]));
                double pit1 = 1 - Smooth(spec.ArmpitRadius * 0.35, spec.ArmpitRadius, Distance(positions, vertex, armpits[1]));
                double armpit = Math.Max(pit0, pit1);
                double collar = (1 - Smooth(spec.CollarRadius * 0.45, spec.CollarRadius, Distance(positions, vertex, neck))) * Smooth(shoulderY - 0.08, shoulderY - 0.02, y);
                double back = Smooth(0.1, 0.5, nx) * (1 - Smooth(spec.BackHalfWidth * 0.5, spec.BackHalfWidth, Math.Abs(z))) * Smooth(shoulderY - spec.BackDepth, shoulderY - spec.BackDepth * 0.5, y) * (1 - Smooth(shoulderY - 0.02, shoulderY + 0.05, y));
                double sweat = amount * spec.Sweat * Math.Min(1, Math.Max(armpit, Math.Max(collar, back))) * (0.6 + 0.4 * blotch);
                // Sun: a little everywhere, most on the faces turned up.
                double sun = amount * spec.Fade * (spec.FadeAll + (1 - spec.FadeAll) * JsMath.Pow(Math.Max(0, ny), 1.5));
                mark(vertex, mud, amount * spec.Grime, fray, sweat, sun);
            }
        }

        private static double Distance(float[] positions, int vertex, in D3 p) =>
            JsMath.Hypot(positions[vertex * 3] - p.X, positions[vertex * 3 + 1] - p.Y, positions[vertex * 3 + 2] - p.Z);

        /// <summary>wornColour: one colour (<paramref name="colors"/> at <paramref name="at"/>, RGB, changed in place) worn by its marks, each 0..1.</summary>
        public static void WornColour(float[] colors, int at, double mud, double grime, double fray, double sweat, double sun, Spec spec = null)
        {
            spec = spec ?? PageSpec;
            double r = colors[at], g = colors[at + 1], b = colors[at + 2];
            // Fading first (the dye), then what lies on it.
            double grey = 0.3 * r + 0.59 * g + 0.11 * b;
            r += (Faded(r, grey) - r) * sun;
            g += (Faded(g, grey) - g) * sun;
            b += (Faded(b, grey) - b) * sun;
            double soil = Math.Min(0.9, mud + grime);
            r *= 1 + (spec.Stain[0] - 1) * soil;
            g *= 1 + (spec.Stain[1] - 1) * soil;
            b *= 1 + (spec.Stain[2] - 1) * soil;
            double cover = mud * spec.MudCover;
            r += (spec.Mud[0] - r) * cover;
            g += (spec.Mud[1] - g) * cover;
            b += (spec.Mud[2] - b) * cover;
            double pale = Math.Min(1, Math.Max(0, (grey - 0.35) / 0.4));
            r *= 1 - sweat;
            g *= 1 - sweat * 1.05;
            b *= 1 - sweat * (1 + spec.SweatYellow * pale);
            colors[at] = (float)(r * (1 - fray));
            colors[at + 1] = (float)(g * (1 - fray));
            colors[at + 2] = (float)(b * (1 - fray));
        }

        private static double Faded(double channel, double grey) => (channel * 0.45 + grey * 0.55) * 0.85 + 0.12;
    }
}
