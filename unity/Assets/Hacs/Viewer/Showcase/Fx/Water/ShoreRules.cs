using System;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// Water against a shore, as rules (pure; Shore.shader draws by the same numbers, PlaceShore drives both): the swell comes in waves of a period, each
    /// running up rock and beach fast and draining off slower, to a height above the still water that grows with the wind and differs from wave to wave
    /// and along the shore (no line of surf arrives everywhere at once); what the last waves reached stays wet above the water and dries from the top.
    /// The numbers are by eye against the reference set (materials/water-interaction 15 to 23 and its notes), unchecked against any measurement.
    /// </summary>
    public static class ShoreRules
    {
        /// <summary>The share of a wave's period its uprush takes; the rest is the backwash.</summary>
        public const float Uprush = 0.3f;
        /// <summary>How the waves' arrival wanders along the shore (two ripples of the phase over the ground, 1/m and their share of a period), and each wave's height (its share, and how it changes along the shore).</summary>
        public const float AlongX1 = 0.031f, AlongZ1 = 0.017f, Share1 = 0.35f, AlongX2 = -0.013f, AlongZ2 = 0.027f, Share2 = 0.25f, Shift2 = 1.7f;
        public const float Least = 0.62f, Swing = 0.38f, PerWave = 2.4f, HighX = 0.011f, HighZ = 0.007f;

        /// <summary>The swell's period (s) under a wind of 0 (calm) to 1 (storm): a short lap in a calm, a long sea in a storm.</summary>
        public static float Period(float wind) => 5f + 4f * Clamp01(wind);

        /// <summary>How high above the still water the biggest wave runs up (m): a hand's breadth in a calm; in a storm 1 m up a beach and nearly 2 m up rock, where the water is thrown and not spent.</summary>
        public static float RunUp(float wind, bool sand)
        {
            float w = Clamp01(wind), storm = w * (float)Math.Sqrt(w);
            return sand ? 0.10f + 0.9f * storm : 0.15f + 1.7f * storm;
        }

        /// <summary>Where in its waves the shore at (x, z) is when the swell's clock (periods gone by) stands at <paramref name="clock"/>: the whole part the wave, the rest how far through it.</summary>
        public static float Phase(float clock, float x, float z) =>
            clock + Share1 * (float)Math.Sin(x * AlongX1 + z * AlongZ1) + Share2 * (float)Math.Sin(x * AlongX2 + z * AlongZ2 + Shift2);

        /// <summary>A wave's height there, as a share of the biggest (<see cref="Least"/> to 1).</summary>
        public static float Amplitude(float wave, float x, float z) => Least + Swing * (float)Math.Sin(wave * PerWave + x * HighX + z * HighZ);

        /// <summary>How high the water stands of its wave's full reach, at a share <paramref name="through"/> (0..1) of the wave: up fast, easing at the top; down slower.</summary>
        public static float Level(float through)
        {
            if (through < Uprush) { float u = 1 - through / Uprush; return 1 - u * u; }
            float d = 1 - (through - Uprush) / (1 - Uprush);
            return d * (float)Math.Sqrt(d);
        }

        /// <summary>How high above the still water the swash stands at (x, z) now (m).</summary>
        public static float Reach(float clock, float x, float z, float runUp)
        {
            float phase = Phase(clock, x, z), wave = (float)Math.Floor(phase);
            return runUp * Amplitude(wave, x, z) * Level(phase - wave);
        }

        /// <summary>Whether a wave reached its height at (x, z) between two readings of the clock, and how high a wave it was (its share): there it strikes the rock.</summary>
        public static bool Peaks(float before, float now, float x, float z, out float amplitude)
        {
            double a = Math.Floor(Phase(before, x, z) - Uprush), b = Math.Floor(Phase(now, x, z) - Uprush);
            amplitude = b > a ? Amplitude((float)b, x, z) : 0;
            return b > a;
        }

        /// <summary>
        /// The wet line: the height (in the world, m) up to which the shore is wet. The water's reach lifts it at once; above the reach it sinks as the rock
        /// dries (<paramref name="drySeconds"/> for a metre of it; no drying in rain).
        /// </summary>
        public static float Mark(float mark, float level, float runUp, float seconds, float drySeconds)
        {
            float reach = level + runUp;
            if (mark < reach) return reach;
            return drySeconds > 0 ? Math.Max(reach, mark - seconds / drySeconds) : mark;
        }

        /// <summary>How long a metre of wet rock above the water takes to dry (s): a quarter of an hour in still air, a third of that in a gale, never while it rains (0).</summary>
        public static float DrySeconds(float wind, float rain) => rain > 0.05f ? 0 : 900f / (1 + 2 * Clamp01(wind));

        private static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
    }
}
