// Slice B6d: muster.js drawUp's level order ('level': physics.js spacedRoom) and its riders (formation.js placeWings), both Physics/Worlds.cs's
// own (SpacedRoom, PlaceWings: public since B3-S).
// - test/muster.test.js 'every formation draws a side up inside its own zone, the riders on its flanks', its second half: the level's own
//   order is where createWorld puts them (wokou, qiJiguang, sekigahara, zeelandia; MusterTests holds the first half);
// - every side of every level with a cast, and the first custom battle's, drawn up in each shape, riders and all, equal by value to the JS's
//   (probes-b6d-setups.mjs `drawn`).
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
        private static readonly string[] Corners = { "red", "blue" };

        private static SetupsKit.Kit K => SetupsKit.Get();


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
                    if (world.Standards != null && world.Standards.TryGetValue(corner, out Standard standard)) general = men.FindIndex(fighter => fighter.Id == (world.Generals != null && world.Generals.TryGetValue(corner, out General led) ? led.Id : standard.Leader));   // (another may bear his flag)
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
    }
}
