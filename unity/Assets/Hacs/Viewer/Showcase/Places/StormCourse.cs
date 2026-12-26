using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A storm's course (owner, 2026-12-25: the shared weather system gets a storm, by day and by night, for every place; Dunnottar its first user): the one
    /// weather's storm is not an even noise but gathers, breaks and eases over some minutes, with lightning now and then, near and far, and its thunder after
    /// it by the distance. Seeded: the same seed gives the same storm each time (a story's night). Pure (no UnityEngine): how hard it blows and rains now
    /// (<see cref="Strength"/>), the strikes (<see cref="Strikes"/>), the flash's light now (<see cref="Flash"/>) and the thunder's loudness now
    /// (<see cref="Loud"/>); the drawing (WeatherFx, the sky, the director's flash light) and a story's rules (how light now, how loud now) read these.
    /// No flashing that hurts: bright flashes at least <see cref="BrightGap"/> seconds apart, each one rise and one fall with no flicker, and
    /// <see cref="Soften"/> (an access setting) takes their height down.
    /// WRITTEN OFFLINE, 12-25: not compiled, not seen, not heard.
    /// </summary>
    public sealed class StormCourse
    {
        /// <summary>A lightning strike: when (s from the storm's start), where from the listener (bearing rad from +x toward +z, m away), how strong (0..1).</summary>
        public struct Strike
        {
            public double Time, Bearing, Distance, Power;
            /// <summary>When its thunder reaches the listener (s): sound at 343 m/s.</summary>
            public double Heard => Time + Distance / SoundSpeed;
            /// <summary>A flash bright enough to count toward the limit (the near ones; a far one is a glow in the cloud).</summary>
            public bool Bright => Light >= BrightFrom;
            /// <summary>Its light at the listener at its height, 0..1: its power, less with the distance (a far strike lights the cloud, not the men).</summary>
            public double Light => Power * NearShare(Distance);
        }

        public const double SoundSpeed = 343;
        /// <summary>The least time between two bright flashes (s), and the light from which a flash is a bright one.</summary>
        public const double BrightGap = 10, BrightFrom = 0.45;
        /// <summary>A flash: its rise (s), its fall's time constant (s), and the whole of it (s). One pulse: no return strokes flickering.</summary>
        public const double Rise = 0.03, Fall = 0.07, FlashLength = 1.2;
        /// <summary>The afterglow in the cloud after the stroke: its share of the flash and its time constant (s). (the coordinator, 12-25: 0.15 to 0.3 s with an afterglow, not a second.)</summary>
        public const double Afterglow = 0.14, AfterFall = 0.35;
        /// <summary>A strike's distance, least and most (m): under a kilometre the crack follows within three seconds; at eight the thunder is a long roll.</summary>
        public const double Nearest = 300, Farthest = 8000;
        /// <summary>An access setting: the flashes' height times this (1: full; 0.25: a soft glow). The thunder and the storm's course are not changed by it.</summary>
        public static double Soften = 1;

        public readonly int Seed;
        /// <summary>The storm's length (s) and its three parts' ends as shares of it: gathering to <see cref="Breaks"/>, at its height to <see cref="Eases"/>, easing to the end.</summary>
        public readonly double Length, Breaks, Eases;
        public readonly IReadOnlyList<Strike> Strikes;
        private readonly Strike[] _strikes;

        /// <summary>The storm of <paramref name="seed"/> over <paramref name="length"/> seconds (a battle's: about five minutes; a story's night: its own).
        /// <paramref name="least"/>: its strength before and after its height (a storm already on when the fight opens: 0.5).</summary>
        public StormCourse(int seed, double length = 300, double least = 0.35)
        {
            Seed = seed; Length = Math.Max(30, length); Least = Math.Max(0, Math.Min(1, least));
            var r = new Random(seed * 7919 + 13);
            Breaks = 0.22 + 0.1 * r.NextDouble();
            Eases = 0.62 + 0.14 * r.NextDouble();
            _gustA = r.NextDouble() * 100; _gustB = r.NextDouble() * 100;
            var list = new List<Strike>();
            double t = 4 + 8 * r.NextDouble(), lastBright = double.NegativeInfinity;
            while (t < Length - 2)
            {
                double s = Mean(t);
                // (near strikes come at the storm's height; while it gathers and eases they stand off)
                double near = s * s, u = r.NextDouble();
                double distance = Nearest + (Farthest - Nearest) * Math.Pow(u, 0.6 + 2.2 * near);
                var k = new Strike { Time = t, Bearing = r.NextDouble() * 2 * Math.PI, Distance = distance, Power = 0.55 + 0.45 * r.NextDouble() };
                if (k.Bright)
                {
                    // (the limit: a bright flash too soon after the last one is moved off into the far cloud, not dropped: the sky still answers)
                    if (t - lastBright < BrightGap) k.Distance = Math.Max(k.Distance, 3500 + 3000 * r.NextDouble());
                    else lastBright = t;
                }
                list.Add(k);
                // (the wait to the next: about 7 s at its height, 25 s at its edges, never under 2.5 s)
                t += Math.Max(2.5, (25 - 18 * s) * (0.45 + 1.1 * r.NextDouble()));
            }
            _strikes = list.ToArray();
            Strikes = _strikes;
        }

        public readonly double Least;
        private readonly double _gustA, _gustB;

        private static double Smooth(double x) { x = Math.Max(0, Math.Min(1, x)); return x * x * (3 - 2 * x); }

        /// <summary>The share of a strike's light that reaches the ground by the listener: all of it under 600 m, a tenth at 4 km, the cloud's glow beyond.</summary>
        public static double NearShare(double distance) => 0.06 + 0.94 / (1 + Math.Pow(Math.Max(0, distance - 600) / 1100, 1.6));

        /// <summary>The storm's mean strength at <paramref name="t"/>, 0..1: rising while it gathers, 1 at its height, falling as it eases; never under <see cref="Least"/>.</summary>
        public double Mean(double t)
        {
            double x = Math.Max(0, Math.Min(1, t / Length));
            double up = Smooth(x / Breaks), down = 1 - Smooth((x - Eases) / (1 - Eases));
            return Least + (1 - Least) * up * down;
        }

        /// <summary>The strength now with its squalls, 0..1: the rain's share and the wind's swell (the fall comes in gusts, a squall of some ten seconds every half minute).</summary>
        public double Strength(double t)
        {
            double squall = 0.5 + 0.3 * Math.Sin(t * 2 * Math.PI / 31 + _gustA) + 0.2 * Math.Sin(t * 2 * Math.PI / 12.7 + _gustB);
            return Math.Max(0, Math.Min(1, Mean(t) * (0.72 + 0.4 * squall)));
        }

        /// <summary>A flash's shape, 0..1, <paramref name="since"/> seconds after its strike: a quick rise, one smooth fall.</summary>
        public static double Pulse(double since) =>
            since < 0 || since > FlashLength ? 0 : since < Rise ? since / Rise
                : Math.Max(Math.Exp(-(since - Rise) / Fall), Afterglow * Math.Exp(-(since - Rise) / AfterFall)) * (1 - Smooth((since - 0.7 * FlashLength) / (0.3 * FlashLength)));

        /// <summary>
        /// The lightning's light now: <paramref name="light"/> 0..1 at the listener (softened by <see cref="Soften"/>), from <paramref name="bearing"/> (the
        /// strike it comes from, for the one-sided light and its shadows), and <paramref name="sky"/> the cloud's glow that way, 0..1, which a far strike has
        /// without lighting the ground. False: none now.
        /// </summary>
        public bool Flash(double t, out double light, out double bearing, out double sky)
        {
            light = 0; bearing = 0; sky = 0;
            bool any = false;
            for (int i = 0; i < _strikes.Length; i++)
            {
                double since = t - _strikes[i].Time;
                if (since < 0) break;
                if (since > FlashLength) continue;
                double p = Pulse(since) * Soften, l = p * _strikes[i].Light;
                sky = Math.Max(sky, p * _strikes[i].Power);
                if (l >= light) { light = l; bearing = _strikes[i].Bearing; }
                any = true;
            }
            return any;
        }

        /// <summary>How light it is now from the lightning alone, 0..1 (a story's watch: for a moment a man in the open is seen). Not softened: the rule is the storm's, the setting the picture's.</summary>
        public double Light(double t)
        {
            double most = 0;
            for (int i = 0; i < _strikes.Length; i++)
            {
                double since = t - _strikes[i].Time;
                if (since < 0) break;
                if (since <= FlashLength) most = Math.Max(most, Pulse(since) * _strikes[i].Light);
            }
            return most;
        }

        /// <summary>A thunder's length (s) by its distance: a crack of two seconds near, a roll of nine far off.</summary>
        public static double Roll(double distance) => 2 + 7 * Smooth(distance / 5000);

        /// <summary>
        /// How loud the storm is now at the listener, 0..1 (a story's watch: thunder covers steps): the thunder that has arrived (a near one all of it, less with
        /// the distance, dying over its roll) over the wind's and rain's own noise (<paramref name="air"/>: its share at full strength, 0.25).
        /// </summary>
        public double Loud(double t, double air = 0.25)
        {
            double most = air * Strength(t);
            for (int i = 0; i < _strikes.Length; i++)
            {
                if (_strikes[i].Time > t) break;
                double since = t - _strikes[i].Heard, roll = Roll(_strikes[i].Distance);
                if (since < 0 || since > roll) continue;
                double level = _strikes[i].Power / (1 + _strikes[i].Distance / 1500);
                most = Math.Max(most, level * Math.Min(1, since / 0.08) * (1 - Smooth(since / roll)));
            }
            return Math.Min(1, most);
        }

        /// <summary>The thunders that begin to be heard in (<paramref name="from"/>, <paramref name="to"/>]: the sound's cue (near: the sample "thunder"; past 2.5 km: "thunder-far").</summary>
        public IEnumerable<Strike> Heard(double from, double to)
        {
            for (int i = 0; i < _strikes.Length; i++)
            {
                double h = _strikes[i].Heard;
                if (h > from && h <= to) yield return _strikes[i];
            }
        }

        /// <summary>The sample a strike's thunder plays.</summary>
        public static string Sample(in Strike k) => k.Distance > 2500 ? "thunder-far" : "thunder";
    }
}
