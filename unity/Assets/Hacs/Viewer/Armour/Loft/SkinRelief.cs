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

        /// <param name="starved">How starved he is, as his face and frame are drawn by (<see cref="BaseRecord.Starve"/>: none from a body mass index of 18.5, all at 14, and only without fat).</param>
        internal static SkinBuild Of(ArmourSculpt.Traits traits, double starved)
        {
            var build = new SkinBuild();
            double shaped = Smooth(0, 0.75, traits.Developed);
            ArmourSculpt.Region[] parts = { traits.Trunk, traits.Arm, traits.Fore, traits.Thigh, traits.Shank };
            for (int r = 0; r < Regions; r++)
            {
                // (the trunk's fat is thicker for the same man than a limb's: skinrules.js's own two scales)
                double defined = r == 0 ? 1 - Smooth(0.007, 0.030, parts[r].Fat) : 1 - Smooth(0.005, 0.018, parts[r].Fat), lean = Clamp(parts[r].Lean);
                build.Muscle[r] = (float)(defined * lean * (0.15 + 0.95 * shaped) * (1 - 0.8 * starved));
                // (bone stands out where both the fat and the muscle over it are gone, on the starved; a lean man who eats shows a trace, his collar bones and knees)
                build.Bone[r] = (float)(lean * (0.12 * Clamp(parts[r].Bony) + 0.95 * starved));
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

        private const double RibSpacing = 0.052, ArchFront = 0.59, ArchSide = 0.41;
        private static readonly double[] AbsLow = { 0.0, 0.265, 0.38, 0.49 }, AbsHigh = { 0.25, 0.37, 0.48, 0.585 };

        private static double ArchAt(double fa) => ArchSide + (ArchFront - ArchSide) * Math.Pow(Fall(0, 1.35, fa), 0.8);

        /// <summary>The trunk: <paramref name="u"/> 0 at the hip joints and 1 at the neck's base, <paramref name="signed"/> the angle from the front (either side the same).</summary>
        private static Place Trunk(double u, double signed, bool female)
        {
            double fa = Math.Abs(signed), back = Math.PI - fa, m = 0, b = 0;
            // ---- muscle, before: the rectus in its blocks (its column narrows to the pubis; the blocks a little out of step, left and right, as most men's are)
            double abs = female ? 0.6 : 1, outer = 0.32 + 0.14 * Smooth(0, 0.5, u), step = signed > 0 ? 0.006 : -0.006;
            m += 0.003 * abs * Band(fa, 0, outer - 0.03, 0.1) * Band(u, 0.05, 0.56, 0.08);
            double across = Clamp(fa / outer);
            if (across > 0 && across < 1)
            {
                double along = 0;
                for (int row = 0; row < 4; row++)
                {
                    double share = (u + step - AbsLow[row]) / (AbsHigh[row] - AbsLow[row]);
                    if (share > 0 && share < 1) along = Math.Max(along, Math.Pow(Math.Sin(Math.PI * share), 0.8) * (row == 0 ? 0.35 : 1));
                }
                m += 0.0055 * abs * Math.Pow(Math.Sin(Math.PI * across), 0.8) * along;
            }
            m -= 0.004 * abs * Hump(fa, outer + 0.06, 0.08) * Band(u, 0.1, 0.5, 0.12);
            // (the obliques' swell over the hip and the V under it; the serratus's fingers, slanting down and forward)
            m += 0.006 * Hump(fa, 1.1, 0.4) * Hump(u, 0.2, 0.08);
            m -= 0.005 * Hump(Segment(fa, u * 4, 1.05, 0.45, 0.24, -0.25), 0, 0.17);
            for (int k = 0; k < 4; k++) m += 0.0045 * Hump(u - (0.475 + 0.047 * k) + 0.09 * (fa - 1.1), 0, 0.016) * Hump(fa, 1.0 + 0.06 * k, 0.2);
            // (the chest: a broad slab from the breastbone to the armpit, its lower edge a shelf that climbs outward, thin under the collar bone)
            if (!female)
            {
                double edge = 0.655 + 0.012 * Smooth(0.6, 0.1, fa) + 0.075 * Smooth(0.6, 1.35, fa), wide = Smooth(0.0, 0.3, fa) * Fall(1.0, 1.6, fa);
                m += 0.011 * wide * Smooth(edge - 0.03, edge + 0.045, u) * Fall(0.72, 0.99, u);
                m -= 0.003 * wide * Hump(u, edge - 0.03, 0.025);
            }
            // ---- bone, before: the ribs from the spine down round the side and forward, no two alike, sunk toward the breastbone, where they are gristle, and under the
            // chest, the shoulder and the blade; the arch, the breastbone, the notch; the collar bones and their hollows
            double droop = 0.17 * Fall(Math.PI / 2, Math.PI - 0.1, fa) + 0.10 * Fall(0.55, Math.PI / 2, fa) - 0.10 * Fall(0.1, 0.6, fa);
            double w = (u + droop) / RibSpacing + 0.16 * Math.Sin(2.3 * u / RibSpacing + 1.1) + 0.05 * Math.Sin(4 * signed + 9 * u), rib = Math.Cos(2 * Math.PI * w);
            double own = 0.78 + 0.22 * Math.Sin(2.6 * Math.Floor(w + 0.5) + (signed > 0 ? 0.6 : 0));
            double arch = fa < 1.9 ? ArchAt(fa) : ArchSide - 0.12 * Smooth(1.9, 2.6, fa), shoulder = Smooth(0.68, 0.78, u) * Band(fa, 1.15, 1.9, 0.3);
            double cage = Smooth(arch - 0.01, arch + 0.06, u) * Fall(0.80, 0.93, u) * (1 - shoulder);
            b += 0.0032 * own * (rib - 0.25 * Math.Cos(4 * Math.PI * w)) * cage * (0.25 + 0.75 * Smooth(0.35, 0.95, fa)) * Smooth(0.08, 0.3, fa) * Smooth(0.2, 0.5, back)
                * (1 - 0.85 * Hump(back, 0.72, 0.42) * Smooth(0.56, 0.68, u)) * (1 - (female ? 0.95 : 0.6) * Hump(u, 0.75, 0.12) * Hump(fa, 0.62, 0.5));
            double front = ArchAt(fa), near = Fall(1.3, 1.9, fa);
            b += 0.005 * Hump(u, front, 0.028) * near;
            b -= 0.004 * Fall(front - 0.09, front - 0.01, u) * Smooth(0.14, 0.26, u) * near;
            b += 0.002 * Hump(fa, 0, 0.09) * Band(u, 0.62, 0.95, 0.04);
            b -= 0.0025 * Hump(fa, 0, 0.12) * Hump(u, ArchFront + 0.02, 0.03);
            b -= 0.005 * Hump(fa, 0, 0.16) * Hump(u, 1.0, 0.03);
            double shaft = 0.962 + 0.03 * Clamp((fa - 0.14) / 1.3), span = Smooth(0.05, 0.3, fa) * Fall(1.0, 1.5, fa);
            b += 0.006 * span * Hump(u, shaft, 0.02);
            b -= 0.0035 * span * Hump(u, shaft + 0.045, 0.024);
            b -= 0.0035 * span * Hump(u, shaft - 0.05, 0.03);
            // (the hip: the crest from its front spine back and up round the side, a hollow over it)
            double crest = Math.Min(Segment(fa, u * 4, 0.86, 0.30, 1.25, 0.72), Segment(fa, u * 4, 1.25, 0.72, 2.3, 0.80));
            b += 0.0055 * Hump(crest, 0, 0.18) + 0.0035 * Hump(fa, 0.86, 0.17) * Hump(u, 0.08, 0.04);
            b -= 0.003 * Hump(fa, 1.25, 0.6) * Hump(u, 0.275, 0.045);
            // ---- the back: the furrow of the spine between its two cords, the lats' sweep from the loin to the armpit, the trapezius's kite, the muscle on the shoulder blade;
            // the spine's knobs and the blade itself
            double behind = Smooth(1.35, 1.9, fa), spine = Band(u, 0.06, 0.9, 0.06);
            if (behind > 0)
            {
                m -= 0.007 * spine * Hump(back, 0, 0.11);
                m += 0.006 * Hump(back, 0.27, 0.14) * Band(u, 0.05, 0.42, 0.14);
                double lat = 0.36 + 0.24 * Smooth(0.25, 1.2, back);
                m += 0.0065 * behind * Smooth(0.2, 0.5, back) * Smooth(lat - 0.07, lat + 0.07, u) * Fall(0.62, 0.78, u) * Fall(1.35, 1.75, back);
                m -= 0.003 * Hump(Segment(back, u * 3, 0, 1.4, 0.5, 2.55), 0, 0.17);
                m += 0.006 * Hump(back, 0.8, 0.3) * Hump(u, 0.8, 0.07) + 0.004 * Hump(back, 0.25, 0.16) * Hump(u, 0.82, 0.12);
                m -= 0.004 * Hump(Segment(back, u * 3, 0.55, 2.02, 1.25, 2.3), 0, 0.12);
                m -= 0.0025 * Hump(back, 0.33, 0.1) * Hump(u, 0.07, 0.03);
                double knob = Math.Max(0, Math.Cos(u / 0.065 * Math.PI * 2));
                b += 0.0035 * spine * knob * knob * Hump(back, 0, 0.07);
                double plate = Triangle(back, u * 3, 0.36, 2.79, 0.5, 1.86, 1.1, 2.7), blade = Fall(-0.16, 0.16, plate);
                b += behind * (0.008 * blade - 0.003 * Hump(plate, 0.2, 0.13) * Fall(0.45, 0.9, back) + 0.004 * Hump(Segment(back, u * 3, 0.38, 2.67, 1.0, 2.8), 0, 0.09));
            }
            // (let go where the arms, the neck and the hips take the skin over)
            double open = Smooth(-0.12, -0.05, u) * Fall(1.0, 1.08, u) * (1 - Hump(fa, 1.6, 0.35) * Smooth(0.8, 0.9, u));
            return new Place { Muscle = m * open, Bone = b * open };
        }

        private static Place Neck(double t, double signed, bool female)
        {
            double fa = Math.Abs(signed), open = Smooth(-0.08, 0.0, t) * Fall(0.3, 0.5, t);
            double cord = Hump(fa, 0.6 + 0.35 * Clamp(t / 0.6), 0.32) * Band(t, -0.02, 0.55, 0.08), pit = Hump(fa, 0, 0.2) * Hump(t, 0.02, 0.07);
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
                // the deltoid's cap running down to its point, the biceps before and the triceps behind with a trough between; the shoulder's point, the elbow's three
                double insertion = 0.44 - 0.2 * Clamp((Math.Sqrt((fa - Math.PI / 2) * (fa - Math.PI / 2) + 0.04) - 0.2) / 1.1), outside = Smooth(-0.5, 0.25, side);
                m += 0.008 * Smooth(-0.2, 0.05, t) * Fall(insertion - 0.13, insertion + 0.03, t) * outside;
                m -= 0.003 * Hump(t, insertion + 0.05, 0.05) * outside;
                m += 0.008 * Hump(fa, 0.05, 0.62) * Hump(t, 0.63, 0.2);
                m += 0.007 * Hump(behind, 0.35, 0.5) * Hump(t, 0.5, 0.2) - 0.003 * Hump(behind, 0, 0.35) * Hump(t, 0.76, 0.07);
                m -= 0.004 * Hump(fa, Math.PI / 2 + 0.5 * (t - 0.6), 0.28) * Band(t, 0.5, 0.75, 0.22);
                m += 0.0003 * Math.Max(Vein(t, turned, 0.45, 0.04, 1.3), Vein(t, turned, -0.75, 0.04, 3.2)) * Band(t, 0.45, 0.8, 0.15);
                b += 0.004 * Hump(t, -0.06, 0.06) * Hump(turned, Math.PI / 2, 0.6);
                b += 0.004 * Hump(t, 0.98, 0.06) * Hump(behind, 0, 0.6) + 0.003 * Hump(t, 0.95, 0.05) * Hump(fa, Math.PI / 2, 0.4);
                flush = Hump(t, 0.99, 0.05) * Hump(behind, 0, 0.7);
                // (nothing where the trunk's skin begins: its map ends in nothing there, and the line between the two was a hard edge over the shoulder's back)
                m *= Smooth(0.02, 0.2, t); b *= Smooth(0.02, 0.2, t);
            }
            else if (region == 2)
            {
                // the brachioradialis, the flexors and the extensors with a trough between, the wrist's cords and veins; the ulna's edge from the elbow to its knob
                m += 0.007 * Hump(turned, 0.7, 0.55) * Hump(t, 0.2, 0.17) + 0.005 * Hump(turned, -0.7, 0.5) * Hump(t, 0.25, 0.17) + 0.005 * Hump(behind, 0.5, 0.5) * Hump(t, 0.3, 0.2);
                m -= 0.0032 * Hump(turned, 1.75 - 0.6 * t, 0.24) * Band(t, 0.2, 0.5, 0.2) + 0.003 * Hump(turned, 0.05, 0.22) * Band(t, 0.12, 0.4, 0.16);
                m += 0.001 * (Hump(turned, 0.12, 0.12) + Hump(turned, -0.25, 0.12)) * Band(t, 0.8, 0.88, 0.16);
                m += 0.0003 * Math.Max(Math.Max(Vein(t, turned, 0.3, 0.032, 2.1), Vein(t, turned, 1.4, 0.032, 5.9)), 0.8 * Vein(t, turned, 2.6, 0.032, 4.2)) * Band(t, 0.2, 0.8, 0.15);
                b += 0.0025 * Hump(behind, 0.15 + 0.35 * t, 0.3) * Band(t, 0.12, 0.75, 0.15) + 0.003 * Hump(t, 0.04, 0.07) * Hump(behind, 0, 0.5);
                b += 0.004 * Hump(t, 0.95, 0.05) * Hump(turned, Math.PI * 0.6, 0.45);
                b -= 0.002 * Hump(fa, Math.PI / 2, 0.4) * Band(t, 0.25, 0.7, 0.18);
                flush = 0.5 * Hump(t, 0.02, 0.06) * Hump(behind, 0, 0.7);
            }
            else if (region == 3)
            {
                // the quadriceps: the outer sweep, the middle, the teardrop over the knee, troughs between them; the hamstrings; the kneecap
                m += 0.008 * Hump(turned, 0.95, 0.45) * Hump(t, 0.55, 0.25) + 0.006 * Hump(turned, 0.05, 0.32) * Hump(t, 0.45, 0.25) + 0.0085 * Hump(turned, -0.72, 0.36) * Hump(t, 0.78, 0.11);
                m -= 0.0035 * (Hump(turned, 0.75 - 0.5 * t, 0.17) * Band(t, 0.35, 0.65, 0.22) + Hump(turned, -0.1 - 0.45 * t, 0.17) * Band(t, 0.45, 0.72, 0.2));
                m -= 0.0035 * Hump(turned, 1.5 + 0.35 * t, 0.22) * Band(t, 0.35, 0.7, 0.22) + 0.003 * Hump(turned, -0.9 - 0.9 * t, 0.26) * Band(t, 0.3, 0.6, 0.2);
                m += 0.005 * Hump(behind, 0.45, 0.35) * Hump(t, 0.5, 0.25) + 0.0025 * Hump(behind, 0.6, 0.2) * Band(t, 0.85, 0.93, 0.13);
                m *= Smooth(-0.02, 0.15, t);
                Knee((t - 0.985) / 0.075, turned, ref m, ref b, ref flush);
            }
            else
            {
                // the calf's two heads and the line between, the heel's cord; the kneecap's foot, the shin's edge, the ankle's knobs
                m += 0.0085 * (Hump(turned, Math.PI - 0.62, 0.45) * Hump(t, 0.27, 0.13) + Hump(turned, -(Math.PI - 0.7), 0.48) * Hump(t, 0.31, 0.14));
                m -= 0.003 * Hump(behind, 0, 0.2) * Band(t, 0.24, 0.38, 0.14) + 0.003 * Hump(turned, 1.75 - 0.4 * t, 0.22) * Band(t, 0.22, 0.5, 0.18);
                m += 0.003 * Hump(turned, 0.65, 0.35) * Hump(t, 0.3, 0.18) - 0.002 * Hump(t, 0.8, 0.12) * Hump(behind, 0.5, 0.25);
                Knee((t + 0.015) / 0.075, turned, ref m, ref b, ref flush);
                b += 0.0032 * Hump(turned, 0.1 - 0.2 * t, 0.3) * Band(t, 0.2, 0.7, 0.18);
                b += 0.003 * Hump(t, 0.93, 0.045) * Hump(fa, Math.PI / 2, 0.45);
                flush += 0.3 * Hump(t, 0.95, 0.04);
            }
            return new Place { Muscle = m, Bone = b, Flush = flush };
        }

        /// <summary>The kneecap, on the thigh's end and the shin's head alike, a low rise with no rim, a dip either side and its cord under it: <paramref name="up"/> 0 at its middle.</summary>
        private static void Knee(double up, double turned, ref double m, ref double b, ref double flush)
        {
            double cap = Math.Exp(-up * up - turned / 0.5 * (turned / 0.5)), dips = Hump(Math.Abs(turned), 1.0, 0.35) * Hump(up, 0, 0.8);
            m += 0.0025 * cap - 0.0015 * dips;
            b += 0.005 * cap - 0.002 * dips + 0.0015 * Hump(turned, 0, 0.3) * Hump(up, 1.6, 0.6);
            flush += 0.35 * cap;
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
                Soften(places, round, tall + 1, tile == 0 ? 4 : 1);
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
