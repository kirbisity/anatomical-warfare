using System;
using System.Collections.Generic;
using Hacs.Sim;

namespace Hacs.Viewer
{
    /// <summary>
    /// Unity's own (owner 12-25: the shape of the man himself): the placed base skin mended where it is not a man's, measured against anthropometry
    /// (unity/Docs~/lead/BODY-SHAPE.md has the numbers). Three places, each in the skin as <see cref="BaseBody"/> places it at rest, each smooth, none moving a joint
    /// or a bind frame, so no fight changes and every pose follows by the same weights:
    /// <para>the shoulder: the deltoid stood 9.4 cm outside the shoulder joint on the standard man (55.6 cm across; a man of his 75 kg has about 49) with a level
    /// top, a box. It is drawn in to the humeral head and the muscle over it (<see cref="DeltoidOverJoint"/> of his height, and his own upper arm's radius), and the
    /// corner between its top and its side is rounded (the box's superellipse brought to an ellipse);</para>
    /// <para>the waist: the lean builds' waist was a wasp's (67 cm, 16 cm deep, on the standard man): never less round than <see cref="WaistOverHeight"/> of his
    /// height, let out by <see cref="WaistMost"/> at most, the belly and the small of the back more than the flanks;</para>
    /// <para>the leg: the modelled thigh eased into the sim's thin ring above the knee (34 cm round there, a real 40), which read as a step: the lower thigh,
    /// the knee and the top of the calf are filled, so the leg runs as one line.</para>
    /// The neck (but for the prototype <see cref="Neck"/>, off), the forearm from its middle down, the wrist and the hand's end are not touched.
    /// A man under a kit modelled on the unmended body keeps it (<see cref="BodyRecord.KitShape"/>).
    /// </summary>
    public static class BodyForm
    {
        /// <summary>The switch (off: the page's body, bit for bit). A run started with <c>-bodyFormOff</c> draws the old body (before-and-after sheets).</summary>
        public static bool On = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-bodyFormOff") < 0;

        /// <summary>The crowd's base mesh mended by the same measures (<c>-bodyFormCrowdOff</c>: not).</summary>
        public static bool Crowd = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-bodyFormCrowdOff") < 0;

        /// <summary>NOT YET SEEN, off: the clothes cut to the mended body (FitCloth: the sleeve's head closed on the shoulder's cap, the cloth drawn in under a belt).
        /// On for a run started with <c>-bodyFormCut</c>.</summary>
        public static bool Cut = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-bodyFormCut") >= 0;

        /// <summary>The shoulder joint's middle to the deltoid's side, less the upper arm's radius, over the reference height: the humeral head's half and the muscle's thickness over the arm's own.</summary>
        public const double DeltoidOverJoint = 0.022;
        /// <summary>How far down the arm from the joint the drawing-in fades out (m at the reference height): the deltoid's insertion.</summary>
        public const double CapDown = 0.20, CapFull = 0.04;
        /// <summary>The least waist girth over height (lean trained men: 0.43 to 0.46), and the most a waist is let out.</summary>
        public const double WaistOverHeight = 0.44, WaistMost = 1.12;
        /// <summary>The lower thigh's swell (of its radius, at its most, 0.84 of the way to the knee), what is left of it at the knee, and the top of the calf's.</summary>
        public const double ThighSwell = 0.16, KneeKeeps = 0.60, CalfSwell = 0.096;
        public const double ReferenceHeight = 1.7424;

        private static double Smooth(double a, double b, double x)
        {
            double u = Math.Min(1, Math.Max(0, (x - a) / (b - a)));
            return u * u * (3 - 2 * u);
        }

        private static bool IsArm(int part) => part == BaseRig.LUpper || part == BaseRig.LFore || part == BaseRig.RUpper || part == BaseRig.RFore;

        /// <summary>
        /// Mend <paramref name="placed"/> (xyz a point, float32, the JS world's axes: x forward, y up, z to his left; at rest, upright) in place.
        /// <paramref name="joints"/>: the joints the skin is placed on, by <see cref="P"/>; <paramref name="armRadius"/>: his upper arm's skin radius (m).
        /// </summary>
        public static void Mend(float[] placed, BaseRig rig, D3[] joints, BodyRecord body, List<int>[] neighbours)
        {
            int n = rig.Sources;
            double height = body.HeightM, armRadius = body.SkinRadius(BodyRecord.LUpperArmSegment);
            Man man = Man.Of(body, rig);
            double s = height / ReferenceHeight;
            // how much of each point is the arm's (the waist leaves the hanging forearm alone)
            var notArm = new double[n];
            for (int v = 0; v < n; v++)
            {
                bool own = IsArm(rig.Part[v]), other = IsArm(rig.Part2[v]);
                double blend = rig.Part2[v] != rig.Part[v] ? Math.Min(1, Math.Max(0, rig.Blend[v])) : 0;
                double arm = (own ? 1 - blend : 0) + (other ? blend : 0);
                notArm[v] = 1 - arm;
            }
            // (a trained man's deltoid stands out past an untrained one's, a woman's less)
            Shoulders(placed, n, joints, s, armRadius, DeltoidOverJoint + (man.Female ? -0.008 : 0.013 * man.Trained - 0.004 * man.Aged));
            Waist(placed, n, notArm, height, s, man.Female ? 0.37 : WaistOverHeight);
            Trunk(placed, n, notArm, height, s, man);
            SmallOfTheBack(placed, n, notArm, height, s);
            Legs(placed, rig, joints);
            Shins(placed, rig, joints, man);
            Arms(placed, rig, joints, man, Math.Max(0.08 * s, 1.8 * armRadius));
            NeckAndTrapezius(placed, rig, joints, notArm, s, man);
            Ease(placed, rig, joints, s, neighbours);
        }

