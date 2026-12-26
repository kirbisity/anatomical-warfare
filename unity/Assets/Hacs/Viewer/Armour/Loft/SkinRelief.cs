using System;
using System.Threading.Tasks;

namespace Hacs.Viewer
{
    /// <summary>
    /// How much of the muscle under it and of the bone under it a man's skin shows, region by region (<see cref="Regions"/>), from what his body is made of: its fat, its
    /// muscle and his training (<see cref="ArmourSculpt.SculptTraits"/>). Continuous, and his own: no unit's.
    /// </summary>
    public sealed class SkinBuild
    {
        /// <summary>The trunk and neck, the upper arms, the forearms, the thighs and the shins.</summary>
        public const int Regions = 5;
        public readonly float[] Muscle = new float[Regions], Bone = new float[Regions];

        /// <summary>His muscle for his height (kg/m2) at which none is wasted, and at which all that can be is.</summary>
        private const double Whole = 11, Wasted = 7;

        /// <param name="muscle">His muscle for his height (kg/m2).</param>
        internal static SkinBuild Of(ArmourSculpt.Traits traits, double muscle)
        {
            var build = new SkinBuild();
            double trained = Clamp(traits.Developed), wasted = 1 - Smooth(Wasted, Whole, muscle);
            ArmourSculpt.Region[] parts = { traits.Trunk, traits.Arm, traits.Fore, traits.Thigh, traits.Shank };
            for (int r = 0; r < Regions; r++)
            {
                // (the trunk's fat is thicker for the same man than a limb's: skinrules.js's own two scales)
                double defined = r == 0 ? 1 - Smooth(0.007, 0.030, parts[r].Fat) : 1 - Smooth(0.005, 0.018, parts[r].Fat), lean = Clamp(parts[r].Lean);
                build.Muscle[r] = (float)(defined * lean * (0.12 + 1.0 * trained));
                // (bone stands out where both the fat and the muscle over it are gone; a lean man who has his muscle shows a little of it, collar bones and knees)
                double bare = Clamp(parts[r].Bony) * (0.25 + 0.75 * wasted) * (1 - 0.5 * trained);
                build.Bone[r] = (float)(lean * (0.15 + 0.95 * Smooth(0.1, 0.9, bare)));
            }
            return build;
        }

        private static double Clamp(double x) => x > 0 ? Math.Min(1, x) : 0;
        internal static double Smooth(double low, double high, double x)
        {
            double t = Clamp((x - low) / (high - low));
            return t * t * (3 - 2 * t);
        }
    }

    /// <summary>
    /// The skin's fine anatomy: how high the skin stands over the body's broad form (m), at a place along each part and an angle round it, in two layers, the muscles
    /// at their hardest and the bones at their barest; a body shows each by its <see cref="SkinBuild"/>. The places and shapes are the page's (src/skinrules.js trunkRule,
    /// neckRule, limbRule), with the crest of the hip, the bones of the elbow and the tendons of wrist and knee added. Laid out in the skin's own map, whose coordinates
    /// every lofted body's skin carries (<see cref="FitBaseSkin.BaseBodyUvs"/>), so one pair of maps serves every body of a sex. No UnityEngine here.
    /// </summary>
    public static class SkinRelief
    {
        public const int Width = (int)FitFinishTables.DetailWidth, Height = (int)FitFinishTables.DetailHeight;

        /// <summary>A sex's maps: four numbers a texel, rows from v = 0.</summary>
        public sealed class Maps
        {
            /// <summary>The muscle layer's rise (m) from texel to texel across and up, then the bone layer's.</summary>
            public float[] Slopes;
            /// <summary>0 to 255, 128 level: how far each layer stands over (or lies under) the skin round it, muscle then bone; how flushed.</summary>
            public byte[] Form;
        }

        private static readonly Task<Maps>[] Made = new Task<Maps>[2];

        /// <summary>The maps of a sex, being made on a worker from the first time they are asked for.</summary>
        public static Task<Maps> Of(bool female)
        {
            lock (Made) return Made[female ? 1 : 0] ??= Task.Run(() => Make(female));
        }

