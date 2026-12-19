using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>The war screen's rules (D12): keepBranch / openBranch (menu.js L433-452), where a battle goes, a battle card's glyph and kicker, the words the war screen reads.</summary>
    public class BranchTests
    {
        private static BranchMemory Memory(Dictionary<string, string> store) =>
            new BranchMemory(() => store.TryGetValue(BranchMemory.StorageKey, out string v) ? v : null,
                key => { if (key == null) store.Remove(BranchMemory.StorageKey); else store[BranchMemory.StorageKey] = key; });

        [Test]
        public void BattleModeOpensOnTheWarKeptAndAWarPressedIsKept()
        {
            var store = new Dictionary<string, string>();
            var wars = TestData.Catalog().Wars();
            var memory = Memory(store);
            Assert.That(memory.Open, Is.Null);
            Assert.That(memory.Resolve(wars), Is.Null, "no war kept: the list of wars");

            memory.Keep("japan");                                       // a war card pressed: keepBranch(key); branchScreen(branch)
            Assert.That(store[BranchMemory.StorageKey], Is.EqualTo("japan"));
            Assert.That(Memory(store).Resolve(wars)?.Key, Is.EqualTo("japan"), "after a battle (a new session, as the page's localStorage): the war again");

            memory.Keep(null);                                          // Back from the war: keepBranch(null); levels()
            Assert.That(store.ContainsKey(BranchMemory.StorageKey), Is.False);
            Assert.That(memory.Resolve(wars), Is.Null);
        }

        [Test]
        public void AWarThatIsGoneIsForgottenAndTheListShown()
        {
            var store = new Dictionary<string, string> { { BranchMemory.StorageKey, "no-such-war" } };
            var memory = Memory(store);
            Assert.That(memory.Resolve(TestData.Catalog().Wars()), Is.Null);
            Assert.That(memory.Open, Is.Null);
            Assert.That(store.ContainsKey(BranchMemory.StorageKey), Is.False, "keepBranch(null) removes it");
        }

        [Test]
        public void AWarsBattlesAreTheOnesItsCardCounts()
        {
            var catalog = TestData.Catalog();
            foreach (War war in catalog.Wars())
                foreach (string key in war.BattleKeys)
                    Assert.That(catalog.Battles.ContainsKey(key), war.Key + ": " + key);
            Assert.That(catalog.Wars().First(w => w.Key == "japan").BattleKeys,
                Is.EqualTo(new[] { "nagashino", "pyongyang", "byeokjegwan", "sekigahara", "ronin47", "shiroyama" }));
        }

        [Test]
        public void EveryBattleHasItsWordsInBothLanguages()
        {
            foreach (Battle battle in TestData.Catalog().Battles.Values)
            {
                Assert.That(battle.Blurb.En, Is.Not.Empty, battle.Key + " blurb");
                Assert.That(battle.Blurb.Pick(Lang.Zh), Is.Not.Empty, battle.Key + " zh blurb");
            }
        }

        [Test]
        public void TheWarsGridIsTheAutoFitOfTwoHundredToTwoFifty()
        {
            // 1600x900: the grid is the body's 980px, gap 10: four 200px tracks fit; a track grows to 250px at most, and the block of tracks is centred
            Assert.That(WarLayout.Columns(1600, 900, 6), Is.EqualTo(4));
            Assert.That(WarLayout.CardWidth(1600, 900, 6), Is.EqualTo(237.5f).Within(1e-4));
            Assert.That(WarLayout.Columns(1600, 900, 1), Is.EqualTo(1), "auto-fit drops the empty tracks");
            Assert.That(WarLayout.CardWidth(1600, 900, 1), Is.EqualTo(250f));
            Assert.That(WarLayout.Columns(1600, 900, 3), Is.EqualTo(3));
            Assert.That(WarLayout.BlockWidth(1600, 900, 3), Is.EqualTo(3 * 250f + 2 * 10f));
            // 700x900 (a phone's width): two columns, the cards share the body, gap 8
            Assert.That(WarLayout.Columns(700, 900, 6), Is.EqualTo(2));
            Assert.That(WarLayout.CardWidth(700, 900, 6), Is.EqualTo((LevelsLayout.GridWidth(700) - 8f) / 2f).Within(1e-4));
            Assert.That(WarLayout.InfoSize(700, 900), Is.EqualTo(28f));
            Assert.That(WarLayout.InfoSize(1600, 900), Is.EqualTo(32f));
        }

        [Test]
        public void ABattleGoesWhereThisPortHasAScreenForIt()
        {
            Assert.That(BattleRoutes.For("sekigahara"), Is.EqualTo(BattleRoute.None), "Sekigahara is a normal battle card now, no stale row in Duels");
            Assert.That(BattleRoutes.For("duel-colosseum"), Is.EqualTo(BattleRoute.LiveDuel));
            Assert.That(BattleRoutes.For("carrhae"), Is.EqualTo(BattleRoute.None));
        }

        [Test]
        public void TheGlyphIsThePagesAndTheKickerIsTheDateAlone()
        {
            Assert.That(BattleRoutes.Glyph("sekigahara"), Is.EqualTo("torii"));
            Assert.That(BattleRoutes.Glyph("pavia"), Is.EqualTo("flame"));
            Assert.That(BattleRoutes.Glyph("carrhae"), Is.EqualTo("banner"), "not in the table");
            Assert.That(BattleRoutes.Kicker("Cerignola, Apulia · 28 April 1503"), Is.EqualTo("28 April 1503"));
            Assert.That(BattleRoutes.Kicker("A what-if"), Is.EqualTo("A what-if"));
            var catalog = TestData.Catalog();
            var strings = TestData.LoadStrings(Lang.En);
            foreach (Battle battle in catalog.Battles.Values) Assert.That(BattleRoutes.Kicker(strings.Name(battle.Place)), Is.Not.Empty, battle.Key);
        }
    }
}
