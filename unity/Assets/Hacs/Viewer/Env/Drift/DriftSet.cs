using System;
using System.Collections.Generic;
using Hacs.Viewer.Land;

namespace Hacs.Viewer.Env.Drift
{
    /// <summary>What is in the air of one kind now: how many (of the kind's count) and in which colours (the first four).</summary>
    public sealed class DriftWanted
    {
        public string Kind;
        public int Count;
        public int[] Colours;
    }

    /// <summary>
    /// The processor side of src/env/particles.js (slice P1): the seeds envBuildParticles gives every kind (one envRandom(90210), kind after kind, four values a particle) and
    /// what envParticlesSet makes of a place's drift under a weather. Pure data and arithmetic: Tests/EnvDriftTests checks both against golden/envdrift.mjs, the page's own code.
    /// </summary>
    public static class DriftSet
    {
        /// <summary>Every kind's seeds, in <see cref="DriftTables.Kinds"/>' order: x, y, z in the box (0..1) and a random number, as the page's Float32Array holds them.</summary>
        public static float[][] Seeds()
        {
            var random = EnvNoise.Random(DriftTables.Seed);
            var all = new float[DriftTables.Kinds.Length][];
            for (int k = 0; k < all.Length; k++)
            {
                var seeds = new float[DriftTables.Kinds[k].Count * 4];
                for (int i = 0; i < seeds.Length; i++) seeds[i] = (float)random.Next();
                all[k] = seeds;
            }
            return all;
        }

        public static DriftPlace PlaceOf(string key)
        {
            foreach (DriftPlace p in DriftTables.Places) if (p.Key == key) return p;
            return null;
        }

        /// <summary>
        /// envParticlesSet: <paramref name="drift"/> the place's own (its fair-weather air), <paramref name="weather"/> what falls from it (rain and snow clear the motes and petals out of
        /// the air), <paramref name="share"/> the quality tier's share of every count. <paramref name="fallColours"/> a level's own colours for what falls (else the weather's tint, else white).
        /// The kinds wanted, in the order of the kinds.
        /// </summary>
        public static List<DriftWanted> Wanted(DriftEntry[] drift, EnvWeather weather, double share, int[] fallColours = null)
        {
            var wanted = new Dictionary<string, (double Share, int[] Colours)>();
            string falling = weather.FallKind;
            if (falling != null) wanted[falling] = (weather.FallShare ?? 0, fallColours ?? (weather.Tint.HasValue ? new[] { weather.Tint.Value } : new[] { 0xffffff }));
            if (drift != null)
            {
                foreach (DriftEntry entry in drift)
                {
                    // Wet air carries no dust or pollen, and rain beats petals down; leaves still blow.
                    if ((falling == "rain" || falling == "snow") && entry.Kind != "leaves") continue;
                    if (!wanted.ContainsKey(entry.Kind)) wanted[entry.Kind] = (entry.Share, entry.Colours);
                }
            }
            // Where snow lies the wind lifts it.
            if (weather.Snow > 0.3 && !wanted.ContainsKey("spindrift")) wanted["spindrift"] = (weather.Snow, new[] { 0xffffff });
            var list = new List<DriftWanted>();
            foreach (DriftKind kind in DriftTables.Kinds)
            {
                if (!wanted.TryGetValue(kind.Name, out var want)) continue;
                int count = Math.Max(1, (int)Math.Floor(kind.Count * Math.Min(1.0, want.Share) * share));
                int n = Math.Min(4, want.Colours.Length);
                var colours = new int[n];
                Array.Copy(want.Colours, colours, n);
                list.Add(new DriftWanted { Kind = kind.Name, Count = count, Colours = colours });
            }
            return list;
        }
    }
}