        /// <summary>The joints of the modelled builds left ledges where one part's shape runs into the next: round the shoulder's point and at the pit of the throat each point is brought toward its neighbours' middle, so the
        /// trapezius runs over the shoulder into the deltoid in one line and the collar bones' heads are no spikes. What a round of it takes from a round shoulder is given back by a push outward.</summary>
        private const int EaseRounds = 6;

        private static void Ease(float[] placed, BaseRig rig, D3[] joints, double s, List<int>[] neighbours)
        {
            int n = rig.Sources;
            var share = new double[n];
            D3 neck = joints[P.Neck];
            for (int v = 0; v < n; v++)
            {
                var at = new D3(placed[v * 3], placed[v * 3 + 1], placed[v * 3 + 2]);
                for (int side = 0; side < 2; side++)
                {
                    double off = D3.Length(D3.Sub(at, joints[side == 0 ? P.LShoulder : P.RShoulder]));
                    // (the armpit's fold stays: only what lies over the joint and beside it)
                    share[v] = Math.Max(share[v], (1 - Smooth(0.07 * s, 0.13 * s, off)) * Smooth(-0.07 * s, 0.0, at.Y - joints[side == 0 ? P.LShoulder : P.RShoulder].Y));
                }
                double x = at.X - neck.X, y = at.Y - (neck.Y + 0.03 * s), z = at.Z;
                if (x > 0) share[v] = Math.Max(share[v], 0.8 * (1 - Smooth(0.03 * s, 0.10 * s, Math.Sqrt(y * y * 0.5 + z * z))));
            }
            var at0 = new D3[n];
            for (int round = 0; round < EaseRounds; round++)
            {
                for (int v = 0; v < n; v++)
                {
                    at0[v] = new D3(placed[v * 3], placed[v * 3 + 1], placed[v * 3 + 2]);
                    if (share[v] <= 0 || neighbours[v].Count < 3) continue;
                    double x = 0, y = 0, z = 0;
                    foreach (int w in neighbours[v]) { x += placed[w * 3]; y += placed[w * 3 + 1]; z += placed[w * 3 + 2]; }
                    double k = 0.5 * share[v], m = neighbours[v].Count;
                    at0[v] = new D3(at0[v].X + (x / m - at0[v].X) * k, at0[v].Y + (y / m - at0[v].Y) * k, at0[v].Z + (z / m - at0[v].Z) * k);
                }
                for (int v = 0; v < n; v++) { placed[v * 3] = (float)at0[v].X; placed[v * 3 + 1] = (float)at0[v].Y; placed[v * 3 + 2] = (float)at0[v].Z; }
            }
        }

        /// <summary>The man's own numbers, by which his girths are judged.</summary>
        private struct Man
        {
            public double Height, Bmi, Starved, Fat, Trained, Aged;
            public bool Female;

            public static Man Of(BodyRecord body, BaseRig rig)
            {
                double bmi = body.Face?.Morph[0] ?? 0;
                // (a man with no face's record: his mass from his segments' muscle and fat: bone, organs and skin go with the muscle)
                if (!(bmi > 0))
                {
                    double muscle = 0, fat = 0;
                    for (int k = 0; k < BodyRecord.SegmentCount; k++) { muscle += body.Muscle(k); fat += body.Fat(k); }
                    bmi = (1.8 * muscle + fat) / (body.HeightM * body.HeightM) + 2.4;
                }
                double fats = body.Face?.Morph[2] ?? 0, smi = body.Face?.Morph[1] ?? 0, age = body.Face?.Morph[5] ?? 30;
                return new Man
                {
                    Fat = fats, Aged = Smooth(45, 78, age), Trained = smi > 0 ? Math.Min(1, Math.Max(0, (smi - (rig.Female ? 7.2 : 9.3)) / 3.0)) : 0, Height = body.HeightM, Bmi = Math.Min(45, Math.Max(13, bmi)), Starved = Math.Min(1, Math.Max(0, (body.Base ?? body.CrowdBase)?.Starve ?? 0)), Female = rig.Female,
                };
            }

            /// <summary>A girth of soldiers of his sex (ANSUR II's mean man of 1.756 m and BMI 27.7, woman of 1.629 m and 25.5) brought to his height and weight; <paramref name="by"/>: how much it goes with weight.</summary>
            public double Girth(double his, double her, double by)
                => (Female ? her * Height / 1.629 : his * Height / 1.756) * Math.Pow(Bmi / (Female ? 25.5 : 27.7), by);

