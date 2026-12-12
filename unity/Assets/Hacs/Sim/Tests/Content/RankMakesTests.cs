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
            // cast.js:361 `banner: side.banner`: of a side `{ tint: {} }` (as the source's walls tests pass it) undefined, not a throw; of
            // `{ tint: {}, banner: null }` (B3-S1's story units, cast.js:530 wokouSamurai's default side) null; of SEKIGAHARA_EAST
            // (scenarios.js:83) its colour. physics.js:2734 reads it only through `??`, but the outfit's own key holds what the side gave (plain
            // and JSON.stringify tell undefined from null): both kept.
            var cast = new CastMakers(FactionsTests.T, CastTables.Load());
            BodyOutfit none = cast.SengokuWarrior(Rng.Seeded(1), Data.ParseJson("{\"tint\":{}}", "a side with no banner"), "katana").Outfit;
            Assert.That(none.Banner, Is.Null);
            Assert.That(none.Has("banner") && none.IsUndefined("banner"), Is.True, "a side with no banner: the outfit's banner key holds undefined");
            BodyOutfit nullBanner = cast.SengokuWarrior(Rng.Seeded(1), Data.ParseJson("{\"tint\":{},\"banner\":null}", "a side with a null banner"), "katana").Outfit;
            Assert.That(nullBanner.Banner, Is.Null);
            Assert.That(nullBanner.Has("banner") && !nullBanner.IsUndefined("banner"), Is.True, "a side with a null banner: the outfit's banner key holds null");
            Assert.That(cast.SengokuWarrior(Rng.Seeded(1), Data.ParseJson("{\"tint\":{\"armor\":\"#9a1f18\",\"lace\":\"#1a1a1d\"},\"banner\":\"#b3161b\"}", "SEKIGAHARA_EAST"), "katana").Outfit.Banner, Is.EqualTo("#b3161b"));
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
