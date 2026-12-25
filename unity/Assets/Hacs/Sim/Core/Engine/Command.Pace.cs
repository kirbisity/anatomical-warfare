using System.Collections.Generic;

namespace Hacs.Sim.Engine
{
    public sealed partial class Command
    {
        /// <summary>
        /// The share of its full pace a march goes at (Unity's own): 1, or less where the slower men on it cannot keep the full pace without losing their breath (CommandFns.KeepPace); and when that
        /// was last looked at (world.Time).
        /// </summary>
        internal double PaceShare = 1, PaceAt = double.NegativeInfinity;

        // (The list the men's paces are sorted in, kept so that no look makes a new one.)
        internal readonly List<double> Paces = new List<double>();
    }
}