            /// <summary>The neck's girth under the larynx (ANSUR II by BMI: men 35.3 cm under 20, 42.4 over 30; women 30.4 and 35.7, a soldier's; drawn 1.5 cm finer).</summary>
            public double Neck => Female ? (0.212 + 0.0036 * Bmi) * Height / 1.629 : (0.247 + 0.00545 * Bmi) * Height / 1.756;
        }

        /// <summary>The body cut across at <paramref name="at"/>: where the sides of the triangles of the points <paramref name="of"/> cross the plane, in its two ways (pairs); nothing farther from it than <paramref name="reach"/>.</summary>
        private static void Section(float[] placed, BaseRig rig, Func<int, bool> of, in D3 at, in D3 axis, in D3 ahead, in D3 side, double reach, List<double> ring)
        {
            ring.Clear();
            int[] triangles = rig.Triangles;
            for (int t = 0; t < triangles.Length; t++)
            {
                int a = rig.RenderSource[triangles[t]], b = rig.RenderSource[triangles[t % 3 == 2 ? t - 2 : t + 1]];
                if (a >= b) continue;
                double pa = (placed[a * 3] - at.X) * axis.X + (placed[a * 3 + 1] - at.Y) * axis.Y + (placed[a * 3 + 2] - at.Z) * axis.Z;
                double pb = (placed[b * 3] - at.X) * axis.X + (placed[b * 3 + 1] - at.Y) * axis.Y + (placed[b * 3 + 2] - at.Z) * axis.Z;
                if (pa * pb > 0 || pa == pb || !of(a) || !of(b)) continue;
                double f = pa / (pa - pb);
                var c = new D3(placed[a * 3] + (placed[b * 3] - placed[a * 3]) * f - at.X, placed[a * 3 + 1] + (placed[b * 3 + 1] - placed[a * 3 + 1]) * f - at.Y, placed[a * 3 + 2] + (placed[b * 3 + 2] - placed[a * 3 + 2]) * f - at.Z);
                double x = D3.Dot(c, ahead), y = D3.Dot(c, side);
                if (x * x + y * y > reach * reach) continue;
                ring.Add(x); ring.Add(y);
            }
        }

        /// <summary>How long a section is one way (0: the first, 1: the second).</summary>
        private static double Extent(List<double> ring, int way)
        {
            double low = double.MaxValue, high = double.MinValue;
            for (int j = way; j < ring.Count; j += 2) { low = Math.Min(low, ring[j]); high = Math.Max(high, ring[j]); }
            return high - low;
        }

        /// <summary>A section's girth and its middle (0: no whole section there).</summary>
        private static double Girth(List<double> ring, out double cx, out double cy)
        {
            cx = cy = 0;
            if (ring.Count < 16) return 0;
            double x0 = ring[0], x1 = x0, y0 = ring[1], y1 = y0;
            for (int j = 0; j < ring.Count; j += 2) { x0 = Math.Min(x0, ring[j]); x1 = Math.Max(x1, ring[j]); y0 = Math.Min(y0, ring[j + 1]); y1 = Math.Max(y1, ring[j + 1]); }
            cx = (x0 + x1) / 2; cy = (y0 + y1) / 2;
            return HullGirth(ring);
        }

        /// <summary>
        /// The calf and the ankle brought out to his own girths (never in): the modelled ankle was a third thinner than a man's, the calf of a lean man a stick. Measured where each is, the swell
        /// run smoothly from one to the next and let go at the knee and at the foot; behind the shin bone more than before it, as the calf lies.
        /// </summary>
        private static void Shins(float[] placed, BaseRig rig, D3[] joints, in Man man)
        {
            for (int side = 0; side < 2; side++)
            {
                D3 knee = joints[side == 0 ? P.LKnee : P.RKnee], foot = joints[side == 0 ? P.LFoot : P.RFoot];
                int upper = side == 0 ? BaseRig.LThigh : BaseRig.RThigh, lower = side == 0 ? BaseRig.LShin : BaseRig.RShin;
                double[] at = { 0.0, 0.30, 0.62, 0.82, 1.0 };
                double calf = man.Girth(0.392, 0.373, 0.42), ankle = man.Girth(0.229, 0.215, 0.3);
                double[] want = { 0, calf, 0.45 * calf + 0.55 * ankle, ankle, ankle * 1.04 };
                Fill(placed, rig, upper, lower, knee, foot, at, want, 1 - 0.6 * man.Starved, 0.35, 1.3);
            }
        }

