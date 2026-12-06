// src/finisher.js's functions that read tables and plain values only (slice C8a, census class (a)), line for line. Its table is FinisherTables
// (d.Finisher: FINISHER, gen-ai.mjs); MOVES are C2's. stopsIn and executionThrough read protectionAt (physics.js, C7.1): they wait for C8b, as
// does everything that reads a man (c8a/CENSUS.md).
using System;

using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static class FinisherFns
    {
        // ---- finisher.js:202 handFrom ----------------------------------------------------------------------------------------------------

        /// <summary>Where his hand is as the thrust starts (FINISHER.hand), kneeling at `place` to put the point to `aim`.</summary>
        public static double[] HandFrom(AiData d, double[] place, double[] aim)
        {
            double[] toward = { aim[0] - place[0], aim[2] - place[2] };
            double apart = Or(JsMath.Hypot(toward[0], toward[1]), 1);
            var hand = d.Finisher.Finisher.Hand;
            double over = Js.Min(hand.Over, apart);
            double x = toward[0] / apart;
            double z = toward[1] / apart;
            // (His right of the way he faces, x forward and z to his left: [z, -x].)
            return new[] { place[0] + x * over + z * hand.Right, aim[1] + hand.Rise, place[2] + z * over - x * hand.Right };
        }

        private static double Or(double x, double fallback) => x != 0 && !double.IsNaN(x) ? x : fallback;

        // ---- finisher.js:368 swingAcross, :375 scaleHarm ---------------------------------------------------------------------------------

        /// <summary>How much of a swing's stroke runs level (0..1): one less the share of the hand's way from its start to its end that is up or down.</summary>
        public static double SwingAcross(MoveSpec spec)
        {
            if (spec.From?.Hand == null || spec.To?.Hand == null) return 1;
            double[] way = V3.Sub(spec.To.Hand, spec.From.Hand);
            return 1 - Math.Abs(way[1]) / Or(V3.Length(way), 1);
        }

        /// <summary>A blow's harm taken at `share` (a new mix, each kind it has scaled), or the harm itself where there is none (null).</summary>
        public static HarmMix ScaleHarm(HarmMix harm, double share)
        {
            if (harm == null) return harm;
            return new HarmMix
            {
                Cut = harm.Cut.HasValue ? harm.Cut.Value * share : (double?)null,
                Pierce = harm.Pierce.HasValue ? harm.Pierce.Value * share : (double?)null,
                Blunt = harm.Blunt.HasValue ? harm.Blunt.Value * share : (double?)null,
            };
        }
    }
}
