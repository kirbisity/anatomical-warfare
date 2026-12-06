// src/riding.js's functions that read tables and plain values only (slice C8a, census class (a)), line for line. Its table is RidingTables
// (d.Riding: RIDING, gen-ai.mjs); pose.js yawRotate is C6a's (Yaw.Rotate). The riding itself reads the man and his horse: C8b's (c8a/CENSUS.md).
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    /// <summary>riding.js bearing's `{ heading, distance }`.</summary>
    public sealed class Bearing
    {
        public double Heading;
        public double Distance;
    }

    public static partial class RidingFns
    {
        // ---- riding.js:153 ringHeading -----------------------------------------------------------------------------------------------------

        /// <summary>
        /// The heading that rides a ring of `radius` about a point `apart` m off at heading `toward` (riding.js:144-152): `turn` +1 round with the man
        /// on the left, −1 the other way; `inward` and `approach` RIDING.archer's by default (null: the default, as an undefined option).
        /// </summary>
        public static double RingHeading(AiData d, double toward, double apart, double radius, double? turn = null, double? inward = null, double? approach = null)
        {
            double t = turn ?? 1;
            double i = inward ?? d.Riding.Riding.Archer.Inward;
            double a = approach ?? d.Riding.Riding.Archer.Approach;
            if (apart > radius * a) return toward - t * JsMath.Asin(Js.Min(1, radius / apart));
            double off = Js.Max(-1, Js.Min(1, (apart - radius) / radius));
            return toward - t * (System.Math.PI / 2 - i * off);
        }

        // ---- riding.js:159 aheadOf, :160 leftwardOf, :161 headingOf ------------------------------------------------------------------------

        public static double[] AheadOf(double yaw) => Yaw.Rotate(new double[] { 1, 0, 0 }, yaw);

        public static double[] LeftwardOf(double yaw) => Yaw.Rotate(new double[] { 0, 0, 1 }, yaw);

        public static double HeadingOf(double x, double z) => JsMath.Atan2(-z, x);

        // ---- riding.js:163 weightedPick ------------------------------------------------------------------------------------------------------

        /// <summary>ai.js pickWeighted's twin: a key drawn by its weight (only those above 0), the first such key, or null.</summary>
        public static string WeightedPick(OrderedMap<string, double> weights, Rng random)
        {
            var keys = new List<string>();
            var values = new List<double>();
            foreach (KeyValuePair<string, double> entry in weights) // js-for-of (Object.entries: a copy, then filtered)
            {
                if (entry.Value > 0)
                {
                    keys.Add(entry.Key);
                    values.Add(entry.Value);
                }
            }
            double total = 0;
            for (int i = 0; i < values.Count; i++) total += values[i];
            double roll = random.Next() * total;
            for (int i = 0; i < keys.Count; i++)
            {
                roll -= values[i];
                if (roll <= 0) return keys[i];
            }
            return keys.Count > 0 ? keys[0] : null;
        }

        // ---- riding.js:783 bearing ---------------------------------------------------------------------------------------------------------

        /// <summary>The way from one floor point to another as a heading, and how far.</summary>
        public static Bearing BearingOf(double[] from, double[] to) =>
            new Bearing { Heading = HeadingOf(to[0] - from[0], to[2] - from[2]), Distance = JsMath.Hypot(to[0] - from[0], to[2] - from[2]) };
    }
}
