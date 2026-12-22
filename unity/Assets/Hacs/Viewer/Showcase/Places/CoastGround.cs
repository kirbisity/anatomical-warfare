using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A coast's ground (pure; 12-22): land drawn as shore lines (a mainland and what lies across the water), level where the sim fights and falling to a sea below it, so a man standing on
    /// the floor sees the water over the slope and not behind a level edge. Three shores: limestone shelves stepping down, a sand beach, a cliff. Unity's frame about the floor's middle.
    /// </summary>
    public sealed class CoastGround
    {
        public enum Kind { Rock, Sand, Cliff }

        /// <summary>One piece of land: its shore as a ring (Unity x, z), how high (m) it stands behind its shore and over how far (m) it climbs to that.</summary>
        public sealed class Land
        {
            public double[][] Shore;
            public double High, Climb;
            /// <summary>The ring's box, for passing over it at once.</summary>
            public double X0, X1, Z0, Z1;
        }

        public readonly Kind Shore;
        /// <summary>The sea's level (m; the fought floor is 0).</summary>
        public readonly double Sea;
        /// <summary>The mainland first, then the lands across the water.</summary>
        public readonly List<Land> Lands = new List<Land>();

        public CoastGround(Kind shore, double sea) { Shore = shore; Sea = sea; }

        /// <summary>
        /// Add a land by its shore's rough corners: each side within <see cref="Fine"/> m of the middle is broken twice about its middle, in and out by a tenth of its length or so, into coves
        /// and points.
        /// </summary>
        public CoastGround Add(double[][] corners, double high, double climb, double rough, int seed)
        {
            double[][] ring = corners;
            for (int pass = 0; pass < 3; pass++)
            {
                var finer = new List<double[]>();
                for (int k = 0; k < ring.Length; k++)
                {
                    double[] a = ring[k], b = ring[(k + 1) % ring.Length];
                    finer.Add(a);
                    double mx = (a[0] + b[0]) / 2, mz = (a[1] + b[1]) / 2, dx = b[0] - a[0], dz = b[1] - a[1], length = Math.Sqrt(dx * dx + dz * dz);
                    if (length < 7 || Math.Sqrt(mx * mx + mz * mz) > Fine) continue;
                    double off = rough * (TownMesh.Hash(k, pass, seed) - 0.5);
                    finer.Add(new double[] { mx - dz * off, mz + dx * off });
                }
                ring = finer.ToArray();
            }
            var land = new Land { Shore = ring, High = high, Climb = climb, X0 = 1e9, X1 = -1e9, Z0 = 1e9, Z1 = -1e9 };
            foreach (double[] p in ring)
            {
                land.X0 = Math.Min(land.X0, p[0]); land.X1 = Math.Max(land.X1, p[0]);
                land.Z0 = Math.Min(land.Z0, p[1]); land.Z1 = Math.Max(land.Z1, p[1]);
            }
            Lands.Add(land);
            return this;
        }

        public const double Fine = 420;

        /// <summary>How far (m) inside <paramref name="land"/>'s shore (x, z) lies; under 0: that far out in the water.</summary>
        public static double Inland(Land land, double x, double z)
        {
            double best = 1e18;
            bool inside = false;
            double[][] ring = land.Shore;
            for (int k = 0; k < ring.Length; k++)
            {
                double[] a = ring[k], b = ring[k + 1 < ring.Length ? k + 1 : 0];
                double dx = b[0] - a[0], dz = b[1] - a[1], px = x - a[0], pz = z - a[1];
                double t = (px * dx + pz * dz) / (dx * dx + dz * dz + 1e-12);
                t = t < 0 ? 0 : t > 1 ? 1 : t;
                double ex = px - t * dx, ez = pz - t * dz, d = ex * ex + ez * ez;
                if (d < best) best = d;
                if (a[1] > z != b[1] > z && x < a[0] + dx * (z - a[1]) / dz) inside = !inside;
            }
            return inside ? Math.Sqrt(best) : -Math.Sqrt(best);
        }

        /// <summary>The ground's height (m) at Unity's (x, z): the highest land there, else the sea's bed.</summary>
        public double At(double x, double z)
        {
            double high = Sea - 7;
            for (int k = 0; k < Lands.Count; k++)
            {
                Land l = Lands[k];
                double off = Math.Max(Math.Max(l.X0 - x, x - l.X1), Math.Max(l.Z0 - z, z - l.Z1));
                if (off > 60) continue;
                high = Math.Max(high, Rise(l, Inland(l, x, z), x, z, k > 0));
            }
            return high;
        }

        /// <summary>How far (m) from its shore the mainland reaches the fought floor's level.</summary>
        public double Slope => Shore == Kind.Cliff ? 7 : Shore == Kind.Sand ? 24 : 19;

        private double Rise(Land l, double s, double x, double z, bool across)
        {
            double top = across ? l.High : 0, reach = across ? l.Climb : Slope;
            if (s <= 0) return Sea + Math.Max(-7, s * (Shore == Kind.Sand ? 0.07 : Shore == Kind.Rock ? 0.3 : 1.6));
            double t = Math.Min(1, s / reach);
            if (!across && t >= 1) return 0;
            // (a rock with a castle on it is flat on its head, a ridge across a harbour is not)
            if (across && Shore == Kind.Cliff) return Sea + (top - Sea) * Math.Sqrt(t) * (1 + 0.012 * PlaceRelief.Noise(x / 24, z / 24, 17));
            if (across) return Sea + (top - Sea) * Math.Sqrt(t) * (0.8 + 0.2 * PlaceRelief.Noise(x / 90, z / 90, 17));
            if (Shore == Kind.Cliff) return Sea * (1 - PlaceLandscape.Smooth(0.12 + 0.88 * t)) * (1 - t * t * t);
            if (Shore == Kind.Sand) return Sea * Math.Pow(1 - t, 1.35);
            // (limestone lies in level beds: the slope broken in three shelves, each worn at its lip)
            double u = t * 3 + 0.35 * PlaceRelief.Noise(x / 9, z / 9, 23) * Math.Min(1, 4 * (1 - t)) * Math.Min(1, 6 * t);
            double step = Math.Floor(u), part = u - step;
            double shelf = (step + PlaceLandscape.Smooth((part - 0.55) / 0.45)) / 3;
            return Sea * (1 - Math.Max(0, Math.Min(1, 0.65 * shelf + 0.35 * t)));
        }

        /// <summary>Whether the sea covers (x, z).</summary>
        public bool Wet(double x, double z) => At(x, z) < Sea;

        /// <summary>
        /// Where the landscape's hills, trees and rocks give way to the coast (1: wholly): over all of its water, over the mainland within <paramref name="reach"/> m of the middle, fading
        /// over <paramref name="fade"/> m, and over the lands across the water, which have their own height.
        /// </summary>
        public double Held(double x, double z, double reach, double fade)
        {
            double s = Inland(Lands[0], x, z), far = Math.Sqrt(x * x + z * z) - reach;
            double shore = 1 - PlaceLandscape.Smooth((s - 25) / 60), near = 1 - PlaceLandscape.Smooth(far / fade);
            return Math.Max(shore, near);
        }

        /// <summary>How bare (0..1) the ground is: the shore's rock or sand, thinning inland over <paramref name="over"/> m.</summary>
        public double Bare(double x, double z, double over)
        {
            double s = Inland(Lands[0], x, z) + 6 * PlaceRelief.Noise(x / 11, z / 11, 31);
            return 1 - PlaceLandscape.Smooth((s - Slope * 0.7) / over);
        }
    }
}
