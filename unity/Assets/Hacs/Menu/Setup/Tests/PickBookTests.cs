using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Content;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>The two-step picker's groups over the whole catalogue: every unit, armour, helm, arm guard, weapon and way to fight in exactly one group, no part too long to read through, every word in Chinese.</summary>
    public class PickBookTests : ChineseWords
    {
        private static PickBook Book => PickBook.Of(SetupFixture.Content);

        private void Holds(string what, PickList list, IEnumerable<string> all)
        {
            var ids = new List<string>();
            int most = 0;
            foreach (PickGroup group in list.Groups)
            {
                Assert.That(group.Key, Is.Not.Empty, what + ": a group of no people or class, holding " + group.Parts[0].Entries[0].Id);
                Shown(what + " group", group.Label(Zh.Value), group.Key);
                if (group.Heading(Zh.Value) != null) Shown(what + " heading", group.Heading(Zh.Value), group.Key);
                Assert.That(group.Parts.Select(part => part.Label(Zh.Value)).Distinct().Count(), Is.EqualTo(group.Parts.Count), what + " " + group.Key + ": two parts of one name");
                foreach (PickPart part in group.Parts)
                {
                    Assert.That(part.Entries, Is.Not.Empty);
                    if (group.Parts.Count > 1) Shown(what + " part", part.Label(Zh.Value), group.Key);
                    most = Math.Max(most, part.Entries.Count);
                    foreach (PickEntry entry in part.Entries)
                    {
                        ids.Add(entry.Id);
                        Shown(what + " " + entry.Id, entry.Name(Zh.Value), entry.Id);
                        if (entry.Detail(Zh.Value).Length > 0) Shown(what + " " + entry.Id + " detail", entry.Detail(Zh.Value).Replace("kg", ""), entry.Id);
                    }
                }
            }
            Assert.That(ids, Is.EquivalentTo(all), what);
            Assert.That(list.Count, Is.EqualTo(ids.Count));
            TestContext.Out.WriteLine(what + ": " + ids.Count + " in " + list.Groups.Count + " groups (most " + list.Groups.Max(g => g.Count) + "), longest part " + most + ": "
                + string.Join(", ", list.Groups.Select(g => g.Key + " " + string.Join("+", g.Parts.Select(p => p.Entries.Count)))));
            Assert.That(most, Is.LessThanOrEqualTo(PickRule.Most), what + ": a part too long to read through");
        }

        [Test]
        public void EveryUnitArmourAndWeapon_IsInOneGroup()
        {
            var rosters = SetupFixture.Content.Rosters;
            Holds("units", Book.Units(), rosters.Units().Select(e => e.Id));
            Holds("armour", Book.Armour(), rosters.Armour().Select(e => e.Id));
            Holds("weapons", Book.Weapons(), rosters.Weapons().Select(e => e.Id));
            NothingLeft();
        }

        [Test]
        public void EveryHelmArmGuardStyleAndOrigin_OfTheCreator_IsInOneGroup()
        {
            VersusFighters fighters = VersusFighters.Of(SetupFixture.Content);
            FighterCreator creator = fighters.Creator(fighters.Saves(() => null, _ => { }));
            creator.Start(3);
            Holds("helms", creator.HelmPicks(), creator.Gear.Helms.SelectMany(t => t.Choices).Select(c => c.Key));
            Holds("arm guards", creator.ArmGuardPicks(), creator.Gear.ArmGuards.SelectMany(t => t.Choices).Select(c => c.Key));
            Holds("styles", creator.StylePicks(), creator.StyleGroups().SelectMany(g => g.Choices).Select(c => c.Key));
            Holds("units to copy", creator.UnitPicks(), creator.UnitPicks().Groups.SelectMany(g => g.Parts).SelectMany(p => p.Entries).Select(e => e.Id));
            PickList origins = creator.OriginPicks();
            Assert.That(origins.Count, Is.EqualTo(creator.Origins().Sum(g => g.Choices.Count)));
            NothingLeft();
        }

        [Test]
        public void EverySidesUnits_AreInOneGroup_ASideOfSeveralPeoplesByThem()
        {
            foreach (FactionOption faction in CustomFactions.Of(SetupFixture.Content).Factions)
            {
                List<SetupUnit> units = SetupFixture.Content.Custom.CustomUnitsOf(faction.Key);
                Holds("side of " + faction.Key, Book.Side(units), units.Select(u => u.Id));
            }
            List<SetupUnit> two = SetupFixture.Content.Custom.CustomUnitsOf(new[] { "ming", "japanese" });
            Assert.That(Book.Side(two).Groups.Select(g => g.Key), Is.EquivalentTo(new[] { "ming", "japanese" }));
            NothingLeft();
        }

        [Test]
        public void EveryArmourOfAnEditor_IsOnTheRoster_AndTheChosenEntryIsFound()
        {
            MusterSheet sheet = MusterSheet.ForCustom(SetupFixture.Content, SetupFixture.Content.Custom.MapKeys()[0], "ming", "japanese");
            foreach (string corner in new[] { "red", "blue" })
                foreach (string unit in sheet.Men(corner).Select(m => m.Unit).Distinct())
                {
                    UnitEditView view = sheet.EditView(corner, unit);
                    Assert.That(sheet.ArmourPicks(view).Count, Is.EqualTo(view.Armours.Count), unit);
                }
            VersusFighters fighters = VersusFighters.Of(SetupFixture.Content);
            VersusKits kits = VersusKits.Of(fighters, SetupFixture.Content);
            for (int i = 0; i < fighters.Fighters.Count; i++)
            {
                KitLook look = kits.Look(FighterPick.Roster(i));
                if (look.Armours.Count <= PickRule.Short) continue; // (a few are shown side by side)
                PickList list = kits.ArmourPicks(look);
                Assert.That(list.Count, Is.EqualTo(look.Armours.Count), fighters.Fighters[i].Key);
                if (look.Armours.Count > 0 && look.Armours.Exists(a => a.Is(look.Worn.Kind, look.Worn.Key))) Assert.That(list.Find(look.Worn.Kind + "/" + look.Worn.Key, out _, out _), Is.True, fighters.Fighters[i].Key);
            }
            PickList weapons = Book.Weapons();
            PickGroup last = weapons.Groups[weapons.Groups.Count - 1];
            string id = last.Parts[last.Parts.Count - 1].Entries[0].Id;
            Assert.That(weapons.Find(id, out int group, out int part), Is.True);
            Assert.That(group, Is.EqualTo(weapons.Groups.Count - 1));
            Assert.That(part, Is.EqualTo(last.Parts.Count - 1));
            Assert.That(weapons.Find("no such thing", out group, out part), Is.False);
            Assert.That(group, Is.Zero);
        }
    }
}
