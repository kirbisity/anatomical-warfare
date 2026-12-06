// The two flagship duels' setups (slice C9a): tools/livesim.mjs:53-74 NAMED, the plain data createSim takes, as main.js newBoutSteps makes
// it. duel-sengoku: the roster's plate knight (red, the Noble Knight) against its Tosei samurai (blue, the One-Eyed Dragon), seed 7, in the
// sengoku clearing (Sekigahara's wood); replay.mjs fights 'duel-sengoku'. duel-colosseum: the murmillo (red) against the retiarius (blue),
// seed 152, on the Colosseum's sand; replay.mjs fights 'duel-colosseum'. Each man is `structuredClone(WARRIOR.get(key))`.
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Body;

namespace Hacs.Game
{
    public static class FlagshipDuels
    {
        /// <summary>`NAMED[fight](seed)`'s setup; null for a fight NAMED does not hold (livesim throws, naming them).</summary>
        public static BoutSetup Named(Roster roster, string fight, double? seed = null)
        {
            switch (fight)
            {
                case "duel-sengoku": return Duel(roster, "plate", "tosei", seed ?? 7, "sengoku");
                case "duel-colosseum": return Duel(roster, "murmillo", "retiarius", seed ?? 152, "colosseum");
                default: return null;
            }
        }

        private static BoutSetup Duel(Roster roster, string red, string blue, double seed, string place) => new BoutSetup
        {
            Mode = "sandbox",
            Scenario = null,
            Muster = null,
            Entries = new List<BoutEntry>
            {
                new BoutEntry { Inputs = BodyInputsClone.Of(roster.InputsOf(red)), Corner = "red" },
                new BoutEntry { Inputs = BodyInputsClone.Of(roster.InputsOf(blue)), Corner = "blue" },
            },
            Seed = seed,
            Place = place,
            General = null,
            BattleMode = false,
            SimQuality = "high",
        };
    }
}
