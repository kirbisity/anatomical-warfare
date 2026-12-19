// Slice B6c: scenarios.js ARMIES' rank makes and muster.js by value against the JS's own (probes-b6c-setups.mjs -> Tests/Probes~/b6c-setups/
// setups.json): every rank in each style at seeds 1 and 2, man for man as deepEqual weighs him; every battle's sides' zones, units, counts,
// army discipline, MUSTER.formations' places, the level mustered (a side placed by the line, and nothing placed) and two boxes filled. A level
// the port does not make yet (its battleOf throws NotPortedException) is named, after all the rest is held: the test is then inconclusive.
using System.Collections.Generic;
using System.IO;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class SetupsTests
    {
        internal static (Scenarios Scenarios, Muster Muster, CastMakers Cast) Made()
        {
            var themes = new ArmyThemes(FactionsTests.T, ArmyThemesTables.Load());
            var cast = new CastMakers(FactionsTests.T, CastTables.Load());
            var scenarios = new Scenarios(FactionsTests.T, cast, RankMakesTests.Tables, themes);
            return (scenarios, new Muster(FactionsTests.T, FactionsTests.F, scenarios, themes, MusterTables.Load()), cast);
        }
    }
}
