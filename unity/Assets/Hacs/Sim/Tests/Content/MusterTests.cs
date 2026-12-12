// Slice B6c: test/muster.test.js ported, its cases and assertions as they are. BATTLES is the JS's own list (the levels with a cast, as the
// probe wrote it: SetupsTests). What the port cannot reach yet is asserted as far as it goes and then named (Assert.Inconclusive), never
// passed: drawUp's 'level' order and its riders (physics.js spacedRoom, formation.js placeWings: needs/b6c.md), and the worlds made from a
// mustered level (createWorld through the level's call: B6c has not wired it). battleOf('pyongyang') is made since B6d (its cast; B7's floor):
// "a side set up by hand comes into the world as it was set" asserted up to its world.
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
    public class MusterTests
    {
        private static readonly string[] Corners = { "red", "blue" };
        private static readonly string[] Guns = { "matchlock", "threeEyed", "handgun", "revolver", "rifle", "shotgun" };
        private static bool Gun(string style) => Array.IndexOf(Guns, style) >= 0;

        private static List<string> Battles()
        {
            var keys = new List<string>();
            foreach (KeyValuePair<string, DataNode> battle in SetupsTests.Probe["battles"].Members) keys.Add(battle.Key); // js-for-of
            return keys;
        }

        /// <summary>battleOf(key), or null (named in `parked`) where the port does not make the level yet.</summary>
        private static ScenarioLevel BattleOf(Scenarios scenarios, string key, List<string> parked)
        {
            try
            {
                return scenarios.BattleOf(key);
            }
            catch (NotPortedException e)
            {
                if (!parked.Contains(key)) parked.Add(key + " (" + e.Message + ")");
                return null;
            }
        }

        private static void Unreached(List<string> parked)
        {
            if (parked.Count > 0) Assert.Inconclusive("the rest held; not reached by the port yet: " + string.Join("; ", parked));
        }

        [Test]
        [Ignore("source test fails at 515af919: 'canton blue: Haiying (bannerArmour, dao) is of no unit' (findings/b6c.md); the C# fails with the same message (scratchpad/b6c/t5.log)")]
        public void EveryBattleNamesItsSidesArmies_AndEveryManOfItsOwnCastIsOneOfTheirUnits()
        {
            (Scenarios scenarios, Muster muster, CastMakers _) = SetupsTests.Made();
            var parked = new List<string>();
            foreach (string key in Battles()) // js-for-of
            {
                ScenarioLevel level = BattleOf(scenarios, key, parked);
                if (level == null) continue;
                foreach (string corner in Corners) // js-for-of
                {
                    LevelPlain armies = level.Data["armies"][corner];
                    Assert.That(armies.Count > 0, key + " " + corner + " has armies");
                    for (int a = 0; a < armies.Count; a++) Assert.That(scenarios.Armies.Has(armies[a].Text()), key + ": " + armies[a].Text());
                    List<SetupUnit> units = muster.UnitsOf(level, corner);
                    List<BodyInputs> men = level.Cast(Rng.Seeded(4))[corner];
                    for (int i = 0; i < men.Count; i++)
                        Assert.That(muster.UnitOf(units, men[i]), Is.Not.Null, key + " " + corner + ": " + men[i].Name + " (" + men[i].Outfit.Kind + ", " + men[i].Style + (men[i].Mounted == true ? ", mounted" : "") + ") is of no unit");
                }
            }
            Unreached(parked);
        }

        [Test]
        [Ignore("source test fails at 515af919: 'zeelandia red: dutch.pikeman.spear makes one of its own' (findings/b6c.md); the C# fails with the same message (scratchpad/b6c/t5.log)")]
        public void ASidesUnitsAreOfItsOwnPeopleAndPeriod()
        {
            (Scenarios scenarios, Muster muster, CastMakers _) = SetupsTests.Made();
            Tables t = FactionsTests.T;
            var memo = new MemoTables();
            var parked = new List<string>();
            foreach (string key in Battles()) // js-for-of
            {
                ScenarioLevel level = BattleOf(scenarios, key, parked);
                if (level == null) continue;
                foreach (string corner in Corners) // js-for-of
                {
                    var own = new OrderedSet<string>();
                    List<BodyInputs> cast = level.Cast(Rng.Seeded(5))[corner];
                    for (int i = 0; i < cast.Count; i++) own.Add(Outfits.FactionOf(t, memo, cast[i]));
                    foreach (SetupUnit unit in muster.UnitsOf(level, corner)) // js-for-of
                    {
                        BodyInputs man = unit.MakeWith(Rng.Seeded(6));
                        string faction = Outfits.FactionOf(t, memo, man);
                        Assert.That(own.Contains(faction), key + " " + corner + ": " + unit.Label + " is " + faction);
                        bool ownMade = false;
                        foreach (int seed in new[] { 6, 7, 8 }) // js-for-of
                            ownMade = ownMade || muster.UnitOf(muster.UnitsOf(level, corner), unit.MakeWith(Rng.Seeded(seed)))?.Id == unit.Id;
                        Assert.That(ownMade, key + " " + corner + ": " + unit.Id + " makes one of its own");
                    }
                }
            }
            // Rome against Han and Maidstone, 1381: no guns.
            foreach (string key in new[] { "legion", "rebellion" }) // js-for-of
                foreach (string corner in Corners) // js-for-of
                    foreach (SetupUnit unit in muster.UnitsOf(scenarios.BattleOf(key), corner)) Assert.That(!Gun(unit.Style), key + ": " + unit.Label); // js-for-of
            // The Inca at Cajamarca: no horse, no gun, no steel.
            foreach (SetupUnit unit in muster.UnitsOf(scenarios.BattleOf("cajamarca"), "blue")) // js-for-of
                Assert.That(!unit.Mounted && !Gun(unit.Style) && (unit.Style == "unskilled" || unit.Style == "champi"), unit.Label);
            // The Romans have no musketeer, the Dutch no Roman.
            Assert.That(muster.UnitsOf(scenarios.BattleOf("legion"), "red").Exists(unit => unit.Style == "matchlock"), Is.False);
            Assert.That(muster.UnitsOf(scenarios.BattleOf("zeelandia"), "red").TrueForAll(unit => unit.Army == "dutch"));
            // Beside the level's own kinds, the others of the same people: the garrison with Pyongyang's Ming regulars.
            ScenarioLevel pyongyang = BattleOf(scenarios, "pyongyang", parked);
            if (pyongyang != null) Assert.That(muster.UnitsOf(pyongyang, "red").Exists(unit => unit.Rank == "garrison"));
            Unreached(parked);
        }

        [Test]
        public void TheCountsOfEachUnitInALevelsOwnSideAddUpToItsMen()
        {
            (Scenarios scenarios, Muster muster, CastMakers _) = SetupsTests.Made();
            ScenarioLevel level = scenarios.BattleOf("wokou");
            CastSides cast = level.Cast(Rng.Seeded(2));
            OrderedMap<string, int> counts = muster.CountUnits(muster.UnitsOf(level, "blue"), cast["blue"]);
            Assert.That(counts["coast.garrison.spear"], Is.EqualTo(17));
            Assert.That(counts["coast.garrison.mingBow"], Is.EqualTo(4));
            Assert.That(counts["coast.brigandine.swordShield"], Is.EqualTo(1));
            int sum = 0;
            foreach (KeyValuePair<string, int> count in counts) sum += count.Value; // js-for-of
            Assert.That(sum, Is.EqualTo(cast["blue"].Count));
            Assert.That(counts.ContainsKey("other"), Is.False);
        }

        [Test]
        public void EveryFormationDrawsASideUpInsideItsOwnZone()
        {
            (Scenarios scenarios, Muster muster, CastMakers _) = SetupsTests.Made();
            var parked = new List<string>();
            foreach (string key in Battles()) // js-for-of
            {
                ScenarioLevel level = BattleOf(scenarios, key, parked);
                if (level == null) continue;
                CastSides cast = level.Cast(Rng.Seeded(7));
                foreach (string corner in Corners) // js-for-of
                    foreach (var (shape, _, _) in muster.FormationsOf()) // js-for-of
                    {
                        List<double[]> places;
                        try
                        {
                            places = muster.DrawUp(level, corner, cast[corner], shape);
                        }
                        catch (NotPortedException)
                        {
                            string what = shape == "level" ? "drawUp's level order (spacedRoom)" : "drawUp's riders (placeWings)";
                            if (!parked.Contains(what)) parked.Add(what);
                            continue;
                        }
                        Assert.That(places.Count, Is.EqualTo(cast[corner].Count));
                        foreach (double[] place in places) Assert.That(muster.InZone(level, corner, place), key + " " + corner + " " + shape + ": " + place[0] + "," + place[1]); // js-for-of
                    }
            }
            // The level's own order against createWorld's places: drawUp's 'level' (above) and the world (not wired).
            parked.Add("the level's own order against createWorld's places (wokou, qiJiguang, sekigahara, zeelandia)");
            Unreached(parked);
        }

        [Test]
        public void ASideSetUpByHandComesIntoTheWorldAsItWasSet_ItsMenEachWhereHeWasPut_TheManToPlay()
        {
            (Scenarios scenarios, Muster muster, CastMakers _) = SetupsTests.Made();
            ScenarioLevel level = scenarios.BattleOf("pyongyang");
            CastSides own = level.Cast(Rng.Seeded(9));
            List<SetupUnit> units = muster.UnitsOf(level, "blue");
            SetupUnit Pick(string id) => units.Find(unit => unit.Id == id);
            // Blue: six samurai with katana, four ashigaru gunners and two mounted samurai, placed by hand.
            Rng random = Rng.Seeded(10);
            var men = new List<BodyInputs>();
            for (int i = 0; i < 6; i++) men.Add(Pick("west.samurai.katana").MakeWith(random));
            for (int i = 0; i < 4; i++) men.Add(Pick("west.ashigaru.matchlock").MakeWith(random));
            for (int i = 0; i < 2; i++) men.Add(Pick("west.horse.yari").MakeWith(random));
            SetupZone zone = muster.ZoneOf(level, "blue");
            var places = new List<double[]>();
            for (int index = 0; index < men.Count; index++) places.Add(new[] { zone.X[0] + 1 + (index % 4) * 1.5, -4 + Math.Floor(index / 4.0) * 3 });
            var setup = new MusterSetup { Cast = new CastSides { ["red"] = own["red"], ["blue"] = men }, Places = new OrderedMap<string, List<double[]>> { ["red"] = null, ["blue"] = places } };
            ScenarioLevel mustered = muster.MusterLevel(level, setup);
            // The red side is the level's own: its order untouched (assert.equal: the same object).
            Assert.That(mustered.Data["formation"]["red"], Is.SameAs(level.Data["formation"]["red"]));
            Assert.Inconclusive("the red side's order held; its world (each man where he was put, inside the zone, the riders held as a wing, leadOf the eighth) not wired in B6c");
        }

        [Test]
        public void QiJiguangsSquadsSetUpByHandKeepTheirDrillAndDiscipline()
        {
            (Scenarios scenarios, Muster muster, CastMakers _) = SetupsTests.Made();
            ScenarioLevel level = scenarios.BattleOf("qiJiguang");
            CastSides cast = level.Cast(Rng.Seeded(11));
            List<double[]> places = muster.DrawUp(level, "blue", cast["blue"], "line");
            ScenarioLevel mustered = muster.MusterLevel(level, new MusterSetup { Cast = cast, Places = new OrderedMap<string, List<double[]>> { ["blue"] = places } });
            Assert.That(mustered.Data["formation"]["blue"]["drill"].Json(), Is.EqualTo(level.Data["formation"]["blue"]["drill"].Json()));
            Assert.That(mustered.Data["formation"]["blue"]["discipline"].Json(), Is.EqualTo(level.Data["formation"]["blue"]["discipline"].Json()));
            Assert.Inconclusive("the formation held; its world (the squads form up, world.discipline.blue) not wired in B6c");
        }

        [Test]
        [Ignore("source test fails at 515af919: legion: kept.cast()'s men are structuredClone's, without cast.js's UNIT_MEAN symbol key, which deepEqual weighs (findings/b6c.md); the C# fails the same way (scratchpad/b6c/t6.log)")]
        public void TheDefaultWayInIsAsItWas()
        {
            (Scenarios scenarios, Muster muster, CastMakers c) = SetupsTests.Made();
            var parked = new List<string>();
            foreach (string key in Battles()) // js-for-of
            {
                ScenarioLevel level = BattleOf(scenarios, key, parked);
                if (level == null) continue;
                Assert.That(Sides(c, level.Cast(Rng.Seeded(12))), Is.EqualTo(Sides(c, scenarios.BattleOf(key).Cast(Rng.Seeded(12)))), key);
                CastSides cast = level.Cast(Rng.Seeded(12));
                ScenarioLevel kept = muster.MusterLevel(level, new MusterSetup { Cast = cast, Places = new OrderedMap<string, List<double[]>>() });
                Assert.That(kept.Data["formation"].Json(), Is.EqualTo(level.Data["formation"].Json()), key);
                Assert.That(Sides(c, kept.Cast(null)), Is.EqualTo(Sides(c, cast)), key);
            }
            Unreached(parked);
        }

        /// <summary>The sides as assert.deepEqual weighs them: each man's own keys and his symbol key, cast.js's UNIT_MEAN (CastMakers.MeanOf).</summary>
        private static string Sides(CastMakers c, CastSides sides) => "red:" + Men(c, sides["red"]) + " blue:" + Men(c, sides["blue"]);

        private static string Men(CastMakers c, List<BodyInputs> men)
        {
            var parts = new List<string>();
            foreach (BodyInputs man in men) // js-for-of
            {
                UnitMean mean = c.MeanOf(man);
                parts.Add(JsPlain.Sorted(man) + " [Symbol(unitMean)]:" + (mean == null ? "none" : JsPlain.Sorted(new OrderedMap<string, object>
                {
                    ["heightCm"] = mean.HeightCm, ["name"] = mean.Name, ["weightKg"] = mean.WeightKg,
                    ["varied"] = new OrderedMap<string, object> { ["aptitude"] = mean.VariedAptitude, ["calories"] = mean.VariedCalories, ["heightCm"] = mean.VariedHeightCm },
                })));
            }
            return "[" + string.Join(",", parts) + "]";
        }

        [Test]
        public void TheCapOnASideIsTheBiggestBattles()
        {
            (Scenarios scenarios, Muster muster, CastMakers _) = SetupsTests.Made();
            var parked = new List<string>();
            double biggest = double.NegativeInfinity;
            foreach (string key in Battles()) // js-for-of
            {
                ScenarioLevel level = BattleOf(scenarios, key, parked);
                if (level == null) continue;
                CastSides cast = level.Cast(Rng.Seeded(1));
                foreach (string corner in cast.Corners) biggest = Js.Max(biggest, cast[corner].Count); // js-for-of
            }
            Assert.That(muster.Cap, Is.EqualTo(biggest));
            Unreached(parked);
        }

        [Test]
        public void ASideMusteredWhollyFromADisciplinedArmyBringsItsDisciplineWithIt()
        {
            (Scenarios scenarios, Muster muster, CastMakers _) = SetupsTests.Made();
            ScenarioLevel wokou = scenarios.BattleOf("wokou");
            LevelPlain armies = LevelPlain.Object(
                ("red", LevelPlain.Array(new List<LevelPlain> { LevelPlain.Of("raiders") })),
                ("blue", LevelPlain.Array(new List<LevelPlain> { LevelPlain.Of("qi"), LevelPlain.Of("coast") })));
            ScenarioLevel level = wokou.With(wokou.Data.With(("armies", armies)), wokou.Cast);
            var qi = new List<BodyInputs>();
            foreach (string style in new[] { "matchlock", "langxian", "spear" }) qi.Add(scenarios.RankMake("qi", "eliteInfantry", Rng.Seeded(2), style)); // js-for-of
            var coast = new List<BodyInputs> { scenarios.RankMake("coast", "garrison", Rng.Seeded(2), "spear") };
            List<BodyInputs> red = level.Cast(Rng.Seeded(2))["red"];
            Assert.That(level.Data["formation"]["blue"]["discipline"].Truthy, Is.False, "the garrison's field: none of its own");
            double qiDiscipline = scenarios.Armies["qi"]["discipline"].Number();
            ScenarioLevel alone = muster.MusterLevel(level, new MusterSetup { Cast = Cast(red, qi) });
            Assert.That(alone.Data["formation"]["blue"]["discipline"].Number(), Is.EqualTo(qiDiscipline));
            var mixedMen = new List<BodyInputs>(qi);
            mixedMen.AddRange(coast);
            ScenarioLevel mixed = muster.MusterLevel(level, new MusterSetup { Cast = Cast(red, mixedMen) });
            Assert.That(mixed.Data["formation"]["blue"]["discipline"].Truthy, Is.False, "a side is as steady as its least drilled part");
            // Never below the level's own.
            ScenarioLevel qiLevel = scenarios.BattleOf("qiJiguang");
            ScenarioLevel own = muster.MusterLevel(qiLevel, new MusterSetup { Cast = Cast(qiLevel.Cast(Rng.Seeded(2))["red"], qi) });
            Assert.That(own.Data["formation"]["blue"]["discipline"].Number(), Is.EqualTo(1));
            // 'kept when placed by hand': its places are drawUp's level order (spacedRoom, needs/b6c.md).
            Assert.Inconclusive("the rest held; 'kept when placed by hand' places by drawUp's level order (physics.js spacedRoom, not reachable)");
        }

        private static CastSides Cast(List<BodyInputs> red, List<BodyInputs> blue)
        {
            var sides = new CastSides();
            sides["red"] = red;
            sides["blue"] = blue;
            return sides;
        }
    }
}