        /// <summary>The arm from the deltoid's end to the wrist brought out to his own girths where it is thinner (never in): a trained man's arm stands past them already; the crowd's women had half an arm.</summary>
        private static void Arms(float[] placed, BaseRig rig, D3[] joints, in Man man, double reach)
        {
            double arm = man.Girth(0.330, 0.278, 0.55) * (1 - 0.06 * man.Aged), elbow = man.Girth(0.268, 0.228, 0.35), fore = man.Girth(0.300, 0.246, 0.42), wrist = man.Girth(0.170, 0.147, 0.2), fed = 1 - 0.7 * man.Starved;
            for (int side = 0; side < 2; side++)
            {
                D3 shoulder = joints[side == 0 ? P.LShoulder : P.RShoulder], bend = joints[side == 0 ? P.LElbow : P.RElbow], hand = joints[side == 0 ? P.LHand : P.RHand];
                int upper = side == 0 ? BaseRig.LUpper : BaseRig.RUpper, lower = side == 0 ? BaseRig.LFore : BaseRig.RFore;
                Fill(placed, rig, upper, lower, shoulder, bend, new[] { 0.02, 0.24, 0.42, 0.60, 0.76, 0.90, 1.0 }, new[] { 0, arm, arm, arm, 0.45 * arm + 0.55 * elbow, elbow, elbow }, fed, 0, 1.5, 1.0, reach, 0.85, new[] { 0, 0.95, 1.04, 1.06, 1.02, 0.96, 0.94 });
                Fill(placed, rig, upper, lower, bend, hand, new[] { 0.0, 0.18, 0.34, 0.62, 0.80, 1.0 }, new[] { elbow, fore, fore, 0.33 * fore + 0.67 * wrist, wrist, wrist }, fed, 0, 1.5, least: 0.88, deep: new[] { 0.94, 0.96, 0, 0, 0, 0 });
            }
        }

        /// <summary>A limb's girth brought out to <paramref name="want"/> (0: left) at the places <paramref name="at"/> along it, where it is thinner. <paramref name="back"/>: how much more behind than before. <paramref name="deep"/>: how deep fore and aft over how wide (0: as it is): the modelled upper arm of the older builds was a blade, half as deep as wide.</summary>
        private static void Fill(float[] placed, BaseRig rig, int upper, int lower, in D3 from, in D3 to, double[] at, double[] want, double share, double back, double most, double until = double.PositiveInfinity, double reach = 0.3, double least = 1, double[] deep = null)
        {
            int n = rig.Sources;
            D3 axis = D3.Sub(to, from);
            double length = D3.Length(axis);
            if (length <= 0) return;
            axis = D3.Scale(axis, 1 / length);
            D3 ahead = D3.Normalize(D3.Sub(D3.UnitX, D3.Scale(axis, axis.X))), side = D3.Cross(axis, ahead);
            int stops = at.Length;
            double[] k = new double[stops], ky = new double[stops], cx = new double[stops], cy = new double[stops];
            var ring = new List<double>();
            for (int i = 0; i < stops; i++)
            {
                Section(placed, rig, v => OfLeg(rig, v, upper, lower) > (rig.Crowd ? 0.3 : 0.5), D3.Add(from, D3.Scale(axis, at[i] * length)), axis, ahead, side, reach, ring);
                double girth = Girth(ring, out cx[i], out cy[i]);
                if (Trace && want[i] > 0) Console.WriteLine(FormattableString.Invariant($"   {BaseRig.Names[upper]}/{BaseRig.Names[lower]} t {at[i]:0.00} girth {girth * 100:0.0} of {want[i] * 100:0.0} ({ring.Count / 2} points)"));
                if (want[i] <= 0) continue;
                if (girth <= 0) { if (i > 0) { k[i] = k[i - 1]; ky[i] = ky[i - 1]; } continue; }
                // (under `least` of 1 a joint swollen past his own is drawn in as well)
                double by = (want[i] > girth ? Math.Min(most, want[i] / girth) : Math.Max(least, Math.Min(1, want[i] / girth))) - 1;
                k[i] = ky[i] = by * share;
                if (deep == null || deep[i] <= 0) continue;
                double dx = Extent(ring, 0), dy = Extent(ring, 1), now = Math.Sqrt(dx * dy), to2 = Math.Sqrt(deep[i]);
                k[i] = Math.Min(0.8, Math.Max(k[i], (1 + k[i]) * now * to2 / dx - 1));
                ky[i] = Math.Max(ky[i] - (i == 1 ? 0.05 : 0.3), (1 + ky[i]) * now / to2 / dy - 1);
            }
            // (where the limb runs into the body, or ends, a section is not its own: the middle of the place next to it)
            for (int i = 0; i < stops; i++)
                if (want[i] <= 0 && i + 1 < stops) { cx[i] = cx[i + 1]; cy[i] = cy[i + 1]; }
            for (int i = 1; i < stops; i++)
                if (cx[i] == 0 && cy[i] == 0) { cx[i] = cx[i - 1]; cy[i] = cy[i - 1]; }
            for (int v = 0; v < n; v++)
            {
                double own = OfLeg(rig, v, upper, lower);
                if (own <= 0) continue;
                D3 rel = D3.Sub(new D3(placed[v * 3], placed[v * 3 + 1], placed[v * 3 + 2]), from);
                double t = D3.Dot(rel, axis) / length;
                if (t <= at[0] || t > until) continue;
                int i = 0;
                while (i < stops - 2 && t > at[i + 1]) i++;
                double u = Smooth(at[i], at[i + 1], t), grow = k[i] + (k[i + 1] - k[i]) * u, wide = ky[i] + (ky[i + 1] - ky[i]) * u;
                if (grow == 0 && wide == 0) continue;
                double x = D3.Dot(rel, ahead) - (cx[i] + (cx[i + 1] - cx[i]) * u), y = D3.Dot(rel, side) - (cy[i] + (cy[i + 1] - cy[i]) * u);
                double r = Math.Sqrt(x * x + y * y);
                if (r < 1e-6) continue;
                double g = own * (1 - back * x / r);
                x *= grow; y *= wide;
                placed[v * 3] = (float)(placed[v * 3] + (ahead.X * x + side.X * y) * g);
                placed[v * 3 + 1] = (float)(placed[v * 3 + 1] + (ahead.Y * x + side.Y * y) * g);
                placed[v * 3 + 2] = (float)(placed[v * 3 + 2] + (ahead.Z * x + side.Z * y) * g);
            }
        }

