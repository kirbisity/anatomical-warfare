// C9m: armycost.js kitLevel as createWorld reads it (Content/Cost/ArmyCost.cs over ArmyCostTables, gen-armycost.mjs; --check there).
//
// The golden (Tools~/golden/armycost.mjs -> Tests/Golden/armycost.json; --check there): every roster man, body preset, army rank's man and the
// source test's variants of a roster man, each by his inputs as the JS hands them to manCost: manCost's five figures, kitLevel and buyingPower
// by their bits, eraOf; weaponKind of every weapon; sidegeneral.js defaultGeneralIndex of teams of them, which is the engine's
// Worlds.DefaultGeneralIndex given the content's kit level (a side of one man is its general whatever his level: no refusal); armyCost of casts.
//
// test/armycost.test.js, its nine cases line for line, with their assertions and tolerances. The source's `warrior(key)` is the golden's
// roster man (structuredClone(entry.inputs)); its `rankMan(army, rank, style)` (scenarios.js ARMIES, which the C# has not) is the golden's
// rank man, the man the JS makes, whose cost is the C#'s. test/sidegeneral.test.js: its two cases are a set battle's (scenarios.js battleOf
// and its cast, createWorld of the battle), not ported (the levels: C9b, b2); the golden's teams stand for its first case's rule.
using System;
using System.Collections.Generic;
using System.Text;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class ArmyCostTests
    {
        private static readonly Tables T = HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly ArmyCost Cost = new ArmyCost(T, ArmyCostTables.Load());

        private static readonly object Gate = new object();
        private static DataNode _golden;
        private static Dictionary<string, DataNode> _men;

        private static DataNode Golden
        {
            get
            {
                lock (Gate)
                {
                    if (_golden != null) return _golden;
                    _golden = SimFiles.Golden("armycost");
                    _men = new Dictionary<string, DataNode>();
                    foreach (DataNode man in _golden["men"].Items) _men.Add(man["name"].Text(), man); // js-for-of
                    return _golden;
                }
            }
        }

        /// <summary>A man of the golden by name: his row.</summary>
        private static DataNode Row(string name)
        {
            DataNode golden = Golden;
            Assert.That(_men.TryGetValue(name, out DataNode row), Is.True, "the golden has no man " + name);
            return row;
        }

        /// <summary>A man of the golden by name: his inputs, a new object each time (as the source's structuredClone); every key of them held.</summary>
        private static BodyInputs Man(string name)
        {
            var dropped = new List<string>();
            BodyInputs inputs = BodyFixture.InputsOf(Row(name)["inputs"], dropped);
            Assert.That(dropped, Is.Empty, name + ": keys of his inputs BodyInputs has no field for");
            return inputs;
        }

        /// <summary>test/armycost.test.js warrior(key).</summary>
        private static BodyInputs Warrior(string key) => Man("warrior:" + key);

        /// <summary>test/armycost.test.js rankMan(army, rank, style): the man ARMIES' rank makes (the golden's), his first style where none is named.</summary>
        private static BodyInputs RankMan(string army, string rank, string style = null)
        {
            if (style != null) return Man("rank:" + army + "." + rank + "." + style);
            string prefix = "rank:" + army + "." + rank + ".";
            foreach (DataNode man in Golden["men"].Items) if (man["name"].Text().StartsWith(prefix, StringComparison.Ordinal)) return Man(man["name"].Text()); // js-for-of
            throw new ArgumentException("the golden has no rank " + army + "." + rank);
        }

        private static MemoTables Memo() => new MemoTables();

        private static ManCost ManCostOf(BodyInputs inputs) => Cost.ManCostOf(Memo(), inputs);

        private static string Fixed1(double x) => x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Number.isFinite.</summary>
        private static bool Finite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);

        // ---- the golden -------------------------------------------------------------------------------------------------------------------

        /// <summary>A figure against the golden's: its bits, or why not (the JS threw, or the C# did).</summary>
        private static string Differs(DataNode want, Func<object> got, string what)
        {
            object value;
            try
            {
                value = got();
            }
            catch (Exception e)
            {
                return what + ": the C# threw " + e.GetType().Name + " (" + e.Message + ")" + (want.Has("threw") ? ", the JS threw " + want["threw"].Text() : "");
            }
            if (want.Has("threw")) return what + ": the JS threw " + want["threw"].Text() + ", the C# gave " + value;
            DataNode r = want["r"];
            if (value is double d) return SimFiles.Bits(r) == SimFiles.Canonical(d) ? null : what + ": expected " + r.Text() + ", got " + d.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            if (value is string s) return r.IsString && r.Text() == s ? null : what + ": expected " + (r.IsNull ? "null" : r.Text()) + ", got " + s;
            if (value == null) return r.IsNull ? null : what + ": expected " + r.Text() + ", got null";
            throw new ArgumentException(what + ": a " + value.GetType().Name);
        }

        /// <summary>A golden number against the C#'s: by its bits.</summary>
        private static string BitsDiffer(DataNode want, double got, string what) =>
            SimFiles.Bits(want) == SimFiles.Canonical(got) ? null : what + ": expected " + want.Text() + ", got " + got.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

        [Test]
        public void EveryMansCostIsTheJsBitForBit()
        {
            var failures = new List<string>();
            int men = 0;
            foreach (DataNode row in Golden["men"].Items) // js-for-of
            {
                string name = row["name"].Text();
                men += 1;
                // (Each figure on a new copy of his inputs, as the golden runs each on a structuredClone; eraOf and buyingPower on the inputs as
                // handed, not normalised, as the golden calls them.)
                BodyInputs Fresh() => Man(name);
                DataNode cost = row["manCost"];
                ManCost c = null;
                string threw = null;
                try
                {
                    c = ManCostOf(Fresh());
                }
                catch (Exception e)
                {
                    threw = e.GetType().Name + " (" + e.Message + ")";
                }
                if (cost.Has("threw")) { if (threw == null) failures.Add(name + " manCost: the JS threw " + cost["threw"].Text() + ", the C# did not"); }
                else if (threw != null) failures.Add(name + " manCost: the C# threw " + threw);
                else
                {
                    DataNode r = cost["r"]["o"];
                    failures.Add(BitsDiffer(r["kit"], c.Kit, name + " manCost.kit"));
                    failures.Add(BitsDiffer(r["food"], c.Food, name + " manCost.food"));
                    failures.Add(BitsDiffer(r["wage"], c.Wage, name + " manCost.wage"));
                    failures.Add(BitsDiffer(r["total"], c.Total, name + " manCost.total"));
                    failures.Add(BitsDiffer(r["nominal"], c.Nominal, name + " manCost.nominal"));
                }
                failures.Add(Differs(row["kitLevel"], () => Cost.KitLevel(Memo(), Fresh()), name + " kitLevel"));
                failures.Add(Differs(row["eraOf"], () => Cost.EraOf(Memo(), Fresh()), name + " eraOf"));
                failures.Add(Differs(row["buyingPower"], () => Cost.BuyingPower(Memo(), Fresh()), name + " buyingPower"));
            }
            failures.RemoveAll(f => f == null);
            TestContext.Progress.WriteLine("armycost golden: " + men + " men, " + failures.Count + " figures differ");
            Assert.That(men, Is.GreaterThan(300), "the golden's men: the roster, the presets, the army ranks and the test's variants");
            Assert.That(failures, Is.Empty, failures.Count + " differ:\n" + string.Join("\n", failures.GetRange(0, Math.Min(20, failures.Count))));
        }

        [Test]
        public void WeaponKindIsTheJsForEveryWeapon()
        {
            var failures = new List<string>();
            int n = 0;
            foreach (DataNode row in Golden["weaponKind"].Items) // js-for-of
            {
                DataNode key = row["key"];
                string k = key.IsNull || OutfitsFixture.IsUndefined(key) ? null : key.Text();
                failures.Add(Differs(row["kind"], () => Cost.WeaponKind(k), "weaponKind(" + (k ?? "undefined") + ")"));
                n += 1;
            }
            failures.RemoveAll(f => f == null);
            Assert.That(n, Is.EqualTo(T.Weapons.Weapons.Count + 3), "every weapon, then undefined, null and an unknown key");
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }

        /// <summary>A golden team's man: his inputs, with the team's change to him (`{ ...man, age }`, `{ ...man, leads: true }`).</summary>
        private static BodyInputs TeamMan(DataNode member)
        {
            BodyInputs man = Man(member["name"].Text());
            if (member.Has("age")) man = BodyInputs.JsWith(man, ("age", member["age"].Number()));
            if (member.Has("leads")) man = BodyInputs.JsWith(man, ("leads", true));
            return man;
        }

        [Test]
        public void ASidesGeneralIsTheJsByTheContentsKitLevel_ASideOfOneManItsOnlyMan()
        {
            int teams = 0, ofOne = 0;
            foreach (DataNode row in Golden["generals"].Items) // js-for-of
            {
                var team = new List<BodyInputs>();
                var names = new StringBuilder();
                foreach (DataNode member in row["men"].Items) // js-for-of
                {
                    team.Add(TeamMan(member));
                    names.Append(member["name"].Text()).Append(member.Has("age") ? " age " + member["age"].Number() : "").Append(member.Has("leads") ? " leads" : "").Append(", ");
                }
                MemoTables memo = Memo();
                var options = new WorldOptions { Memo = memo };
                // (createWorld's content: the kit level over the world's memos, as WorldContent.Given hands it to the engine.)
                WorldContent.Load(T).Given(options);
                for (int i = 0; i < team.Count; i++)
                    Assert.That(SimFiles.Canonical(options.KitLevel(team[i])), Is.EqualTo(SimFiles.Bits(row["kitLevels"][i])), names + ": kitLevel of man " + i);
                int index = Worlds.DefaultGeneralIndex(options, team);
                Assert.That(index, Is.EqualTo(row["index"].Int()), "defaultGeneralIndex of [" + names + "]");
                if (team.Count == 1)
                {
                    Assert.That(index, Is.EqualTo(0), names + ": a side of one man is its general whatever his level (sidegeneral.js:24)");
                    ofOne += 1;
                }
                teams += 1;
            }
            Assert.That(teams, Is.GreaterThanOrEqualTo(15));
            Assert.That(ofOne, Is.GreaterThanOrEqualTo(4), "the flagship duels' four men, each a side of one");
        }

        [Test]
        public void AnArmysCostIsTheJs()
        {
            foreach (DataNode row in Golden["armies"].Items) // js-for-of
            {
                var cast = new List<BodyInputs>();
                foreach (DataNode name in row["cast"].Items) cast.Add(Man(name.Text())); // js-for-of
                string differs = Differs(row["armyCost"], () => Cost.ArmyCostOf(Memo(), cast), "armyCost of " + row["cast"].Count + " men");
                Assert.That(differs, Is.Null);
            }
        }

        // ---- test/armycost.test.js --------------------------------------------------------------------------------------------------------

        [Test]
        public void AMansCostIsHisKitHisFoodAndHisWageForASeasonInSilverOunces()
        {
            ManCost cost = ManCostOf(Warrior("footSpear"));
            Assert.That(cost.Kit > 0 && cost.Food > 0 && cost.Wage > 0, Is.True);
            Assert.That(Math.Abs(cost.Kit + cost.Food + cost.Wage - cost.Total) < 1e-9, Is.True);
            Assert.That(Cost.Prices.ArmyCost.Days, Is.EqualTo(90));
            // An English spearman of 1415: within a factor of two of 30 oz (about £4: his 6 d a day for the season and his kit).
            Assert.That(cost.Total > 15 && cost.Total < 60, Is.True, Fixed1(cost.Total));
        }

        [Test]
        public void ALegionaryCostsLessThanAMountedKnight()
        {
            double legionary = ManCostOf(RankMan("legion", "legionary")).Total;
            double knight = ManCostOf(RankMan("lords", "knight", "longsword")).Total;
            Assert.That(legionary < knight, Is.True, Fixed1(legionary) + " against " + Fixed1(knight));
        }

        [Test]
        public void AStarvedLevyCostsLessThanTheSameManWellFed()
        {
            BodyInputs starved = Warrior("starved");
            BodyInputs fed = BodyInputs.JsWith(starved, ("calories", 3600.0));
            Assert.That(starved.Calories < 2000, Is.True);
            Assert.That(ManCostOf(starved).Food < ManCostOf(fed).Food, Is.True);
            Assert.That(ManCostOf(starved).Total < ManCostOf(fed).Total, Is.True);
            Assert.That(ManCostOf(starved).Kit, Is.EqualTo(ManCostOf(fed).Kit), "feeding changes only the food");
        }

        [Test]
        public void PlateCostsMoreThanMailMailMoreThanNone_AHorseAdds()
        {
            BodyInputs man = Warrior("footSpear");
            MemoTables memo = Memo();
            BodyInputs Dressed(string kind, string set = null) =>
                BodyInputs.JsWith(man, ("outfit", BodyOutfit.JsLiteral(("kind", kind), ("design", set != null ? Outfits.FirstDesignOf(T, memo, kind, set) : 0.0))));
            double plate = ManCostOf(Dressed("knight")).Kit;
            double mail = ManCostOf(Dressed("footman", "mail")).Kit;
            double none = ManCostOf(Dressed("commoner")).Kit;
            Assert.That(plate > mail && mail > none, Is.True, Fixed1(plate) + " > " + Fixed1(mail) + " > " + Fixed1(none));
            BodyInputs knight = Warrior("plate");
            Assert.That(ManCostOf(BodyInputs.JsWith(knight, ("mounted", true))).Kit > ManCostOf(knight).Kit, Is.True, "his horse");
            Assert.That(ManCostOf(BodyInputs.JsWith(knight, ("mounted", true))).Food > ManCostOf(knight).Food, Is.True, "its fodder");
        }

        [Test]
        public void EveryNamedFighterAndEveryArmyRankHasAFiniteCostAboveNothing()
        {
            int warriors = 0, ranks = 0;
            foreach (DataNode row in Golden["men"].Items) // js-for-of
            {
                string name = row["name"].Text();
                bool warrior = name.StartsWith("warrior:", StringComparison.Ordinal);
                bool rank = name.StartsWith("rank:", StringComparison.Ordinal);
                if (!warrior && !rank) continue;
                ManCost cost = ManCostOf(Man(name));
                if (warrior)
                {
                    foreach (double value in new[] { cost.Kit, cost.Food, cost.Wage }) Assert.That(Finite(value) && value >= 0, Is.True, name + ": " + value);
                    warriors += 1;
                }
                else ranks += 1;
                Assert.That(Finite(cost.Total) && cost.Total > 0, Is.True, name + ": " + cost.Total);
            }
            Assert.That(warriors, Is.GreaterThan(100), "every named fighter");
            Assert.That(ranks, Is.GreaterThan(100), "every army rank in each of its styles");
        }

        [Test]
        public void TheRanksOfAnArmyCostInTheirOrder_ALevyLeastTheBestKitMost()
        {
            double CostOf(string army, string rank, string style = null) => ManCostOf(RankMan(army, rank, style)).Total;
            Assert.That(CostOf("ming", "garrison") < CostOf("ming", "brigandine"), Is.True);
            Assert.That(CostOf("ming", "brigandine") < CostOf("ming", "elite"), Is.True);
            Assert.That(CostOf("ming", "elite") < ManCostOf(Warrior("ironManBlade")).Total, Is.True, "the Iron Man the dearest");
            Assert.That(CostOf("east", "ashigaru", "yari") * 3 < CostOf("east", "samurai", "yari"), Is.True, "a samurai several ashigaru");
            Assert.That(CostOf("commons", "rebel") < CostOf("england", "archer") && CostOf("england", "archer") < CostOf("england", "manAtArms"), Is.True);
        }

        [Test]
        public void EachManIsCostedAtHisPeriodsPrices_AnArmyCostsItsMen()
        {
            MemoTables memo = Memo();
            // (eraOf reads the man as the caller hands him; the test's are roster entries, which are normalised.)
            Assert.That(Cost.EraOf(memo, Warrior("legionary")), Is.EqualTo("ancient"));
            Assert.That(Cost.EraOf(memo, Warrior("hanCrossbow")), Is.EqualTo("ancient"), "the Han among the Chinese");
            Assert.That(Cost.EraOf(memo, Warrior("plate")), Is.EqualTo("medieval"));
            Assert.That(Cost.EraOf(memo, Warrior("ashigaruSpear")), Is.EqualTo("eastAsia"));
            Assert.That(Cost.EraOf(memo, Warrior("greenStandard")), Is.EqualTo("qing"), "the Qing of 1841 among the banners");
            Assert.That(Cost.EraOf(memo, Warrior("infantry")), Is.EqualTo("modern"));
            foreach (KeyValuePair<string, EraPricesEntry> era in Cost.Prices.EraPrices) // js-for-of
            {
                EraPricesEntry prices = era.Value;
                foreach (double value in new[] { prices.Grain, prices.Ration, prices.Wage, prices.Doubling, prices.Horse }) Assert.That(value > 0, Is.True, era.Key);
            }
            Assert.That(Array.ConvertAll(new[] { "yari", "katana", "longbow", "crossbow", "matchlock", "pilum" }, key => Cost.WeaponKind(key)), Is.EqualTo(new[] { "haft", "blade", "bow", "crossbow", "gun", "haft" }));
            var men = new List<BodyInputs> { Warrior("legionary"), Warrior("centurion") };
            Assert.That(Math.Abs(Cost.ArmyCostOf(memo, men) - ManCostOf(men[0]).Total - ManCostOf(men[1]).Total) < 1e-9, Is.True);
            Assert.That(Cost.ArmyCostOf(memo, new List<BodyInputs>()), Is.EqualTo(0));
        }

        [Test]
        public void CostsAreInSilverPpp_EachPeriodsOuncesCountedForTheGrainTheyBought()
        {
            MemoTables memo = Memo();
            Assert.That(Cost.BuyingPower(memo, Warrior("plate")), Is.EqualTo(1), "the reference");
            double eastAsia = Cost.BuyingPower(memo, Warrior("ashigaruSpear"));
            Assert.That(eastAsia > 1 && eastAsia < 1.5, Is.True, "East Asia's ounce a little more: " + eastAsia.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            Assert.That(Cost.BuyingPower(memo, Warrior("greenStandard")) > Cost.BuyingPower(memo, Warrior("lineInfantry")), Is.True, "the Qing's ounce bought more than Britain's in 1840");
            foreach (DataNode row in Golden["men"].Items) // js-for-of
            {
                string name = row["name"].Text();
                if (!name.StartsWith("warrior:", StringComparison.Ordinal)) continue;
                ManCost cost = ManCostOf(Man(name));
                Assert.That(Math.Abs(cost.Total - cost.Nominal * Cost.BuyingPower(memo, Man(name))) < 1e-9, Is.True, name);
            }
            // A Mcal of grain costs the same in silver (PPP) at any period's prices: the food of the same calories differs only by the ration.
            double PerRation(BodyInputs inputs) => ManCostOf(inputs).Food / Cost.Prices.EraPrices[Cost.EraOf(memo, inputs)].Ration;
            Assert.That(Math.Abs(PerRation(BodyInputs.JsWith(Warrior("ashigaruSpear"), ("calories", 3000.0))) - PerRation(BodyInputs.JsWith(Warrior("footSpear"), ("calories", 3000.0)))) < 1e-9, Is.True);
        }

        [Test]
        public void FoodIsCostedDelivered_ItsPriceTimesTheHaul()
        {
            Assert.That(Cost.Prices.ArmyCost.Haul >= 2 && Cost.Prices.ArmyCost.Haul <= 5, Is.True);
            BodyInputs man = Warrior("footSpear");
            ManCost lean = ManCostOf(BodyInputs.JsWith(man, ("calories", 2800.0)));
            ManCost fed = ManCostOf(BodyInputs.JsWith(man, ("calories", 4300.0)));
            Assert.That(fed.Total / lean.Total > 1.08, Is.True, Fixed1(lean.Total) + " to " + Fixed1(fed.Total));
        }
    }
}
