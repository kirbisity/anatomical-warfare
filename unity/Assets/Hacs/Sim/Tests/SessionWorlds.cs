using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice B5r: a recorded session's world 0 by C#'s own createSim, as livesim.mjs boutOf makes it from the session's start: a flagship duel
    /// (`fight`: FlagshipDuels.Create, NAMED) or a band (`setup`, the plain data createSim takes: each man's inputs read from it, as
    /// sessions.mjs bandSetup wrote them, `structuredClone(WARRIOR.get(key))`; the C# roster holds the flagship four only). The content is HACS's
    /// (WorldContent: the place's lie, the kit level); Battle Mode's generals by BattleGeneralFns.ArmGenerals, its guards drawn by armycost.js
    /// noBetterKit over the content's kit level.
    /// </summary>
    internal static class SessionWorlds
    {
        /// <summary>The session's world 0 from its <paramref name="start"/> (a `fight` or a `setup`).</summary>
        internal static World Of(DataNode start, Tables t, AiData ai, Func<string, string> readData)
        {
            if (start.Has("fight")) return FlagshipDuels.Create(t, readData, start["fight"].Text(), start["seed"].Number());
            DataNode given = start["setup"];
            // (each man's inputs as the setup holds them, `structuredClone(WARRIOR.get(key))`: read as the oracle reads roster.json's)
            var entries = new List<BoutEntry>();
            foreach (DataNode man in given["entries"].Items)
            {
                foreach (KeyValuePair<string, DataNode> member in man.Members)
                    if (member.Key != "inputs" && member.Key != "corner") throw new ArgumentException("a setup entry's key not read here: " + member.Key);
                entries.Add(new BoutEntry { Inputs = BodyInputs.Read(man["inputs"], new TableLinks()), Corner = man["corner"].Text() });
            }
            foreach (KeyValuePair<string, DataNode> member in given.Members)
                if (Array.IndexOf(new[] { "mode", "scenario", "muster", "entries", "seed", "place", "general", "battleMode", "simQuality" }, member.Key) < 0)
                    throw new ArgumentException("a band's setup key not read here: " + member.Key);
            if (!Nullish(given, "scenario") || !Nullish(given, "muster")) throw new ArgumentException("a band's setup is the sandbox's: no scenario, no muster");
            var setup = new BoutSetup
            {
                Mode = given["mode"].Text(),
                Scenario = null,
                Muster = null,
                Entries = entries,
                Seed = start.Has("seed") ? start["seed"].Number() : given["seed"].Number(),
                Place = given["place"].Text(),
                General = Nullish(given, "general") ? null : new BoutGeneral { Corner = given["general"]["corner"].Text(), Index = given["general"]["index"].Number() },
                BattleMode = given.Has("battleMode") && given["battleMode"].Bool(),
                SimQuality = given.Has("simQuality") ? given["simQuality"].Text() : null,
            };
            WorldContent content = WorldContent.Load(t);
            var places = new PlaceArenas(ArenaSizeTables.Load(readData));
            return SimSetup.CreateSim(setup, places, call => SimWorld.CreateWorld(t, call, content), ArmGeneralsOf(ai, content));
        }

        private static bool Nullish(DataNode o, string key) => !o.Has(key) || o[key].IsNull;

        /// <summary>
        /// sim.js:87 armGenerals as createSim calls it, over <paramref name="content"/>: armycost.js:262 noBetterKit (`kitLevel(inputs) <=
        /// kitLevel(than) * (1 + KIT_LEVEL_SLACK)`) over the world's memos; a level's guard counts (`guards`) each a number.
        /// </summary>
        internal static SimSetup.ArmGeneralsCall ArmGeneralsOf(AiData ai, WorldContent content) => (world, playerCorner, playerIndex, custom, guards) =>
        {
            OrderedMap<string, double> counts = null;
            if (guards is DataNode node)
            {
                counts = new OrderedMap<string, double>(jsObjectKeys: true);
                foreach (KeyValuePair<string, DataNode> member in node.Members) counts[member.Key] = member.Value.Number();
            }
            else if (guards != null) throw new ArgumentException("a level's guards read here are its data's: " + guards.GetType().Name);
            double slack = content.Cost.Prices.KitLevelSlack;
            BattleGeneralFns.ArmGenerals(ai, world, playerCorner, playerIndex, custom, counts,
                (inputs, than) => content.Cost.KitLevel(world.Memo, inputs) <= content.Cost.KitLevel(world.Memo, than) * (1 + slack));
        };
    }
}
