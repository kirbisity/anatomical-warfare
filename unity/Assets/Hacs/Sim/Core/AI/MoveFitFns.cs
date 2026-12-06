// src/movefit.js (slice C8a): moveFit reads a move's `fits` and the sense only (census class (a)); fitSense reads both men's bodies through
// physics.js point (C7.1): C8b's. Its table is MoveFitTables (d.MoveFit, gen-ai.mjs).

namespace Hacs.Sim.AI
{
    /// <summary>What a man sees of his man for choosing a move (movefit.js fitSense's `{ inLine, guardHigh }`).</summary>
    public sealed class FitSense
    {
        public bool InLine;
        public bool GuardHigh;
    }

    public static class MoveFitFns
    {
        // ---- movefit.js:49 moveFit -------------------------------------------------------------------------------------------------------

        /// <summary>The multiplier on a move's weight for the moment (`fits`): his man `distance` m off against the move's `reach`.</summary>
        public static double MoveFit(AiData d, MoveSpec spec, FitSense sense, double distance, double reach)
        {
            MoveFits fits = spec.Fits;
            if (fits == null) return 1;
            var table = d.MoveFit.MoveFit;
            double share = 1;
            if (fits.Near.HasValue && distance < reach * table.Near) share *= fits.Near.Value;
            if (fits.Far.HasValue && distance > reach * table.Far) share *= fits.Far.Value;
            if (sense.InLine && fits.InLine.HasValue) share *= fits.InLine.Value;
            if (!sense.InLine && fits.Open.HasValue) share *= fits.Open.Value;
            if (sense.GuardHigh && fits.GuardHigh.HasValue) share *= fits.GuardHigh.Value;
            return share;
        }
    }
}
