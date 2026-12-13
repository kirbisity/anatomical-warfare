using System.Collections.Generic;
using System.Linq;
using Hacs.Content;
using Hacs.Game.Modes;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Lane E-MODES (D54): test/armourroster.test.js, unitroster.test.js and weaponroster.test.js at 515af919 (Game/Modes/*Roster.cs). Each
    /// file's data cases are here with their asserts. The rest are the roster pages' (UI_TABLES words, filterEntries, the picker DOM, the radar
    /// card: rosterview.js, setcard.js: the menu's, B4c) or read content not in the pack (UNIT_NOTES, STYLE_NOTES): needs/e-modes.md, and the
    /// notes' cases are kept below, ignored with that reason, their asserts as written.
    /// </summary>
    public class RosterPortedTests
    {
        private static Tables T => ModesKit.T;
        private static Rosters R => ModesKit.Rosters;

        private static ArmourEntry Armour(string id) => R.Armour().First(entry => entry.Id == id);
        private static UnitEntry Unit(string id) => R.Units().First(entry => entry.Id == id);
        private static WeaponEntry Weapon(string id) => R.Weapons().First(entry => entry.Id == id);

        // ---- armourroster.test.js

        [Test]
        public void Armour_TheRosterListsEverySetTheBuildersOffer_Once()
        {
            List<string> ids = R.Armour().Select(entry => entry.Id).ToList();
            Assert.That(ids, Is.EqualTo(Outfits.PickableSets(T, ModesKit.Memo).Select(set => set.Kind + "/" + set.Key)));
            Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Count));
        }

        [Test]
        public void Armour_EveryEntryHasItsDescription_ATier_APeriod_AndItsCardFigures()
        {
            foreach (ArmourEntry entry in R.Armour())
            {
                // (`entry.blurb?.en || typeof entry.blurb === 'string'`: an en text, or any string, the empty one too.)
                Assert.That(!string.IsNullOrEmpty((entry.Blurb.Object as OutfitBlurb)?.En) || entry.Blurb.Kind == JsKind.String, Is.True, entry.Id + " has a description");
                Assert.That(T.Outfits.ArmourTiers, Has.Member(entry.Tier), entry.Id + " tier " + entry.Tier);
                Assert.That(string.IsNullOrEmpty(entry.Era), Is.False, entry.Id + " has a period");
                Assert.That(entry.Torso, Is.SameAs(entry.Card.Torso));
                Assert.That(entry.Head, Is.SameAs(entry.Card.Head));
                Assert.That(entry.Arm, Is.SameAs(entry.Card.Arm));
                Assert.That(entry.Kg, Is.EqualTo(entry.Card.Kg));
            }
        }

        [Test]
        public void Armour_ThePriceIsArmourCostOnTheDefaultManInTheSet_InSilverPpp()
        {
            foreach (ArmourEntry entry in R.Armour())
            {
                BodyInputs inputs = BodyInputs.JsWith(BodyInputsClone.Of(T.Body.Presets["contender"]),
                    ("outfit", Rosters.OutfitLiteral(entry.Kind, Outfits.FirstDesignOf(T, ModesKit.Memo, entry.Kind, entry.Key))));
                Assert.That(entry.Price, Is.EqualTo(ModesKit.Cost.ArmourCost(ModesKit.Memo, inputs)), entry.Id);
                Assert.That(!double.IsNaN(entry.Price) && !double.IsInfinity(entry.Price) && entry.Price >= 0, Is.True, entry.Id);
            }
            // A knight's harness costs far more than a mail shirt, and street clothes nothing.
            Assert.That(Armour("knight/sallet").Price, Is.GreaterThan(4 * Armour("footman/mail").Price));
            Assert.That(Armour("boxing/own").Price, Is.EqualTo(0));
            Assert.That(Armour("knight/sallet").Tier, Is.EqualTo("plate"));
            Assert.That(Armour("footman/mail").Tier, Is.EqualTo("mail"));
            Assert.That(Armour("boxing/own").Tier, Is.EqualTo("none"));
            Assert.That(Rosters.PriceText(3.14), Is.EqualTo("3.1"));
            Assert.That(Rosters.PriceText(59.4), Is.EqualTo("59"));
        }

        // ---- unitroster.test.js

        [Test]
        public void Units_TheRosterListsEveryFactionFighterAndEveryBattleModeRankUnit_Once()
        {
            List<string> ids = R.Units().Select(entry => entry.Id).ToList();
            Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Count));
            Assert.That(R.Units().Where(entry => entry.Source == "fighter").Select(entry => entry.Id), Is.EqualTo(R.Roster.Cards.Select(card => card.Key)));
            var ranks = new HashSet<string>();
            foreach (var faction in ModesKit.Custom.CustomFactions())
                foreach (var unit in ModesKit.Custom.CustomUnitsOf(faction.Key)) if (unit.Army != null) ranks.Add(unit.Id);
            Assert.That(new HashSet<string>(R.Units().Where(entry => entry.Source == "army").Select(entry => entry.Id)).SetEquals(ranks), Is.True);
        }

        [Test]
        public void Units_EveryUnitHasItsFaction_Period_Type_Kit_RatingAndCost()
        {
            foreach (UnitEntry entry in R.Units())
            {
                Assert.That(R.Factions.Polity(entry.Faction), Is.Not.Null, entry.Id + " faction " + entry.Faction);
                Assert.That(string.IsNullOrEmpty(entry.Era), Is.False, entry.Id);
                Assert.That(Rosters.UnitTypes, Has.Member(entry.Type), entry.Id + " type " + entry.Type);
                Assert.That(entry.Kit.Weapons, Is.Not.Null, entry.Id);
                Assert.That(entry.Rating, Is.EqualTo(R.Roster.RatingOf(entry.Inputs)), entry.Id);
                // The cost is armycost.js manCost's total for one man of it: what Battle Mode's setup shows.
                Assert.That(entry.Price, Is.EqualTo(ModesKit.Cost.ManCostOf(ModesKit.Memo, entry.Inputs).Total), entry.Id);
                Assert.That(!double.IsNaN(entry.Price) && !double.IsInfinity(entry.Price) && entry.Price > 0, Is.True, entry.Id);
            }
            foreach (string type in Rosters.UnitTypes) Assert.That(R.Units().Any(entry => entry.Type == type), Is.True, type);
            // A mounted knight costs more for a season than an archer on foot.
            Assert.That(Unit("lords.knight.longsword").Price, Is.GreaterThan(3 * Unit("england.archer.longbow").Price));
            Assert.That(Unit("lords.knight.longsword").Type, Is.EqualTo("horse"));
            Assert.That(Unit("england.archer.longbow").Type, Is.EqualTo("missile"));
        }

        [Test, Ignore("UNIT_NOTES (src/unitnotes.js) is not in the content pack: needs/e-modes.md")]
        public void Units_EveryUnitHasItsOwnNote_InEnglishAndChinese_OfAFewSentences()
        {
            foreach (UnitEntry entry in R.Units())
            {
                var note = entry.Note as DataNode;
                Assert.That(note != null && note.Has("en") && note.Has("zh"), Is.True, entry.Id);
                Assert.That(note["en"].Text().Length, Is.LessThanOrEqualTo(300), entry.Id);
            }
        }

        // ---- weaponroster.test.js

        [Test]
        public void Weapons_TheRosterListsEveryWeaponAndShieldTheBuildersOffer_Once()
        {
            List<string> ids = R.Weapons().Select(entry => entry.Id).ToList();
            Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Count));
            foreach (string key in T.Moves.CustomStyleKeys)
            {
                StyleSpec style = T.Moves.Styles[key];
                if (!string.IsNullOrEmpty(style.Weapon)) Assert.That(ids, Has.Member(style.Weapon), key + "'s " + style.Weapon);
                if (!string.IsNullOrEmpty(style.OffWeapon)) Assert.That(ids, Has.Member(style.OffWeapon), key + "'s " + style.OffWeapon);
                if (!string.IsNullOrEmpty(style.Shield)) Assert.That(ids, Has.Member("shield/" + style.Shield), key + "'s " + style.Shield);
            }
            for (int i = 0; i < T.Loadout.KitArms.Count; i++)
            {
                KitArms arms = T.Loadout.KitArms.ValueAt(i);
                foreach (string key in arms.Second.Concat(arms.Third ?? new string[0])) Assert.That(ids, Has.Member(key), key);
            }
            Assert.That(ids, Is.EqualTo(R.OfferedWeapons().Concat(R.OfferedShields().Select(key => "shield/" + key))));
        }

        [Test]
        public void Weapons_EveryWeaponHasItsKind_Period_People_AndFigures()
        {
            foreach (WeaponEntry entry in R.Weapons())
            {
                Assert.That(Rosters.WeaponRosterKinds, Has.Member(entry.Kind), entry.Id + " kind " + entry.Kind);
                Assert.That(!string.IsNullOrEmpty(entry.Era) && !string.IsNullOrEmpty(entry.Faction), Is.True, entry.Id);
                Assert.That(entry.Kg > 0 && entry.Length > 0, Is.True, entry.Id + " figures");
                Assert.That(new[] { "one", "two", "hybrid" }, Has.Member(entry.Hands), entry.Id + " hands " + entry.Hands);
            }
            Assert.That(Weapon("longsword").Kind, Is.EqualTo("sword"));
            Assert.That(Weapon("halberd").Kind, Is.EqualTo("polearm"));
            Assert.That(Weapon("warhammer").Kind, Is.EqualTo("blunt"));
            Assert.That(Weapon("longbow").Kind, Is.EqualTo("bow"));
            Assert.That(Weapon("matchlock").Kind, Is.EqualTo("firearm"));
            Assert.That(Weapon("shield/heater").Kind, Is.EqualTo("shield"));
        }

        [Test, Ignore("STYLE_NOTES (src/stylenotes.js), the weapons' descriptions, is not in the content pack: needs/e-modes.md")]
        public void Weapons_MostHaveADescription()
        {
            Assert.That(R.Weapons().Count(entry => entry.Blurb != null), Is.GreaterThan(R.Weapons().Count * 0.7), "most have a description");
        }

        [Test]
        public void Weapons_ThePriceIsWeaponCostOnTheManWhoCarriesIt_InSilverPpp()
        {
            foreach (WeaponEntry entry in R.Weapons())
            {
                Assert.That(entry.Price, Is.EqualTo(ModesKit.Cost.WeaponCost(ModesKit.Memo, entry.Shield ? "shield" : entry.Key, entry.PricedOn)), entry.Id);
                Assert.That(!double.IsNaN(entry.Price) && !double.IsInfinity(entry.Price) && entry.Price > 0, Is.True, entry.Id);
            }
            // A crossbow costs more than a pike of its time, a modern rifle more than either.
            Assert.That(Weapon("crossbow").Price, Is.GreaterThan(Weapon("pike").Price));
            Assert.That(Weapon("rifle").Price, Is.GreaterThan(Weapon("crossbow").Price));
        }
    }
}
