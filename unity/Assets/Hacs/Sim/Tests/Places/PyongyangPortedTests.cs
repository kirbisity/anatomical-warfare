// Slice B7: the source's tests of Battle Mode's Pyongyang (scenarios.js:2510) on its town floor, with identical cases, assertions and
// tolerances. Each world is scenarioWorld('pyongyang', seed) as the JS made it: its createWorld call recorded (Tests/Probes~/b7-pyongyang,
// unity/Tools~/probes-b7-pyongyang.mjs; probe/corpus.mjs `scenario:pyongyang` is scenarios.js:2786 scenarioWorld at the seed) and made again
// by C#'s createWorld with the places' Tables (Content/Places/PlacesPack), its floor the Tables' own (PyongyangTown.TownTerrain), bound to the
// record's by value. (C#'s own battleOf cannot make the level yet: its cast, scenarios.js:145 pyongyangSides and the wings' :2532, is
// Content/Scenarios' to port: unity/Docs~/lead/needs/b7.md.)
// Each test loads Tables of its own, as each JS test file runs in a process of its own: the town's floor is one object per run
// (pyongyang.js:907 `pyTownTerrainMade`), and the queries of a fight stamp it (terrain.js `stamp`), so a second fight on one Tables starts
// on a stamped floor, as a second fight in one JS process does.
using System;
using System.Collections.Generic;
using System.IO;
using Hacs.Content;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Orc;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Places
{
    public class PyongyangPortedTests
    {
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));

        private static Tables Fresh() => PlacesPack.LoadTables(name => SimFiles.Read("Data", name));

        /// <summary>scenarioWorld('pyongyang', seed): the fight's recorded createWorld call made again (OrcFights.Made, a level has no set-up).</summary>
        private static World ScenarioWorld(Tables t, int seed)
        {
            string fight = seed == 1 ? "corpus-scenario-pyongyang" : "corpus-scenario-pyongyang@" + seed;
            return OrcFights.Made(t, Ai, fight, Path.Combine(SimFiles.Root, "Tests", "Probes~", "b7-pyongyang", fight, "world0"), out SnapshotCodec _);
        }

        // ---- test/groundplan.test.js ----

        /// <summary>groundplan.test.js:94.</summary>
        [Test]
        public void BattleModesPyongyangIsFoughtOnTheBroadStreetOpenBetweenItsYardWallsItsEndsWalkableToEachOtherAndNobodyInAWall()
        {
            Tables t = Fresh();
            Config cfg = t.Config;
            World world = ScenarioWorld(t, 3);
            GroundPlan plan = GroundPlanFns.GroundPlanOf(world);
            Assert.That(plan, Is.Not.Null, "a plan for the town fight");
            Assert.That(GroundPlanFns.GroundOpen(plan, 0, 0, 1) && GroundPlanFns.GroundOpen(plan, 0, 0, 2), Is.True, "the crossing is open");
            Assert.That(GroundPlanFns.ClearOnGround(cfg, plan, new double[] { -24, 0 }, new double[] { 24, 0 }, 2), Is.True, "the broad street runs clear end to end");
            TerrainData terrain = world.Arena.Terrain;
            CfgWorldTerrain spec = cfg.World.Terrain;
            double Deep(double x, double z, double lift, double radius = 0.02)
            {
                var at = new[] { x, z };
                return Terrain.PushOut(cfg, terrain, at, radius, lift + spec.Sag, lift + spec.Sag + 1.4, spec.StepUp) ? JsMath.Hypot(at[0] - x, at[1] - z) - radius : 0;
            }
            double worst = 0;
            Engine.Sim.Advance(world, 20, (current, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt);
                foreach (Fighter man in current.Fighters) // js-for-of
                    if (man.Mount == null && man.State == FighterStates.Up) worst = Js.Max(worst, Deep(man.Root[0], man.Root[1], man.Lift ?? 0));
                foreach (Horse horse in current.Horses) // js-for-of
                {
                    if (horse.State != "up") continue;
                    double[] f = { JsMath.Cos(horse.Yaw), -JsMath.Sin(horse.Yaw) };
                    foreach (double s in new[] { 0.36, -0.03, -0.42 }) worst = Js.Max(worst, Deep(horse.At[0] + f[0] * s * horse.Withers, horse.At[1] + f[1] * s * horse.Withers, 0)); // js-for-of
                }
            });
            Assert.That(worst < 0.1, Is.True, "deepest into a wall in 20 s: " + worst.ToString("F3") + " m");
        }

        // ---- test/wings.test.js ----

        /// <summary>wings.test.js:157.</summary>
        [Test]
        public void ARiderStruckOrAnEnemyHorsemanNearReleasesTheWingAtOnce()
        {
            World world = ScenarioWorld(Fresh(), 1);
            var wing = new List<Fighter>();
            foreach (Fighter fighter in world.Fighters) if (fighter.Mount != null) wing.Add(fighter); // js-for-of
            Assert.That(wing.TrueForAll(fighter => fighter.Wing.Held), Is.True);
            wing[0].HitAt[P.Pelvis] = world.Time;
            Engine.Sim.Advance(world, 0.5, (current, dt) => Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt));
            Assert.That(wing[0].Wing.Held, Is.EqualTo(false), "the one struck rides");
        }
    }
}