        /// <summary>How far the collar bones, the pit of the throat and the trapezius between neck and shoulder are let down (m at the reference height), and the share of it behind: the pit stood 2 cm under the chin, a man's
        /// stands 8 (ANSUR II: 0.82 of his height), and the trapezius ran from the jaw to the shoulder in one slope.</summary>
        public const double CollarDown = 0.026, CollarBehind = 0.45;

        /// <summary>
        /// The neck. The collar's height is let down (most at the pit of the throat and beside the neck, nothing at the shoulder's point, the breast and under the jaw: the chest's top is pressed and the
        /// neck above it drawn out, no point passes another), then the column between it and the jaw brought out to his own girth. Its top is run up under the head after this.
        /// </summary>
        private static void NeckAndTrapezius(float[] placed, BaseRig rig, D3[] joints, double[] notArm, double s, in Man man)
        {
            int n = rig.Sources;
            D3 neck = joints[P.Neck], head = joints[P.Head], axis = D3.Normalize(D3.Sub(head, neck));
            double shoulder = (joints[P.LShoulder].Y + joints[P.RShoulder].Y) / 2, half = Math.Abs(joints[P.LShoulder].Z - joints[P.RShoulder].Z) / 2;
            for (int v = 0; v < n; v++)
            {
                if (notArm[v] <= 0) continue;
                double y = placed[v * 3 + 1] - shoulder, x = placed[v * 3] - neck.X, l = Math.Abs(placed[v * 3 + 2]) / half;
                double down = Smooth(-0.07 * s, 0.045 * s, y) * (1 - Smooth(0.065 * s, 0.14 * s, y)) * (1 - Smooth(0.5, 1.0, l)) * notArm[v];
                down *= CollarBehind + (1 - CollarBehind) * Smooth(-0.05 * s, 0.02 * s, x);
                placed[v * 3 + 1] = (float)(placed[v * 3 + 1] - CollarDown * s * down);
            }
            double length = D3.Length(D3.Sub(head, neck));
            D3 ahead = D3.Normalize(D3.Sub(D3.UnitX, D3.Scale(axis, axis.X))), side = D3.Cross(axis, ahead);
            double reach = 0.095 * s;
            const int Stops = 7;
            const double First = 0.16, Last = 0.64;
            double[] k = new double[Stops], cx = new double[Stops], cy = new double[Stops];
            var ring = new List<double>();
            for (int i = 0; i < Stops; i++)
            {
                double t = First + (Last - First) * i / (Stops - 1);
                Section(placed, rig, v => rig.Part[v] == BaseRig.Neck || rig.Part[v] == BaseRig.Trunk, D3.Add(neck, D3.Scale(axis, t * length)), axis, ahead, side, reach, ring);
                double girth = Girth(ring, out cx[i], out cy[i]);
                k[i] = girth > 0 ? Math.Min(0.3, Math.Max(0, man.Neck / girth - 1)) : i > 0 ? k[i - 1] : 0;
                if (Trace) Console.WriteLine(FormattableString.Invariant($"   neck t {t:0.00} girth {girth * 100:0.0} of {man.Neck * 100:0.0} ({ring.Count / 2} points) y {neck.Y + axis.Y * t * length:0.000}"));
            }
            if (Trace) Console.WriteLine(FormattableString.Invariant($"   neck joint {neck.X:0.000} {neck.Y:0.000} head {head.X:0.000} {head.Y:0.000} shoulder {shoulder:0.000} half {half:0.000} bmi {man.Bmi:0.0} starved {man.Starved:0.00}"));
            for (int v = 0; v < n; v++)
            {
                if (rig.Part[v] != BaseRig.Neck && rig.Part[v] != BaseRig.Trunk) continue;
                D3 rel = D3.Sub(new D3(placed[v * 3], placed[v * 3 + 1], placed[v * 3 + 2]), neck);
                double t = D3.Dot(rel, axis) / length, f = Math.Min(Stops - 1.001, Math.Max(0, (t - First) / (Last - First) * (Stops - 1)));
                int i = (int)f;
                f -= i;
                double x = D3.Dot(rel, ahead) - (cx[i] + (cx[i + 1] - cx[i]) * f), y = D3.Dot(rel, side) - (cy[i] + (cy[i + 1] - cy[i]) * f);
                double grow = k[i] + (k[i + 1] - k[i]) * f;
                double w = Smooth(-0.02, 0.25, t) * (1 - Smooth(0.07 * s, 0.12 * s, Math.Sqrt(x * x + y * y))) * notArm[v];
                if (w <= 0) continue;
                x *= grow * w; y *= grow * w;
                placed[v * 3] = (float)(placed[v * 3] + ahead.X * x + side.X * y);
                placed[v * 3 + 1] = (float)(placed[v * 3 + 1] + ahead.Y * x + side.Y * y);
                placed[v * 3 + 2] = (float)(placed[v * 3 + 2] + ahead.Z * x + side.Z * y);
            }
        }

