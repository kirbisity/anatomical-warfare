using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Hacs.Content;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;
using static Hacs.Sim.Tests.OrdersTool;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// What an order to fall back costs a step: 250 French on Agincourt's field with its woods and mud, 250 English 20 m before them who stand; the French stand, fall back, or fall back with a wall across
    /// their way. Of 12 s after the first two: the mean, the 99th in a hundred and the longest step (ms), three rounds of each, the cases in turn; and the garbage collections in them. To HACS_BENCH_OUT.
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class FallBackCostBench
    {
        private static World Field(bool wall, out Fighter leader)
        {
            const int side = 250;
            CastSides cast = Levels.BattleOf("agincourt").Cast(Rng.Seeded(1));
            BodyInputs[] foot = cast["red"].Where(inputs => inputs.Mounted != true).Take(24).ToArray();
            var entries = new List<WorldEntry>();
            for (int i = 0; i < 2 * side; i++) entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(foot[i % foot.Length]), Corner = i < side ? "red" : "blue" });
            Arena field = Levels.ArenaOf(Levels.BattleOf("agincourt"));
            var works = new Works { Soft = field.Works.Soft, Stakes = field.Works.Stakes, Walls = new List<WorksWall>(field.Works.Walls) };
            if (wall) works.Walls.Add(new WorksWall { Points = new List<double[]> { new[] { -44.0, -5 }, new[] { -44.0, 5 } }, Height = 3, Kind = "wood" });
            World world = Engine.Sim.CreateWorld(OrdersTool.T, entries, WorldContent.Load(OrdersTool.T).Given(new WorldOptions { Seed = 1, Arena = new Arena { HalfX = field.HalfX, HalfZ = field.HalfZ, Works = works } }));
            for (int i = 0; i < side; i++)
            {
                double z = (i % 18 - 8.5) * 1.0, deep = i / 18 * 1.1;
                Engine.Sim.PlaceFighter(world.Fighters[i], -22 - deep, z);
                Engine.Sim.PlaceFighter(world.Fighters[side + i], -2 + deep, z);
            }
            leader = world.Fighters[0];
            AiFns.KeepLeaders(Ai, world);
            return world;
        }

        private static string Case(bool ordered, bool wall)
        {
            World world = Field(wall, out Fighter leader);
            var stand = new OrderedSet<double> { leader.Id };
            for (int i = 250; i < 500; i++) stand.Add(world.Fighters[i].Id);
            void Step() => Engine.Sim.Advance(world, 1 / 60.0, (current, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt, stand);
                foreach (Fighter still in current.Fighters) if (stand.Contains(still.Id)) { still.Move = 0; still.Strafe = 0; }
            });
            for (int i = 0; i < 60; i++) Step();
            if (ordered) CommandFns.GiveOrder(Ai, world, leader, "fallback", new double[] { 1, 0 });
            for (int i = 0; i < 60; i++) Step();
            GC.Collect();
            int collected = GC.CollectionCount(0);
            var took = new List<double>();
            var watch = new Stopwatch();
            for (int i = 0; i < 720; i++)
            {
                watch.Restart();
                Step();
                took.Add(watch.Elapsed.TotalMilliseconds);
            }
            took.Sort();
            string F(double x) => x.ToString("0.00", CultureInfo.InvariantCulture);
            return "mean " + F(took.Average()) + "\tp99 " + F(took[(int)(0.99 * took.Count)]) + "\tlongest " + F(took[took.Count - 1]) + "\tsecond " + F(took[took.Count - 2]) + "\tcollections " + (GC.CollectionCount(0) - collected);
        }

        [Test, Timeout(3600000)]
        public void WhatFallingBackCosts()
        {
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            Case(true, true);   // (the compiler's own first round)
            for (int round = 1; round <= 3; round++)
                foreach ((string name, bool ordered, bool wall) in new[] { ("stand", false, false), ("fall back", true, false), ("stand, wall", false, true), ("fall back, wall", true, true) })
                {
                    string line = name.PadRight(16) + "\tround " + round + "\t" + Case(ordered, wall);
                    if (string.IsNullOrEmpty(path)) TestContext.Out.WriteLine(line); else File.AppendAllText(path, line + "\n");
                }
        }
    }
}
