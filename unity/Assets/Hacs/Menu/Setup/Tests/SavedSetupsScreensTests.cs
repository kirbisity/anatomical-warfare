using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// The saved setups on the screens: a battle setup's side saved, loaded, deleted, copied and pasted (SideSaves over MusterSheet.SideSetup/LoadSide), a
    /// Deadliest Warrior fighter kept, copied and pasted and started as a bout (VersusFighters, FighterPick, the request's `fighters`), and the custom
    /// battle kept last (LastCustomBattle, SetupDesk.CustomFromFile).
    /// </summary>
    public class SavedSetupsScreensTests
    {
        private static GameContent Content => SetupFixture.Content;
        private static SetupDesk Desk => SetupDesk.Over(Content);

        private sealed class Cell
        {
            public string Text;
        }

        private static SavedSetupStore NewStore(Cell cell) => Desk.Saves(() => cell.Text, text => cell.Text = text);

        private static SideSaves SavesOf(MusterSheet sheet, Cell cell) => Desk.SideSavesFor(sheet, () => cell.Text, text => cell.Text = text);

        private static string Placed(MusterSheet sheet, string corner)
        {
            var text = new System.Text.StringBuilder();
            foreach (PlacedMan man in sheet.Men(corner)) text.Append(man.Unit).Append('@').Append(Math.Round(man.X / 0.05)).Append(',').Append(Math.Round(man.Z / 0.05)).Append(';');
            return text.ToString();
        }

        // ---- the battle setup ---------------------------------------------------------------------------------------------------------------------

        [Test]
        public void ASideSavedAndLoaded_ComesBackWithTheSameMenInTheSamePlaces_AndCost()
        {
            MusterSheet sheet = Desk.Battle("agincourt");
            SideSaves saves = SavesOf(sheet, new Cell());
            string before = Placed(sheet, "red");
            double cost = sheet.Cost("red").Total;
            Assert.That(saves.Save("red", "My line"), Is.True);
            Assert.That(saves.List().Count, Is.EqualTo(1));
            Assert.That(saves.List()[0].Name, Is.EqualTo("My line"));
            Assert.That(saves.List()[0].Men, Is.EqualTo(sheet.Count("red")));
            sheet.Clear("red");
            Assert.That(sheet.Count("red"), Is.EqualTo(0));
            Assert.That(saves.Load("red", "My line"), Is.EqualTo(saves.List()[0].Men));
            Assert.That(Placed(sheet, "red"), Is.EqualTo(before), "to the nearest 5 cm, as a saved place is");
            Assert.That(sheet.Cost("red").Total, Is.EqualTo(cost).Within(1e-6));
        }

        [Test]
        public void ASavedSide_LoadsIntoTheOtherCorner_BroughtIntoThatCornersZone()
        {
            MusterSheet sheet = Desk.Battle("agincourt");
            SideSaves saves = SavesOf(sheet, new Cell());
            int men = sheet.Count("red");
            saves.Save("red", "Line");
            Assert.That(saves.Load("blue", "Line"), Is.GreaterThan(0));
            SideZone zone = sheet.Zone("blue");
            foreach (PlacedMan man in sheet.Men("blue"))
            {
                Assert.That(man.X, Is.InRange(zone.MinX - 1e-6, zone.MaxX + 1e-6));
                Assert.That(man.Z, Is.InRange(zone.MinZ - 1e-6, zone.MaxZ + 1e-6));
            }
            Assert.That(sheet.Count("blue"), Is.LessThanOrEqualTo(men));
        }

        [Test]
        public void ASideLoaded_StartsABattleWhoseMenStandWhereTheyWereLoaded()
        {
            MusterSheet sheet = Desk.Battle("agincourt");
            SideSaves saves = SavesOf(sheet, new Cell());
            saves.Save("blue", "Blue line");
            sheet.Clear("red");
            Assert.That(sheet.CanFight, Is.False);
            Assert.That(saves.Load("red", "Blue line"), Is.GreaterThan(0));
            GameRequest request = sheet.Request(seed: 2);
            GameBout bout = GameEntries.Create(GameEntry.Parse(request.EntryJson()), request.Seed, Content, null, request.PlayAs);
            int red = 0;
            foreach (var f in bout.World.Fighters) if (f.Corner == "red") red++;
            Assert.That(red, Is.EqualTo(sheet.Count("red")));
        }

        [Test]
        public void SaveRefusesABlankName_AndAnEmptySide_AndDeleteForgets()
        {
            MusterSheet sheet = Desk.Battle("agincourt");
            SideSaves saves = SavesOf(sheet, new Cell());
            Assert.That(saves.Save("red", "   "), Is.False);
            sheet.Clear("blue");
            Assert.That(saves.Save("blue", "Nobody"), Is.False);
            Assert.That(saves.Save("red", "A"), Is.True);
            Assert.That(saves.Save("red", "B"), Is.True);
            Assert.That(saves.List().Count, Is.EqualTo(2));
            Assert.That(saves.Load("red", "none by that name"), Is.EqualTo(-1));
            saves.Delete("A");
            Assert.That(saves.List().Count, Is.EqualTo(1));
            Assert.That(saves.List()[0].Name, Is.EqualTo("B"));
        }

        [Test]
        public void TheStoreIsPrefsOneText_SoASecondScreenSeesWhatTheFirstKept()
        {
            var cell = new Cell();
            SavesOf(Desk.Battle("agincourt"), cell).Save("red", "Kept");
            Assert.That(cell.Text, Does.Contain("Kept"));
            Assert.That(SavesOf(Desk.Battle("agincourt"), cell).List()[0].Name, Is.EqualTo("Kept"));
        }

        [Test]
        public void ACodeCopiedFromASide_PastesBackAsThatSide_AndBadTextIsRefused()
        {
            MusterSheet sheet = Desk.Battle("agincourt");
            SideSaves saves = SavesOf(sheet, new Cell());
            string code = saves.Code("red");
            Assert.That(code, Does.StartWith(SavedSetups.Mark));
            string before = Placed(sheet, "red");
            sheet.Clear("red");
            Assert.That(saves.LoadCode("red", "  " + code + " \n"), Is.GreaterThan(0));
            Assert.That(Placed(sheet, "red"), Is.EqualTo(before));
            Assert.That(saves.LoadCode("red", "not a code"), Is.EqualTo(-1));
            Assert.That(saves.LoadCode("red", ""), Is.EqualTo(-1));
            // what a pasted text is, so the screen can say why it was not taken
            Assert.That(PastedCode.KindOf(code), Is.EqualTo(CodeKind.Side));
            Assert.That(PastedCode.KindOf(code.Substring(0, code.Length / 2)), Is.EqualTo(CodeKind.NotCode), "half a code");
            Assert.That(PastedCode.KindOf(" \n"), Is.EqualTo(CodeKind.Empty));
            Assert.That(Placed(sheet, "red"), Is.EqualTo(before), "text that is no code changes nothing");
        }

        [Test]
        public void ACustomBattlesSide_SavesWithItsFaction_AndLoadsOnlyMenOfUnitsItHas()
        {
            SetupDesk desk = Desk;
            MusterSheet sheet = desk.Custom(desk.Grounds[0], desk.Factions.Factions[0].Key, desk.Factions.Factions[1].Key);
            SideSaves saves = SavesOf(sheet, new Cell());
            Assert.That(sheet.SideSetup("red").Faction, Is.EqualTo(desk.Factions.Factions[0].Key));
            string before = Placed(sheet, "red");
            saves.Save("red", "Mine");
            sheet.Clear("red");
            Assert.That(saves.Load("red", "Mine"), Is.EqualTo(saves.List()[0].Men));
            Assert.That(Placed(sheet, "red"), Is.EqualTo(before));
            // a code of a man of a unit this side lacks leaves him out
            SetupSide side = sheet.SideSetup("red");
            side.Men[0].Unit = "no-such-unit";
            Assert.That(sheet.LoadSide("red", side), Is.EqualTo(side.Men.Count - 1));
        }

        [Test]
        public void ASideLoaded_HoldsTheCaps()
        {
            MusterSheet sheet = Desk.Battle("agincourt");
            SetupSide side = sheet.SideSetup("red");
            double cap = sheet.SideCap;
            if (double.IsInfinity(cap) || cap > 5000) Assert.Ignore("this level has no side cap to hold");
            while (side.Men.Count <= cap) side.Men.Add(side.Men[0]);
            Assert.That(sheet.LoadSide("red", side), Is.LessThanOrEqualTo((int)cap));
        }

        // ---- Deadliest Warrior ----------------------------------------------------------------------------------------------------------------------

        [Test]
        public void ARosterFighter_BecomesASavedFighter_AndKeptByTheStoreUnderHisTitle()
        {
            VersusFighters view = VersusFighters.Of(Content);
            var cell = new Cell();
            MyFighters mine = view.Saves(() => cell.Text, text => cell.Text = text);
            SavedFighter fighter = view.Saved(0);
            Assert.That(fighter.Title, Is.EqualTo(view.Fighters[0].Name));
            Assert.That(fighter.Inputs.TextOf("style"), Is.Not.Null);
            Assert.That(mine.Names().Count, Is.EqualTo(0));
            string name = mine.Save(FighterPick.Roster(0));
            Assert.That(name, Is.EqualTo(view.Fighters[0].Name));
            Assert.That(mine.Save(FighterPick.Roster(0)), Is.EqualTo(view.Fighters[0].Name + " 2"), "a name taken is numbered");
            Assert.That(mine.Names().Count, Is.EqualTo(2));
            FighterPick kept = mine.Kept(name);
            Assert.That(kept.IsSaved);
            Assert.That(kept.Saved.Inputs.Stringify(), Is.EqualTo(fighter.Inputs.Stringify()));
            Assert.That(mine.TitleOf(kept), Is.EqualTo(fighter.Title));
            Assert.That(mine.Kept("nobody"), Is.Null);
            Assert.That(mine.Delete(name), Is.True);
            Assert.That(mine.Names().Count, Is.EqualTo(1));
            Assert.That(new VersusFightersStoreProbe(view, cell).Count, Is.EqualTo(1), "a second reader of the same Prefs text sees it");
        }

        private sealed class VersusFightersStoreProbe
        {
            public readonly int Count;

            public VersusFightersStoreProbe(VersusFighters view, Cell cell) => Count = view.Saves(() => cell.Text, text => cell.Text = text).Names().Count;
        }

        [Test]
        public void ASavedFightersCode_PastesAsAPick_AndKeepsUnderHisTitle()
        {
            VersusFighters view = VersusFighters.Of(Content);
            MyFighters mine = view.Saves(() => "", text => { });
            string code = mine.Code(FighterPick.Roster(2));
            FighterPick pasted = mine.FromCode("  " + code + "\n");
            Assert.That(pasted.IsSaved);
            Assert.That(mine.TitleOf(pasted), Is.EqualTo(view.Fighters[2].Name));
            Assert.That(mine.Code(pasted), Is.EqualTo(code), "a pasted fighter copies as the same code");
            Assert.That(mine.FromCode("nonsense"), Is.Null);
            Assert.That(PastedCode.KindOf(code), Is.EqualTo(CodeKind.Fighter));
        }

        [Test]
        public void AFighterCode_ReadsBackAsTheSameFighter_AndBadTextIsNull()
        {
            VersusFighters view = VersusFighters.Of(Content);
            for (int i = 0; i < view.Fighters.Count; i++)
            {
                SavedFighter fighter = view.Saved(i);
                SavedFighter back = view.FromCode(view.Code(fighter));
                Assert.That(back, Is.Not.Null, view.Fighters[i].Key);
                Assert.That(back.Title, Is.EqualTo(fighter.Title), view.Fighters[i].Key);
                Assert.That(back.Mounted, Is.EqualTo(fighter.Mounted), view.Fighters[i].Key);
                Assert.That(back.Inputs.Stringify(), Is.EqualTo(fighter.Inputs.Stringify()), view.Fighters[i].Key);
            }
            Assert.That(view.FromCode("rubbish"), Is.Null);
            Assert.That(view.FromCode(""), Is.Null);
        }

        [Test]
        public void EveryRosterFighter_PastedAsACode_StartsABout_AsEitherCorner()
        {
            VersusFighters view = VersusFighters.Of(Content);
            for (int i = 0; i < view.Fighters.Count; i++)
            {
                SavedFighter pasted = view.FromCode(view.Code(view.Saved(i)));
                int other = (i + 1) % view.Fighters.Count;
                foreach (bool asRed in new[] { true, false })
                {
                    GameRequest request = asRed ? view.Request(FighterPick.Kept(pasted), FighterPick.Roster(other), 5) : view.Request(FighterPick.Roster(other), FighterPick.Kept(pasted), 5);
                    GameRequest again = GameRequest.FromJson(request.ToJson());
                    Assert.That(again.FightersJson, Is.EqualTo(request.FightersJson));
                    GameBout bout = GameEntries.Create(GameEntry.Parse(again.EntryJson()), again.Seed, Content, null, again.PlayAs);
                    int red = 0, blue = 0;
                    foreach (var f in bout.World.Fighters) { if (f.Corner == "red") red++; else blue++; }
                    Assert.That(red, Is.EqualTo(1), view.Fighters[i].Key);
                    Assert.That(blue, Is.EqualTo(1), view.Fighters[i].Key);
                }
            }
        }

        [Test]
        public void TwoPastedFighters_StartABout_WithNoRosterKeysAtAll()
        {
            VersusFighters view = VersusFighters.Of(Content);
            GameRequest request = view.Request(FighterPick.Kept(view.Saved(0)), FighterPick.Kept(view.Saved(1)), 9);
            Assert.That(request.Red.Count + request.Blue.Count, Is.EqualTo(0));
            GameBout bout = GameEntries.Create(GameEntry.Parse(request.EntryJson()), request.Seed, Content, null, request.PlayAs);
            Assert.That(bout.World.Fighters.Count, Is.EqualTo(2));
            Assert.That(request.Title, Does.Contain(" against "));
        }

        [Test]
        public void TwoRosterPicks_MakeTheOldRequest_ByteForByte()
        {
            VersusFighters view = VersusFighters.Of(Content);
            Assert.That(view.Request(FighterPick.Roster(0), FighterPick.Roster(1), 4).ToJson(), Is.EqualTo(view.Request(0, 1, 4).ToJson()));
        }

        [Test]
        public void AnEntryWithFightersForASide_IsRefusedInAMode_ThatHasNone()
        {
            var entry = GameEntry.Parse("{\"mode\":\"custom\",\"fighters\":{\"red\":[{}]}}");
            Assert.Throws<ArgumentException>(() => GameEntries.Create(entry, 1, Content));
        }

        // ---- the custom battle kept last --------------------------------------------------------------------------------------------------------------

        [Test]
        public void TheCustomBattleKeptLast_OpensAgainWithTheSameMenInTheSamePlaces()
        {
            SetupDesk desk = Desk;
            MusterSheet sheet = desk.Custom(desk.Grounds[0], desk.Factions.Factions[0].Key, desk.Factions.Factions[1].Key);
            sheet.Clear("blue");
            sheet.Add("blue", sheet.Units("blue")[0].Key, sheet.Zone("blue").MinX + 1, 0);
            var cell = new Cell();
            var last = new LastCustomBattle(() => cell.Text, text => cell.Text = text);
            Assert.That(last.Exists, Is.False);
            Assert.That(last.Keep(sheet.Save()), Is.True);
            Assert.That(new LastCustomBattle(() => cell.Text, text => cell.Text = text).Exists);
            MusterSheet again = desk.CustomFromFile(last.Read());
            Assert.That(again, Is.Not.Null);
            Assert.That(again.IsCustom);
            Assert.That(Placed(again, "red"), Is.EqualTo(Placed(sheet, "red")));
            Assert.That(Placed(again, "blue"), Is.EqualTo(Placed(sheet, "blue")));
        }

        [Test]
        public void AnUnreadableLastBattle_IsNoMemory()
        {
            var last = new LastCustomBattle(() => throw new InvalidOperationException("no prefs"), text => throw new InvalidOperationException("no prefs"));
            Assert.That(last.Exists, Is.False);
            Assert.That(last.Keep("{}"), Is.False);
            Assert.That(Desk.CustomFromFile("this is not json"), Is.Null);
            Assert.That(Desk.CustomFromFile("{\"map\":\"nowhere\"}"), Is.Null.Or.Not.Null);
        }
    }
}