        /// <summary>Print the measures (the offline pictures).</summary>
        public static bool Trace;

        private static void Shoulders(float[] placed, int n, D3[] joints, double s, double armRadius, double overJoint)
        {
            for (int side = 0; side < 2; side++)
            {
                double sign = side == 0 ? 1 : -1;
                D3 joint = joints[side == 0 ? P.LShoulder : P.RShoulder];
                double near = 0.12 * s;
                // the deltoid's side at the joint's height, and its top over the joint
                double sideNow = 0, top = 0;
                for (int v = 0; v < n; v++)
                {
                    if (Math.Abs(placed[v * 3] - joint.X) >= near) continue;
                    double l = sign * (placed[v * 3 + 2] - joint.Z), u = placed[v * 3 + 1] - joint.Y;
                    if (l > 0 && Math.Abs(u) < 0.03 * s) sideNow = Math.Max(sideNow, l);
                    if (Math.Abs(l) < 0.015 * s && u > 0 && u < 0.12 * s) top = Math.Max(top, u);
                }
                if (sideNow <= 0 || top <= 0) continue;
                double sideTo = overJoint * s + armRadius;
                double keep = Math.Min(1, sideTo / sideNow);
                for (int v = 0; v < n; v++)
                {
                    if (Math.Abs(placed[v * 3] - joint.X) >= near) continue;
                    double l = sign * (placed[v * 3 + 2] - joint.Z), u = placed[v * 3 + 1] - joint.Y;
                    if (l <= 0) continue;
                    // (eased out before and behind, so nothing steps at the limit; down the arm it fades by `CapDown` as it did. Told apart by the mesh's parts it
                    // was not: the deltoid's lower half is the trunk's part there, and left out it kept the shoulders 3 cm wide of their measure)
                    double own = 1 - Smooth(0.09 * s, near, Math.Abs(placed[v * 3] - joint.X));
                    double w = Smooth(-CapDown * s, -CapFull * s, u) * own;
                    l *= 1 - w * (1 - keep);
                    if (u > 0)
                    {
                        double a = l / sideTo, b = u / top;
                        double r = Math.Sqrt(a * a + b * b);
                        if (r > 0)
                        {
                            double c = a / r, d = b / r;
                            double round = Math.Sqrt(Math.Sqrt(c * c * c * c + d * d * d * d));
                            double g = 1 - (1 - round) * Smooth(0.3, 0.7, r) * own;
                            l *= g;
                            u *= g;
                        }
                    }
                    placed[v * 3 + 2] = (float)(joint.Z + sign * l);
                    placed[v * 3 + 1] = (float)(joint.Y + u);
                }
            }
        }

        private static void Waist(float[] placed, int n, double[] notArm, double height, double s, double overHeight)
        {
            double band = 0.012 * s, bestGirth = double.MaxValue, bestY = 0, bestX = 0;
            var ring = new List<double>();
            for (double y = 0.57 * height; y < 0.68 * height; y += 0.01 * s)
            {
                ring.Clear();
                double sumX = 0;
                for (int v = 0; v < n; v++)
                {
                    if (notArm[v] < 0.5 || Math.Abs(placed[v * 3 + 1] - y) >= band) continue;
                    ring.Add(placed[v * 3]);
                    ring.Add(placed[v * 3 + 2]);
                    sumX += placed[v * 3];
                }
                if (ring.Count < 16) continue;
                double girth = HullGirth(ring);
                if (girth < bestGirth) { bestGirth = girth; bestY = y; bestX = sumX / (ring.Count / 2); }
            }
            if (bestGirth == double.MaxValue || bestGirth <= 0) return;
            double grow = Math.Min(WaistMost, Math.Max(1, overHeight * height / bestGirth)) - 1;
            if (grow <= 0) return;
            for (int v = 0; v < n; v++)
            {
                double y = placed[v * 3 + 1];
                double w = Smooth(bestY - 0.16 * s, bestY - 0.03 * s, y) * (1 - Smooth(bestY + 0.03 * s, bestY + 0.16 * s, y)) * notArm[v];
                if (w <= 0) continue;
                placed[v * 3 + 2] = (float)(placed[v * 3 + 2] * (1 + grow * w * 0.7));
                placed[v * 3] = (float)(bestX + (placed[v * 3] - bestX) * (1 + grow * w * 1.3));
            }
        }

