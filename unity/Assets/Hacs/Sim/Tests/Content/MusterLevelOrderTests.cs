// Slice B6d: muster.js drawUp's level order ('level': physics.js spacedRoom) and its riders (formation.js placeWings), both reached through
// MusterPhysicsPending until lane B3-S makes Physics/Worlds.cs's SpacedRoom and PlaceWings internal.
// - test/muster.test.js 'every formation draws a side up inside its own zone, the riders on its flanks', its second half: the level's own
//   order is where createWorld puts them (wokou, qiJiguang, sekigahara, zeelandia; MusterTests holds the first half). Ignored until B3-S:
//   every level it takes draws up in 'level', so none of it runs before;
// - every side of every level with a cast, and the first custom battle's, drawn up in each shape, riders and all, equal by value to the JS's
//   (probes-b6d-setups.mjs `drawn`): every shape that reaches neither (MUSTER.formations' for a side without riders) compared now, each one
//   that does Inconclusive with its NotPorted named.
using System;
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
    public class MusterLevelOrderTests
    {
        private const string WaitsOnB3S = "waits on B3-S's Worlds.cs";
        private static readonly string[] Corners = { "red", "blue" };

        private static SetupsKit.Kit K => SetupsKit.Get();

        private static DataNode _probe;

        private static DataNode Probe => _probe ??= Data.Parse(File.ReadAllText(Path.Combine(SimFiles.Root, "Tests", "Probes~", "b6d-setups", "setups.json")), "setups.json");

        /// <summary>`spot(fighter)`: his pelvis's x and z.</summary>
        private static double[] Spot(Fighter fighter) => new[] { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] };

        /// <summary>`worldOf(level, cast, seed = 3)`: createWorld of the cast on the level's floor, rules and formation.</summary>
        private static World WorldOf(ScenarioLevel level, CastSides cast, uint seed = 3)
        {
            var entries = new List<WorldEntry>();
            foreach (string corner in Corners) // js-for-of (a literal)
                for (int i = 0; i < cast[corner].Count; i++) entries.Add(new WorldEntry { Inputs = Bodies.NormaliseInputs(K.T, BodyInputsClone.Of(cast[corner][i])), Corner = corner });
            WorldOptions options = WorldContent.Load(K.T).Given(new WorldOptions
            {
                Seed = seed,
                Arena = K.Scenarios.ArenaOf(level),
                Rules = K.Scenarios.RulesOf(level),
                Formation = LevelWorld.FormationOf(level.Formation, level.Key)?.Orders,
            });
            return Engine.Sim.CreateWorld(K.T, entries, options);
        }

        [Test]
        [Ignore(WaitsOnB3S)]
        public void TheLevelsOwnOrderIsWhereCreateWorldPutsThem_GiveOrTakeTheCrowdsScatter()
        {
            foreach (string key in new[] { "wokou", "qiJiguang", "sekigahara", "zeelandia" }) // js-for-of (a literal)
            {
                ScenarioLevel level = K.Scenarios.BattleOf(key);
                CastSides cast = level.Cast(Rng.Seeded(8));
                World world = WorldOf(level, cast);
                foreach (string corner in Corners) // js-for-of (a literal)
                {
                    List<double[]> places = K.Muster.DrawUp(level, corner, cast[corner], "level");
                    List<Fighter> men = world.Fighters.FindAll(fighter => fighter.Corner == corner);
                    double slack = 2 * (level.Formation[corner]["loose"].NumberOrNull ?? 0) + 0.05;
                    // (Its general stands at the middle of its rear instead, physics.js rearGeneral; where the floor has no room there, the man
                    // nearest that spot gives him his place and stands in the general's.)
                    int general = -1;
                    if (world.Standards != null && world.Standards.TryGetValue(corner, out Standard standard)) general = men.FindIndex(fighter => fighter.Id == standard.Leader);
                    for (int index = 0; index < men.Count; index++)
                    {
                        Fighter fighter = men[index];
                        if (fighter.Mount != null || index == general) continue;
                        double[] at = Spot(fighter);
                        bool Near(double[] place) => Math.Abs(at[0] - place[0]) < slack && Math.Abs(at[1] - place[1]) < slack;
                        Assert.That(Near(places[index]) || (general >= 0 && Near(places[general])),
                            key + " " + corner + " #" + index + ": drawn up at " + Js.ToFixed(places[index][0], 2) + "," + Js.ToFixed(places[index][1], 2) + ", stands at " + Js.ToFixed(at[0], 2) + ", " + Js.ToFixed(at[1], 2));
                    }
                }
            }
        }

        [Test]
        public void EverySideDrawnUpInEachShape_RidersAndAll_EqualByValueToTheJs()
        {
            var parked = new List<string>();
            var shapesParked = new List<string>();
            int sides = 0, waiting = 0;
            foreach (KeyValuePair<string, DataNode> entry in Probe["drawn"].Members) // js-for-of
            {
                Assert.That(entry.Value.Has("error"), Is.False, entry.Key + ": the JS threw");
                ScenarioLevel level;
                CastSides cast;
                try
                {
                    if (entry.Key == "custom:first")
                    {
                        CustomLevel custom = K.Custom.CustomLevelOf(K.Custom.FirstBattle());
                        level = custom.Level;
                        cast = custom.Cast();
                    }
                    else
                    {
                        level = K.Scenarios.BattleOf(entry.Key);
                        cast = level.Cast(Rng.Seeded(7));
                    }
                }
                catch (NotPortedException e)
                {
                    parked.Add(entry.Key + " (" + e.Message + ")");
                    continue;
                }
                foreach (string corner in Corners) // js-for-of (a literal)
                {
                    foreach (KeyValuePair<string, DataNode> shape in entry.Value[corner].Members) // js-for-of
                    {
                        string at = entry.Key + " " + corner + " " + shape.Key;
                        Assert.That(shape.Value.IsString, at + ": the JS threw " + (shape.Value.IsString ? "" : shape.Value["error"].Text()));
                        List<double[]> places;
                        try
                        {
                            places = K.Muster.DrawUp(level, corner, cast[corner], shape.Key);
                        }
                        catch (NotPortedException e)
                        {
                            // (The level order's spacedRoom or the riders' placeWings: MusterPhysicsPending's, each naming its source line.)
                            if (waiting++ < 6) shapesParked.Add(at + " (" + e.Message + ")");
                            continue;
                        }
                        Assert.That(SetupsRollTests.Places(places), Is.EqualTo(shape.Value.Text()), at);
                        sides++;
                    }
                }
            }
            TestContext.Progress.WriteLine("drawn up equal by value to the JS's: " + sides + " sides in a shape; " + waiting + " waiting on what is not ported");
            Assert.That(sides, Is.GreaterThan(0));
            if (waiting > 0) parked.Add(waiting + " sides in a shape, the first " + shapesParked.Count + ": " + string.Join("; ", shapesParked));
            if (parked.Count > 0) Assert.Inconclusive(sides + " sides in a shape held; not made by the port yet: " + string.Join("; ", parked));
        }
    }
}
