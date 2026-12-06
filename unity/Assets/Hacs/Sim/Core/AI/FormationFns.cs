// src/formation.js's functions that read tables and plain values only (slice C8a, census class (a)), line for line. Its tables are
// FormationTables (d.Formation: DRILL, WINGS, gen-ai.mjs). The formations' own moves read and write world state: C8b's (c8a/CENSUS.md).
using System.Collections.Generic;
using Hacs.Sim.Engine;

namespace Hacs.Sim.AI
{
    public static class FormationFns
    {
        // ---- formation.js:150 dot --------------------------------------------------------------------------------------------------------

        public static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1];

        // ---- formation.js:336 rankOf -----------------------------------------------------------------------------------------------------

        /// <summary>The rank (an index into shotRanks, the foremost 0) a slot stands in.</summary>
        public static int RankOf(List<double> ranks, Slot slot)
        {
            int best = 0;
            for (int index = 1; index < ranks.Count; index += 1) if (System.Math.Abs(ranks[index] - slot.Ahead) < System.Math.Abs(ranks[best] - slot.Ahead)) best = index;
            return best;
        }
    }
}
