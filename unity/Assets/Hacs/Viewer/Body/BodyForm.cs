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

        /// <summary>NOT YET SEEN, off: the crowd's base mesh mended with the same three measures. On for a run started with <c>-bodyFormCrowd</c>.</summary>
        public static bool Crowd = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-bodyFormCrowd") >= 0;

        /// <summary>NOT YET SEEN, off: the clothes cut to the mended body (FitCloth: the sleeve's head closed on the shoulder's cap, the cloth drawn in under a belt).
        /// On for a run started with <c>-bodyFormCut</c>.</summary>
        public static bool Cut = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-bodyFormCut") >= 0;

        /// <summary>PROTOTYPE, off until it has been seen (collars are lofted from the record, not drawn in with it): the neck drawn in to the man's own neck girth
        /// on the drawn points (BaseBody.SlimNeck), under where it runs up into the head. On for a run started with <c>-neckDrawn</c>.</summary>
        public static bool Neck = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-neckDrawn") >= 0;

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
        public static void Mend(float[] placed, BaseRig rig, D3[] joints, double height, double armRadius)
        {
            int n = rig.Sources;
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
            Shoulders(placed, n, joints, s, armRadius);
            Waist(placed, n, notArm, height, s);
            Legs(placed, rig, joints);
        }

        private static void Shoulders(float[] placed, int n, D3[] joints, double s, double armRadius)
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
                double sideTo = DeltoidOverJoint * s + armRadius;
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

        private static void Waist(float[] placed, int n, double[] notArm, double height, double s)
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
            double grow = Math.Min(WaistMost, Math.Max(1, WaistOverHeight * height / bestGirth)) - 1;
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
