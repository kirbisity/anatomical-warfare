// Slice B6c: scenarios.js ARMIES' ranks' `make` closures (Scenarios.Armies.cs): one ported for each the module holds (ScenariosTables.Functions),
// none more; and each makes a man in every style of its rank. Their men by value against the JS's: SetupsTests (probes-b6c-setups.mjs).
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class RankMakesTests
    {
        internal static readonly ScenariosTables Tables = ScenariosTables.Load();
        internal static Scenarios NewScenarios() => new Scenarios(FactionsTests.T, new CastMakers(FactionsTests.T, CastTables.Load()), Tables, new ArmyThemes(FactionsTests.T, ArmyThemesTables.Load()));

        [Test]
        public void ASideWithNoBannerKey_ItsSamuraiHasNone_AsTheJsReadsUndefined()
        {
            // cast.js:361 `banner: side.banner` of a side `{ tint: {} }` (as the source's walls tests pass it): undefined, not a throw.
            BodyInputs man = new CastMakers(FactionsTests.T, CastTables.Load()).SengokuWarrior(Rng.Seeded(1), Data.ParseJson("{\"tint\":{}}", "a side with no banner"), "katana");
            Assert.That(man.Outfit.Banner, Is.Null);
        }

        [Test]
        public void EveryRanksMakeIsPorted_AndNoneMore()
        {
            var listed = new List<string>();
            for (int i = 0; i < Tables.Functions.Count; i++)
            {
                string path = Tables.Functions[i].Text();
                if (path.StartsWith("ARMIES.") && path.EndsWith(".make")) listed.Add(path);
            }
            Assert.That(NewScenarios().RankMakePaths(), Is.EqualTo(listed));
        }

        [Test]
        public void EveryRankMakesAManInEachOfItsStyles()
        {
            Scenarios scenarios = NewScenarios();
            foreach (KeyValuePair<string, DataNode> army in scenarios.Armies.Members) // js-for-of
                foreach (KeyValuePair<string, DataNode> rank in army.Value["ranks"].Members) // js-for-of
                    for (int s = 0; s < rank.Value["styles"].Count; s++)
                    {
                        BodyInputs man = scenarios.RankMake(army.Key, rank.Key, Rng.Seeded(1), rank.Value["styles"][s].Text());
                        Assert.That(man, Is.Not.Null, army.Key + "." + rank.Key);
                    }
        }
    }
}
