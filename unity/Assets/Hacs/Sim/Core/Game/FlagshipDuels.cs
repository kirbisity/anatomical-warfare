// The two flagship duels' setups (slice C9a): tools/livesim.mjs:53-74 NAMED, the plain data createSim takes, as main.js newBoutSteps makes
// it. duel-sengoku: the roster's plate knight (red, the Noble Knight) against its Tosei samurai (blue, the One-Eyed Dragon), seed 7, in the
// sengoku clearing (Sekigahara's wood); replay.mjs fights 'duel-sengoku'. duel-colosseum: the murmillo (red) against the retiarius (blue),
// seed 152, on the Colosseum's sand; replay.mjs fights 'duel-colosseum'. Each man is `structuredClone(WARRIOR.get(key))`.
// Slice C9m: the duel's world as livesim.mjs makes it, `createSim(setup)` (sim.js:77), from content alone: the place's floor (PLACE_ARENAS),
// the lie of its land (PLACE_ENV) and the kit level a side's general is picked by (armycost.js), with a fresh process's engine state and memos.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;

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

        /// <summary>
        /// `createSim(NAMED[fight](seed).setup)` (livesim.mjs, sim.js:77): the duel's world from the content alone (<paramref name="roster"/>'s men,
        /// <paramref name="places"/>' floor, <paramref name="content"/>'s lie and kit level), its engine state and memos a fresh process's; null
        /// for a fight NAMED does not hold.
        /// </summary>
        public static World Create(Tables t, Roster roster, PlaceArenas places, WorldContent content, string fight, double? seed = null)
        {
            BoutSetup setup = Named(roster, fight, seed);
            return setup == null ? null : SimSetup.CreateSim(setup, places, call => SimWorld.CreateWorld(t, call, content));
        }

        /// <summary>
        /// <see cref="Create(Tables, Roster, PlaceArenas, WorldContent, string, double?)"/> with HACS's content: the roster, the floors (read by
        /// <paramref name="readData"/>, a file of Sim/Data by its name), the generated lies and prices.
        /// </summary>
        public static World Create(Tables t, Func<string, string> readData, string fight, double? seed = null) =>
            Create(t, new Roster(t, RosterTables.Load(readData)), new PlaceArenas(ArenaSizeTables.Load(readData)), WorldContent.Load(t), fight, seed);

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
