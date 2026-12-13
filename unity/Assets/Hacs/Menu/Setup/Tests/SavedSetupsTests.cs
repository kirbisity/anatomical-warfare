using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// The saved setups (named side setups, My fighters) and their codes: a code reads back as the setup it was made from, a code that will not read
    /// back is null, and the store (Prefs' one text) keeps, lists, loads and forgets by name. Round trips in C# only: the code is a versioned text
    /// ("HS1." + URL-safe base64 of packed JSON), no web copy is required.
    /// </summary>
    public class SavedSetupsTests
    {
        private static GameContent Content => SetupFixture.Content;

        private static SetupValue Inputs(string name, double height, string style = "longsword") =>
            SetupValue.NewObject().Set("name", name).Set("style", style).Set("heightCm", height).Set("calories", 2800)
                .Set("outfit", SetupValue.NewObject().Set("kind", "plate").Set("design", 2)).Set("accessories", SetupValue.NewArray().Add(SetupValue.Of("crest")));

        private static SetupSide Side()
        {
            var side = new SetupSide { Faction = "england", Edits = SetupValue.NewObject().Set("spear", SetupValue.NewObject().Set("fed", 0.8)) };
            side.Allies.Add("france");
            side.Men.Add(new SetupMan { Unit = "lord", Inputs = Inputs("Sir é 中文", 181), AtBack = -3, AtAcross = 0, Leads = true });
            for (int n = 0; n < 5; n++) side.Men.Add(new SetupMan { Unit = "spear", Inputs = Inputs("Man " + n, 170 + n * 0.5), AtBack = 1 + n * 1.05, AtAcross = n % 2 == 0 ? 1.234 : -0.0149 });
            SetupValue lacking = Inputs("No kit", 170);
            lacking.Members.Remove("outfit");
            side.Men.Add(new SetupMan { Unit = "spear", Inputs = lacking, AtBack = 9, AtAcross = 9 });
            return side;
        }

        private static string Describe(SetupSide side)
        {
            var text = new System.Text.StringBuilder(side.Faction + "|" + string.Join(",", side.Allies) + "|" + side.Edits.Stringify());
            foreach (SetupMan man in side.Men) text.Append("|" + man.Unit + man.Inputs.Stringify() + man.AtBack + "," + man.AtAcross + (man.Leads ? "L" : ""));
            return text.ToString();
        }

        [Test]
        public void ASideReadsBackFromItsCode_PlacesToTheNearest5cm()
        {
            SetupSide side = Side();
            string code = SavedSetupStore.SetupCode(side);
            Assert.That(code, Does.StartWith("HS1."));
            SetupSide read = SavedSetupStore.SetupFromCode(Content, code);
            Assert.That(read, Is.Not.Null);
            Assert.That(read.Men.Count, Is.EqualTo(side.Men.Count));
            Assert.That(read.Men[2].AtBack, Is.EqualTo(2.05).Within(1e-9), "1 + 1.05 = 2.05");
            Assert.That(read.Men[1].AtAcross, Is.EqualTo(1.25).Within(1e-9), "1.234 to the nearest 5 cm");
            Assert.That(read.Men[2].AtAcross, Is.EqualTo(0).Within(1e-9), "-0.0149 to the nearest 5 cm");
            Assert.That(read.Men[6].Inputs.Get("outfit"), Is.Null, "what the unit's first man has and he lacks is left out again");
            Assert.That(read.Men[0].Leads, Is.True);
            Assert.That(read.Men[1].Leads, Is.False);
            Assert.That(read.Men[0].Inputs.Stringify(), Is.EqualTo(side.Men[0].Inputs.Stringify()));
            Assert.That(read.Faction, Is.EqualTo("england"));
            Assert.That(read.Allies, Is.EqualTo(new[] { "france" }));
            // A second round trip changes nothing (the places are already on the 5 cm grid).
            Assert.That(Describe(SavedSetupStore.SetupFromCode(Content, SavedSetupStore.SetupCode(read))), Is.EqualTo(Describe(read)));
        }

        [Test]
        public void AnEmptySide_AndAnOldFaction_Read()
        {
            SetupSide empty = SavedSetupStore.SetupFromCode(Content, SavedSetupStore.SetupCode(new SetupSide()));
            Assert.That(empty.Men, Is.Empty);
            Assert.That(empty.Faction, Is.Null);
            var old = new SetupSide { Faction = "knights" };
            old.Allies.AddRange(new[] { "chinese", "nowhere" });
            SetupSide made = SavedSetupStore.SetupFromCode(Content, SavedSetupStore.SetupCode(old));
            Assert.That(made.Faction, Is.EqualTo("england"), "an old faction key stands for the one it is now");
            Assert.That(made.Allies, Is.EqualTo(new[] { "ming", "nowhere" }), "a key that stands for nothing stays");
        }

        [Test]
        public void ACodeWithSpacesAndLineBreaks_StillReads()
        {
            string code = SavedSetupStore.SetupCode(Side());
            Assert.That(SavedSetupStore.SetupFromCode(Content, "  " + code.Substring(0, 30) + "\r\n " + code.Substring(30) + "\t"), Is.Not.Null);
        }

        [Test]
        public void ACodeThatWillNotReadBack_IsNull()
        {
            string good = SavedSetupStore.SetupCode(Side());
            foreach (string code in new[] { null, "", "HS1.", "HS2.AAAA", "garbage", good + "!", good.Substring(0, 40), good.Replace("HS1.", "hs1."), "HS1.!!!" })
                Assert.That(SavedSetupStore.SetupFromCode(Content, code), Is.Null, "[" + code + "]");
        }

        [Test]
        public void ThePacker_ReadsBackBytesWhoseTableOutgrowsItsLimit()
        {
            var rng = new Random(7);
            var bytes = new byte[400000];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)(rng.Next(4) == 0 ? rng.Next(256) : 97 + i % 7);
            Assert.That(SavedSetups.UnpackBytes(SavedSetups.PackBytes(bytes)), Is.EqualTo(bytes));
            Assert.That(SavedSetups.UnpackBytes(SavedSetups.PackBytes(new byte[0])), Is.EqualTo(new byte[0]));
        }

        [Test]
        public void ABigSideRoundTrips()
        {
            var side = new SetupSide { Faction = "ming" };
            for (int n = 0; n < 300; n++) side.Men.Add(new SetupMan { Unit = "spear", Inputs = Inputs("Man " + n, 165 + n % 20), AtBack = n * 0.5, AtAcross = n % 7 });
            SetupSide read = SavedSetupStore.SetupFromCode(Content, SavedSetupStore.SetupCode(side));
            Assert.That(read.Men.Count, Is.EqualTo(300));
            Assert.That(read.Men[299].Inputs.Stringify(), Is.EqualTo(side.Men[299].Inputs.Stringify()));
        }

        // ---- a fighter ----

        [Test]
        public void AFighterReadsBackFromHisCode()
        {
            var fighter = new SavedFighter { Inputs = Inputs("Sir Edric", 180), Title = "Sir Edric 骑士", Faction = "england", Mounted = true };
            SavedFighter read = SavedSetupStore.FighterFromCode(Content, SavedSetupStore.FighterCode(fighter));
            Assert.That(read, Is.Not.Null);
            Assert.That(read.Title, Is.EqualTo(fighter.Title));
            Assert.That(read.Faction, Is.EqualTo("england"));
            Assert.That(read.Mounted, Is.True);
            Assert.That(read.Inputs.Stringify(), Is.EqualTo(fighter.Inputs.Stringify()));
        }

        [Test]
        public void AFightersTitleIsHisNameWhereNoneIsGiven_AndLeadsAndSavedAreDropped()
        {
            SetupValue inputs = Inputs("Edric", 180).Set("leads", true).Set("saved", 5);
            SavedFighter read = SavedSetupStore.FighterFromCode(Content, SavedSetupStore.FighterCode(new SavedFighter { Inputs = inputs }));
            Assert.That(read.Title, Is.EqualTo("Edric"));
            Assert.That(read.Mounted, Is.False);
            Assert.That(read.Faction, Is.Null);
            Assert.That(read.Inputs.Get("leads"), Is.Null);
            Assert.That(read.Inputs.Get("saved"), Is.Null);
        }

        [Test]
        public void AFighterNeedsAStyleTheGameKnows_AndIsReadFromASidesCodeAsItsGeneral()
        {
            Assert.That(SavedSetupStore.FighterFromCode(Content, SavedSetupStore.FighterCode(new SavedFighter { Inputs = Inputs("X", 180, "noSuchStyle") })), Is.Null);
            Assert.That(SavedSetupStore.FighterFromCode(Content, SavedSetupStore.SetupCode(new SetupSide())), Is.Null, "a side of no men");
            SavedFighter general = SavedSetupStore.FighterFromCode(Content, SavedSetupStore.SetupCode(Side()));
            Assert.That(general.Inputs.TextOf("name"), Is.EqualTo("Sir é 中文"));
            Assert.That(general.Faction, Is.EqualTo("england"));
            SetupSide noGeneral = Side();
            noGeneral.Men[0].Leads = false;
            Assert.That(SavedSetupStore.FighterFromCode(Content, SavedSetupStore.SetupCode(noGeneral)).Inputs.TextOf("name"), Is.EqualTo("Sir é 中文"), "else his first man");
        }

        // ---- the store ----

        private sealed class Cell
        {
            public string Text;
        }

        private static SavedSetupStore StoreOn(Cell cell, double start) { double now = start; return new SavedSetupStore(Content, () => cell.Text, text => cell.Text = text, () => now += 1000); }

        [Test]
        public void TheStoreKeepsListsLoadsAndForgetsSetupsByName()
        {
            var cell = new Cell();
            SavedSetupStore kept = StoreOn(cell, 1_700_000_000_000);
            SetupSide first = Side();
            SetupSide second = new SetupSide { Faction = "france" };
            second.Men.Add(new SetupMan { Unit = "pike", Inputs = Inputs("P", 170), AtBack = 1, AtAcross = 1 });
            Assert.That(kept.Save("  First  ", first), Is.True);
            Assert.That(kept.Save("Second", second), Is.True);
            Assert.That(kept.List().Count, Is.EqualTo(2));
            Assert.That(kept.List()[0].Name, Is.EqualTo("Second"), "newest first");
            Assert.That(kept.List()[1].Name, Is.EqualTo("First"), "a name is trimmed");
            Assert.That(kept.List()[1].Men, Is.EqualTo(7));
            Assert.That(kept.List()[1].Faction, Is.EqualTo("england"));
            Assert.That(kept.List()[1].Allies, Is.EqualTo(new[] { "france" }));
            Assert.That(kept.Load(" First ").Men.Count, Is.EqualTo(7));
            Assert.That(kept.Load("Nope"), Is.Null);
            Assert.That(kept.Save("First", second), Is.True, "a name taken is replaced");
            Assert.That(kept.List().Count, Is.EqualTo(2));
            Assert.That(kept.Load("First").Faction, Is.EqualTo("france"));
            Assert.That(kept.List()[0].Name, Is.EqualTo("First"), "and is the newest now");
            Assert.That(kept.Delete("Second"), Is.True);
            Assert.That(kept.List().Count, Is.EqualTo(1));
            // A second store on the same text sees the same.
            Assert.That(StoreOn(cell, 0).List()[0].Name, Is.EqualTo("First"));
        }

        [Test]
        public void MyFightersAreKeptApartFromTheSetups_NewestFirst_TitlesMadeUnique()
        {
            var cell = new Cell();
            SavedSetupStore kept = StoreOn(cell, 1_700_000_000_000);
            var edric = new SavedFighter { Inputs = Inputs("Edric", 180), Title = "Sir Edric", Faction = "england" };
            Assert.That(kept.SaveFighter(edric), Is.EqualTo("Sir Edric"));
            Assert.That(kept.SaveFighter(edric), Is.EqualTo("Sir Edric 2"));
            Assert.That(kept.SaveFighter(new SavedFighter { Inputs = Inputs("Grand Master", 182), Title = "", Mounted = true }), Is.EqualTo("Grand Master"));
            Assert.That(kept.SaveFighter(new SavedFighter { Inputs = SetupValue.NewObject().Set("style", "boxing") }), Is.EqualTo("Fighter"));
            Assert.That(kept.Save("A side", Side()), Is.True);
            Assert.That(kept.List().Count, Is.EqualTo(1), "the setup list leaves the fighters out");
            IReadOnlyList<KeptFighter> fighters = kept.Fighters();
            Assert.That(fighters.Count, Is.EqualTo(4));
            Assert.That(fighters[0].Name, Is.EqualTo("Fighter"), "newest first");
            Assert.That(fighters[3].Name, Is.EqualTo("Sir Edric"));
            Assert.That(fighters[1].Fighter.Mounted, Is.True);
            Assert.That(fighters[3].Fighter.Faction, Is.EqualTo("england"));
            Assert.That(kept.Load("Sir Edric"), Is.Not.Null, "a fighter's code is a side of one man");
            Assert.That(kept.Delete("Sir Edric 2"), Is.True);
            Assert.That(kept.Fighters().Count, Is.EqualTo(3));
        }

        [Test]
        public void AStoreThatCannotBeRead_IsEmpty_NeverAnError()
        {
            foreach (string text in new[] { null, "", "{", "[1,2]", "null", "\"x\"" })
            {
                SavedSetupStore store = StoreOn(new Cell { Text = text }, 0);
                Assert.That(store.List(), Is.Empty, "[" + text + "]");
                Assert.That(store.Fighters(), Is.Empty);
                Assert.That(store.Load("x"), Is.Null);
            }
            var broken = new SavedSetupStore(Content, () => throw new InvalidOperationException("no store"), _ => throw new InvalidOperationException("no store"));
            Assert.That(broken.List(), Is.Empty);
            Assert.That(broken.Save("a", new SetupSide()), Is.False, "false where the store will not keep it");
            Assert.That(broken.SaveFighter(new SavedFighter { Inputs = SetupValue.NewObject(), Title = "x" }), Is.Null);
        }

        [Test]
        public void ABlankNameKeepsNothing()
        {
            var cell = new Cell();
            Assert.That(StoreOn(cell, 0).Save("   ", new SetupSide()), Is.False);
            Assert.That(cell.Text, Is.Null);
        }

        [Test]
        public void TheStoreKeyIsUnderTheGamesName()
        {
            Assert.That(SavedSetupStore.StorageKey, Is.EqualTo("anatomical-warfare.setups.v1"));
        }
    }
}
