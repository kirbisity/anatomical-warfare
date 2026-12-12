// Slice B6d: random armies made by the C# port equal by value to the JS's (unity/Tools~/probes-b6d-setups.mjs -> Probes~/b6d-setups/setups.json):
// eight rolls at seeds 1 to 8, each man (his own keys in order, JsPlain), the places (-0 as -0), lead, units, grades, era, core and the
// general's first three guards; gradeShares over tiers and sets of grades; pyramidCounts of ARMIES.optimal's pyramids by men and by budget; unitedit.js applyUnitEdit's women (womanRank's queue) over twelve legionaries.
// Kirbisity's Order's pyramid rolls (randomarmy.js pyramidArmy) the same way, Inconclusive until BodyInputs holds `doctrine` (needs/b6d.md);
// armythemes.js factionThemes over every pair of factions, the old keys and sides of several.
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class SetupsRollTests
    {
        private static DataNode _probe;

        private static DataNode Probe => _probe ??= Data.Parse(File.ReadAllText(Path.Combine(SimFiles.Root, "Tests", "Probes~", "b6d-setups", "setups.json")), "setups.json");

        private static SetupsKit.Kit K => SetupsKit.Get();

        /// <summary>The probe's plain(): numbers as String writes them, -0 as -0.</summary>
        internal static string Num(double v) => v == 0 && double.IsNegative(v) ? "-0" : Js.NumberToString(v);

        /// <summary>plain(places): each `[x, z]`, a place not given `undefined`.</summary>
        internal static string Places(List<double[]> places)
        {
            var sb = new StringBuilder("[");
            for (int i = 0; i < places.Count; i++)
            {
                if (i > 0) sb.Append(',');
                if (places[i] == null) { sb.Append("undefined"); continue; }
                sb.Append('[');
                for (int k = 0; k < places[i].Length; k++) sb.Append(k > 0 ? "," : "").Append(Num(places[i][k]));
                sb.Append(']');
            }
            return sb.Append(']').ToString();
        }

        private static List<string> Strings(DataNode list)
        {
            var strings = new List<string>();
            for (int i = 0; i < list.Count; i++) strings.Add(list[i].Text());
            return strings;
        }

        /// <summary>One of the probe's rolls as the port makes it: its faction and options, the seed's random, the open field, the seed's corner.</summary>
        private static RolledArmy Roll(DataNode roll, int seed)
        {
            DataNode options = roll[1];
            var asked = new RandomArmyOptions
            {
                Rng = Rng.Seeded(seed),
                MapArena = new[] { Probe["field"]["halfX"].Number(), Probe["field"]["halfZ"].Number() },
                Corner = seed % 2 == 1 ? "red" : "blue",
            };
            if (options.Has("men")) asked.Men = options["men"].Number();
            if (options.Has("tier")) asked.Tier = options["tier"].Number();
            if (options.Has("budget")) asked.Budget = options["budget"].Number();
            if (options.Has("era")) asked.Era = options["era"].Text();
            if (options.Has("core")) asked.Core = options["core"].Text();
            if (options.Has("front")) asked.Front = options["front"].Number();
            return K.Armies.Roll(roll[0].Text(), asked);
        }

        [Test]
        public void EightRandomArmiesAtEightSeeds_EveryManEqualByValue()
        {
            int men = 0;
            var differ = new List<string>();
            RollsEqual(Probe["rolls"], Probe["armies"], 8, differ, ref men);
            Assert.That(differ, Is.Empty, differ.Count + " of " + men + " men differ; the first:\n" + (differ.Count > 0 ? differ[0] : ""));
            Assert.That(men, Is.GreaterThan(0));
        }

        [Test]
        public void TheOrdersPyramidArmyFourWaysAtFourSeeds_EveryManEqualByValue()
        {
            // randomarmy.js:511 pyramidArmy (ARMIES.optimal, the one army with a `pyramid`): its counts are pinned by
            // PyramidCountsOfTheOptimalArmy; its men, styleAt's rounding, `cheapest` and the first man's `leads` here, once they can be made.
            int men = 0;
            var differ = new List<string>();
            try
            {
                RollsEqual(Probe["pyramidRolls"], Probe["pyramidArmies"], 4, differ, ref men);
            }
            catch (NotPortedException e)
            {
                Assert.Inconclusive("RandomArmy.PyramidArmy is read-verified only until its men can be made (needs/b6d.md): " + e.Message);
            }
            Assert.That(differ, Is.Empty, differ.Count + " of " + men + " men differ; the first:\n" + (differ.Count > 0 ? differ[0] : ""));
            Assert.That(men, Is.GreaterThan(0));
        }

        /// <summary>Each roll of <paramref name="rolls"/> at seeds 1 to <paramref name="seeds"/> against the JS's (<paramref name="armies"/>): each man by value, then the rest.</summary>
        private static void RollsEqual(DataNode rolls, DataNode armies, int seeds, List<string> differ, ref int men)
        {
            foreach (KeyValuePair<string, DataNode> entry in rolls.Members) // js-for-of
            {
                DataNode want = armies[entry.Key];
                for (int seed = 1; seed <= seeds; seed++)
                {
                    DataNode js = want[seed - 1];
                    string label = entry.Key + " seed " + seed;
                    Assert.That(js.Has("error"), Is.False, label + ": the JS threw " + (js.Has("error") ? js["error"].Text() : ""));
                    RolledArmy army = Roll(entry.Value, seed);
                    Assert.That(army.Cast.Count, Is.EqualTo(js["cast"].Count), label + ": men");
                    for (int i = 0; i < army.Cast.Count; i++)
                    {
                        men++;
                        string own = JsPlain.Of(army.Cast[i]);
                        if (own != js["cast"][i].Text()) differ.Add(label + " man " + i + ":\n  C#: " + own + "\n  JS: " + js["cast"][i].Text());
                    }
                    Assert.That(Places(army.Places), Is.EqualTo(js["places"].Text()), label + ": places");
                    Assert.That(army.Lead.HasValue ? (double?)army.Lead.Value : null, Is.EqualTo(js["lead"].IsNull ? (double?)null : js["lead"].Number()), label + ": lead");
                    Assert.That(JsPlain.Of(army.Units), Is.EqualTo(js["units"].Text()), label + ": units");
                    Assert.That(JsPlain.Of(army.Grades), Is.EqualTo(js["grades"].Text()), label + ": grades");
                    Assert.That(army.Era, Is.EqualTo(js["era"].IsNull ? null : js["era"].Text()), label + ": era");
                    Assert.That(army.Core, Is.EqualTo(js["core"].IsNull ? null : js["core"].Text()), label + ": core");
                    var guards = new List<string>();
                    if (army.Lead.HasValue) for (int index = 0; index < 3; index++) guards.Add(JsPlain.Of(K.Armies.GuardRetainer(army.Cast[army.Lead.Value], index)));
                    Assert.That(guards, Is.EqualTo(Strings(js["guards"])), label + ": guards");
                }
            }
        }

        [Test]
        public void GradeSharesOverTiersAndGradesPresent_EqualByValue()
        {
            DataNode shares = Probe["shares"];
            for (int i = 0; i < shares.Count; i++)
            {
                var present = new OrderedSet<string>();
                List<string> grades = Strings(shares[i]["present"]);
                for (int g = 0; g < grades.Count; g++) present.Add(grades[g]);
                OrderedMap<string, double> own = K.Armies.GradeShares(shares[i]["tier"].Number(), present);
                var sb = new StringBuilder("{");
                int k = 0;
                foreach (KeyValuePair<string, double> share in own) sb.Append(k++ > 0 ? "," : "").Append(share.Key).Append(':').Append(Num(share.Value)); // js-for-of
                Assert.That(sb.Append('}').ToString(), Is.EqualTo(shares[i]["shares"].Text()), "tier " + shares[i]["tier"].Number() + " " + string.Join(",", grades));
            }
        }

        [Test]
        public void PyramidCountsOfTheOptimalArmy_ByMenAndByBudget_EqualByValue()
        {
            DataNode pyramids = Probe["pyramids"];
            DataNode prices = Probe["prices"];
            DataNode optimal = K.Scenarios.Armies["optimal"]["pyramids"];
            for (int i = 0; i < pyramids.Count; i++)
            {
                DataNode p = pyramids[i];
                double? men = p["men"].IsNull ? (double?)null : p["men"].Number();
                double? budget = p["budget"].IsNull ? (double?)null : p["budget"].Number();
                OrderedMap<string, double> counts = RandomArmy.PyramidCounts(optimal[p["key"].Text()], men, budget, p["most"].Number(), rank => prices.Has(rank) ? prices[rank].Number() : double.NaN);
                var sb = new StringBuilder("{");
                int k = 0;
                foreach (KeyValuePair<string, double> count in counts) sb.Append(k++ > 0 ? "," : "").Append(count.Key).Append(':').Append(Num(count.Value)); // js-for-of
                Assert.That(sb.Append('}').ToString(), Is.EqualTo(p["counts"].Text()), p["key"].Text() + " men " + men + " budget " + budget);
            }
        }

        [Test]
        public void TheWomenOfAUnit_WhichMenEachShareMakesWomen_EqualByValue()
        {
            // unitedit.js applyUnitEdit's `women` (womanRank's queue) over twelve legionaries (customUnitsOf('romans') 'legionary', make(0..11)).
            SetupUnit legionary = K.Custom.CustomUnitsOf("romans").Find(unit => unit.Id == "legionary");
            var crowd = new List<BodyInputs>();
            for (int index = 0; index < 12; index++) crowd.Add(legionary.MakeAt(index));
            DataNode women = Probe["women"];
            Assert.That(women.Count, Is.EqualTo(21));
            for (int i = 0; i < women.Count; i++)
            {
                string key = women[i]["key"].Text();
                double share = women[i]["share"].Number();
                List<BodyInputs> made = K.Editor.ApplyUnitEdit(crowd, key, new UnitEditChange { Women = share }, _ => key);
                var own = new List<string>();
                for (int index = 0; index < made.Count; index++) if (made[index].Sex == "female") own.Add(Js.NumberToString(index));
                var want = new List<string>();
                for (int w = 0; w < women[i]["women"].Count; w++) want.Add(Js.NumberToString(women[i]["women"][w].Number()));
                Assert.That(string.Join(",", own), Is.EqualTo(string.Join(",", want)), key + " " + Js.NumberToString(share));
            }
        }

        [Test]
        public void FactionThemesOfEveryPairOfFactions_TheOldKeysAndSidesOfSeveral_EqualByValue()
        {
            // armythemes.js:445 factionThemes({ red, blue }): `red|blue`, a side's factions joined by '+' (its listOf: one or several).
            int pairs = 0, alts = 0;
            foreach (KeyValuePair<string, DataNode> entry in Probe["themes"].Members) // js-for-of
            {
                string[] sides = entry.Key.Split('|');
                List<string> red = SideOf(sides[0]), blue = SideOf(sides[1]);
                LevelPlain themes = K.Themes.FactionThemes(red, blue, K.Factions.PolityKey);
                Assert.That(ThemesPlain(themes), Is.EqualTo(entry.Value.Text()), entry.Key);
                // (A blue side alone takes each faction's main: where it differs here, the alternate was taken.)
                LevelPlain alone = K.Themes.FactionThemes(new List<string>(), blue, K.Factions.PolityKey);
                if (JsPlain.Of(ThemeKeys(themes["blue"])) != JsPlain.Of(ThemeKeys(alone["blue"]))) alts++;
                pairs++;
            }
            TestContext.Progress.WriteLine("factionThemes: " + pairs + " cases equal to the JS's, " + alts + " with a blue side in its alternate");
            Assert.That(pairs, Is.GreaterThan(1089));
            Assert.That(alts, Is.GreaterThan(0), "no case took a blue side's alternate: the alt branch went unweighed");
        }

        private static List<string> SideOf(string joined) => joined.Length == 0 ? new List<string>() : new List<string>(joined.Split('+'));

        private static List<string> ThemeKeys(LevelPlain list)
        {
            var keys = new List<string>();
            for (int i = 0; i < list.Count; i++) keys.Add(list[i].Text());
            return keys;
        }

        /// <summary>plain(factionThemes(...)): `{red:[keys],blue:[keys]}`, its keys in the order it wrote them.</summary>
        private static string ThemesPlain(LevelPlain themes)
        {
            var sb = new StringBuilder("{");
            for (int k = 0; k < themes.Keys.Count; k++) sb.Append(k > 0 ? "," : "").Append(themes.Keys[k]).Append(':').Append(JsPlain.Of(ThemeKeys(themes[themes.Keys[k]])));
            return sb.Append('}').ToString();
        }
    }
}
