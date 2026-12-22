using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>A stretch of shallow water the fight crosses (a ford): its bounds on the ground (Unity axes, x and z; <see cref="Min"/>'s y the water's surface) and the water's depth (m).</summary>
    public struct Ford
    {
        public Vector3 Min, Max;
        public float Depth;
        public Ford(Vector3 min, Vector3 max, float depth) { Min = min; Max = max; Depth = depth; }
        public bool Holds(Vector3 p) => p.x >= Min.x && p.x <= Max.x && p.z >= Min.z && p.z <= Max.z;
    }

    /// <summary>One splash's size: the drops thrown, how fast, and the ring it leaves.</summary>
    public struct SplashSpec
    {
        public int Drops;
        public float Speed, Up, DropSize, Ring, RingLife;
    }

    /// <summary>
    /// The water's rules (lane 5, round 2): where the ground is a ford and how deep (the place's soft ground named "ford": the sim's soft-ground presets,
    /// handed to the viewer by the hub when it can (needs/mac-fx.md FX4); until then a forced ford for the proof), and how a foot, a fall or a
    /// horse's stride splashes: the drops grow with the blow's strength and the water's depth, the steps of quality scale the drops.
    /// </summary>
    public static class SplashRules
    {
        /// <summary>A horse throws a splash every this many metres of its rider's travel (a stride's two beats).</summary>
        public const float HorseStride = 1.1f;

        /// <summary>
        /// The place's fords (U-PLACEFX, FX4): each soft patch whose surface is water, its box (an ellipse's box: the splash test is the box), its water's surface
        /// the ground at its middle plus the water standing over it (<paramref name="ground"/>: the ground's height at a point), its depth the water's.
        /// </summary>
        /// <summary>
        /// What a place's fx are, as one number (0: none): its patches' and fires' kinds and places. PlaceFxView.None is made fresh on each call (w3l), so
        /// the director tells a change by this, never by the view's reference.
        /// </summary>
        public static int Signature(Hacs.Sim.Engine.PlaceFxView fx)
        {
            if (fx == null || (Count(fx.Soft) == 0 && Count(fx.Fires) == 0)) return 0;
            unchecked
            {
                int h = 17 + Count(fx.Soft) * 31 + Count(fx.Fires) * 7919;
                foreach (Hacs.Sim.Engine.SoftGroundView s in fx.Soft) if (s != null) h = h * 31 + (s.Surface ?? "").GetHashCode() + s.MinX.GetHashCode() * 3 + s.MaxZ.GetHashCode() * 5 + s.Water.GetHashCode() * 7;
                foreach (Hacs.Sim.Engine.FirePointView f in fx.Fires) if (f != null) h = h * 31 + (f.Kind ?? "").GetHashCode() + f.X.GetHashCode() * 3 + f.Z.GetHashCode() * 5 + (f.Rest ? 11 : 0);
                return h == 0 ? 1 : h;
            }
        }

        private static int Count<T>(IReadOnlyList<T> list) => list == null ? 0 : list.Count;

        /// <summary>The fords of a place's soft ground; <paramref name="drawnTop"/>: how high over the ground (m) the water is drawn, where the place draws it (NaN: at the sim's own depth).</summary>
        public static List<Ford> FordsOf(Hacs.Sim.Engine.PlaceFxView fx, System.Func<Vector3, float> ground, float drawnTop = float.NaN)
        {
            var fords = new List<Ford>();
            if (fx == null || fx.Soft == null) return fords;
            foreach (Hacs.Sim.Engine.SoftGroundView s in fx.Soft)
            {
                if (s == null || !s.Ford) continue;
                // (the views are the sim's doubles: w3l 6542dbe1)
                float minX = (float)s.MinX, maxX = (float)s.MaxX, minZ = (float)s.MinZ, maxZ = (float)s.MaxZ, water = (float)s.Water;
                var middle = new Vector3((minX + maxX) * 0.5f, 0f, (minZ + maxZ) * 0.5f);
                float depth = Mathf.Max(0.05f, water > 0f ? water : (float)s.Depth);
                float surface = (ground != null ? ground(middle) : 0f) + (!float.IsNaN(drawnTop) ? drawnTop : water > 0f ? water : 0f);
                fords.Add(new Ford(new Vector3(minX, surface, minZ), new Vector3(maxX, surface, maxZ), depth));
            }
            return fords;
        }

        public static float DepthAt(IReadOnlyList<Ford> fords, Vector3 p)
        {
            if (fords == null) return 0f;
            float d = 0f;
            for (int i = 0; i < fords.Count; i++) if (fords[i].Holds(p)) d = Mathf.Max(d, fords[i].Depth);
            return d;
        }

        /// <summary>The water's surface over <paramref name="p"/>: the holding ford's <see cref="Ford.Min"/> y (its top, when the place draws its water), else -infinity.</summary>
        public static float SurfaceAt(IReadOnlyList<Ford> fords, Vector3 p)
        {
            float y = float.NegativeInfinity;
            if (fords == null) return y;
            for (int i = 0; i < fords.Count; i++) if (fords[i].Holds(p)) y = Mathf.Max(y, fords[i].Min.y);
            return y;
        }

        /// <summary>A splash of <paramref name="strength"/> (0..1, the ground strike's) in water <paramref name="depth"/> deep, at a quality's particle share.</summary>
        public static SplashSpec Of(float strength, float depth, float particles, bool horse = false)
        {
            strength = Mathf.Clamp01(strength);
            float deep = Mathf.Clamp01(depth / 0.4f);
            float n = (horse ? 26f : 8f) + (horse ? 30f : 34f) * strength;
            n *= 0.5f + 0.5f * deep;
            return new SplashSpec
            {
                Drops = Mathf.Max(2, Mathf.RoundToInt(n * Mathf.Clamp(particles, 0.25f, 1f))),
                Speed = (horse ? 1.4f : 0.6f) + 1.6f * strength,
                Up = (horse ? 2.4f : 1.2f) + 2.2f * strength * (0.6f + 0.4f * deep),
                DropSize = 0.018f + 0.02f * strength,
                Ring = (horse ? 1.2f : 0.45f) + 0.6f * strength,
                RingLife = 0.9f + 0.6f * strength,
            };
        }
    }
}