        /// <summary>A place's two heights (m) and its flush.</summary>
        public struct Place
        {
            public double Muscle, Bone, Flush;
        }

        private static double Smooth(double low, double high, double x) => SkinBuild.Smooth(low, high, x);
        /// <summary>1 at <paramref name="low"/> and under, 0 at <paramref name="high"/> and over.</summary>
        private static double Fall(double low, double high, double x) => 1 - SkinBuild.Smooth(low, high, x);
        private static double Hump(double x, double centre, double width) { double d = (x - centre) / width; return d * d > 30 ? 0 : Math.Exp(-d * d); }
        private static double Band(double x, double low, double high, double edge) => Smooth(low - edge, low, x) * Fall(high, high + edge, x);
        private static double Clamp(double x, double low = 0, double high = 1) => Math.Min(high, Math.Max(low, x));

        private static double Segment(double x, double y, double ax, double ay, double bx, double by)
        {
            double dx = bx - ax, dy = by - ay, t = Clamp(((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy)), ox = x - ax - t * dx, oy = y - ay - t * dy;
            return Math.Sqrt(ox * ox + oy * oy);
        }

        /// <summary>Signed distance to the triangle a, b, c (under 0 inside).</summary>
        private static double Triangle(double x, double y, double ax, double ay, double bx, double by, double cx, double cy)
        {
            double edge = Math.Min(Segment(x, y, ax, ay, bx, by), Math.Min(Segment(x, y, bx, by, cx, cy), Segment(x, y, cx, cy, ax, ay)));
            double s1 = (bx - ax) * (y - ay) - (by - ay) * (x - ax), s2 = (cx - bx) * (y - by) - (cy - by) * (x - bx), s3 = (ax - cx) * (y - cy) - (ay - cy) * (x - cx);
            return s1 >= 0 && s2 >= 0 && s3 >= 0 || s1 <= 0 && s2 <= 0 && s3 <= 0 ? -edge : edge;
        }

        private const double RibSpacing = 0.05, ArchFront = 0.59, ArchSide = 0.41, PecEdge = 0.665, PecRise = 0.05;
        private static readonly double[] AbsLow = { 0.0, 0.265, 0.38, 0.49 }, AbsHigh = { 0.25, 0.37, 0.48, 0.585 };

        private static double ArchAt(double fa) => ArchSide + (ArchFront - ArchSide) * Math.Pow(Fall(0, 1.35, fa), 0.8);

        /// <summary>The trunk: <paramref name="u"/> 0 at the hip joints and 1 at the neck's base, <paramref name="signed"/> the angle from the front (either side the same).</summary>
        private static Place Trunk(double u, double signed, bool female)
        {
            double fa = Math.Abs(signed), back = Math.PI - fa, m = 0, b = 0;
            // ---- muscle: the rectus in its blocks, the line at its edge, the obliques and the V, the pectoral's shelf, the serratus's fingers
            // (the column narrows to the pubis; its blocks stand a little out of step, left and right, as most men's do)
            double abs = female ? 0.6 : 1, outer = 0.30 + 0.13 * Smooth(0, 0.5, u), step = signed > 0 ? 0.006 : -0.006;
            m += 0.002 * abs * Band(fa, 0.02, outer - 0.03, 0.08) * Band(u, 0, 0.59, 0.04);
            double across = Clamp((fa - 0.008) / (outer - 0.008));
            if (across > 0 && across < 1)
            {
                double along = 0;
                for (int row = 0; row < 4; row++)
                {
                    double share = (u + step - AbsLow[row]) / (AbsHigh[row] - AbsLow[row]);
                    if (share > 0 && share < 1) along = Math.Max(along, Math.Pow(Math.Sin(Math.PI * share), 0.8) * (row == 0 ? 0.25 : 1));
                }
                m += 0.0045 * abs * Math.Pow(Math.Sin(Math.PI * across), 0.8) * along;
            }
            m -= 0.0018 * abs * Hump(fa, outer + 0.04, 0.045) * Band(u, 0.05, 0.52, 0.1);
            m -= 0.0045 * Hump(Segment(fa, u * 4, 1.02, 0.4, 0.24, -0.3), 0, 0.12);
            m += 0.003 * Hump(fa, 1.1, 0.25) * Hump(u, 0.17, 0.06);
            if (!female)
            {
                double edge = PecEdge + PecRise * Smooth(0.15, 1.15, fa), wide = Smooth(0.03, 0.2, fa) * Fall(0.85, 1.45, fa);
                m += 0.0045 * wide * Smooth(edge - 0.012, edge + 0.045, u) * Fall(0.74, 0.97, u);
                m -= 0.0035 * wide * Hump(u, edge - 0.012, 0.012);
                m -= 0.0025 * Hump(fa, 0, 0.06) * Band(u, 0.68, 0.86, 0.1);
            }
            for (int k = 0; k < 3; k++) m += 0.0028 * Hump(u - (0.54 + 0.045 * k) + 0.06 * (fa - 1.1), 0, 0.011) * Hump(fa, 1.12, 0.16);
            // ---- bone: the ribs between the arch and the armpit, sloping down to the front; the arch, the breastbone, the notch; the collar bones and their hollows
            double droop = 0.15 * Fall(Math.PI / 2, Math.PI - 0.1, fa) + 0.045 * Fall(0.7, Math.PI / 2, fa) - 0.06 * Fall(0.2, 0.75, fa);
            double w = (u + droop) / RibSpacing, x = w - Math.Floor(w);
            double rib = x < 0.58 ? Math.Pow(Math.Sin(Math.PI * x / 0.58), 0.75) : -0.45 * Math.Sin(Math.PI * (x - 0.58) / 0.42);
            double arch = fa < 1.9 ? ArchAt(fa) : ArchSide - 0.12 * Smooth(1.9, 2.6, fa);
            b += 0.004 * rib * Smooth(arch - 0.005, arch + 0.035, u) * Fall(0.87, 0.95, u) * Smooth(0.14, 0.3, fa) * Smooth(0.22, 0.42, back)
                * (1 - 0.8 * Hump(back, 0.7, 0.45) * Hump(u, 0.78, 0.12)) * (1 - 0.4 * (female ? 0.9 : 0.6) * Hump(u, 0.77, 0.09) * Hump(fa, 0.6, 0.45));
            double front = ArchAt(fa), near = Fall(1.5, 1.9, fa);
            b += 0.0046 * Hump(u, front, 0.016) * near;
            b -= 0.0025 * Fall(front - 0.05, front - 0.005, u) * Smooth(0.14, 0.22, u) * near;
            b += 0.0015 * Hump(fa, 0, 0.07) * Band(u, 0.6, 0.97, 0.03);
            b -= 0.0025 * Hump(fa, 0, 0.09) * Hump(u, ArchFront + 0.02, 0.02);
            b -= 0.008 * Hump(fa, 0, 0.12) * Hump(u, 1.0, 0.025);
            double shaft = 0.975 + 0.025 * Clamp((fa - 0.14) / 1.3), span = Smooth(0.08, 0.2, fa) * Fall(1.35, 1.6, fa);
            b += 0.0065 * span * Hump(u, shaft, 0.016);
            b -= 0.005 * span * Hump(u, shaft + 0.042, 0.02);
            b -= 0.0025 * span * Hump(u, shaft - 0.04, 0.022);
            // (the hip: the crest from its front spine back and up round the side, a hollow over it)
            double crest = Math.Min(Segment(fa, u * 4, 0.86, 0.30, 1.25, 0.72), Segment(fa, u * 4, 1.25, 0.72, 2.3, 0.80));
            b += 0.0055 * Hump(crest, 0, 0.11) + 0.004 * Hump(fa, 0.86, 0.13) * Hump(u, 0.08, 0.03);
            b -= 0.003 * Hump(fa, 1.25, 0.6) * Hump(u, 0.265, 0.035);
            // ---- the back: the furrow of the spine between its two cords and the lats' and trapezius's edges; the spine's knobs and the shoulder blades
            double behind = Smooth(1.35, 1.9, fa), spine = Band(u, 0.06, 0.9, 0.05);
            if (behind > 0)
            {
                m -= 0.004 * spine * Hump(back, 0, 0.055);
                m += 0.0035 * Hump(back, 0.2, 0.085) * Band(u, 0.04, 0.45, 0.08);
                m -= 0.0014 * behind * Hump(Segment(fa, u * 3, 1.7, 1.05, 2.55, 1.86), 0, 0.12);
                m -= 0.0012 * Hump(Segment(back, u * 3, 0, 1.35, 0.45, 2.64), 0, 0.11);
                m -= 0.0025 * Hump(back, 0.33, 0.07) * Hump(u, 0.07, 0.025);
                double knob = Math.Max(0, Math.Cos(u / 0.065 * Math.PI * 2));
                b += 0.0036 * spine * knob * knob * Hump(back, 0, 0.05);
                double plate = Triangle(back, u * 3, 0.36, 2.79, 0.5, 1.86, 1.1, 2.7), blade = Fall(-0.12, 0.12, plate);
                m += 0.002 * behind * blade;
                b += behind * (0.008 * blade - 0.006 * Hump(plate, 0.13, 0.09) * Fall(0.45, 0.9, back) + 0.0048 * Hump(Segment(back, u * 3, 0.38, 2.67, 1.05, 2.88), 0, 0.06));
            }
            // (let go where the arms, the neck and the hips take the skin over)
            double open = Smooth(-0.12, -0.05, u) * Fall(1.03, 1.12, u) * (1 - Hump(fa, 1.6, 0.35) * Smooth(0.8, 0.9, u));
            return new Place { Muscle = m * open, Bone = b * open };
        }

        private static Place Neck(double t, double signed, bool female)
        {
            double fa = Math.Abs(signed), open = Smooth(-0.08, 0.0, t) * Fall(0.4, 0.58, t);
            double cord = Hump(fa, 0.6 + 0.35 * Clamp(t / 0.6), 0.2) * Band(t, -0.02, 0.55, 0.08), pit = Hump(fa, 0, 0.2) * Hump(t, 0.02, 0.07);
            return new Place
            {
                Muscle = open * (0.003 * cord - 0.002 * pit),
                Bone = open * (0.004 * cord - 0.003 * pit - 0.0025 * Hump(fa, 1.15, 0.2) * Band(t, 0, 0.4, 0.08) + (female ? 0 : 0.0035 * Hump(fa, 0, 0.13) * Hump(t, 0.32, 0.06))),
            };
        }

        /// <summary>How near (0 to 1) a wandering vein runs, on a limb <paramref name="radius"/> m thick, about the angle <paramref name="at"/> from the front (to the outside).</summary>
        private static double Vein(double t, double turned, double at, double radius, double seed)
        {
            double d = turned - at - 0.28 * Math.Sin(4.7 * t + seed) - 0.12 * Math.Sin(12.1 * t + 1.2 * seed);
            return Hump(Math.Atan2(Math.Sin(d), Math.Cos(d)) * radius, 0, 0.0028);
        }

        /// <summary>A limb: <paramref name="t"/> 0 at its root and 1 at its end, <paramref name="turned"/> the angle from the front to the outside (inside: under 0).</summary>
        private static Place Limb(int region, double t, double turned)
        {
            double fa = Math.Abs(turned), behind = Math.PI - fa, side = Math.Sin(turned), m = 0, b = 0, flush = 0;
            if (region == 1)
            {
                // the deltoid's V, the biceps before and the triceps behind with the groove between, its horseshoe; the shoulder's point, the elbow's three
                double insertion = 0.42 - 0.18 * Clamp((Math.Sqrt((fa - Math.PI / 2) * (fa - Math.PI / 2) + 0.04) - 0.2) / 1.1), root = Smooth(-0.15, 0.08, t);
                m -= 0.0035 * Hump(t, insertion, 0.035) * Smooth(-0.6, 0.2, side);
                m += 0.0025 * root * Fall(insertion - 0.08, insertion + 0.02, t) * Smooth(-0.4, 0.3, side);
                m -= 0.0036 * Hump(fa, Math.PI / 2 + 0.5 * (t - 0.6), 0.2) * Band(t, 0.5, 0.75, 0.22);
                m += 0.0025 * Hump(fa, 0, 0.5) * Hump(t, 0.6, 0.15);
                m -= 0.0024 * Hump(behind, 0, 0.35) * Hump(t, 0.7, 0.05);
                m += 0.0004 * Math.Max(Vein(t, turned, 0.45, 0.04, 1.3), Vein(t, turned, -0.75, 0.04, 3.2)) * Band(t, 0.3, 0.9, 0.1);
                b += 0.004 * Hump(t, -0.06, 0.05) * Hump(turned, Math.PI / 2, 0.6);
                b += 0.005 * Hump(t, 0.98, 0.04) * Hump(behind, 0, 0.5) + 0.003 * Hump(t, 0.95, 0.035) * Hump(fa, Math.PI / 2, 0.3);
                flush = Hump(t, 0.99, 0.05) * Hump(behind, 0, 0.7);
            }
            else if (region == 2)
            {
                // the brachioradialis, the groove between flexors and extensors, the wrist's two cords and veins; the ulna's edge from the elbow to its knob
                m += 0.0032 * Hump(turned, 0.6, 0.45) * Hump(t, 0.2, 0.13);
                m -= 0.0028 * Hump(turned, 1.9 - 0.7 * t, 0.17) * Band(t, 0.2, 0.5, 0.2) + 0.0026 * Hump(turned, -1.5 - 0.5 * t, 0.17) * Band(t, 0.2, 0.45, 0.2);
                m += 0.0016 * (Hump(turned, 0.12, 0.09) + Hump(turned, -0.2, 0.09)) * Band(t, 0.8, 0.88, 0.16);
                m += 0.0004 * Math.Max(Math.Max(Vein(t, turned, 0.3, 0.032, 2.1), Vein(t, turned, 1.4, 0.032, 5.9)), 0.8 * Vein(t, turned, 2.6, 0.032, 4.2)) * Band(t, 0.08, 0.9, 0.08);
                b += 0.0025 * Hump(behind, 0.15 + 0.35 * t, 0.2) * Band(t, 0.1, 0.75, 0.14) + 0.004 * Hump(t, 0.04, 0.05) * Hump(behind, 0, 0.45);
                b += 0.005 * Hump(t, 0.95, 0.04) * Hump(turned, Math.PI * 0.6, 0.4);
                b -= 0.002 * Hump(fa, Math.PI / 2, 0.3) * Band(t, 0.2, 0.75, 0.12);
                flush = 0.5 * Hump(t, 0.02, 0.06) * Hump(behind, 0, 0.7);
            }
            else if (region == 3)
            {
                // the quadriceps' sweep, its middle, the teardrop over the knee, the grooves between and the band outside; the hamstrings' cords; the kneecap
                double root = Smooth(-0.02, 0.12, t);
                m += 0.0038 * Hump(turned, 0.95, 0.38) * Hump(t, 0.5, 0.22) + 0.0028 * Hump(turned, 0.05, 0.28) * Hump(t, 0.42, 0.22) + 0.0045 * Hump(turned, -0.75, 0.3) * Hump(t, 0.82, 0.08);
                m -= 0.003 * (Hump(turned, 0.75 - 0.5 * t, 0.12) * Band(t, 0.35, 0.65, 0.22) + Hump(turned, -0.1 - 0.45 * t, 0.12) * Band(t, 0.45, 0.72, 0.2));
                m -= 0.003 * Hump(turned, 1.5 + 0.35 * t, 0.16) * Band(t, 0.35, 0.7, 0.22) + 0.0025 * Hump(turned, -0.9 - 0.9 * t, 0.2) * Band(t, 0.3, 0.6, 0.2);
                m += 0.0022 * Hump(behind, 0.55, 0.15) * Band(t, 0.85, 0.93, 0.13) - 0.002 * Hump(behind, 0.1, 0.18) * Band(t, 0.35, 0.65, 0.2);
                m *= root;
                Knee(Math.Sqrt((t - 0.985) / 0.045 * ((t - 0.985) / 0.045) + turned / 0.42 * (turned / 0.42)), ref m, ref b, ref flush);
                b += 0.003 * Hump(t, 0.96, 0.05) * Hump(fa, Math.PI / 2, 0.35);
            }
            else
            {
                // the calf's two heads and the line between, the heel's cord; the kneecap's foot, the shin's edge, the ankle's knobs
                m += 0.0038 * (Hump(turned, Math.PI - 0.5, 0.35) * Hump(t, 0.28, 0.1) + Hump(turned, -(Math.PI - 0.55), 0.35) * Hump(t, 0.33, 0.11));
                m -= 0.003 * Hump(behind, 0, 0.16) * Band(t, 0.22, 0.38, 0.14) + 0.0024 * Hump(turned, 1.75 - 0.4 * t, 0.17) * Band(t, 0.22, 0.5, 0.18);
                m -= 0.002 * Hump(t, 0.8, 0.12) * Hump(behind, 0.45, 0.2);
                Knee(Math.Sqrt((t + 0.015) / 0.045 * ((t + 0.015) / 0.045) + turned / 0.42 * (turned / 0.42)), ref m, ref b, ref flush);
                b += 0.0022 * Hump(turned, 0, 0.3) * Hump(t, 0.09, 0.03);
                b += 0.004 * Hump(turned, 0.1 - 0.2 * t, 0.2) * Band(t, 0.18, 0.7, 0.16) - 0.0015 * Hump(turned, 0.55, 0.2) * Band(t, 0.15, 0.8, 0.1);
                b += 0.0035 * Hump(t, 0.93, 0.035) * Hump(fa, Math.PI / 2, 0.4);
                flush += 0.3 * Hump(t, 0.95, 0.04);
            }
            return new Place { Muscle = m, Bone = b, Flush = flush };
        }

        /// <summary>The kneecap, on the thigh's end and the shin's head alike: <paramref name="cap"/> 1 at its rim.</summary>
        private static void Knee(double cap, ref double m, ref double b, ref double flush)
        {
            m += 0.0015 * Fall(0.7, 1.25, cap) - 0.0008 * Hump(cap, 1.25, 0.32);
            b += 0.0045 * Fall(0.7, 1.25, cap) - 0.0022 * Hump(cap, 1.25, 0.32);
            flush += 0.35 * Fall(0.5, 1.4, cap);
        }

        /// <summary>The place at <paramref name="t"/> along tile <paramref name="tile"/> of the skin's map and <paramref name="angle"/> round it from the front (to the man's left).</summary>
        public static Place At(int tile, double t, double angle, bool female)
        {
            double signed = Math.Atan2(Math.Sin(angle), Math.Cos(angle));
            // (nobody is drawn with a rule: every line wanders a few millimetres)
            t += 0.007 * Math.Sin(3 * signed + 5 * t) * Math.Sin(11 * t + 1.3 * tile) + 0.004 * Math.Sin(7 * signed - 9 * t + tile);
            signed += 0.035 * Math.Sin(13 * t + 0.7 * tile) + 0.02 * Math.Sin(29 * t + 2.1 + tile);
            if (tile == 0) return Trunk(t, signed, female);
            if (tile == 1) return Neck(t, signed, female);
            return Limb(1 + (tile - 2) % 4, t, tile < 6 ? signed : -signed);
        }

        private static Maps Make(bool female)
        {
            var maps = new Maps { Slopes = new float[Width * Height * 4], Form = new byte[Width * Height * 4] };
            for (int i = 0; i < maps.Form.Length; i += 4) { maps.Form[i] = maps.Form[i + 1] = 128; }
            const int g = (int)FitFinishTables.DetailGutter;
            // (each right limb is its left one's mirror image, column for column)
            for (int tile = 0; tile < 10; tile++)
            {
                int w = (int)FitFinishTables.TileW[tile], h = (int)FitFinishTables.TileH[tile], x0 = (int)FitFinishTables.TileX[tile], y0 = (int)FitFinishTables.TileY[tile];
                int round = w - 2 * g - 1, tall = h - 2 * g - 1;
                double from = FitFinishTables.TileFrom[tile], to = FitFinishTables.TileTo[tile];
                var places = new Place[round * (tall + 1)];
                Parallel.For(0, tall + 1, row =>
                {
                    for (int c = 0; c < round; c++) places[row * round + c] = At(tile, from + (to - from) * row / tall, c * 2 * Math.PI / round, female);
                });
                // (no edge of a muscle is as hard as a rule's: a few millimetres are run together, more of the muscle's than of the bone's)
                Soften(places, round, tall + 1, tile == 0 ? 3 : 1);
                Place On(int row, int column) => places[Math.Min(tall, Math.Max(0, row)) * round + ((column % round) + round) % round];
                // (what stands over the skin round it: against the mean of a ring about 1 cm out)
                int acrossBy = Math.Max(2, w / 80), upBy = Math.Max(3, h / 55);
                for (int row = 0; row < h; row++)
                    for (int c = 0; c < w; c++)
                    {
                        int r = row - g, a = c - g, to4 = ((y0 + row) * Width + x0 + c) * 4;
                        Place here = On(r, a), left = On(r, a - 1), right = On(r, a + 1), under = On(r - 1, a), over = On(r + 1, a);
                        bool end = r <= 0 || r >= tall;
                        maps.Slopes[to4] = (float)((right.Muscle - left.Muscle) / 2);
                        maps.Slopes[to4 + 1] = end ? 0 : (float)((over.Muscle - under.Muscle) / 2);
                        maps.Slopes[to4 + 2] = (float)((right.Bone - left.Bone) / 2);
                        maps.Slopes[to4 + 3] = end ? 0 : (float)((over.Bone - under.Bone) / 2);
                        Place e = On(r, a - acrossBy), f = On(r, a + acrossBy), n = On(r + upBy, a), s = On(r - upBy, a);
                        maps.Form[to4] = Stands(here.Muscle - (e.Muscle + f.Muscle + n.Muscle + s.Muscle) / 4);
                        maps.Form[to4 + 1] = Stands(here.Bone - (e.Bone + f.Bone + n.Bone + s.Bone) / 4);
                        maps.Form[to4 + 2] = (byte)(255 * Clamp(here.Flush));
                    }
            }
            return maps;
        }

        /// <summary>Each place the mean of its neighbours, across (round and round) and up, <paramref name="times"/> over; the bones' once.</summary>
        private static void Soften(Place[] places, int round, int rows, int times)
        {
            var was = new Place[places.Length];
            for (int time = 0; time < times; time++)
            {
                Array.Copy(places, was, places.Length);
                for (int row = 0; row < rows; row++)
                    for (int c = 0; c < round; c++)
                    {
                        double muscle = 0, bone = 0;
                        for (int up = -1; up <= 1; up++)
                            for (int on = -1; on <= 1; on++)
                            {
                                Place from = was[Math.Min(rows - 1, Math.Max(0, row + up)) * round + (c + on + round) % round];
                                double share = (up == 0 ? 0.5 : 0.25) * (on == 0 ? 0.5 : 0.25);
                                muscle += share * from.Muscle;
                                bone += share * from.Bone;
                            }
                        places[row * round + c].Muscle = muscle;
                        if (time == 0) places[row * round + c].Bone = bone;
                    }
            }
        }

        /// <summary>4 mm over the skin round it is all the byte holds.</summary>
        private static byte Stands(double by) => (byte)Math.Round(128 + 127 * Clamp(by / 0.004, -1, 1));
    }
}
