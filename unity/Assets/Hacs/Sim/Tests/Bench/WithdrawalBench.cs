using System;
using System.Collections.Generic;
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
    /// What the order to fall back is worth to a line under attack: sixteen French men-at-arms, as many English of the same arms 3 m before them; from the tenth second the French are ordered back, or
    /// fight on without an order (HACS_SEEDS fights of each, 10). How long the middle man of those still on their feet needs to come 20 m away, 120 s at most, and how many each side has lost by then;
    /// of the fights without the order, the losses at the same moment. A line a fight to HACS_BENCH_OUT.
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class WithdrawalBench
    {
        private const double Away = 20, Most = 120, Begins = 10;

        private static World Lines(int seed, int men, out Fighter leader)
        {
            CastSides cast = Levels.BattleOf("agincourt").Cast(Rng.Seeded((uint)seed));
            var entries = new List<WorldEntry>();
            foreach (BodyInputs inputs in cast["red"]) if (inputs.Mounted != true && entries.Count <= men) entries.Add(new WorldEntry { Inputs = inputs, Corner = "red" });
            foreach (WorldEntry red in entries.GetRange(1, men)) entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(red.Inputs), Corner = "blue" });
            World world = Engine.Sim.CreateWorld(OrdersTool.T, entries, WorldContent.Load(OrdersTool.T).Given(new WorldOptions { Seed = Js.ToUint32(seed), Arena = new Arena { HalfX = 90, HalfZ = 40 } }));
            leader = world.Fighters[0];
            // (Where a man who leads them would stand: behind the middle of his line.)
            Engine.Sim.PlaceFighter(leader, -9, 0);
            for (int i = 0; i < men; i++)
            {
                double z = (i / 2 - (men / 2 - 1) / 2.0) * 1.4, deep = i % 2 * 1.3;
                Engine.Sim.PlaceFighter(world.Fighters[1 + i], -1.5 - deep, z);
                Engine.Sim.PlaceFighter(world.Fighters[1 + men + i], 1.5 + deep, z);
            }
            return world;
        }

        /// <summary>One fight: when its middle man was `Away` back (NaN: not within `Most`), and the losses of both sides second by second.</summary>
        private static (double Came, List<int[]> Lost, double Back, string Order) Fought(int seed, bool ordered)
        {
            const int men = 16;
            World world = Lines(seed, men, out Fighter leader);
            bool Fights(Fighter man) => man.State != "out" && man.Fled != true && man.Panicked != true && man.Crawling != true && man.Yielded == null;
            int Lost(int from) => world.Fighters.GetRange(from, men).Count(man => !Fights(man));
            double Middle(IEnumerable<double> of) { double[] sorted = of.OrderBy(x => x).ToArray(); return sorted.Length == 0 ? double.NaN : sorted[sorted.Length / 2]; }
            RunOrders(world, leader, Begins);
            Dictionary<Fighter, double[]> stood = world.Fighters.GetRange(1, men).ToDictionary(man => man, At);
            if (ordered) CommandFns.GiveOrder(Ai, world, leader, "fallback", new double[] { 1, 0 });
            var lost = new List<int[]> { new[] { Lost(1), Lost(1 + men) } };
            double came = double.NaN, back = 0;
            for (int second = 1; second <= Most && double.IsNaN(came); second++)
            {
                RunOrders(world, leader, 1);
                lost.Add(new[] { Lost(1), Lost(1 + men) });
                back = Middle(stood.Keys.Where(Fights).Select(man => Apart(stood[man], At(man))));
                if (double.IsNaN(back)) break;
                if (back >= Away) came = second;
            }
            // (How many of those still fighting have an enemy within 4 m; and how far of the way went straight back.)
            Fighter[] left = stood.Keys.Where(Fights).ToArray();
            int pressed = left.Count(man => world.Fighters.GetRange(1 + men, men).Any(foe => foe.State == "up" && Apart(At(foe), At(man)) < 4));
            string end = CommandFns.StandingOrder(world, "red") + ", straight back " + Middle(left.Select(man => stood[man][0] - At(man)[0])).ToString("0.0", CultureInfo.InvariantCulture) + ", pressed " + pressed + " of " + left.Length;
            return (came, lost, back, end);
        }

        [Test, Timeout(7200000)]
        public void WhatFallingBackUnderAttackIsWorth()
        {
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("HACS_SEEDS"), out int n) && n > 0 ? n : 10;
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            string F(double x) => x.ToString("0.0", CultureInfo.InvariantCulture);
            for (int seed = 1; seed <= seeds; seed++)
            {
                (double came, List<int[]> lost, double back, string order) = Fought(seed, true);
                (_, List<int[]> stayed, _, _) = Fought(seed, false);
                int at = lost.Count - 1, same = Math.Min(at, stayed.Count - 1);
                string line = "seed=" + seed + "\tcame20m=" + (double.IsNaN(came) ? "no" : F(came)) + "\tafter=" + at + "\tback=" + F(back) + "\torder=" + order + "\tlost before " + lost[0][0] + ":" + lost[0][1]
                    + "\tlost ordered back " + lost[at][0] + ":" + lost[at][1] + "\tlost fighting on " + stayed[same][0] + ":" + stayed[same][1] + " (after " + same + " s)";
                if (string.IsNullOrEmpty(path)) TestContext.Out.WriteLine(line); else File.AppendAllText(path, line + "\n");
            }
        }
    }
}
