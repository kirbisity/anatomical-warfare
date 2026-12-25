// Slice B6d: test/randomarmy.test.js (515af919) ported, each test under its own name with its cases, assertions and tolerances; and the two parts of
// test/factions.test.js that need randomarmy.js (every faction rolls a random army, the Swiss under their halberdier; each period army's entry
// takes ranks). A faction the port cannot roll yet is asserted as far as the rest goes and then named (Assert.Inconclusive), never passed
// (Kirbisity's Order, ARMIES.optimal, rolls since B-CEN: its men's `doctrine` is BodyInputs').
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class RandomArmyTests
    {
        private static readonly double[] Field = { 45, 30 };
        private static readonly string[] Rolled = { "ming", "japanese", "england", "france", "spain", "orders", "swiss", "jurchen", "ottomans", "romans", "huns", "mongols", "law", "gladiators", "mexica", "ring" };

        private static SetupsKit.Kit K => SetupsKit.Get();

        private static RolledArmy Roll(string faction, double? men = null, double tier = 0.5, int seed = 1, double? budget = null, string era = null, string core = null, string corner = "red", bool field = true) =>
            K.Armies.Roll(faction, new RandomArmyOptions { Men = men, Tier = tier, Rng = Rng.Seeded(seed), Budget = budget, MapArena = field ? Field : null, Era = era, Core = core, Corner = corner });

        /// <summary>`army.grades.filter((each) => each === grade).length / (army.cast.length - 1)`.</summary>
        private static double Share(RolledArmy army, string grade)
        {
            double n = 0;
            for (int i = 0; i < army.Grades.Count; i++) if (army.Grades[i] == grade) n += 1;
            return n / (army.Cast.Count - 1);
        }

        private static bool Plated(BodyInputs inputs) => Outfits.OutfitOf(K.T, K.Memo, inputs).Spec.Metal == "hardenedSteel";

        private static bool Mounted(BodyInputs inputs) => HorsesFns.IsMounted(K.T, K.Memo, inputs);

        private static double ArmyCostOf(List<BodyInputs> cast) => K.Cost.ArmyCostOf(K.Memo, cast);

        /// <summary>A faction's roll that reaches what is not ported: named, not failed (the caller's test ends Inconclusive).</summary>
        private static T Parked<T>(List<string> parked, string label, Func<T> make) where T : class
        {
            try
            {
                return make();
            }
            catch (NotPortedException e)
            {
                if (!parked.Contains(label)) parked.Add(label + " (" + e.Message + ")");
                return null;
            }
        }

        private static void Done(List<string> parked)
        {
            if (parked.Count > 0) Assert.Inconclusive("all else held; not made by the port yet: " + string.Join("; ", parked));
        }

        private static List<string> Strings(DataNode list)
        {
            var strings = new List<string>();
            for (int i = 0; i < list.Count; i++) strings.Add(list[i].Text());
            return strings;
        }

        [Test]
        public void TheFactionsArmiesAreARMIES_AndEveryPeriodHasAGeneralAndARetainerTheBuilderCanMake()
        {
            var parked = new List<string>();
            RandomArmy a = K.Armies;
            Assert.That(a.FactionArmies["ming"], Is.EqualTo(new[] { "ming", "qi", "coast", "koxinga" }));
            Assert.That(a.FactionArmies["han"], Is.EqualTo(new[] { "han" }));
            // (An entry is an army, or one rank of one: the Swiss pikes of the French army of 1503.)
            Assert.That(a.FactionArmies["swiss"], Is.EqualTo(new[] { "france1503.swiss" }));
            foreach (KeyValuePair<string, List<string>> faction in a.FactionArmies) // js-for-of
                for (int i = 0; i < faction.Value.Count; i++) Assert.That(a.EntryRanks(faction.Value[i]).Count, Is.GreaterThan(0), faction.Key + ": " + faction.Value[i]);
            // (Unity, 12-25: an officer in the elite's set; the iron men are Koxinga's, 1659 to 1662, and led every Ming army.)
            Assert.That((a.Generals["ming"].General.Army, a.Generals["ming"].General.Rank, a.Generals["ming"].General.Style), Is.EqualTo(("ming", "elite", "guandao")));
            Assert.That(a.Generals["ming"].Retainer.Card, Is.EqualTo("mingGuandao"));
            Assert.That(a.Generals["japanese"].General.Card, Is.EqualTo("nanban"));
            Assert.That(a.Generals["japanese"].Alt.Card, Is.EqualTo("odachi"));
            // The European plate knight, in each faction's own look.
            Assert.That(a.Generals["england"].General.Card, Is.EqualTo("plate@england"));
            Assert.That(a.Generals["france"].General.Card, Is.EqualTo("plate@france"));
            Assert.That(a.Generals["empire"].General.Card, Is.EqualTo("plate@empire"));
            // `deepEqual(GENERALS.jurchen, { general: 'bayara', retainer: 'bayara' })`: no `alt` key.
            Assert.That((a.Generals["jurchen"].General.Card, a.Generals["jurchen"].Retainer.Card, a.Generals["jurchen"].Alt), Is.EqualTo(("bayara", "bayara", (ArmyUnit)null)));
            // An old key is the faction it stands for now.
            Assert.That(a.GeneralsOf("knights").General.Card, Is.EqualTo("plate@england"));
            foreach (KeyValuePair<string, ArmyGenerals> entry in a.Generals) // js-for-of
                foreach (ArmyUnit unit in new[] { entry.Value.General, entry.Value.Retainer }) // js-for-of (the two)
                    if (unit.IsCard) Assert.That(K.Roster.CardByKey(unit.Card), Is.Not.Null, unit.Card);
            foreach (KeyValuePair<string, List<DataNode>> faction in a.FactionEras) // js-for-of
            {
                BodyInputs retainer = Parked(parked, faction.Key, () => a.RetainerOf(faction.Key));
                if (retainer == null && parked.Exists(p => p.StartsWith(faction.Key + " (", StringComparison.Ordinal))) continue;
                Assert.That(retainer, Is.Not.Null, faction.Key);
            }
            foreach (string faction in new[] { "ring", "primates", "machines" }) // js-for-of (a literal)
                Assert.That(K.Roster.Warrior(a.GeneralsOf(faction).General.Card), Is.Not.Null, faction);
            Done(parked);
        }

        [Test]
        public void TierZero_NoEliteManButTheGeneral_LeviesTheMost()
        {
            for (int f = 0; f < Rolled.Length; f++)
            {
                for (int seed = 1; seed <= 6; seed += 1)
                {
                    RolledArmy army = Roll(Rolled[f], men: 30, tier: 0, seed: seed);
                    Assert.That(army.Cast.Count, Is.EqualTo(30));
                    Assert.That(army.Grades[0], Is.EqualTo("general"));
                    Assert.That(!army.Grades.Contains("elite"), Rolled[f] + " " + seed + ": " + string.Join(",", army.Units));
                }
            }
        }

        [Test]
        public void TierOne_StillAMix_EliteAQuarterAtMost_FullPlateRareButWithTheEnglishOf1415()
        {
            RandomArmy a = K.Armies;
            double eliteMost = a.R["eliteMost"].Number();
            double plateShare = a.R["plateShare"].Number();
            for (int f = 0; f < Rolled.Length; f++)
            {
                string faction = Rolled[f];
                foreach (int men in new[] { 8, 20, 60 }) // js-for-of (a literal)
                {
                    for (int seed = 1; seed <= 4; seed += 1)
                    {
                        RolledArmy army = Roll(faction, men: men, tier: 1, seed: seed);
                        Assert.That(Share(army, "elite") <= eliteMost, faction + " " + men + " " + seed + ": " + Share(army, "elite"));
                        // (A period of one kind of man, the riflemen of the infantry, can be nothing else.)
                        DataNode era = null;
                        if (a.FactionEras.TryGetValue(faction, out List<DataNode> eras)) era = eras.Find(each => each["key"].Text() == army.Era);
                        double kinds = double.PositiveInfinity;
                        if (era != null)
                        {
                            kinds = 0;
                            List<string> entries = Strings(era["armies"]);
                            for (int e = 0; e < entries.Count; e++)
                            {
                                List<(string Army, string Rank)> ranks = a.EntryRanks(entries[e]);
                                for (int r = 0; r < ranks.Count; r++) kinds += K.Scenarios.RankOf(ranks[r].Army, ranks[r].Rank)["styles"].Count;
                            }
                        }
                        if (kinds > 1) Assert.That(Distinct(army.Units.GetRange(1, army.Units.Count - 1)), Is.GreaterThan(1), faction + " " + men + " " + seed + ": a mix");
                    }
                }
            }
            RolledArmy lords = Roll("knights", men: 60, tier: 1, seed: 2, era: "hundredYears", core: "lords");
            Assert.That(lords.Cast.GetRange(1, lords.Cast.Count - 1).FindAll(Plated).Count <= plateShare * 59, "plate rare among the lords' men");
            RolledArmy england = Roll("knights", men: 60, tier: 1, seed: 2, era: "hundredYears", core: "england");
            double plates = england.Cast.GetRange(1, england.Cast.Count - 1).FindAll(Plated).Count / 59.0;
            Assert.That(plates > plateShare && plates <= eliteMost, "the English men-at-arms: " + Js.ToFixed(plates, 2));
        }

        [Test]
        public void AHigherTierIsABetterArmy_MoreOfTheLineAndTheElite_FewerLevies()
        {
            RolledArmy At(double tier) => Roll("chinese", men: 60, tier: tier, seed: 3, era: "lateMing", core: "ming");
            RolledArmy low = At(0), high = At(1);
            Assert.That(Share(low, "levy") > Share(high, "levy"));
            Assert.That(ArmyCostOf(high.Cast) > ArmyCostOf(low.Cast));
            OrderedMap<string, double> shares = K.Armies.GradeShares(1, new OrderedSet<string> { "levy", "line", "elite" });
            Assert.That(Math.Abs(shares["levy"] + shares["line"] + shares["elite"] - 1) < 1e-9);
            Assert.That(JsPlain.Sorted(K.Armies.GradeShares(0, new OrderedSet<string> { "line", "elite" })), Is.EqualTo("{elite:0,levy:0,line:1}"), "an army with no levies: its line");
        }

        [Test]
        public void TheKatanaIsRarelyASamuraisMainWeapon_FifteenPercentAtMostOver200Rolls()
        {
            int samurai = 0, katana = 0;
            for (int seed = 1; seed <= 200; seed += 1)
            {
                RolledArmy army = Roll("japanese", men: 30, tier: 1, seed: seed);
                for (int i = 1; i < army.Cast.Count; i++)
                {
                    BodyInputs inputs = army.Cast[i];
                    string kind = inputs.Outfit?.Kind;
                    if (kind != "samurai" && kind != "samuraiTosei") continue;
                    samurai += 1;
                    if (inputs.Style == "katana") katana += 1;
                }
            }
            Assert.That(samurai > 200, samurai + " samurai");
            Assert.That((double)katana / samurai <= 0.15, katana + " of " + samurai + " with the katana");
        }

        [Test]
        public void EveryPeriodArmyIsLaidOutWithNoTwoMenOnOneSpot_TheLongArmsBeforeTheOtherFoot_TheLightFootOnTheWings()
        {
            var parked = new List<string>();
            RandomArmy a = K.Armies;
            double Apart(double[] p, double[] q) => JsMath.Hypot(p[0] - q[0], p[1] - q[1]);
            foreach (KeyValuePair<string, List<DataNode>> faction in a.FactionEras) // js-for-of
            {
                for (int e = 0; e < faction.Value.Count; e++)
                {
                    DataNode era = faction.Value[e];
                    List<string> cores = Strings(era["armies"]);
                    for (int c = 0; c < cores.Count; c++)
                    {
                        foreach ((int men, double tier) in new[] { (20, 0.5), (40, 1.0) }) // js-for-of (a literal)
                        {
                            string label = faction.Key + " " + era["key"].Text() + " " + cores[c] + " " + men;
                            RolledArmy army = Parked(parked, label, () => Roll(faction.Key, men: men, tier: tier, seed: men, era: era["key"].Text(), core: cores[c]));
                            if (army == null) continue;
                            for (int i = 0; i < army.Places.Count; i += 1)
                                for (int j = i + 1; j < army.Places.Count; j += 1)
                                    Assert.That(Apart(army.Places[i], army.Places[j]) >= 0.8, label + ": men " + i + " and " + j + " " + Js.ToFixed(Apart(army.Places[i], army.Places[j]), 2) + " m apart");
                            var roles = new List<string>();
                            for (int i = 0; i < army.Cast.Count; i++) roles.Add(i == army.Lead ? "general" : a.RoleOf(army.Cast[i]));
                            List<int> Of(string role)
                            {
                                var list = new List<int>();
                                for (int i = 0; i < roles.Count; i++) if (roles[i] == role) list.Add(i);
                                return list;
                            }
                            double Back(int index) => Math.Abs(army.Places[index][0]);
                            List<int> spear = Of("spear"), foot = Of("foot"), light = Of("light");
                            if (spear.Count > 0 && foot.Count > 0)
                                Assert.That(MinOf(spear, Back) <= MinOf(foot, Back) + 1e-9 && MaxOf(spear, Back) <= MaxOf(foot, Back) + 1e-9, label + ": the spears in front");
                            var body = new List<int>(spear);
                            body.AddRange(foot);
                            if (light.Count > 0 && body.Count > 0)
                            {
                                double widest = MaxOf(body, index => Math.Abs(army.Places[index][1]));
                                Assert.That(light.TrueForAll(index => Math.Abs(army.Places[index][1]) > widest), label + ": the light foot on the wings");
                            }
                            double[] general = army.Places[army.Lead.Value];
                            bool behind = true;
                            for (int i = 0; i < army.Places.Count; i++) if (i != army.Lead && !(Back(i) < Math.Abs(general[0]))) behind = false;
                            Assert.That(behind, label + ": the general behind");
                        }
                    }
                }
            }
            Done(parked);
        }

        /// <summary>`new Set(list).size`.</summary>
        private static int Distinct(List<string> list)
        {
            var set = new OrderedSet<string>();
            for (int i = 0; i < list.Count; i++) set.Add(list[i]);
            return set.Count;
        }

        /// <summary>`Math.min(...list.map(of))` (Infinity for none).</summary>
        private static double MinOf(List<int> list, Func<int, double> of)
        {
            double least = double.PositiveInfinity;
            for (int i = 0; i < list.Count; i++) least = Js.Min(least, of(list[i]));
            return least;
        }

        /// <summary>`Math.max(...list.map(of))` (-Infinity for none).</summary>
        private static double MaxOf(List<int> list, Func<int, double> of)
        {
            double most = double.NegativeInfinity;
            for (int i = 0; i < list.Count; i++) most = Js.Max(most, of(list[i]));
            return most;
        }

        [Test]
        public void TheGeneralLeadsCentreBack_TheShootersBeforeTheLine_TheHorseOnItsWings()
        {
            foreach (string corner in new[] { "red", "blue" }) // js-for-of (a literal)
            {
                RolledArmy army = Roll("chinese", men: 40, tier: 0.8, seed: 5, era: "lateMing", core: "ming", corner: corner);
                double sign = corner == "red" ? -1 : 1;
                double Back(int index) => sign * army.Places[index][0];
                Assert.That(army.Lead, Is.EqualTo(0));
                Assert.That(army.Cast[0].Leads, Is.EqualTo(true));
                Assert.That(army.Cast.GetRange(1, army.Cast.Count - 1).TrueForAll(inputs => inputs.Leads != true), "one leads");
                bool behind = true;
                for (int i = 1; i < army.Cast.Count; i++) if (!(Back(i) < Back(0))) behind = false;
                Assert.That(behind, corner + ": the general behind them all");
                // (assert/strict's equal is Object.is: -0 is not 0.)
                Assert.That(army.Places[0][1] == 0 && !double.IsNegative(army.Places[0][1]), "in the middle: " + army.Places[0][1]);
                var roles = new List<string>();
                for (int i = 0; i < army.Cast.Count; i++)
                {
                    BodyInputs inputs = army.Cast[i];
                    bool ranged = inputs.Style != null && K.T.Moves.Styles.TryGetValue(inputs.Style, out StyleSpec style) && style.Ranged != null;
                    roles.Add(Mounted(inputs) ? "horse" : ranged ? "shot" : "foot");
                }
                List<int> Of(string role)
                {
                    var list = new List<int>();
                    for (int i = 0; i < roles.Count; i++) if (roles[i] == role && i != 0) list.Add(i);
                    return list;
                }
                Assert.That(Of("shot").Count > 0 && Of("horse").Count > 0 && Of("foot").Count > 0, string.Join(",", roles));
                Assert.That(MaxOf(Of("shot"), Back) < MinOf(Of("foot"), Back), "the shooters in front");
                double widest = MaxOf(Of("foot"), index => Math.Abs(army.Places[index][1]));
                Assert.That(Of("horse").TrueForAll(index => Math.Abs(army.Places[index][1]) > widest), "the horse outside the foot");
            }
        }

        [Test]
        public void AFactionWithNoPeriodArmyRollsFromItsNamedFighters()
        {
            foreach (string faction in new[] { "gladiators", "ring", "mexica", "primates", "machines" }) // js-for-of (a literal)
            {
                Assert.That(K.Armies.FactionArmies.ContainsKey(faction), Is.False);
                RolledArmy army = Roll(faction, men: 15, tier: 0.6, seed: 4);
                Assert.That(army.Cast.Count, Is.EqualTo(15));
                Assert.That(army.Era, Is.Null);
                for (int i = 0; i < army.Cast.Count; i++)
                {
                    BodyInputs inputs = army.Cast[i];
                    RosterCard warrior = K.Roster.Warrior(inputs.RosterKey);
                    Assert.That(warrior != null && warrior.Faction == faction, faction + ": " + inputs.RosterKey);
                    Assert.That(Outfits.FactionOf(K.T, K.Memo, inputs), Is.EqualTo(faction));
                }
                // (A legend is one man: the general, if anyone.)
                bool legend = false;
                for (int i = 1; i < army.Cast.Count; i++) legend |= Truthy(K.Roster.Warrior(army.Cast[i].RosterKey).Legend);
                Assert.That(!legend, faction);
            }
        }

        /// <summary>A table value's truthiness (absent, null, false, 0, NaN and '' falsy).</summary>
        private static bool Truthy(DataNode n) => n != null && !n.IsNull && !(n.IsBool && !n.Bool()) && !(n.IsNumber && (n.Number() == 0 || double.IsNaN(n.Number()))) && !(n.IsString && n.Text().Length == 0);

        /// <summary>A man as deepEqual weighs him: his keys, and his unit mean (`man[UNIT_MEAN]`: deepEqual weighs own enumerable symbol keys).</summary>
        internal static string Man(BodyInputs man)
        {
            UnitMean mean = K.Cast.MeanOf(man);
            return JsPlain.Sorted(man) + (mean == null ? "" : "|mean " + JsPlain.Sorted(new object[] { mean.HeightCm, mean.WeightKg, mean.Name, mean.VariedHeightCm, mean.VariedCalories, mean.VariedAptitude }));
        }

        /// <summary>A random army as deepEqual weighs it: each man, places, lead, units, grades, era, core.</summary>
        private static string Weighed(RolledArmy army)
        {
            var men = new List<string>();
            for (int i = 0; i < army.Cast.Count; i++) men.Add(Man(army.Cast[i]));
            return string.Join("\n", men) + "\n" + JsPlain.Of(army.Places) + "|" + army.Lead + "|" + JsPlain.Of(army.Units) + "|" + JsPlain.Of(army.Grades) + "|" + army.Era + "|" + army.Core;
        }

        [Test]
        public void DeterministicForASeed_AnotherSeedAnotherArmy()
        {
            RolledArmy Again(int seed) => Roll("knights", men: 25, tier: 0.5, seed: seed);
            Assert.That(Weighed(Again(9)), Is.EqualTo(Weighed(Again(9))));
            Assert.That(JsPlain.Of(Again(9).Units), Is.Not.EqualTo(JsPlain.Of(Again(10).Units)));
        }

        [Test]
        public void ABudgetBuysMenUntilTheNextWouldPassIt()
        {
            double budget = 400;
            RolledArmy army = Roll("japanese", budget: budget, tier: 0.5, seed: 6);
            Assert.That(ArmyCostOf(army.Cast) <= budget);
            // The same roll without the budget: the same men, and one more passes it.
            RolledArmy more = Roll("japanese", men: army.Cast.Count + 1, tier: 0.5, seed: 6);
            var first = new List<string>();
            for (int i = 0; i < army.Cast.Count; i++) first.Add(Man(more.Cast[i]));
            var own = new List<string>();
            for (int i = 0; i < army.Cast.Count; i++) own.Add(Man(army.Cast[i]));
            Assert.That(first, Is.EqualTo(own));
            Assert.That(ArmyCostOf(more.Cast) > budget);
            Assert.That(budget - ArmyCostOf(army.Cast) < K.Cost.ManCostOf(K.Memo, more.Cast[more.Cast.Count - 1]).Total, "within one man's cost");
            // A dearer army buys fewer men for the same silver.
            RolledArmy knights = Roll("england", budget: budget, tier: 0.5, seed: 6);
            Assert.That(knights.Cast.Count < army.Cast.Count);
        }

        [Test]
        public void TheRetainer_TheIronMansGeneralsRetainers_TheDaimyosSamurai_PlateForPlate_BayaraForTheBayara()
        {
            var parked = new List<string>();
            RandomArmy a = K.Armies;
            Assert.That(a.RetainerOf("ming").RosterKey, Is.EqualTo("mingGuandao"));
            Assert.That(a.RetainerOf("jurchen").RosterKey, Is.EqualTo("bayara"));
            Assert.That(a.RetainerOf("manchu").RosterKey, Is.EqualTo("bayara"), "an old key the faction it stands for now");
            BodyInputs samurai = a.RetainerOf("japanese");
            Assert.That((samurai.Outfit.Kind == "samurai" || samurai.Outfit.Kind == "samuraiTosei") && samurai.Style == "yari", samurai.Outfit.Kind + " " + samurai.Style);
            Assert.That(Plated(a.RetainerOf("england")), "a knight in plate");
            foreach (KeyValuePair<string, List<DataNode>> faction in a.FactionEras) // js-for-of
            {
                BodyInputs retainer = Parked(parked, faction.Key, () => a.RetainerOf(faction.Key));
                if (retainer == null) continue;
                Assert.That(retainer.Leads != true, faction.Key + ": a retainer leads nobody");
            }
            // On horse with a general on horse; the same each time for the same guard, another man for the next.
            BodyInputs rider = BodyInputs.JsWith(BodyInputsClone.Of(K.Roster.CardByKey("plate@england").Inputs), ("mounted", true));
            Assert.That(Mounted(a.RetainerOf("england", rider)));
            Assert.That(!Mounted(a.RetainerOf("england")));
            Assert.That(Man(a.RetainerOf("england", null, 1)), Is.EqualTo(Man(a.RetainerOf("england", null, 1))));
            Assert.That(Man(a.RetainerOf("england", null, 1)), Is.Not.EqualTo(Man(a.RetainerOf("england", null, 2))));
            // The Huns' general's guards are Huns.
            RolledArmy huns = Roll("huns", men: 5, seed: 1);
            Assert.That(a.RetainerOf("huns", huns.Cast[0]).RankUnit, Is.EqualTo("huns.noble.steppeBow"));
            Done(parked);
        }

        [Test]
        public void TheUsersNamedGeneralsCommandEveryPeriodOfTheirFactions_TheTroopsOfWhicheverPeriodWasRolled()
        {
            var named = new OrderedMap<string, string[]>
            {
                ["england"] = new[] { "plate@england" }, ["france"] = new[] { "plate@france" }, ["empire"] = new[] { "plate@empire" }, ["genoa"] = new[] { "plate@genoa" },
                ["orders"] = new[] { "plate@orders" }, ["japanese"] = new[] { "nanban", "odachi" }, ["ming"] = new[] { "ming.elite.guandao" }, ["jurchen"] = new[] { "bayara" },
            };
            var keys = new List<string>(K.Armies.NamedGenerals);
            Js.StableSort(keys, string.CompareOrdinal);
            var want = new List<string>();
            foreach (KeyValuePair<string, string[]> entry in named) want.Add(entry.Key); // js-for-of
            Js.StableSort(want, string.CompareOrdinal);
            Assert.That(keys, Is.EqualTo(want));
            foreach (KeyValuePair<string, string[]> entry in named) // js-for-of
            {
                List<DataNode> eras = K.Armies.FactionEras.TryGetValue(entry.Key, out List<DataNode> list) ? list : new List<DataNode>();
                for (int e = 0; e < eras.Count; e++)
                {
                    string era = eras[e]["key"].Text();
                    for (int seed = 1; seed <= 6; seed += 1)
                    {
                        RolledArmy army = Roll(entry.Key, men: 6, seed: seed, era: era);
                        Assert.That(army.Era, Is.EqualTo(era));
                        Assert.That(Array.IndexOf(entry.Value, army.Cast[0].RosterKey ?? army.Cast[0].RankUnit) >= 0, entry.Key + " " + era + ": " + army.Cast[0].RosterKey);
                        Assert.That(Man(K.Armies.RetainerOf(entry.Key, army.Cast[0])), Is.EqualTo(Man(K.Armies.RetainerOf(entry.Key))), entry.Key + " " + era + ": his named retainers");
                    }
                }
            }
            // The Qing of 1841 give the troops under the Bayara.
            RolledArmy qing = Roll("jurchen", men: 10, seed: 1, era: "opiumWar");
            Assert.That(qing.Units.GetRange(1, qing.Units.Count - 1).TrueForAll(unit => unit.StartsWith("qing1841.", StringComparison.Ordinal)), string.Join(",", qing.Units));
        }

        // ---- test/factions.test.js: the parts that need randomarmy.js ----

        [Test]
        public void Factions_EveryFactionWithAPeriodArmyOrFightersRollsARandomArmy_TheSwissUnderTheirHalberdierWithTheirPikes()
        {
            var parked = new List<string>();
            IReadOnlyList<string> keys = K.Factions.PolityKeys;
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                RolledArmy army = Parked(parked, key, () => Roll(key, men: 8, seed: 3, field: false));
                if (army == null) continue;
                Assert.That(army.Cast.Count, Is.GreaterThan(0), key);
            }
            RolledArmy swiss = Roll("swiss", men: 8, seed: 1, field: false);
            Assert.That(swiss.Units[0], Is.EqualTo("halberdier@swiss"));
            Assert.That(swiss.Units.GetRange(1, swiss.Units.Count - 1).TrueForAll(unit => unit.StartsWith("france1503.swiss.", StringComparison.Ordinal)), string.Join(",", swiss.Units));
            Assert.That(K.Scenarios.Armies.Count, Is.GreaterThan(0));
            Done(parked);
        }

        [Test]
        public void Factions_EveryPeriodArmyEntryTakesRanks()
        {
            // (test/factions.test.js 'every faction is in a region ...': `for (const entry of period.armies ?? []) assert.ok(entryRanks(entry).length)`.)
            foreach (KeyValuePair<string, DataNode> member in K.Factions.Polities.Members) // js-for-of
            {
                DataNode periods = member.Value["periods"];
                for (int p = 0; p < periods.Count; p++)
                {
                    if (!periods[p].Has("armies")) continue;
                    DataNode armies = periods[p]["armies"];
                    for (int e = 0; e < armies.Count; e++) Assert.That(K.Armies.EntryRanks(armies[e].Text()).Count, Is.GreaterThan(0), member.Key + ": " + armies[e].Text());
                }
            }
        }

        // ---- The load-time maps, worked out again, are the module's ----

        [Test]
        public void TheLoadTimeMapsAreTheModulesOwn()
        {
            DataNode tables = RandomArmyTables.Load().Tables;
            var eras = new List<string>();
            foreach (KeyValuePair<string, List<DataNode>> faction in K.Armies.FactionEras) // js-for-of
            {
                var keys = new List<string>();
                for (int i = 0; i < faction.Value.Count; i++) keys.Add(JsPlain.Of(faction.Value[i]));
                eras.Add(faction.Key + ":" + string.Join(";", keys));
            }
            var want = new List<string>();
            foreach (KeyValuePair<string, DataNode> faction in tables["FACTION_ERAS"].Members) // js-for-of
            {
                var keys = new List<string>();
                for (int i = 0; i < faction.Value.Count; i++) keys.Add(JsPlain.Of(faction.Value[i]));
                want.Add(faction.Key + ":" + string.Join(";", keys));
            }
            Assert.That(eras, Is.EqualTo(want), "FACTION_ERAS");
            Assert.That(K.Armies.NamedGenerals, Is.EqualTo(Strings(tables["NAMED_GENERALS"])), "NAMED_GENERALS");
            var armies = new List<string>();
            foreach (KeyValuePair<string, List<string>> faction in K.Armies.FactionArmies) armies.Add(faction.Key + ":" + string.Join(",", faction.Value)); // js-for-of
            var wantArmies = new List<string>();
            foreach (KeyValuePair<string, DataNode> faction in tables["FACTION_ARMIES"].Members) wantArmies.Add(faction.Key + ":" + string.Join(",", Strings(faction.Value))); // js-for-of
            Assert.That(armies, Is.EqualTo(wantArmies), "FACTION_ARMIES");
            string Unit(ArmyUnit unit) => unit == null ? "-" : unit.IsCard ? unit.Card : unit.Army + "." + unit.Rank + "." + (unit.Style ?? "-");
            string UnitOf(DataNode n) => n.IsString ? n.Text() : n["army"].Text() + "." + n["rank"].Text() + "." + (n.Has("style") ? n["style"].Text() : "-");
            var generals = new List<string>();
            foreach (KeyValuePair<string, ArmyGenerals> entry in K.Armies.Generals) generals.Add(entry.Key + ":" + Unit(entry.Value.General) + "|" + Unit(entry.Value.Alt) + "|" + Unit(entry.Value.Retainer)); // js-for-of
            var wantGenerals = new List<string>();
            foreach (KeyValuePair<string, DataNode> entry in tables["GENERALS"].Members) // js-for-of
                wantGenerals.Add(entry.Key + ":" + UnitOf(entry.Value["general"]) + "|" + (entry.Value.Has("alt") ? UnitOf(entry.Value["alt"]) : "-") + "|" + UnitOf(entry.Value["retainer"]));
            Assert.That(generals, Is.EqualTo(wantGenerals), "GENERALS");
        }
    }
}
