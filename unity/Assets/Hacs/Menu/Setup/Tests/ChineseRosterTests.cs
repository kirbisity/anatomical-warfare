using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Hacs.Game.Modes;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// In Chinese no English is left: every word the three rosters, Deadliest Warrior's picker and the custom battle's units show is put in Chinese as the screens put it, and any that
    /// still has Latin words in it fails here by name. A new unit, weapon, armour or note must bring its Chinese (Menu/Data/names.json, roster-notes.json, or the content's own pair).
    /// </summary>
    public class ChineseRosterTests : ChineseWords
    {
        [Test]
        public void TheArmourRoster()
        {
            RosterView<ArmourCard> view = ArmourRosterView.Of(SetupFixture.Content);
            Filters("armour", view);
            foreach (ArmourCard card in view.Entries)
            {
                Name("armour " + card.Id, card.Name);
                Name("armour people " + card.Id, card.FactionLabel);
                Name("armour helm " + card.Id, card.Helm);
                Pair("armour note " + card.Id, card.Blurb);
                Word("armour", card.TierKey);
                Word("armour", "roster.armour.era." + card.Era);
                Word("armour", "cards.face." + card.Face);
                Word("armour", "cards.move." + card.Movement);
            }
            NothingLeft();
        }

        [Test]
        public void TheWeaponRoster()
        {
            RosterView<WeaponCard> view = WeaponRosterView.Of(SetupFixture.Content, Notes.Value);
            Filters("weapon", view);
            foreach (WeaponCard card in view.Entries)
            {
                Name("weapon " + card.Id, card.Name);
                Name("weapon people " + card.Id, card.FactionLabel);
                Pair("weapon note " + card.Id, card.Blurb);
                foreach (string style in card.Styles) Name("weapon style " + card.Id, style);
                Word("weapon", card.KindKey);
                Word("weapon", "roster.armour.era." + card.Era);
                Word("weapon", "roster.weapons.hands." + card.Hands);
                foreach (BlowHarm blow in card.Harm) Word("weapon", "roster.weapons." + blow.Blow);
            }
            NothingLeft();
        }

        [Test]
        public void TheUnitRoster()
        {
            RosterView<UnitCard> view = UnitRosterView.Of(SetupFixture.Content, Notes.Value);
            Filters("unit", view);
            foreach (UnitCard card in view.Entries)
            {
                foreach (string part in card.NameParts) Name("unit " + card.Id, part);
                Name("unit faction " + card.Id, card.FactionLabel);
                Name("unit style " + card.Id, card.StyleLabel);
                Name("unit style's weapon " + card.Id, card.StyleWeaponLabel);
                Name("unit armour " + card.Id, card.KitArmour);
                foreach (string weapon in card.KitWeapons) Name("unit weapon " + card.Id, weapon);
                Name("unit shield " + card.Id, card.KitShield);
                Pair("unit note " + card.Id, card.Blurb);
                Shown("unit line " + card.Id, card.Line(Zh.Value), "[line] " + card.WornLabel + " | " + card.StyleLabel);
                Shown("unit period " + card.Id, card.PeriodWords(Zh.Value), "[period] " + card.PeriodLabel + " " + card.PeriodYears);
                Word("unit", card.TypeKey);
                Word("unit", card.EraKey);
            }
            NothingLeft();
        }

        [Test]
        public void DeadliestWarriorsPicker()
        {
            VersusFighters fighters = VersusFighters.Load(SetupFixture.ReadData);
            VersusPicker picker = VersusPicker.Of(fighters);
            foreach (PickerRegion region in picker.Regions)
            {
                Name("region", region.Label);
                foreach (PickerFaction faction in region.Factions)
                {
                    Name("faction", faction.Label);
                    foreach (PickerCard card in faction.Cards)
                    {
                        Name("card " + card.Key, card.Title);
                        Shown("card line " + card.Key, Zh.Value.NameLine(card.Line), "[line] " + card.Line);
                        if (card.Period == null) continue;
                        Name("card period " + card.Key, card.Period.Label);
                        Shown("card years " + card.Key, Zh.Value.Years(card.Period.Years), null);
                    }
                }
            }
            NothingLeft();
        }

        [Test]
        public void ThePeriodsYears_InChinese()
        {
            Assert.That(Zh.Value.Years("105 BC\u2013AD 404"), Is.EqualTo("公元前105年\u2013公元404年"));
            Assert.That(Zh.Value.Years("c. 1400\u20131480"), Is.EqualTo("约1400\u20131480"));
        }

        [Test]
        public void TheCustomBattlesUnits_AndTheirPeoples()
        {
            foreach (FactionOption faction in CustomFactions.Of(SetupFixture.Content).Factions)
            {
                Name("custom faction " + faction.Key, faction.Label);
                foreach (Hacs.Content.SetupUnit unit in SetupFixture.Content.Custom.CustomUnitsOf(faction.Key)) Name("custom unit " + unit.Id, unit.Label);
            }
            NothingLeft();
        }

        [Test]
        public void EveryStringOfTheMenus_HasItsChinese()
        {
            foreach (string key in Zh.Value.Keys)
                if (!Zh.Value.Has(key, Lang.Zh)) _left[key] = "no Chinese";
            NothingLeft();
        }
    }
}
