using System.Collections.Generic;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>Who wears which kit (<see cref="KitWearers"/>). No UnityEngine here (unity/dotnet-kits runs it too).</summary>
    public sealed class KitWearersTests
    {
        private static KitWearers Table() => new KitWearers(new Dictionary<string, string> { { "mingElite/0", "Ming" }, { "knight/0@plate", "Knight" }, { "knight/*@plate", "Knight" }, { "tosei/2@sekigahara", "Samurai" } });

        [Test]
        public void AnOutfitsEntryHoldsAnywhere()
        {
            KitWearers table = Table();
            Assert.That(table.Of("mingElite", 0), Is.EqualTo("Ming"));
            Assert.That(table.Of("mingElite", 1), Is.Null);
            table.Fight("tumu");
            Assert.That(table.Of("mingElite", 0), Is.EqualTo("Ming"));
        }

        [Test]
        public void ACardsKitIsItsOwnMansOnly()
        {
            KitWearers table = Table();
            Assert.That(table.Of("knight", 0), Is.Null, "no fight");
            table.Fight("agincourt");
            Assert.That(table.Of("knight", 0), Is.Null, "the same outfit in a battle");
            table.Fight(red: "plate", blue: "tosei");
            Assert.That(table.Of("knight", 3, 0), Is.EqualTo("Knight"), "in whichever design the dice gave him");
            Assert.That(table.Of("knight", 3, 1), Is.Null, "the other corner");
            table.Fight(red: "plate", redChosen: true);
            Assert.That(table.Of("knight", 3, 0), Is.Null, "an armour the player picked is the one he sees");
            Assert.That(table.Of("knight", 0, 0), Is.EqualTo("Knight"));
            table.Fight();
            Assert.That(table.Of("knight", 0, 0), Is.Null, "the next fight has forgotten it");
        }

        [Test]
        public void ABattlesKitIsThatBattlesOnly()
        {
            KitWearers table = Table();
            table.Fight("sekigahara");
            Assert.That(table.Of("tosei", 2), Is.EqualTo("Samurai"));
            Assert.That(table.Of("tosei", 3), Is.Null);
            table.Fight("mohi");
            Assert.That(table.Of("tosei", 2), Is.Null);
        }

        // ---- the game's own table

        /// <summary>The leaders the owner said yes to on 1 January 2027, in the kit he was shown: as a duel's card in every design the dice deal, in an army's ranks and as its general.</summary>
        [TestCase("odachi", "samuraiTosei", "OdachiChampion")]
        [TestCase("nanban", "samuraiTosei", "ChristianDaimyo")]
        [TestCase("hidalgo", "conquistadorPlate", "Conquistador")]
        public void TheOwnersChosenMenWearWhatHeSaidYesTo(string card, string kind, string kit)
        {
            var table = new KitWearers(KitWearers.Table);
            for (int design = 0; design < 9; design++)
            {
                table.Fight(red: card, blue: "kanabo");
                Assert.That(table.Of(kind, design, 0), Is.EqualTo(kit), "red, design " + design);
                table.Fight(red: "kanabo", blue: card);
                Assert.That(table.Of(kind, design, 1), Is.EqualTo(kit), "blue, design " + design);
                foreach (string level in new[] { null, "nagashino", "sekigahara", "wokou", "cerignola" })
                {
                    table.Fight(level);
                    Assert.That(table.Of(kind, design, -1, card), Is.EqualTo(kit), level + ", design " + design);
                }
            }
        }

        [Test]
        public void JoanWearsTheHarnessOfHerYears()
        {
            var table = new KitWearers(KitWearers.Table);
            table.Fight(red: "joan");
            Assert.That(table.Of("joan", 0, 0), Is.EqualTo("KnightMaid"));
            Assert.That(KitRecipes.Fits("KnightMaid", true));
        }

        [Test]
        public void AWomanWearsWhatIsMadeForHerAndAManDoesNot()
        {
            Assert.That(new KitWearers(KitWearers.Table).Of("joseonCivilian", 1, -1), Is.EqualTo("FugitiveDaughter"));
            Assert.That(KitRecipes.Fits("FugitiveDaughter", true));
            Assert.That(KitRecipes.Fits("FugitiveDaughter", false), Is.False);
            Assert.That(KitRecipes.Fits("FugitiveFather", false));
            Assert.That(KitRecipes.Fits("FugitiveFather", true), Is.False, "made on a man's body");
            Assert.That(KitRecipes.Fits("GreatArmour", true));
            Assert.That(KitRecipes.Fits("KnightGothic", true), Is.False);
        }

        /// <summary>The eight named generals of Europe each in his own arms, in whichever harness his battle's men have, and nobody else in them.</summary>
        [TestCase("Gonzalo Fernández de Córdoba", "GeneralCordoba", "k80.base.cordoba")]
        [TestCase("Louis d'Armagnac, Duke of Nemours", "GeneralNemours", "k80.base.nemours")]
        [TestCase("Philippe Villiers de L'Isle-Adam", "GeneralVilliers", "k80.base.order")]
        [TestCase("Francis I", "GeneralFrance", "k80.base.france")]
        [TestCase("Henry V", "GeneralEngland", "helmet.crown")]
        [TestCase("Charles d'Albret", "GeneralAlbret", "k00.tabard.albret")]
        [TestCase("Jean de Beaumanoir", "GeneralBeaumanoir", "k00.billets")]
        [TestCase("Robert Bemborough", "GeneralBemborough", "k00.covered")]
        public void ANamedGeneralWearsHisOwnArms(string name, string kit, string part)
        {
            var table = new KitWearers(KitWearers.Table);
            foreach (string level in new[] { null, "agincourt", "cerignola", "pavia", "rhodes", "thirty" })
                for (int design = 0; design < 18; design++)
                {
                    table.Fight(level);
                    Assert.That(table.Of("knight", design, -1, null, name), Is.EqualTo(kit), level + ", design " + design);
                    Assert.That(table.Of("knight", design, -1, null, "Sir Thomas Neville"), Is.Not.EqualTo(kit));
                }
            Assert.That(KitRecipes.All[kit].Parts, Has.Member(part));
            if (part != "k00.covered") foreach (KeyValuePair<string, KitRecipe> other in KitRecipes.All) if (other.Key != kit) Assert.That(other.Value.Parts, Has.No.Member(part), other.Key);
        }

        /// <summary>Who may not change before the owner has seen a picture: he keeps the gear he had, in any outfit and design, while the men beside him have their kit.</summary>
        [Test]
        public void ALeaderWhoWaitsStaysAsHeWasAmongHisMen([ValueSource(typeof(KitWearers), nameof(KitWearers.Waiting))] string name)
        {
            var table = new KitWearers(KitWearers.Table);
            table.Fight("hattin");
            for (int design = 0; design < 4; design++) Assert.That(table.Of("templar", design, -1, null, name), Is.Null, "design " + design);
            Assert.That(table.Of("templar", 0, -1, null, "Guillaume"), Is.EqualTo("BrotherKnight"), "a knight in his cloak");
            Assert.That(table.Of("templar", 1, -1, null, "Guillaume"), Is.EqualTo("Brother"), "a sergeant in none");
        }

        /// <summary>Every name is one the battles' casts write, letter for letter, or the man would be passed over unseen.</summary>
        [Test]
        public void TheLeadersAreNamedAsTheirBattlesNameThem()
        {
            string root = Root();
            var text = new System.Text.StringBuilder(System.IO.File.ReadAllText(System.IO.Path.Combine(root, "Assets", "StreamingAssets", "Content", "tables", "scenarios.json")));
            foreach (string path in System.IO.Directory.GetFiles(System.IO.Path.Combine(root, "Assets", "Hacs", "Sim", "Core", "Content", "Scenarios"), "*.cs")) text.Append(System.IO.File.ReadAllText(path));
            string all = text.ToString();
            foreach (string name in KitWearers.Waiting) Assert.That(all.Contains("\"" + name + "\""), name);
            foreach (string name in KitWearers.Named.Keys) Assert.That(all.Contains("\"" + name + "\""), name);
        }

        /// <summary>Tumu, 1449: every second regular in the laced iron coat (the owner's yes of 1 January), and a kit for it.</summary>
        [Test]
        public void EverySecondRegularAtTumuIsInLacedIron()
        {
            string tables = System.IO.File.ReadAllText(System.IO.Path.Combine(Root(), "Assets", "StreamingAssets", "Content", "tables", "scenarios.json"));
            int at = tables.IndexOf("\"laced\"", System.StringComparison.Ordinal);
            Assert.That(at, Is.GreaterThan(0));
            string laced = tables.Substring(at, tables.IndexOf('}', at) - at);
            Assert.That(laced, Does.Contain("\"every\": 2").And.Contain("\"design\": 4"));
            Assert.That(new KitWearers(KitWearers.Table).Of("mingBrigandine", 4), Is.EqualTo("MingLamellar"));
        }

        /// <summary>The Conquistador Captain was dealt a pikeman's pot in a duel (1 January): who was shown to the owner in a morion has it in every design, unless the player picks his armour.</summary>
        [Test]
        public void AManShownInAMorionKeepsIt()
        {
            var table = new KitWearers(KitWearers.Table);
            table.Fight(red: "hidalgo", blue: "odachi");
            Assert.That(table.HeadOf("conquistadorPlate", 0), Is.EqualTo(0));
            Assert.That(table.HeadOf("samuraiTosei", 1), Is.Null, "the other corner");
            table.Fight(red: "hidalgo", redChosen: true);
            Assert.That(table.HeadOf("conquistadorPlate", 0), Is.Null, "an armour the player picked");
            table.Fight("otumba");
            Assert.That(table.HeadOf("conquistadorPlate", -1, null, "Hernán Cortés"), Is.EqualTo(0));
            Assert.That(table.HeadOf("conquistadorPlate", -1, null, "Diego Díaz"), Is.Null, "his men have their own");
            table.Fight("cajamarca");
            Assert.That(table.HeadOf("conquistadorPlate", -1, null, "Francisco Pizarro"), Is.EqualTo(2));
            Assert.That(table.HeadOf("conquistadorPlate", -1, "hidalgo"), Is.EqualTo(0), "the general of Spain");
        }

        private static string Root()
        {
            string root = TestContext.CurrentContext.TestDirectory;
            while (!System.IO.Directory.Exists(System.IO.Path.Combine(root, "Assets"))) root = System.IO.Path.GetDirectoryName(root);
            return root;
        }

        /// <summary>A card's kit is reached whichever design the dice give its man: Tiger of Kai and the Glaive Maiden fought in their old gear, their kits entered for one design alone (1 January).</summary>
        [TestCase("oyoroi", "samurai", "GreatArmour")]
        [TestCase("naginata", "samurai", "GreatArmour")]
        [TestCase("archer", "samurai", "GreatArmourSun")]
        [TestCase("tametomo", "oyoroi", "GreatArcher")]
        [TestCase("tosei", "samuraiTosei", "SamuraiTosei")]
        public void ACardsKitIsReachedInEveryDesignDealt(string card, string kind, string kit)
        {
            var table = new KitWearers(KitWearers.Table);
            for (int design = 0; design < 5; design++)
            {
                table.Fight(red: card, blue: "odachi");
                Assert.That(table.Of(kind, design, 0), Is.EqualTo(kit), "duel, design " + design);
                table.Fight();
                if (card != "tosei") Assert.That(table.Of(kind, design, -1, card), Is.EqualTo(kit), "in an army, design " + design);
            }
        }

        /// <summary>No entry for one design of an outfit whose designs are dealt is a card's: it would be reached one bout in five.</summary>
        [Test]
        public void NoCardsEntryHoldsForOneDesignAlone()
        {
            string[] battles = { "nagashino", "wokou", "qiJiguang" };
            foreach (string entry in KitWearers.Table.Keys)
            {
                int at = entry.IndexOf('@');
                if (at >= 0 && System.Array.IndexOf(battles, entry.Substring(at + 1)) < 0) Assert.That(entry.Substring(0, at), Does.EndWith("/*"), entry);
            }
        }
    }
}
