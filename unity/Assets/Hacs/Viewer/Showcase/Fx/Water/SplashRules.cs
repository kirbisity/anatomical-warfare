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
                DropSize = 0.012f + 0.014f * strength,
                Ring = (horse ? 1.2f : 0.45f) + 0.6f * strength,
                RingLife = 0.9f + 0.6f * strength,
            };
        }
    }
}
