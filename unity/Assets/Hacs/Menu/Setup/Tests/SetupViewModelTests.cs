using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// The setup view-models (Hacs.Menu.Setup) say what the sim's readers say, in plain data: a side's units (muster.js unitsOf) priced by armycost.js,
    /// its zone (zoneOf), its army's cost (armyCost), a custom battle's grounds, factions and units (custombattle.js). Each is held to the reader it
    /// is built on, read here by its own door (the content's, not the view-model's).
    /// </summary>
    public class SetupViewModelTests
    {
        private static GameContent Content => SetupFixture.Content;

        // ---- a side's units -------------------------------------------------------------------------------------------------------------------

        [Test]
        public void SideUnits_AreTheMustersUnitsInOrder_EachNamedAndPricedByTheContent()
        {
            ScenarioLevel level = Content.Scenarios.BattleOf("agincourt");
            List<SetupUnit> read = Content.Muster.UnitsOf(level, "red");
            SideUnits view = SideUnits.Of(Content, "agincourt", "red");
            Assert.That(read.Count, Is.GreaterThan(1), "Agincourt's English have more than one kind of man");
            Assert.That(view.Battle, Is.EqualTo("agincourt"));
            Assert.That(view.Corner, Is.EqualTo("red"));
            Assert.That(view.Units.Count, Is.EqualTo(read.Count));
            var memo = new MemoTables();
            for (int i = 0; i < read.Count; i++)
            {
                Assert.That(view.Units[i].Key, Is.EqualTo(read[i].Id), "unit " + i);
                Assert.That(view.Units[i].Name, Is.EqualTo(read[i].Label), "unit " + i);
                Assert.That(view.Units[i].Mounted, Is.EqualTo(read[i].Mounted), "unit " + i);
                Assert.That(view.Units[i].Shoots, Is.EqualTo(read[i].Shoots), "unit " + i);
                BodyInputs man = read[i].MakeWith(Hacs.Sim.Foundation.Rng.Seeded(1));
                Assert.That(view.Units[i].Cost, Is.EqualTo(Content.Cost.ManCostOf(memo, man).Total), "unit " + i + " costs what the army's price list says");
                Assert.That(view.Units[i].Cost, Is.GreaterThan(0), "unit " + i);
            }
        }

        [Test]
        public void SideUnits_OfTheTwoSidesShareNoKey_AndAreTheSameByLevelAsByKey()
        {
            SideUnits red = SideUnits.Of(Content, "agincourt", "red");
            SideUnits blue = SideUnits.Of(Content, Content.Scenarios.BattleOf("agincourt"), "blue");
            var keys = new List<string>();
            foreach (UnitOption unit in red.Units) keys.Add(unit.Key);
            foreach (UnitOption unit in blue.Units) Assert.That(keys, Does.Not.Contain(unit.Key), "a unit is one side's");
            Assert.That(blue.Units.Count, Is.GreaterThan(0));
            Assert.That(blue.Corner, Is.EqualTo("blue"));
        }

        [Test]
        public void SideUnits_RefuseWhatIsNoSideOrNoBattle()
        {
            Assert.Throws<ArgumentException>(() => SideUnits.Of(Content, "agincourt", "green"));
            Assert.Throws<ArgumentException>(() => SideUnits.Of(Content, "", "red"));
            Assert.Throws<ArgumentNullException>(() => SideUnits.Of(null, "agincourt", "red"));
            Assert.That(() => SideUnits.Of(Content, "no-such-battle", "red"), Throws.Exception, "an unknown battle is thrown, not a side with no men");
        }

        // ---- a side's zone ----------------------------------------------------------------------------------------------------------------------

        [Test]
        public void SideZone_IsTheMustersZoneOfTheSide_RedOnTheNegativeSide()
        {
            ScenarioLevel level = Content.Scenarios.BattleOf("agincourt");
            foreach (string corner in new[] { "red", "blue" })
            {
                SetupZone read = Content.Muster.ZoneOf(level, corner);
                SideZone view = SideZone.Of(Content, "agincourt", corner);
                Assert.That(new[] { view.MinX, view.MaxX, view.MinZ, view.MaxZ }, Is.EqualTo(new[] { read.X[0], read.X[1], read.Z[0], read.Z[1] }), corner);
                Assert.That(view.MinX, Is.LessThan(view.MaxX), corner);
                Assert.That(view.MinZ, Is.LessThan(view.MaxZ), corner);
            }
            Assert.That(SideZone.Of(Content, "agincourt", "red").MaxX, Is.LessThanOrEqualTo(0), "red musters on the negative side");
            Assert.That(SideZone.Of(Content, level, "blue").MinX, Is.GreaterThanOrEqualTo(0), "blue on the positive");
        }

        [Test]
        public void SideZone_RefusesWhatIsNoSideOrNoBattle()
        {
            Assert.Throws<ArgumentException>(() => SideZone.Of(Content, "agincourt", "green"));
            Assert.Throws<ArgumentException>(() => SideZone.Of(Content, (string)null, "red"));
            Assert.That(() => SideZone.Of(Content, "no-such-battle", "red"), Throws.Exception);
        }

        // ---- a side's cost ------------------------------------------------------------------------------------------------------------------------

        [Test]
        public void SideCost_IsTheSumOfItsMensCosts_InTheCastsOrder()
        {
            CastSides cast = Content.Custom.CustomSetup(Content.Custom.FirstBattle()).Cast;
            var memo = new MemoTables();
            foreach (string corner in new[] { "red", "blue" })
            {
                double sum = 0;
                foreach (BodyInputs man in cast[corner]) sum = sum + Content.Cost.ManCostOf(memo, man).Total;
                SideCost view = SideCost.Of(Content, cast, corner);
                Assert.That(view.Men, Is.EqualTo(cast[corner].Count), corner);
                Assert.That(view.Total, Is.EqualTo(sum), corner);
                Assert.That(view.Total, Is.EqualTo(Content.Cost.ArmyCostOf(memo, cast[corner])), corner + " as armyCost reads it");
                Assert.That(view.Corner, Is.EqualTo(corner));
            }
            Assert.That(SideCost.Of(Content, cast, "red").Men, Is.GreaterThan(0), "the first battle has men");
            Assert.That(SideCost.Of(Content, cast, "red").Total, Is.GreaterThan(0));
        }

        [Test]
        public void SideCost_OfASideTheCastLacksIsNothing_AndRefusesNoSide()
        {
            var cast = new CastSides();
            cast["red"] = new List<BodyInputs>();
            Assert.That(SideCost.Of(Content, cast, "red").Total, Is.EqualTo(0));
            Assert.That(SideCost.Of(Content, cast, "blue").Men, Is.EqualTo(0));
            Assert.That(SideCost.Of(Content, cast, "blue").Total, Is.EqualTo(0));
            Assert.Throws<ArgumentException>(() => SideCost.Of(Content, cast, "green"));
        }

        // ---- a custom battle: the grounds, the factions and their units ------------------------------------------------------------------------

        [Test]
        public void CustomMaps_AreTheCustomBattlesGroundsInOrder()
        {
            List<string> read = Content.Custom.MapKeys();
            CustomMaps view = CustomMaps.Of(Content);
            Assert.That(view.Keys, Is.EqualTo(read));
            Assert.That(view.Keys.Count, Is.GreaterThan(3));
            Assert.That(view.Has(read[0]), Is.True);
            Assert.That(view.Has(read[read.Count - 1]), Is.True, "the grounds made on first use are in it too");
            Assert.That(view.Has("no-such-ground"), Is.False);
            Assert.That(view.Has(null), Is.False);
        }

        [Test]
        public void CustomFactions_AreTheFactionsASideMayBe_InTheirOrder()
        {
            List<CustomFaction> read = Content.Custom.CustomFactions();
            CustomFactions view = CustomFactions.Of(Content);
            Assert.That(view.Factions.Count, Is.EqualTo(read.Count));
            Assert.That(read.Count, Is.GreaterThan(5));
            for (int i = 0; i < read.Count; i++)
            {
                Assert.That(view.Factions[i].Key, Is.EqualTo(read[i].Key), "faction " + i);
                Assert.That(view.Factions[i].Label, Is.EqualTo(read[i].Label), "faction " + i);
                Assert.That(view.Factions[i].Glyph, Is.EqualTo(read[i].Glyph), "faction " + i);
                Assert.That(view.Factions[i].Region, Is.EqualTo(read[i].Region), "faction " + i);
                Assert.That(view.Factions[i].Key, Is.Not.Empty, "faction " + i);
            }
        }

        [Test]
        public void CustomUnits_AreAFactionsUnitsPriced()
        {
            string faction = Content.Custom.CustomFactions()[0].Key;
            List<SetupUnit> read = Content.Custom.CustomUnitsOf(faction);
            CustomUnits view = CustomUnits.Of(Content, faction);
            Assert.That(view.Faction, Is.EqualTo(faction));
            Assert.That(read.Count, Is.GreaterThan(0));
            Assert.That(view.Units.Count, Is.EqualTo(read.Count));
            var memo = new MemoTables();
            for (int i = 0; i < read.Count; i++)
            {
                Assert.That(view.Units[i].Key, Is.EqualTo(read[i].Id), "unit " + i);
                Assert.That(view.Units[i].Name, Is.EqualTo(read[i].Label), "unit " + i);
                Assert.That(view.Units[i].Cost, Is.EqualTo(Content.Cost.ManCostOf(memo, read[i].MakeAt(0)).Total), "unit " + i);
            }
            Assert.Throws<ArgumentException>(() => CustomUnits.Of(Content, ""));
        }
    }
}