        /// <summary>
        /// The trunk's own build, past what the modelled builds give: the ribcage round before and the shoulder blades behind (from the side a lean man was a board); an old man's stoop, his back bowed
        /// at the shoulder blades, his chest sunk, his seat flat and his belly let down; a heavy man's breast and belly; a woman's hips broader than her waist and shoulders.
        /// </summary>
        private static void Trunk(float[] placed, int n, double[] notArm, double height, double s, in Man man)
        {
            double Bell(double y, double at, double wide) => Math.Exp(-(y - at) * (y - at) / (2 * wide * wide));
            double fat = Smooth(0.20, 0.36, man.Fat), lean = 1 - fat, old = man.Aged;
            for (int v = 0; v < n; v++)
            {
                double own = notArm[v];
                if (own <= 0) continue;
                double x = placed[v * 3], y = placed[v * 3 + 1] / height, z = placed[v * 3 + 2], l = Math.Abs(z) / (0.17 * s);
                double middle = 1 - Smooth(0.5, 1.05, l), before = Smooth(-0.01 * s, 0.06 * s, x) * middle * own, behind = Smooth(0.01 * s, -0.06 * s, x) * middle * own;
                double ahead = 0, back = 0;
                if (!man.Female)
                {
                    // (the breast, highest at the nipples; under it the belly's wall a little in)
                    ahead += lean * (0.011 + 0.010 * man.Trained - 0.016 * old) * Bell(y, 0.735, 0.030) - lean * (1 - old) * 0.006 * Bell(y, 0.625, 0.030);
                    ahead += 0.018 * fat * Bell(y, 0.715, 0.022) * Smooth(0.15, 0.5, l);
                }
                back += (0.010 * lean * (1 - 0.4 * man.Trained) + 0.030 * old) * Bell(y, 0.775, 0.040) + 0.009 * old * Bell(y, 0.835, 0.022) - 0.014 * old * Bell(y, 0.52, 0.035);
                ahead += (0.020 * old + 0.022 * fat) * Bell(y, 0.585, 0.036) * Smooth(0.03, 0.15, man.Fat);
                placed[v * 3] = (float)(x + s * (ahead * before - back * behind));
                // (the flanks over the hip bones of a heavy man; a woman's hips)
                double wide = 0.05 * fat * Bell(y, 0.60, 0.030) + (man.Female ? 0.055 * Bell(y, 0.49, 0.045) - 0.03 * lean * Bell(y, 0.635, 0.025) : 0);
                if (wide != 0) placed[v * 3 + 2] = (float)(z * (1 + wide * own * Smooth(0.35, 0.8, l)));
            }
        }

        /// <summary>How deep the small of the back lies under a rule laid from the shoulder blades to the seat (m at the reference height), at most: a man's stands 3 to 4 cm in.</summary>
        public const double BackHollow = 0.044;

        /// <summary>The lean builds' small of the back was a hollow a fist fits in, the seat a shelf under it: what is past <see cref="BackHollow"/> is filled, two parts at the back and one taken off the seat.</summary>
        private static void SmallOfTheBack(float[] placed, int n, double[] notArm, double height, double s)
        {
            const int Rows = 30;
            double from = 0.46 * height, to = 0.80 * height, row = (to - from) / Rows;
            var back = new double[Rows];
            for (int i = 0; i < Rows; i++) back[i] = double.MaxValue;
            for (int v = 0; v < n; v++)
            {
                if (notArm[v] < 0.9 || Math.Abs(placed[v * 3 + 2]) > 0.09 * s || placed[v * 3] > -0.02 * s) continue;
                int i = (int)Math.Floor((placed[v * 3 + 1] - from) / row);
                if (i >= 0 && i < Rows) back[i] = Math.Min(back[i], placed[v * 3]);
            }
            int seat = -1, blades = -1;
            for (int i = 0; i < Rows; i++)
            {
                if (back[i] == double.MaxValue) continue;
                if (i < Rows * 0.35 && (seat < 0 || back[i] < back[seat])) seat = i;
                if (i > Rows * 0.55 && (blades < 0 || back[i] < back[blades])) blades = i;
            }
            if (seat < 0 || blades <= seat) return;
            double most = 0, at = 0;
            for (int i = seat; i <= blades; i++)
            {
                if (back[i] == double.MaxValue) continue;
                double hollow = back[i] - (back[seat] + (back[blades] - back[seat]) * (i - seat) / (blades - seat));
                if (hollow > most) { most = hollow; at = from + (i + 0.5) * row; }
            }
            if (Trace) Console.WriteLine(FormattableString.Invariant($"   small of the back {most * 100:0.0} cm in at {at:0.00}; seat {back[seat] * 100:0.0} at {from + seat * row:0.00}, blades {back[blades] * 100:0.0} at {from + blades * row:0.00}"));
            double past = Math.Min(most - BackHollow * s, 0.025 * s);
            if (past <= 0) return;
            double low = from + (seat + 0.5) * row, high = from + (blades + 0.5) * row;
            for (int v = 0; v < n; v++)
            {
                double y = placed[v * 3 + 1];
                // (only the back half: full at the back, none at the flank's middle)
                double behind = (1 - Smooth(-0.07 * s, 0.0, placed[v * 3])) * notArm[v];
                if (behind <= 0) continue;
                double fill = Smooth(low, at, y) * (1 - Smooth(at, high, y)), trim = 1 - Smooth(0.06 * s, 0.16 * s, Math.Abs(y - low));
                placed[v * 3] = (float)(placed[v * 3] + behind * past * (0.34 * trim - 0.66 * fill));
            }
        }

