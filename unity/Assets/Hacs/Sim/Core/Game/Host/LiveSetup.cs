// livesim.mjs:111 boutOf's own setup (slice B5s): a start that gives `setup` (the plain data createSim takes, as main.js newBoutSteps and
// sessions.mjs bandSetup write it) read as the engine's BoutSetup, and createSim of it (sim.js:77) over HACS's content: the place's floor
// (PLACE_ARENAS), the lie of its land and the kit level (WorldContent), a level by scenarios.js battleOf (SimSetup.SimLevel), Battle Mode's
// generals (SimGenerals). Each man's inputs are read as the roster's are (BodyInputs.Read: `structuredClone(WARRIOR.get(key))` in the setup).
// A key createSim reads that the C# does not make is thrown where it is reached (SimSetup: `muster`, `posts`, the custom battle).
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Host
{
    public static class LiveSetup
    {
        private static bool Nullish(DataNode o, string key) => !o.Has(key) || o[key].IsNull;

        /// <summary>
        /// A setup's plain data as BoutSetup (sim.js:68-76's keys; a key createSim does not read is not read, as the JS leaves it). An entry
        /// holds `inputs` and `corner` only: another key is one createWorld might read, and is thrown (NotPortedException), never dropped.
        /// <paramref name="seed"/>: the start's own `seed` where it has the key (livesim.mjs:124 `if (request.seed !== undefined) setup.seed =
        /// request.seed`: a null one too), else null.
        /// </summary>
        public static BoutSetup Read(DataNode given, DataNode seed = null)
        {
            BoutSetup setup = SetupOf(given);
            if (seed != null) setup.Seed = seed.IsNull ? (double?)null : seed.Number();
            return setup;
        }

        private static BoutSetup SetupOf(DataNode given)
        {
            var entries = new List<BoutEntry>();
            foreach (DataNode man in given["entries"].Items) // js-for-of (a read)
            {
                foreach (KeyValuePair<string, DataNode> member in man.Members) // js-for-of (a read)
                    if (member.Key != "inputs" && member.Key != "corner") throw new NotPortedException("livesim.mjs:118 a setup entry's `" + member.Key + "` (createWorld's entries are read as { inputs, corner })");
                entries.Add(new BoutEntry { Inputs = BodyInputs.Read(man["inputs"], new TableLinks()), Corner = man["corner"].Text() });
            }
            return new BoutSetup
            {
                Mode = Nullish(given, "mode") ? null : given["mode"].Text(),
                Scenario = Nullish(given, "scenario") ? null : given["scenario"].Text(),
                Muster = Nullish(given, "muster") ? null : given["muster"],
                Entries = entries,
                Seed = Nullish(given, "seed") ? (double?)null : given["seed"].Number(),
                Place = Nullish(given, "place") ? null : given["place"].Text(),
                General = Nullish(given, "general") ? null : new BoutGeneral { Corner = given["general"]["corner"].Text(), Index = Nullish(given["general"], "index") ? 0 : given["general"]["index"].Number() },
                BattleMode = given.Has("battleMode") && Truthy(given["battleMode"]),
                LargeBattle = Nullish(given, "largeBattle") ? (bool?)null : Truthy(given["largeBattle"]),
                SimQuality = Nullish(given, "simQuality") ? null : given["simQuality"].Text(),
                Posts = Nullish(given, "posts") ? null : given["posts"],
            };
        }

        /// <summary>`Boolean(value)` of a JSON value.</summary>
        private static bool Truthy(DataNode value) =>
            value.IsBool ? value.Bool() : value.IsNumber ? value.Number() != 0 && !double.IsNaN(value.Number()) : value.IsString ? value.Text().Length > 0 : !value.IsNull;

        /// <summary>
        /// sim.js:77 createSim(setup) over HACS's content: <paramref name="scenarios"/> gives a level (null: the setup names none, or the caller
        /// holds none, and a level is thrown).
        /// </summary>
        public static World CreateSim(BoutSetup setup, Tables t, AiData ai, Func<string, string> readData, Scenarios scenarios = null)
        {
            WorldContent content = WorldContent.Load(t);
            var places = new PlaceArenas(ArenaSizeTables.Load(readData));
            IBoutLevel level = scenarios != null ? SimSetup.SimLevel(setup, scenarios) : SimSetup.SimLevel(setup);
            return SimSetup.CreateSim(setup, level, places, call => SimWorld.CreateWorld(t, call, content), SimGenerals.Of(ai, content));
        }

        /// <summary>`JSON.stringify(setup)` of a setup's plain data, its `seed` the start's where the start gives one (livesim.mjs:121).</summary>
        public static string Json(DataNode given, DataNode seed)
        {
            var o = new JsJson();
            o.Open();
            bool seedWritten = false;
            foreach (KeyValuePair<string, DataNode> member in given.Members) // js-for-of (JSON.stringify's own keys)
            {
                o.Key(member.Key);
                if (member.Key == "seed" && seed != null)
                {
                    Value(o, seed);
                    seedWritten = true;
                }
                else Value(o, member.Value);
            }
            if (seed != null && !seedWritten)
            {
                o.Key("seed");
                Value(o, seed);
            }
            o.Close();
            return o.Text;
        }

        private static void Value(JsJson o, DataNode value)
        {
            if (value.IsNull) o.Null();
            else if (value.IsBool) o.Bool(value.Bool());
            else if (value.IsNumber) o.Number(value.Number());
            else if (value.IsString) o.String(value.Text());
            else if (value.IsArray)
            {
                o.OpenArray();
                foreach (DataNode item in value.Items) Value(o, item); // js-for-of
                o.CloseArray();
            }
            else
            {
                o.Open();
                foreach (KeyValuePair<string, DataNode> member in value.Members) // js-for-of
                {
                    o.Key(member.Key);
                    Value(o, member.Value);
                }
                o.Close();
            }
        }
    }
}
