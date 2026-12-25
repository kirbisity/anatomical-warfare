using System.Collections.Generic;
using Hacs.Game.Host;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>The custom battle's first screen as state (custombattleview.js picker): grounds, weathers, regions, factions and allies all read from the content.</summary>
    public class CustomPickTests
    {
        private static SetupDesk Desk => SetupDesk.Over(SetupFixture.Content);

        [Test]
        public void EveryRegionTab_HoldsFactions_EveryFactionHasAColour_AndEveryGroundAnIcon()
        {
            SetupDesk desk = Desk;
            Assert.That(desk.Factions.Regions.Count, Is.GreaterThan(1));
            int total = 0;
            foreach (RegionOption region in desk.Factions.Regions)
            {
                List<FactionOption> held = desk.Factions.In(region.Key);
                Assert.That(held.Count, Is.GreaterThan(0), region.Key);
                Assert.That(region.Colour, Does.StartWith("#"), region.Key);
                foreach (FactionOption faction in held) Assert.That(faction.Colour, Does.StartWith("#"), faction.Key);
                total += held.Count;
            }
            Assert.That(total, Is.EqualTo(desk.Factions.Factions.Count), "each faction is in a region tab");
            // (a ground the data file gives no icon, as pyongyang's today, is drawn by its picture or its name alone)
            int icons = 0;
            foreach (string ground in desk.Grounds) icons += string.IsNullOrEmpty(desk.MapIcon(ground)) ? 0 : 1;
            Assert.That(icons, Is.GreaterThan(desk.Grounds.Count / 2));
        }

        [Test]
        public void AFactionTapped_IsTheSidesAlone_UnlessAllyIsOn_ThenItIsAddedOrTakenOff_UpToTheContentsMost()
        {
            SetupDesk desk = Desk;
            var pick = new CustomPick(desk);
            string a = desk.Factions.Factions[2].Key, b = desk.Factions.Factions[3].Key, c = desk.Factions.Factions[4].Key;
            Assert.That(pick.PickFaction("red", a), Is.True);
            Assert.That(pick.Held("red"), Is.EqualTo(new[] { a }));
            Assert.That(pick.PickFaction("red", b), Is.True);
            Assert.That(pick.Held("red"), Is.EqualTo(new[] { b }), "ally off: the side's alone");

            pick.ToggleAdding("red");
            Assert.That(pick.PickFaction("red", a), Is.True);
            Assert.That(pick.Held("red"), Is.EqualTo(new[] { b, a }));
            Assert.That(pick.AlliesOf("red"), Is.EqualTo(new[] { a }));
            for (int i = 0; i < desk.MaxAllies; i++) pick.PickFaction("red", desk.Factions.Factions[5 + i].Key);
            Assert.That(pick.Held("red").Count, Is.EqualTo(desk.MaxAllies + 1), "no more than the content's allies");
            Assert.That(pick.Full("red"), Is.True);
            Assert.That(pick.PickFaction("red", c), Is.False);
            Assert.That(pick.PickFaction("red", b), Is.True, "the side's own may be taken off");
            Assert.That(pick.Faction("red"), Is.EqualTo(a), "the first ally is then the side's own");
            Assert.That(pick.Adding("blue"), Is.False, "the other side's button is its own");
        }

        [Test]
        public void ALastFaction_CannotBeTakenOff()
        {
            var pick = new CustomPick(Desk);
            pick.ToggleAdding("blue");
            Assert.That(pick.PickFaction("blue", pick.Faction("blue")), Is.False);
            Assert.That(pick.Held("blue").Count, Is.EqualTo(1));
        }

        [Test]
        public void TheRegionOpen_IsTheSidesFactions_UntilAnotherIsShown()
        {
            SetupDesk desk = Desk;
            var pick = new CustomPick(desk);
            string own = pick.Faction("red");
            Assert.That(pick.Region("red"), Is.EqualTo(desk.Factions.Find(own).Region));
            string other = desk.Factions.Regions[desk.Factions.Regions.Count - 1].Key;
            pick.ShowRegion("red", other);
            Assert.That(pick.Region("red"), Is.EqualTo(other));
            Assert.That(pick.Region("blue"), Is.EqualTo(desk.Factions.Find(pick.Faction("blue")).Region));
        }

        [Test]
        public void TheWeather_IsTheGroundsOwn_DefaultFirst_AndOnlyShownWhereThereIsMoreThanOne()
        {
            SetupDesk desk = Desk;
            var pick = new CustomPick(desk);
            int shown = 0;
            foreach (string ground in desk.Grounds)
            {
                Assert.That(pick.PickMap(ground), Is.True);
                CustomWeathers weathers = desk.WeathersOf(ground);
                Assert.That(pick.WeathersShown, Is.EqualTo(weathers.Options.Count > 1), ground);
                Assert.That(pick.Weather, Is.EqualTo(weathers.Default), ground);
                if (weathers.Options.Count > 1)
                {
                    shown++;
                    string second = weathers.Options[1].Key;
                    Assert.That(pick.PickWeather(second), Is.True);
                    Assert.That(pick.Sheet().Weather, Is.EqualTo(second), "the battle is made in the weather picked");
                }
                Assert.That(pick.PickWeather("no-such-weather"), Is.False);
            }
            Assert.That(shown, Is.GreaterThan(0));
            Assert.That(pick.PickMap("no-such-ground"), Is.False);
        }

        [Test]
        public void TheSideLine_CountsTheMenByKind_TheCommonestFirst_AndAddsUpToTheSidesMen()
        {
            var pick = new CustomPick(Desk);
            foreach (string corner in new[] { "red", "blue" })
            {
                List<SideKind> kinds = pick.Kinds(corner);
                int sum = 0;
                for (int i = 0; i < kinds.Count; i++)
                {
                    sum += kinds[i].Count;
                    if (i > 0) Assert.That(kinds[i].Count, Is.LessThanOrEqualTo(kinds[i - 1].Count));
                }
                Assert.That(sum, Is.EqualTo(pick.Men(corner)), corner);
            }
        }

        [Test]
        public void AllyFactions_FightBesideTheSidesOwn_InTheBattleMade()
        {
            SetupDesk desk = Desk;
            var pick = new CustomPick(desk);
            pick.ToggleAdding("red");
            pick.PickFaction("red", desk.Factions.Factions[3].Key);
            Assert.That(pick.Sheet().Allies("red"), Is.EqualTo(pick.AlliesOf("red")));
            Assert.That(pick.Sheet().Allies("red").Count, Is.EqualTo(1));
        }

        [Test]
        public void ThePicker_OpensOnTheKeptBattle_AndPyongyangHasItsIcon()
        {
            SetupDesk desk = Desk;
            var first = new CustomPick(desk);
            string ground = desk.Grounds[desk.Grounds.Count - 1];
            string red = desk.Factions.Factions[2].Key, blue = desk.Factions.Factions[3].Key;
            Assert.That(first.PickMap(ground), Is.True);
            first.PickFaction("red", red);
            first.PickFaction("blue", blue);
            var again = new CustomPick(desk, first.Sheet().Save());
            Assert.That(again.Map, Is.EqualTo(ground));
            Assert.That(again.Faction("red"), Is.EqualTo(red));
            Assert.That(again.Faction("blue"), Is.EqualTo(blue));
            if (new List<string>(desk.Grounds).Contains("pyongyang")) Assert.That(desk.MapIcon("pyongyang"), Is.EqualTo("castle"));
        }

        [Test]
        public void AnEnemyThatStands_IsSaidInTheRequest_ForTheSideNotPlayed_AndReachesTheBout()
        {
            MusterSheet sheet = new CustomPick(Desk).Sheet();
            Assert.That(sheet.Request().Still, Is.Null);
            sheet.EnemyStands = true;
            sheet.PlayAs = 0;
            GameRequest request = GameRequest.FromJson(sheet.Request().ToJson());
            Assert.That(request.Still, Is.EqualTo("blue"));
            Assert.That(GameEntries.Create(GameEntry.Parse(request.EntryJson()), 1, SetupFixture.Content).StandStill, Is.EqualTo("blue"));
            sheet.PlayAs = 1;
            Assert.That(sheet.Request().Still, Is.EqualTo("red"));
            sheet.PlayAs = MusterSheet.Watch;
            Assert.That(sheet.Request().Still, Is.EqualTo("blue"));
        }

        [Test]
        public void TheCanalTown_IsOffered_AndPickedWithItsOwnWeathers()
        {
            SetupDesk desk = Desk;
            Assert.That(desk.Grounds, Does.Contain("canaltown"), "the canal town's ground is made (D56 C1), not skipped");
            Assert.That(desk.MapLabel("canaltown"), Is.EqualTo("Jiangnan canal town"));
            Assert.That(desk.MapIcon("canaltown"), Is.EqualTo("pagoda"));
            var pick = new CustomPick(desk);
            Assert.That(pick.PickMap("canaltown"), Is.True);
            Assert.That(pick.Map, Is.EqualTo("canaltown"));
            Assert.That(desk.WeathersOf("canaltown").Default, Is.EqualTo("damp"));
        }

        [Test]
        public void TheOldWaterTown_IsNotOffered_AndABattleKeptOnIt_OpensOnTheCanalTown_WithNothingElseLost()
        {
            SetupDesk desk = Desk;
            Assert.That(desk.Grounds, Does.Not.Contain("jiangnan").And.Contain("canaltown"));
            var pick = new CustomPick(desk);
            pick.PickMap("canaltown");
            pick.PickFaction("red", desk.Factions.Factions[2].Key);
            pick.PickFaction("blue", desk.Factions.Factions[4].Key);
            pick.ToggleAdding("red");
            pick.PickFaction("red", desk.Factions.Factions[5].Key);
            string now = pick.Sheet().Save();
            // (a file as it was kept while the picker had the water town: that ground, and no weather, which it had none of)
            var file = Hacs.Content.LevelPlain.From(Hacs.Sim.Foundation.Data.ParseJson(now, "kept"));
            string old = file.With(("map", Hacs.Content.LevelPlain.Of("jiangnan")), ("weather", Hacs.Content.LevelPlain.Null)).Json();
            Assert.That(desk.ReadPicks(old, out string map, out string weather, out string red, out string blue, out List<string> redAllies, out List<string> blueAllies), Is.True);
            Assert.That(map, Is.EqualTo("canaltown"));
            Assert.That(red, Is.EqualTo(pick.Faction("red")));
            Assert.That(blue, Is.EqualTo(pick.Faction("blue")));
            Assert.That(redAllies, Is.EqualTo(pick.AlliesOf("red")));
            MusterSheet opened = desk.CustomFromFile(old), same = desk.CustomFromFile(now);
            Assert.That(opened, Is.Not.Null);
            foreach (string corner in new[] { "red", "blue" }) Assert.That(opened.Count(corner), Is.EqualTo(same.Count(corner)), corner);
            Assert.That(opened.PlaceName, Is.EqualTo(same.PlaceName));
            Assert.That(new CustomPick(desk, old).Map, Is.EqualTo("canaltown"));
            Assert.That(desk.Custom("jiangnan", red, blue).PlaceName, Is.EqualTo(same.PlaceName));
        }
    }
}
