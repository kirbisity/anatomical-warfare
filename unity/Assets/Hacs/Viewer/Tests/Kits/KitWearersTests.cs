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

        /// <summary>Who may not change before the owner has seen a picture: as they stood on 26 December. The bout's dice deal a duellist any design of his outfit, so every one is asked.</summary>
        [TestCase("odachi", "samuraiTosei")]
        [TestCase("nanban", "samuraiTosei")]
        [TestCase("hidalgo", "conquistadorPlate")]
        [TestCase("joan", "joan")]
        public void TheOwnersChosenMenStayAsTheyWere(string card, string kind)
        {
            var table = new KitWearers(KitWearers.Table);
            for (int design = 0; design < 18; design++)
            {
                foreach (bool chosen in new[] { false, true })
                {
                    table.Fight(red: card, redChosen: chosen, blue: "kanabo");
                    Assert.That(table.Of(kind, design, 0), Is.Null, "red, design " + design);
                    table.Fight(red: "kanabo", blue: card, blueChosen: chosen);
                    Assert.That(table.Of(kind, design, 1), Is.Null, "blue, design " + design);
                }
                foreach (string level in new[] { null, "nagashino", "sekigahara", "wokou", "duel-sengoku", "cerignola" })
                {
                    table.Fight(level);
                    Assert.That(table.Of(kind, design, -1, card), Is.Null, level + ", design " + design);
                }
            }
        }

        /// <summary>A leader his battle names waits for the owner, in any outfit and design, while the men beside him have their kit.</summary>
        [Test]
        public void ANamedLeaderStaysAsHeWasAmongHisMen([Values("Gérard de Ridefort", "Georg von Frundsberg", "Charles de Lannoy", "Hernán Cortés", "Gonzalo de Sandoval", "Cristóbal de Olid", "Pedro de Alvarado", "Francisco Pizarro", "Hernando Pizarro", "Hernando de Soto",
            "Sebastián de Benalcázar", "Pedro de Candia")] string name)
        {
            var table = new KitWearers(KitWearers.Table);
            foreach (string kind in new[] { "templar", "landsknecht", "conquistadorPlate", "conquistadorQuilted" })
                for (int design = 0; design < 5; design++)
                {
                    table.Fight("hattin");
                    Assert.That(table.Of(kind, design, -1, null, name), Is.Null, kind + " " + design);
                }
            Assert.That(table.Of("templar", 0, -1, null, "Guillaume"), Is.EqualTo("Brother"));
        }

        /// <summary>Every name on the list is one the battles' casts write, letter for letter, or the leader would change unseen.</summary>
        [Test]
        public void TheWaitingLeadersAreNamedAsTheirBattlesNameThem()
        {
            string root = TestContext.CurrentContext.TestDirectory;
            while (!System.IO.Directory.Exists(System.IO.Path.Combine(root, "Assets"))) root = System.IO.Path.GetDirectoryName(root);
            var text = new System.Text.StringBuilder(System.IO.File.ReadAllText(System.IO.Path.Combine(root, "Assets", "StreamingAssets", "Content", "tables", "scenarios.json")));
            foreach (string path in System.IO.Directory.GetFiles(System.IO.Path.Combine(root, "Assets", "Hacs", "Sim", "Core", "Content", "Scenarios"), "*.cs")) text.Append(System.IO.File.ReadAllText(path));
            string all = text.ToString();
            foreach (string name in KitWearers.Waiting) Assert.That(all.Contains("\"" + name + "\""), name);
        }

        /// <summary>The named generals of Europe wear the harness of their battle's men, and none the arms cut for them: those wait for the owner. So do Tumu's laced coats.</summary>
        [Test]
        public void TheNamedGeneralsAndTumuWaitForTheOwner()
        {
            var table = new KitWearers(KitWearers.Table);
            string[] knights = { "KnightHarness", "KnightWhite", "KnightHarness", "KnightArmet", "KnightWhite", null, null, null, "KnightBascinet-surcoat-belt-dagger", "KnightBascinet-lShoulder-rShoulder-mail.skirt", "KnightWhite", "KnightCovered", "KnightHarness", "KnightHarness", "KnightHarness",
                "KnightCovered-helmet.k00.visor-helmet.k00.plume", "KnightCovered-helmet.k00.visor-helmet.k00.plume", "KnightCovered-helmet.k00.visor-helmet.k00.plume" };
            foreach (string level in new[] { "agincourt", "cerignola", "pavia", "rhodes", "malta", "thirty" })
            {
                table.Fight(level);
                for (int design = 0; design < knights.Length; design++) Assert.That(table.Of("knight", design), Is.EqualTo(knights[design]), level + ", knight " + design);
            }
            foreach (KeyValuePair<string, KitRecipe> kit in KitRecipes.All)
                foreach (string part in kit.Value.Parts)
                    Assert.That(part == "helmet.crown" || part == "k00.billets" || part.StartsWith("k00.tabard") || part.StartsWith("k80.base.") && part != "k80.base.plain", Is.False, kit.Key + " wears " + part);
            string root = TestContext.CurrentContext.TestDirectory;
            while (!System.IO.Directory.Exists(System.IO.Path.Combine(root, "Assets"))) root = System.IO.Path.GetDirectoryName(root);
            Assert.That(System.IO.File.ReadAllText(System.IO.Path.Combine(root, "Assets", "Hacs", "Sim", "Data", "scenarios.json")), Does.Not.Contain("\"laced\""), "Tumu's regulars in studded cloth");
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