        /// <summary>The girth of the convex outline of the points (x, z pairs): a tape round them.</summary>
        internal static double HullGirth(List<double> xz)
        {
            int m = xz.Count / 2;
            var order = new int[m];
            for (int i = 0; i < m; i++) order[i] = i;
            Array.Sort(order, (a, b) => xz[a * 2] != xz[b * 2] ? xz[a * 2].CompareTo(xz[b * 2]) : xz[a * 2 + 1].CompareTo(xz[b * 2 + 1]));
            var hull = new List<int>();
            for (int pass = 0; pass < 2; pass++)
            {
                int start = hull.Count;
                for (int k = 0; k < m; k++)
                {
                    int p = order[pass == 0 ? k : m - 1 - k];
                    while (hull.Count >= start + 2)
                    {
                        int a = hull[hull.Count - 2], b = hull[hull.Count - 1];
                        double cross = (xz[b * 2] - xz[a * 2]) * (xz[p * 2 + 1] - xz[a * 2 + 1]) - (xz[b * 2 + 1] - xz[a * 2 + 1]) * (xz[p * 2] - xz[a * 2]);
                        if (cross > 0) break;
                        hull.RemoveAt(hull.Count - 1);
                    }
                    hull.Add(p);
                }
                hull.RemoveAt(hull.Count - 1);
            }
            double girth = 0;
            for (int i = 0; i < hull.Count; i++)
            {
                int a = hull[i], b = hull[(i + 1) % hull.Count];
                double dx = xz[b * 2] - xz[a * 2], dz = xz[b * 2 + 1] - xz[a * 2 + 1];
                girth += Math.Sqrt(dx * dx + dz * dz);
            }
            return girth;
        }

        private static void Legs(float[] placed, BaseRig rig, D3[] joints)
        {
            for (int side = 0; side < 2; side++)
            {
                D3 hip = joints[side == 0 ? P.LHip : P.RHip], knee = joints[side == 0 ? P.LKnee : P.RKnee], foot = joints[side == 0 ? P.LFoot : P.RFoot];
                int upper = side == 0 ? BaseRig.LThigh : BaseRig.RThigh, lower = side == 0 ? BaseRig.LShin : BaseRig.RShin;
                Swell(placed, rig, upper, lower, hip, knee, true);
                Swell(placed, rig, upper, lower, knee, foot, false);
            }
        }

        /// <summary>How much of a point is this leg's (its thigh's and its shin's parts): the swell is the leg's own, however thick it is, and never the other leg's.</summary>
        private static double OfLeg(BaseRig rig, int v, int upper, int lower)
        {
            bool own = rig.Part[v] == upper || rig.Part[v] == lower, other = rig.Part2[v] == upper || rig.Part2[v] == lower;
            double blend = rig.Part2[v] != rig.Part[v] ? Math.Min(1, Math.Max(0, rig.Blend[v])) : 0;
            return (own ? 1 - blend : 0) + (other ? blend : 0);
        }

        private static void Swell(float[] placed, BaseRig rig, int upper, int lower, in D3 from, in D3 to, bool thigh)
        {
            int n = rig.Sources;
            D3 axis = D3.Sub(to, from);
            double length = D3.Length(axis);
            if (length <= 0) return;
            axis = D3.Scale(axis, 1 / length);
            for (int v = 0; v < n; v++)
            {
                double share = OfLeg(rig, v, upper, lower);
                if (share <= 0) continue;
                var rel = new D3(placed[v * 3] - from.X, placed[v * 3 + 1] - from.Y, placed[v * 3 + 2] - from.Z);
                double along = D3.Dot(rel, axis), t = along / length;
                if (thigh ? t <= 0.5 || t >= 1 : t < 0 || t >= 0.25) continue;
                D3 radial = D3.Sub(rel, D3.Scale(axis, along));
                double swell = share * (thigh
                    ? ThighSwell * Smooth(0.58, 0.84, t) * (1 - (1 - KneeKeeps) * Smooth(0.86, 1.0, t))
                    : CalfSwell * (1 - Smooth(-0.02, 0.2, t)));
                placed[v * 3] = (float)(placed[v * 3] + radial.X * swell);
                placed[v * 3 + 1] = (float)(placed[v * 3 + 1] + radial.Y * swell);
                placed[v * 3 + 2] = (float)(placed[v * 3 + 2] + radial.Z * swell);
            }
        }
    }
}
