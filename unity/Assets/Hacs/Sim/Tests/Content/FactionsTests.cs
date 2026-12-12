// Slice B6c: test/factions.test.js (515af919) ported, each test under its own name with its cases and assertions, over Content/Factions
// (factions.js) and Content/Roster/RosterCards (roster.js WARRIORS and CARDS). What the source test reads of modules not ported (the
// emblems, emblems.js and emblems-data.js; portraits.js portraitPrint) is named where it stands and not asserted; nothing else is left out.
// The test that rolls a random army per faction is in RandomArmyTests (it needs randomarmy.js).
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class FactionsTests
    {
        internal static readonly Tables T = HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        internal static readonly FactionBook F = new FactionBook(T, FactionsTables.Load());
        internal static readonly RosterCards R = new RosterCards(T, F, RosterCardsTables.Load(), name => SimFiles.Read("Data", name));
        private static readonly string[] Eras = { "ancient", "medieval", "earlyModern", "modern", "beasts" };

        private static IEnumerable<KeyValuePair<string, DataNode>> Polities() => F.Polities.Members;

        [Test]
        public void EveryFactionIsInARegion_WithAPeriodPricesALabelAnIconAndABlurbInBothLanguages()
        {
            DataNode themes = ArmyThemesTables.Load().Tables["ARMY_THEMES"];
            for (int i = 0; i < F.RegionKeys.Count; i++) Assert.That(F.PolitiesIn(F.RegionKeys[i]).Count, Is.GreaterThan(0), F.RegionKeys[i] + " has factions");
            foreach (KeyValuePair<string, DataNode> member in Polities()) // js-for-of
            {
                string key = member.Key;
                DataNode spec = member.Value;
                Assert.That(F.Regions.Has(spec["region"].Text()), key + ": region");
                Assert.That(Array.IndexOf(Eras, spec["era"].Text()), Is.GreaterThanOrEqualTo(0), key + ": era " + spec["era"].Text());
                Assert.That(spec["label"].Text().Length > 0 && spec["glyph"].Text().Length > 0 && spec["blurb"]["en"].Text().Length > 0 && spec["blurb"]["zh"].Text().Length > 0, key);
                Assert.That(spec["periods"].Count, Is.GreaterThan(0), key + ": a period");
                if (spec.Has("theme")) Assert.That(themes.Has(spec["theme"]["main"].Text()) && (!spec["theme"].Has("alt") || themes.Has(spec["theme"]["alt"].Text())), key + ": theme");
                for (int p = 0; p < spec["periods"].Count; p++)
                {
                    DataNode period = spec["periods"][p];
                    Assert.That(period["key"].Text().Length > 0 && period["label"].Text().Length > 0 && period["units"].IsArray, key + ": " + period["key"].Text());
                    // (`entryRanks(entry).length` for each of its armies: RandomArmyTests.EveryFactionsPeriodArmiesAreARMIES.)
                }
                if (spec.Has("presets")) for (int p = 0; p < spec["presets"].Count; p++) Assert.That(T.Body.Presets.ContainsKey(spec["presets"][p].Text()), key + ": preset " + spec["presets"][p].Text());
            }
        }

        [Test]
        public void EveryRosterFighterIsInAFaction_AndEveryFactionNamesOnlyRosterFighters()
        {
            var units = new OrderedSet<string>();
            for (int i = 0; i < R.Cards.Count; i++) units.Add(R.Cards[i].Unit);
            for (int i = 0; i < R.Warriors.Count; i++)
            {
                RosterCard warrior = R.Warriors[i];
                Assert.That(units.Contains(warrior.Key), warrior.Key);
                Assert.That(warrior.Faction, Is.EqualTo(F.HomePolityOf(warrior.Key)), warrior.Key);
            }
            foreach (KeyValuePair<string, DataNode> member in Polities()) // js-for-of
                for (int p = 0; p < member.Value["periods"].Count; p++)
                {
                    DataNode list = member.Value["periods"][p]["units"];
                    for (int u = 0; u < list.Count; u++) Assert.That(R.Warrior(list[u].Text()), Is.Not.Null, list[u].Text());
                }
            var keys = new OrderedSet<string>();
            for (int i = 0; i < R.Cards.Count; i++) keys.Add(R.Cards[i].Key);
            Assert.That(keys.Count, Is.EqualTo(R.Cards.Count), "card keys unique");
        }

        private static string FactionOfUnit(string unit)
        {
            for (int i = 0; i < R.Cards.Count; i++) if (R.Cards[i].Unit == unit) return R.Cards[i].Faction;
            return null;
        }

        private static RosterCard CardOfUnit(string unit)
        {
            for (int i = 0; i < R.Cards.Count; i++) if (R.Cards[i].Unit == unit) return R.Cards[i];
            return null;
        }

        [Test]
        public void TheUsersPlacements()
        {
            foreach (string unit in new[] { "ironPagoda", "bayara", "bannerArcher", "greenStandard" }) Assert.That(FactionOfUnit(unit), Is.EqualTo("jurchen"), unit); // js-for-of
            Assert.That(CardOfUnit("ironPagoda").Period, Is.EqualTo("jin"));
            Assert.That(CardOfUnit("bayara").Period, Is.EqualTo("laterJin"));
            Assert.That(FactionOfUnit("guanYu"), Is.EqualTo("han"));
            Assert.That(FactionOfUnit("esen"), Is.EqualTo("mongols"));
            Assert.That(FactionOfUnit("cuman"), Is.EqualTo("cumans"));
            foreach (string unit in new[] { "wuxia", "shaolin", "taichi", "martialArtist" }) Assert.That(FactionOfUnit(unit), Is.EqualTo("street"), unit); // js-for-of
            Assert.That(F.Polities["street"]["region"].Text(), Is.EqualTo("nonHistorical"));
            Assert.That(FactionOfUnit("maximus"), Is.EqualTo("gladiators"));
            Assert.That(F.Polities["gladiators"]["region"].Text(), Is.EqualTo("europe"));
            Assert.That(FactionOfUnit("legionary"), Is.EqualTo("romans"));
            Assert.That(F.Polities["ottomans"]["region"].Text(), Is.EqualTo("westAsia"));
            Assert.That(F.Polities["orders"]["label"].Text(), Is.EqualTo("Crusader Orders"));
            foreach (KeyValuePair<string, DataNode> member in Polities()) Assert.That(member.Value["label"].Text(), Is.Not.EqualTo("Knights"), "no faction is \"Knights\""); // js-for-of
        }

        [Test]
        public void TheKnightIsOneUnitWithALookPerFaction()
        {
            string[] keys = { "plate@england", "plate@france", "plate@empire", "plate@genoa", "plate@orders" };
            var looks = new List<RosterCard>();
            for (int i = 0; i < keys.Length; i++) looks.Add(R.CardByKey(keys[i]));
            for (int i = 0; i < looks.Count; i++) Assert.That(looks[i], Is.Not.Null, keys[i]);
            var titles = new OrderedSet<string>();
            for (int i = 0; i < looks.Count; i++) titles.Add(looks[i].Title);
            Assert.That(titles.Count, Is.EqualTo(looks.Count), "a name each");
            // (`portraitPrint(card.inputs)` a picture each: portraits.js, not ported: not asserted.)
            RosterCard basis = R.Warrior("plate");
            for (int i = 0; i < looks.Count; i++)
            {
                RosterCard card = looks[i];
                Assert.That(card.Unit, Is.EqualTo("plate"));
                Assert.That(card.Inputs.Outfit.Kind, Is.EqualTo("knight"));
                Assert.That(card.Inputs.HeightCm, Is.EqualTo(basis.Inputs.HeightCm), card.Key + ": heightCm");
                Assert.That(card.Inputs.Calories, Is.EqualTo(basis.Inputs.Calories), card.Key + ": calories");
                Assert.That(card.Inputs.Exercise, Is.EqualTo(basis.Inputs.Exercise), card.Key + ": exercise");
                Assert.That(card.Inputs.Style, Is.EqualTo(basis.Inputs.Style), card.Key + ": style");
                Assert.That(card.Inputs.Sex, Is.EqualTo(basis.Inputs.Sex), card.Key + ": sex");
                Assert.That(card.Inputs.Frame, Is.EqualTo(basis.Inputs.Frame), card.Key + ": frame");
                Assert.That(card.Inputs.Skill, Is.EqualTo(basis.Inputs.Skill), card.Key + ": skill");
            }
            RosterCard english = looks[0], french = looks[1];
            var memo = new MemoTables();
            Assert.That(Json(Outfits.OutfitOf(T, memo, english.Inputs).Spec.Protection), Is.EqualTo(Json(Outfits.OutfitOf(T, memo, french.Inputs).Spec.Protection)));
            Assert.That(english.Inputs.Outfit.Theme, Is.EqualTo("english"));
            Assert.That(french.Inputs.Outfit.Theme, Is.EqualTo("french"));
            Assert.That(R.CardByKey("halberdier@swiss").Inputs.Outfit.Design, Is.EqualTo(R.Warrior("halberdier").Inputs.Outfit.Design));
            Assert.That(T.Outfits.Outfits["knight"].Designs[(int)english.Inputs.Outfit.Design], Is.Not.Null);
        }

        /// <summary>A table record's value as JSON (deepEqual's measure).</summary>
        private static string Json(object record) => JsPlain.Sorted(record);

        [Test]
        public void OldFactionKeysStandForAFactionNow_AMansFactionIsHisCardsHisRanksArmysElseHisKitsPeoples()
        {
            Assert.That(F.Aliases.Count, Is.EqualTo(6));
            string[][] aliases = { new[] { "knights", "england" }, new[] { "chinese", "ming" }, new[] { "manchu", "jurchen" }, new[] { "steppe", "mongols" }, new[] { "napoleonic", "britain" }, new[] { "martialArts", "street" } };
            int at = 0;
            foreach (KeyValuePair<string, DataNode> member in F.Aliases.Members) // js-for-of
            {
                Assert.That(member.Key, Is.EqualTo(aliases[at][0]));
                Assert.That(member.Value.Text(), Is.EqualTo(aliases[at][1]));
                at += 1;
            }
            foreach (string key in new[] { "japanese", "ottomans", "gladiators", "ring", "romans", "mexica", "inca", "law", "street", "goths", "parthians", "primates", "machines" }) Assert.That(F.PolityKey(key), Is.EqualTo(key)); // js-for-of
            Assert.That(F.PolityKey("atlantis"), Is.Null);
            var memo = new MemoTables();
            Assert.That(F.PolityOfMan(memo, BodyInputs.JsLiteral(("rosterKey", "plate@france"))), Is.EqualTo("france"));
            Assert.That(F.PolityOfMan(memo, BodyInputs.JsLiteral(("rosterKey", "plate"))), Is.EqualTo("england"));
            Assert.That(F.PolityOfMan(memo, BodyInputs.JsLiteral(("rankUnit", "france1503.swiss.pike"))), Is.EqualTo("swiss"));
            Assert.That(F.PolityOfMan(memo, BodyInputs.JsLiteral(("rankUnit", "france1503.gendarme.lance"))), Is.EqualTo("france"));
            Assert.That(F.PolityOfMan(memo, T.Body.Presets["bayara"]), Is.EqualTo("jurchen"));
            Assert.That(F.CardKeyOf("plate", "france"), Is.EqualTo("plate@france"));
            Assert.That(F.CardKeyOf("joan", "france"), Is.EqualTo("joan"));
        }

        [Test]
        public void AFactionsLookCostsWhatTheManCosts()
        {
            var cost = new ArmyCost(T, ArmyCostTables.Load());
            var memo = new MemoTables();
            double basis = cost.ManCostOf(memo, R.Warrior("plate").Inputs).Total;
            Assert.That(Math.Abs(cost.ManCostOf(memo, R.CardByKey("plate@empire").Inputs).Total - basis), Is.LessThan(1e-9));
            Assert.That(Math.Abs(cost.ManCostOf(memo, R.CardByKey("plate@orders").Inputs).Total - basis), Is.LessThan(1e-9));
        }

        [Test]
        public void TheRegionsAreTheUsersSheet()
        {
            Assert.That(F.RegionKeys, Is.EqualTo(new[] { "europe", "eastAsia", "steppe", "westAsia", "americas", "nonHistorical" }));
            Assert.That(F.Regions["steppe"]["label"].Text(), Is.EqualTo("Central Asia"));
            Assert.That(F.PolitiesIn("nonHistorical"), Is.EqualTo(new[] { "street", "ring", "law", "machines", "optimal", "primates" }));
            List<string> labels = F.PolitiesIn("nonHistorical").ConvertAll(key => F.Polities[key]["label"].Text());
            Assert.That(labels, Is.EqualTo(new[] { "Civilians", "Ring sports", "Modern", "Machines", "Kirbisity", "Primates" }));
            Assert.That(F.Polities["frenchEmpire"]["label"].Text(), Is.EqualTo("Napoleonic France"));
            foreach (string old in new[] { "civilian", "modern", "wild" }) Assert.That(F.RegionKey(old), Is.EqualTo("nonHistorical"), old); // js-for-of
            Assert.That(F.RegionKey("europe"), Is.EqualTo("europe"));
            Assert.That(F.RegionKey("atlantis"), Is.Null);
            foreach (KeyValuePair<string, DataNode> member in F.RegionAliases.Members) Assert.That(F.Regions.Has(member.Key), Is.False); // js-for-of
            Assert.That(F.PolityKey("martialArts"), Is.EqualTo("street"));
        }

        [Test]
        public void EveryFactionAndRegionHasAnAccentColour_AndAnEmblemOrADrawnShieldWithItsCharge()
        {
            // (Each emblem in the sheet, EMBLEM_INDEX of emblems-data.js, and emblemSpec, emblemHtml, sideFactionOf of emblems.js: the UI's, not
            // ported, not asserted. The colours, the charges and which factions have no emblem are the factions' data: asserted.)
            var hex = new Regex("^#[0-9A-F]{6}$", RegexOptions.IgnoreCase);
            foreach (KeyValuePair<string, DataNode> member in F.Regions.Members) Assert.That(hex.IsMatch(member.Value["colour"].Text()), member.Key); // js-for-of
            var none = new List<string>();
            foreach (KeyValuePair<string, DataNode> member in Polities()) // js-for-of
            {
                Assert.That(hex.IsMatch(member.Value["colour"].Text()), member.Key);
                if (member.Value["emblem"].IsNull) Assert.That(member.Value.Has("charge") && member.Value["charge"].Text().Length > 0, member.Key + ": a charge on its shield");
                if (member.Value["emblem"].IsNull) none.Add(member.Key);
            }
            Assert.That(none, Is.EqualTo(new[] { "russia", "optimal" }));
        }
    }
}
