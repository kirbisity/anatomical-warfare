// Slice B6c: scenarios.js ARMIES' rank makes and muster.js by value against the JS's own (probes-b6c-setups.mjs -> Tests/Probes~/b6c-setups/
// setups.json): every rank in each style at seeds 1 and 2, man for man as deepEqual weighs him; every battle's sides' zones, units, counts,
// army discipline, MUSTER.formations' places, the level mustered (a side placed by the line, and nothing placed) and two boxes filled. A level
// the port does not make yet (its battleOf throws NotPortedException) is named, after all the rest is held: the test is then inconclusive.
using System.Collections.Generic;
using System.IO;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class SetupsTests
    {
        internal static readonly DataNode Probe = Data.Parse(File.ReadAllText(Path.Combine(SimFiles.Root, "Tests", "Probes~", "b6c-setups", "setups.json")), "setups.json");

        internal static (Scenarios Scenarios, Muster Muster, CastMakers Cast) Made()
        {
            var themes = new ArmyThemes(FactionsTests.T, ArmyThemesTables.Load());
            var cast = new CastMakers(FactionsTests.T, CastTables.Load());
            var scenarios = new Scenarios(FactionsTests.T, cast, RankMakesTests.Tables, themes);
            return (scenarios, new Muster(FactionsTests.T, FactionsTests.F, scenarios, themes, MusterTables.Load()), cast);
        }

        [Test]
        public void EveryRankMakesTheJsMan_AtSeedsOneAndTwo()
        {
            Scenarios scenarios = Made().Scenarios;
            var bad = new List<string>();
            int made = 0;
            foreach (KeyValuePair<string, DataNode> unit in Probe["makes"].Members) // js-for-of
            {
                string[] id = unit.Key.Split('.');
                for (int seed = 1; seed <= 2; seed++)
                {
                    string got = JsPlain.Of(scenarios.RankMake(id[0], id[1], Rng.Seeded(seed), id[2]));
                    string want = unit.Value[seed - 1].Text();
                    made++;
                    if (got != want) bad.Add(unit.Key + " @" + seed + "\n  js: " + want + "\n  c#: " + got);
                }
            }
            Assert.That(made, Is.GreaterThan(0));
            Assert.That(bad, Is.Empty, bad.Count + " of " + made + " men differ; the first: " + (bad.Count > 0 ? bad[0] : ""));
        }

        [Test]
        public void EveryBattlesMusterIsTheJsOwn()
        {
            (Scenarios scenarios, Muster muster, CastMakers _) = Made();
            var parked = new List<string>();
            int sides = 0;
            foreach (KeyValuePair<string, DataNode> battle in Probe["battles"].Members) // js-for-of
            {
                ScenarioLevel level;
                try
                {
                    level = scenarios.BattleOf(battle.Key);
                }
                catch (NotPortedException e)
                {
                    parked.Add(battle.Key + " (" + e.Message + ")");
                    continue;
                }
                CastSides cast = level.Cast(Rng.Seeded(7));
                Assert.That(muster.MusterLevel(level, new MusterSetup { Cast = cast, Places = new OrderedMap<string, List<double[]>>() }).Data["formation"].Json(),
                    Is.EqualTo(battle.Value["kept"].Text()), battle.Key + ": kept");
                foreach (KeyValuePair<string, DataNode> side in battle.Value["sides"].Members) // js-for-of
                {
                    string corner = side.Key;
                    DataNode want = side.Value;
                    string at = battle.Key + " " + corner;
                    List<BodyInputs> men = cast[corner];
                    SetupZone zone = muster.ZoneOf(level, corner);
                    Assert.That(Numbers(zone.X) + Numbers(zone.Z), Is.EqualTo(Numbers(want["zone"]["x"]) + Numbers(want["zone"]["z"])), at + ": zone");
                    List<SetupUnit> units = muster.UnitsOf(level, corner);
                    var gotUnits = new List<string>();
                    for (int i = 0; i < units.Count; i++) gotUnits.Add(units[i].Id + "|" + (units[i].Faction ?? "null") + "|" + units[i].Label + "|" + units[i].Mounted + "|" + units[i].Shoots);
                    var wantUnits = new List<string>();
                    for (int i = 0; i < want["units"].Count; i++)
                    {
                        DataNode u = want["units"][i];
                        wantUnits.Add(u["id"].Text() + "|" + (u["faction"].IsNull ? "null" : u["faction"].Text()) + "|" + u["label"].Text() + "|" + u["mounted"].Bool() + "|" + u["shoots"].Bool());
                    }
                    Assert.That(gotUnits, Is.EqualTo(wantUnits), at + ": units");
                    Assert.That(JsPlain.Of(muster.CountUnits(units, men)), Is.EqualTo(want["counts"].Text()), at + ": counts");
                    double? discipline = muster.ArmyDiscipline(level, corner, men);
                    Assert.That(discipline, Is.EqualTo(want["discipline"].IsNull ? (double?)null : want["discipline"].Number()), at + ": discipline");
                    List<double[]> line = null;
                    foreach (KeyValuePair<string, DataNode> drawn in want["drawn"].Members) // js-for-of
                    {
                        if (drawn.Value.IsNull)
                        {
                            // (A side with riders: formation.js placeWings, not ported: thrown, never guessed.)
                            Assert.Throws<NotPortedException>(() => muster.DrawUp(level, corner, men, drawn.Key), at + " " + drawn.Key);
                            continue;
                        }
                        List<double[]> places = muster.DrawUp(level, corner, men, drawn.Key);
                        Assert.That(Places(places), Is.EqualTo(Places(drawn.Value)), at + " " + drawn.Key);
                        if (drawn.Key == "line") line = places;
                    }
                    if (!want["mustered"].IsNull)
                    {
                        var placed = new OrderedMap<string, List<double[]>> { [corner] = line };
                        Assert.That(muster.MusterLevel(level, new MusterSetup { Cast = cast, Places = placed }).Data["formation"].Json(), Is.EqualTo(want["mustered"].Text()), at + ": mustered");
                    }
                    SetupUnit foot = null, rider = null;
                    for (int i = 0; i < units.Count; i++)
                    {
                        if (!units[i].Mounted && foot == null) foot = units[i];
                        if (units[i].Mounted && rider == null) rider = units[i];
                    }
                    Assert.That(Box(muster, level, corner, zone, foot), Is.EqualTo(want["boxFoot"].IsNull ? "null" : Places(want["boxFoot"])), at + ": box of foot");
                    Assert.That(Box(muster, level, corner, zone, rider), Is.EqualTo(want["boxRider"].IsNull ? "null" : Places(want["boxRider"])), at + ": box of riders");
                    sides++;
                }
            }
            Assert.That(sides, Is.GreaterThan(0));
            if (parked.Count > 0) Assert.Inconclusive(sides + " sides equal; not made by the port yet: " + string.Join("; ", parked));
        }

        private static string Box(Muster muster, ScenarioLevel level, string corner, SetupZone zone, SetupUnit unit) =>
            unit == null ? "null" : Places(muster.BoxFill(level, corner, new[] { zone.X[0], zone.Z[0] }, new[] { zone.X[0] + 6, zone.Z[0] + 9 }, unit, 3, 5));

        private static string Numbers(double[] xs)
        {
            var parts = new List<string>();
            for (int i = 0; i < xs.Length; i++) parts.Add(Js.NumberToString(xs[i]));
            return "[" + string.Join(",", parts) + "]";
        }

        private static string Numbers(DataNode xs)
        {
            var parts = new List<string>();
            for (int i = 0; i < xs.Count; i++) parts.Add(Js.NumberToString(xs[i].Number()));
            return "[" + string.Join(",", parts) + "]";
        }

        private static string Places(List<double[]> places)
        {
            var parts = new List<string>();
            for (int i = 0; i < places.Count; i++) parts.Add(places[i] == null ? "null" : Numbers(places[i]));
            return string.Join(";", parts);
        }

        private static string Places(DataNode places)
        {
            var parts = new List<string>();
            for (int i = 0; i < places.Count; i++) parts.Add(places[i].IsNull ? "null" : Numbers(places[i]));
            return string.Join(";", parts);
        }
    }
}
