// HACS's content pack as the engine's Tables read it (ENGINE-ARCHITECTURE.md section 3, `HacsPack` that hands the pack to Tables.Load; slice
// E4b part 2 builds the first of it, the identity seam). The engine never names a module of the pack: the pack registers the modules whose
// table objects a world holds by reference, by source file and holder (Engine/Tables.Pack.cs ITablesPack), after the engine's own, in the
// order probe/identity.mjs TABLE_MODULES lists them.
//
// scenarios.js: a battle's world holds its scenario's own objects (scenarioWorld, scenarios.js:2790, `arena: scenario.arena, rules:
// scenario.rules`), so a probe record lists them as `scenarios.js:SCENARIOS.<key>.arena` and below. The pack holds SCENARIOS as the nodes of
// its data file (Sim/Data/scenarios.json; the levels are not ported yet, slice C9), which every path of SCENARIOS resolves in. The world's
// places are the engine's census classes (Arena, Works, Rules), so a listed scenario row loads as a new object of its class and is listed
// again when saved (SnapshotCodec.UnfitTableRows, E2's known gap), until the levels' port holds a scenario's arena as the engine's Arena.
using System;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    public sealed class HacsPack : ITablesPack
    {
        /// <summary>The engine's Tables with HACS's pack (<see cref="Tables.Load(Func{string, string}, ITablesPack)"/>).</summary>
        public static Tables LoadTables(Func<string, string> readData) => Tables.Load(readData, new HacsPack());

        public void RegisterIdentityModules(Action<string, object> register, Func<string, string> readData)
        {
            register("scenarios.js", new ScenariosModule(Data.Parse(readData("scenarios.json"), "scenarios.json")["tables"]["SCENARIOS"]));
        }

        /// <summary>scenarios.js's exported table the pack holds: SCENARIOS, as its data file's nodes.</summary>
        private sealed class ScenariosModule
        {
            public readonly DataNode Scenarios;

            public ScenariosModule(DataNode scenarios) { Scenarios = scenarios; }
        }
    }
}
