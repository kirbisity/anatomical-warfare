using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Content;
using Hacs.Game.Host;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>The setup's fighter editor: one man, several or a unit built over in one battle, only what was changed, kept through every way a setup is kept, the preset untouched.</summary>
    public class RebuildTests
    {
        private static GameContent Content => SetupFixture.Content;
        private static SetupDesk Desk => SetupDesk.Over(Content);

        private static MusterSheet Sheet() => MusterSheet.ForCustom(Content, Content.Custom.MapKeys()[0], "ming", "japanese");

        private static FighterCreator Creator()
        {
            VersusFighters fighters = VersusFighters.Of(Content);
            return fighters.Creator(fighters.Saves(() => null, _ => { }));
        }

        private static List<SetupValue> Made(MusterSheet sheet, string corner) => Of(sheet.Save(), corner);

        private static List<SetupValue> Of(string file, string corner) => Content.Custom.CustomLevelOf(Content.Custom.SettleBattle(LevelPlain.From(Hacs.Sim.Foundation.Data.ParseJson(file, "file")))).Made(corner).Select(SavedFighters.ValueOf).ToList();

        private static string[] Texts(IEnumerable<SetupValue> men) => men.Select(man => man.Stringify()).ToArray();

        private static bool Change(MusterSheet sheet, string corner, string unit, int[] men, Action<FighterCreator> what)
        {
            FighterCreator creator = Creator();
            FighterPick was = creator.Adjusting(sheet.BuildOf(corner, unit, men));
            what(creator);
            return sheet.Rebuild(corner, unit, men, was, creator.Build(), creator.Said);
        }

        [Test]
        public void ManTakenUpAndPutBackUnchanged_ChangesNothing()
        {
            MusterSheet sheet = Sheet();
            string before = sheet.Save();
            foreach (string corner in new[] { "red", "blue" })
                foreach (string unit in sheet.Units(corner).Select(u => u.Key)) Assert.That(Change(sheet, corner, unit, null, _ => { }), Is.False, unit);
            Assert.That(sheet.Save(), Is.EqualTo(before));
        }

        [Test]
        public void AFaceShapedForOneMan_IsKeptInTheBattlesFile_WornInTheFight_AndHisAlone()
        {
            MusterSheet sheet = Sheet();
            string unit = sheet.Men("red")[1].Unit;
            string[] was = Texts(Made(sheet, "red"));
            Assert.That(Change(sheet, "red", unit, new[] { 1 }, c => { CustomFace face = c.ShapeFace(); face.Width = 0.6; face.HairStyle = ""; c.SetFace(face); }));
            MusterSheet again = Desk.CustomFromFile(sheet.Save());
            Assert.That(SavedFighters.FaceOf(again.BuildOf("red", unit, new[] { 1 }).Saved.Inputs)?.Get("width")?.Num, Is.EqualTo(0.6), "the face after the file is read again");
            Assert.That(SavedFighters.FaceOf(again.BuildOf("red", unit).Saved.Inputs), Is.Null, "a whole unit has no one face");
            Assert.That(Texts(Made(again, "red")), Is.EqualTo(was), "nothing else of any man moved");
            GameBout bout = GameEntries.Create(GameEntry.Parse(again.Request(3).EntryJson()), 3, Content, null, 0);
            List<int> faced = Enumerable.Range(0, bout.Setup.Entries.Count).Where(i => bout.Setup.Entries[i].Face != null).ToList();
            Assert.That(faced, Is.EqualTo(new[] { 1 }));
            Assert.That(Change(again, "red", unit, new[] { 1 }, c => c.SetHeight(190)));
            Assert.That(SavedFighters.FaceOf(again.BuildOf("red", unit, new[] { 1 }).Saved.Inputs), Is.Not.Null, "another change leaves it");
            bout = GameEntries.Create(GameEntry.Parse(again.Request(3).EntryJson()), 3, Content, null, 0);
            Assert.That(bout.World.Fighters.Count(f => f.Corner == "red" && Math.Abs((double)f.Body.StatureM - 1.90) < 1e-9), Is.GreaterThan(0), "his height is his in the fight");
            Assert.That(Change(again, "red", unit, new[] { 1 }, c => c.DropFace()));
            Assert.That(SavedFighters.FaceOf(again.BuildOf("red", unit, new[] { 1 }).Saved.Inputs), Is.Null);
        }

        [Test]
        public void EveryArmourWeaponAndBodyStat_IsPutOnTheMenNamed_AndOnlyThat()
        {
            MusterSheet sheet = Sheet();
            string[] was = Texts(Made(sheet, "red"));
            string unit = sheet.Men("red")[0].Unit;
            int[] men = { 0, 2 };
            string helm = Creator().HelmPicks().Groups[0].Parts[0].Entries[0].Id;
            Assert.That(Change(sheet, "red", unit, men, c => c.SetHelm(helm)));
            List<SetupValue> now = Made(sheet, "red");
            for (int i = 0; i < was.Length; i++)
                if (Array.IndexOf(men, i) < 0) Assert.That(now[i].Stringify(), Is.EqualTo(was[i]), "man " + i + " was not named");
            SetupValue first = now[0], old = SetupValue.Parse(was[0]);
            Assert.That(first.Get("outfit").Get("helm"), Is.Not.Null);
            foreach (string key in old.Members.Select(m => m.Key).Where(k => k != "outfit")) Assert.That(first.Get(key)?.Stringify(), Is.EqualTo(old.Get(key).Stringify()), key + " was not changed");

            Assert.That(Change(sheet, "red", unit, men, c => { c.SetHeight(201); c.SetExercise(0.9); c.SetAge(44); c.SetFrame("large"); c.SetCalories(3500); }));
            now = Made(sheet, "red");
            foreach (int i in men)
            {
                Assert.That(now[i].Get("heightCm").Num, Is.EqualTo(201));
                Assert.That(now[i].TextOf("frame"), Is.EqualTo("large"));
                Assert.That(now[i].Get("outfit").Get("helm"), Is.Not.Null, "the first change stays under the second");
            }
            Assert.That(Change(sheet, "red", unit, men, c => { c.WearSet("ronin", Content.Rosters.Armour().First(a => a.Kind == "ronin").Key); c.ChooseStyle("katana"); }));
            now = Made(sheet, "red");
            foreach (int i in men) { Assert.That(now[i].Get("outfit").TextOf("kind"), Is.EqualTo("ronin")); Assert.That(now[i].TextOf("style"), Is.EqualTo("katana")); Assert.That(now[i].Get("heightCm").Num, Is.EqualTo(201)); }
            Assert.That(sheet.IsRebuilt("red", unit, men));
            sheet.AsMade("red", unit, men);
            Assert.That(Texts(Made(sheet, "red")), Is.EqualTo(was), "reset puts the original back");
            Assert.That(sheet.IsRebuilt("red", unit, men), Is.False);
        }

        [Test]
        public void AUnitBuiltOver_HoldsForItsMenPutLater_AndForAUnitWithNoneYet_AndResets()
        {
            MusterSheet sheet = Sheet();
            string preset = SavedFighters.ValueOf(Content.Roster.Warriors[0].Inputs).Stringify();
            string unit = sheet.Units("red").Select(u => u.Key).First(key => sheet.CountOf("red", key) == 0);
            Assert.That(Change(sheet, "red", unit, null, c => c.SetHeight(199)));
            Assert.That(sheet.AddMany("red", unit, 3), Is.EqualTo(3));
            List<SetupValue> made = Made(sheet, "red");
            IReadOnlyList<PlacedMan> men = sheet.Men("red");
            for (int i = 0; i < men.Count; i++) if (men[i].Unit == unit) Assert.That(made[i].Get("heightCm").Num, Is.EqualTo(199)); else Assert.That(made[i].Get("heightCm").Num, Is.Not.EqualTo(199));
            Assert.That(sheet.SetEdit("red", unit, women: 1));
            Assert.That(Made(sheet, "red")[men.ToList().FindIndex(m => m.Unit == unit)].Get("heightCm").Num, Is.EqualTo(199), "the food and women sliders keep it");
            sheet.AsMade("red", unit);
            made = Made(sheet, "red");
            for (int i = 0; i < men.Count; i++) Assert.That(made[i].Get("heightCm").Num, Is.Not.EqualTo(199));
            Assert.That(SavedFighters.ValueOf(Content.Roster.Warriors[0].Inputs).Stringify(), Is.EqualTo(preset));
            Assert.That(Texts(Made(Sheet(), "red")), Is.EqualTo(Texts(Made(Sheet(), "red"))));
        }

        [Test]
        public void Builds_AreKept_InTheRequestTheLastBattleASavedSideAndItsCode()
        {
            MusterSheet sheet = Sheet();
            string unit = sheet.Men("red")[0].Unit;
            Change(sheet, "red", unit, new[] { 0 }, c => c.SetHeight(203));
            Change(sheet, "red", unit, null, c => c.SetAge(61));
            string[] made = Texts(Made(sheet, "red"));
            Assert.That(sheet.Cost("red").Total, Is.GreaterThan(0));
            Assert.That(Texts(Of(sheet.Request().BattleJson, "red")), Is.EqualTo(made), "the request, which a restart sends again");
            Assert.That(Texts(Made(Desk.CustomFromFile(sheet.Save()), "red")), Is.EqualTo(made), "the last custom battle");

            string kept = null;
            MusterSheet other = Sheet();
            Assert.That(Desk.SideSavesFor(sheet, () => kept, t => kept = t).Save("red", "mine"));
            Desk.SideSavesFor(other, () => kept, t => kept = t).Load("red", "mine");
            Assert.That(Made(other, "red")[0].Get("heightCm").Num, Is.EqualTo(203));
            Assert.That(Made(other, "red")[0].Get("age").Num, Is.EqualTo(61));
            other = Sheet();
            Desk.SideSavesFor(other, () => null, _ => { }).LoadCode("red", Desk.SideSavesFor(sheet, () => null, _ => { }).Code("red"));
            Assert.That(Made(other, "red")[0].Get("heightCm").Num, Is.EqualTo(203), "a code");
            Assert.That(sheet.Roll("blue"));
            Assert.That(Made(sheet, "red")[0].Get("heightCm").Num, Is.EqualTo(203), "the other side rolled");
        }

        [Test]
        public void ABrokenBuildInAFile_IsLeftOut()
        {
            MusterSheet sheet = Sheet();
            string[] was = Texts(Made(sheet, "red"));
            LevelPlain file = LevelPlain.From(Hacs.Sim.Foundation.Data.ParseJson(sheet.Save(), "file"));
            string unit = sheet.Men("red")[0].Unit;
            foreach (string bad in new[] { "3", "{}", "{\"set\":{\"style\":\"no such\"},\"drop\":{}}", "{\"set\":{\"outfit\":{\"kind\":\"no such\"}},\"drop\":{}}", "{\"set\":{},\"drop\":{\"style\":true}}" })
            {
                LevelPlain build = LevelPlain.From(Hacs.Sim.Foundation.Data.ParseJson("{\"v\":" + bad + "}", "bad")["v"]);
                LevelPlain sides = file["sides"], red = sides["red"].With(("edits", LevelPlain.Object((unit, LevelPlain.Object(("build", build))))));
                Assert.That(Texts(Of(file.With(("sides", sides.With(("red", red)))).Json(), "red")), Is.EqualTo(was), bad);
            }
        }
    }
}
