using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// The custom battle's basics beyond the men: the weather of the ground, allies fighting beside a side, a random army by tier and budget, and the
    /// unit editor (fed, armour, women). Each is checked in the view-model and from the request the setup sends to the bout the host makes of it.
    /// </summary>
    public class CustomBattleBasicsTests
    {
        private static GameContent Content => SetupFixture.Content;
        private static SetupDesk Desk => SetupDesk.Over(Content);

        private static string FactionKey(int at) => Desk.Factions.Factions[at].Key;

        private static string GroundWithWeathers()
        {
            foreach (string map in Desk.Grounds) if (Desk.WeathersOf(map).Options.Count > 1) return map; // js-for-of
            Assert.Fail("no custom ground offers more than one weather");
            return null;
        }

        private static GameBout Bout(MusterSheet sheet)
        {
            GameRequest request = sheet.Request(seed: 3);
            return GameEntries.Create(GameEntry.Parse(request.EntryJson()), request.Seed, Content, null, request.PlayAs);
        }

        private static string WeatherOfBout(GameBout bout) => ((SimSetup.CustomBoutLevel)bout.Level).Level.Data["weather"]["town"]["name"].Text();

        private static List<BoutEntry> EntriesOf(GameBout bout, string corner)
        {
            var list = new List<BoutEntry>();
            foreach (BoutEntry entry in bout.Setup.Entries) if (entry.Corner == corner) list.Add(entry); // js-for-of
            return list;
        }

        // ---- weather ---------------------------------------------------------------------------------------------------------------------------

        [Test]
        public void AGroundOffersTheWeathersTheContentAllows_TheFirstByDefault()
        {
            SetupDesk desk = Desk;
            foreach (string map in desk.Grounds)
            {
                CustomWeathers weathers = desk.WeathersOf(map);
                var content = new List<string>();
                foreach (var weather in Content.Custom.CustomWeathersOf(map)) content.Add(weather["key"].Text()); // js-for-of
                var offered = new List<string>();
                foreach (WeatherOption option in weathers.Options) { offered.Add(option.Key); Assert.That(option.Label, Is.Not.Empty, map); } // js-for-of
                Assert.That(offered, Is.EqualTo(content), map);
                Assert.That(weathers.Default, Is.EqualTo(content.Count > 0 ? content[0] : null), map);
                MusterSheet sheet = desk.Custom(map, FactionKey(0), FactionKey(1));
                Assert.That(sheet.Weather, Is.EqualTo(weathers.Default), map + ": a sheet starts in the content's default weather");
            }
        }

        [Test]
        public void ThePickedWeather_RidesTheRequest_AndIsTheWeatherOfTheBout()
        {
            SetupDesk desk = Desk;
            string map = GroundWithWeathers();
            CustomWeathers weathers = desk.WeathersOf(map);
            string other = weathers.Options[1].Key;
            MusterSheet sheet = desk.Custom(map, FactionKey(0), FactionKey(1), other, null, null);
            Assert.That(sheet.Weather, Is.EqualTo(other));
            Assert.That(WeatherOfBout(Bout(sheet)), Is.EqualTo(other), "the bout is fought in the weather asked for");

            Assert.That(sheet.SetWeather(weathers.Default), Is.True);
            Assert.That(sheet.Request().BattleJson, Does.Contain("\"weather\":\"" + weathers.Default + "\""));
            Assert.That(WeatherOfBout(Bout(sheet)), Is.EqualTo(weathers.Default));
            Assert.That(sheet.SetWeather("no-such-weather"), Is.False);
            Assert.That(sheet.Weather, Is.EqualTo(weathers.Default), "a weather the ground lacks is refused");
        }

        [Test]
        public void ASetupKept_AndReadBack_KeepsItsWeather()
        {
            SetupDesk desk = Desk;
            string map = GroundWithWeathers();
            string other = desk.WeathersOf(map).Options[1].Key;
            MusterSheet sheet = desk.Custom(map, FactionKey(0), FactionKey(1), other, null, null);
            Assert.That(desk.CustomFromFile(sheet.Save()).Weather, Is.EqualTo(other));
        }

        // ---- allies ----------------------------------------------------------------------------------------------------------------------------

        [Test]
        public void AnAlliedFaction_FightsBesideTheSide_ItsUnitsToPlaceAndItsMenInTheArmy()
        {
            SetupDesk desk = Desk;
            Assert.That(desk.MaxAllies, Is.GreaterThan(0));
            string map = desk.Grounds[0], own = FactionKey(0), enemy = FactionKey(1), ally = FactionKey(2);
            MusterSheet plain = desk.Custom(map, own, enemy);
            MusterSheet allied = desk.Custom(map, own, enemy, null, new[] { ally }, null);
            Assert.That(allied.Allies("red"), Is.EqualTo(new[] { ally }));
            Assert.That(allied.Allies("blue"), Is.Empty);
            Assert.That(plain.Allies("red"), Is.Empty);
            Assert.That(allied.Units("red").Count, Is.GreaterThan(plain.Units("red").Count), "the ally's units are the side's to place");
            Assert.That(allied.Units("blue").Count, Is.EqualTo(plain.Units("blue").Count));
            var ownUnits = new HashSet<string>();
            foreach (UnitOption unit in plain.Units("red")) ownUnits.Add(unit.Key); // js-for-of
            int alliedMen = 0;
            foreach (PlacedMan man in allied.Men("red")) if (!ownUnits.Contains(man.Unit)) alliedMen++; // js-for-of
            Assert.That(alliedMen, Is.GreaterThan(0), "the side's rolled army has men of the ally's own units");
            Assert.That(allied.CanFight);
        }

        [Test]
        public void AnAlliedMan_PlacedOnTheSide_StandsInItsBout_AndTheAlliesRideTheFile()
        {
            SetupDesk desk = Desk;
            string map = desk.Grounds[0], own = FactionKey(0), enemy = FactionKey(1), ally = FactionKey(2);
            MusterSheet plain = desk.Custom(map, own, enemy);
            MusterSheet sheet = desk.Custom(map, own, enemy, null, new[] { ally }, null);
            var ownUnits = new HashSet<string>();
            foreach (UnitOption unit in plain.Units("red")) ownUnits.Add(unit.Key); // js-for-of
            UnitOption alliedUnit = null;
            foreach (UnitOption unit in sheet.Units("red")) if (!ownUnits.Contains(unit.Key)) { alliedUnit = unit; break; } // js-for-of
            Assert.That(alliedUnit, Is.Not.Null, "a unit of the ally's own");
            sheet.Clear("red");
            SideZone zone = sheet.Zone("red");
            Assert.That(sheet.Add("red", alliedUnit.Key, (zone.MinX + zone.MaxX) / 2, 0), Is.True);
            Assert.That(sheet.Request().BattleJson, Does.Contain("\"allies\":{\"red\":[\"" + ally + "\"]"));
            GameBout bout = Bout(sheet);
            Assert.That(EntriesOf(bout, "red").Count, Is.EqualTo(1), "the allied man fights on the red side");
            Assert.That(desk.CustomFromFile(sheet.Save()).Allies("red"), Is.EqualTo(new[] { ally }), "the allies are kept with the setup");
        }

        [Test]
        public void AllyChoices_AreHeldToTheContentsMost()
        {
            SetupDesk desk = Desk;
            var many = new List<string>();
            for (int i = 2; i < desk.Factions.Factions.Count && many.Count < desk.MaxAllies + 2; i++) many.Add(FactionKey(i));
            MusterSheet sheet = desk.Custom(desk.Grounds[0], FactionKey(0), FactionKey(1), null, many, null);
            Assert.That(sheet.Allies("red").Count, Is.LessThanOrEqualTo(desk.MaxAllies));
        }

        // ---- a random army by tier and budget --------------------------------------------------------------------------------------------------

        [Test]
        public void ARollAtAHigherTier_IsAnArmyThatCostsMore_AndTheEnemyIsMatchedToTheBudget()
        {
            MusterSheet sheet = Desk.Custom(Desk.Grounds[0], FactionKey(0), FactionKey(1));
            Assert.That(sheet.BudgetRange.Min, Is.LessThan(sheet.BudgetRange.Max));
            sheet.SetTier(0);
            Assert.That(sheet.Roll("red"), Is.True);
            double levies = sheet.Cost("red").Total;
            int men = sheet.Count("red");
            sheet.SetTier(1);
            sheet.Roll("red");
            double elite = sheet.Cost("red").Total;
            Assert.That(elite, Is.GreaterThan(levies), "elite men cost more than levies");
            Assert.That(sheet.Count("red"), Is.EqualTo(men), "the player's side keeps as many men as it had");
            Assert.That(sheet.Cost("blue").Total, Is.EqualTo(elite * sheet.BudgetScale).Within(elite * 0.35), "the enemy the game rolled costs about what the player's side does");
            Assert.That(sheet.CanFight);
            Assert.That(Bout(sheet), Is.Not.Null);
        }

        [Test]
        public void TheBudgetScale_SetsWhatARolledEnemyCosts_AndStaysInTheContentsRange()
        {
            MusterSheet sheet = Desk.Custom(Desk.Grounds[0], FactionKey(0), FactionKey(1));
            sheet.SetBudgetScale(1000);
            Assert.That(sheet.BudgetScale, Is.EqualTo(sheet.BudgetRange.Max));
            sheet.SetBudgetScale(-1);
            Assert.That(sheet.BudgetScale, Is.EqualTo(sheet.BudgetRange.Min));
            sheet.SetBudgetScale(sheet.BudgetRange.Min);
            sheet.Roll("blue");
            double small = sheet.Cost("blue").Total;
            sheet.SetBudgetScale(sheet.BudgetRange.Max);
            sheet.Roll("blue");
            Assert.That(sheet.Cost("blue").Total, Is.GreaterThan(small), "a bigger budget buys a dearer enemy");
        }

        [Test]
        public void AnArmyPutBytHand_IsNotRolledAgainWithThePlayersSide()
        {
            MusterSheet sheet = Desk.Custom(Desk.Grounds[0], FactionKey(0), FactionKey(1));
            SideZone zone = sheet.Zone("blue");
            sheet.Clear("blue");
            sheet.Add("blue", sheet.Units("blue")[0].Key, (zone.MinX + zone.MaxX) / 2, 0);
            double hand = sheet.Cost("blue").Total;
            sheet.Roll("red");
            Assert.That(sheet.Count("blue"), Is.EqualTo(1), "an enemy set up by hand stays as it is");
            Assert.That(sheet.Cost("blue").Total, Is.EqualTo(hand));
        }

        // ---- the unit editor -------------------------------------------------------------------------------------------------------------------

        private static (MusterSheet Sheet, string Unit) SheetWithMen()
        {
            MusterSheet sheet = Desk.Custom(Desk.Grounds[0], FactionKey(0), FactionKey(1));
            string unit = sheet.Men("red")[0].Unit;
            return (sheet, unit);
        }

        [Test]
        public void TheEditorShowsAUnitsMen_ItsFedRange_ItsArmours_AndItsWomen()
        {
            (MusterSheet sheet, string unit) = SheetWithMen();
            UnitEditView view = sheet.EditView("red", unit);
            int onField = 0;
            foreach (PlacedMan man in sheet.Men("red")) if (man.Unit == unit) onField++; // js-for-of
            Assert.That(view.OnField, Is.EqualTo(onField));
            Assert.That(view.FedMin, Is.LessThan(0));
            Assert.That(view.FedMax, Is.GreaterThan(1));
            Assert.That(view.Fed, Is.InRange(view.FedMin, view.FedMax));
            Assert.That(view.Women, Is.InRange(0, 1));
            Assert.That(view.Armours.Count, Is.GreaterThan(0));
            Assert.That(view.Edited, Is.False);
            var worn = new List<string>();
            foreach (UnitArmour option in view.Armours) worn.Add(option.Kind + "/" + option.Key); // js-for-of
            Assert.That(worn, Does.Contain(view.ArmourKind + "/" + view.ArmourKey), "the armour worn is among those it may wear");
            Assert.That(sheet.EditView("red", "no-such-unit"), Is.Null);
        }

        [Test]
        public void AnEditedUnit_IsEditedInTheViewAndInTheBout_AndClearedAgain()
        {
            (MusterSheet sheet, string unit) = SheetWithMen();
            UnitEditView before = sheet.EditView("red", unit);
            double costBefore = sheet.Cost("red").Total;
            UnitArmour other = null;
            foreach (UnitArmour option in before.Armours) if (option.Kind != before.ArmourKind || option.Key != before.ArmourKey) { other = option; break; } // js-for-of
            Assert.That(other, Is.Not.Null, "another armour to put the unit in");

            Assert.That(sheet.SetEdit("red", unit, fed: before.FedMax, armour: other, women: 1.0), Is.True);
            UnitEditView after = sheet.EditView("red", unit);
            Assert.That(after.Edited);
            Assert.That(after.Women, Is.EqualTo(1.0), "every man of the unit a woman");
            Assert.That(after.Fed, Is.EqualTo(before.FedMax).Within(0.05), "fed as far as the slider goes");
            Assert.That(after.ArmourKind + "/" + after.ArmourKey, Is.EqualTo(other.Kind + "/" + other.Key));
            Assert.That(sheet.Cost("red").Total, Is.Not.EqualTo(costBefore), "the side costs what its edited men cost");

            Assert.That(sheet.Request().BattleJson, Does.Contain("\"edits\""));
            GameBout bout = Bout(sheet);
            int edited = 0;
            foreach (BoutEntry entry in EntriesOf(bout, "red"))
            {
                if (entry.Inputs.RankUnit != unit && entry.Inputs.RosterKey != unit) continue;
                edited++;
                Assert.That(entry.Inputs.Sex, Is.EqualTo("female"));
                Assert.That(entry.Inputs.Outfit.Kind, Is.EqualTo(other.Kind));
            }
            Assert.That(edited, Is.GreaterThan(0), "the unit's men are in the bout, edited");

            sheet.ClearEdit("red", unit);
            Assert.That(sheet.EditView("red", unit).Edited, Is.False);
            Assert.That(sheet.Cost("red").Total, Is.EqualTo(costBefore).Within(1e-6));
        }

        [Test]
        public void AnEdit_OfOneSide_LeavesTheOtherAlone_AndSurvivesReadingTheSetupBack()
        {
            (MusterSheet sheet, string unit) = SheetWithMen();
            double blue = sheet.Cost("blue").Total;
            sheet.SetEdit("red", unit, women: 0.5);
            Assert.That(sheet.Cost("blue").Total, Is.EqualTo(blue));
            MusterSheet again = Desk.CustomFromFile(sheet.Save());
            Assert.That(again.EditView("red", unit).Women, Is.EqualTo(sheet.EditView("red", unit).Women));
            Assert.That(again.EditView("red", unit).Edited);
        }

        [Test]
        public void ABattleCardsSheet_HasNoUnitEditorNorWeather()
        {
            MusterSheet card = Desk.Battle("agincourt");
            Assert.That(card.EditView("red", card.Units("red")[0].Key), Is.Null);
            Assert.That(card.SetEdit("red", card.Units("red")[0].Key, women: 1), Is.False);
            Assert.That(card.Weathers.Options, Is.Empty);
            Assert.That(card.Roll("red"), Is.False);
        }
    }
}
