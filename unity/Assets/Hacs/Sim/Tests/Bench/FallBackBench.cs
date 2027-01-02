using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;
using static Hacs.Sim.Tests.OrdersTool;

namespace Hacs.Sim.Tests
{
    /// <summary>What an order to fall back does (HACS_SEEDS fights in each of HACS_BATTLES): 45 s of it from the fifth second, then an advance; how far the men got, and who stands after 150 s. No computer general gives this order, so a battle left to itself says nothing of it.</summary>
    [Explicit("a measurement: run by name")]
    public class FallBackBench
    {
        [Test, Timeout(7200000)]
        public void WhatFallingBackDoes()
        {
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("HACS_SEEDS"), out int n) ? n : 10;
            foreach (string battle in (Environment.GetEnvironmentVariable("HACS_BATTLES") ?? "wokou,legion,agincourt").Split(','))
                for (int seed = 1; seed <= seeds; seed++)
                {
                    (World world, Fighter player, List<Fighter> men) = OrderBattle(battle, seed);
                    player.Player = true;
                    double[] At(Fighter man) => new[] { man.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 2] };
                    int Up(string corner) => world.Fighters.Count(man => man.Corner == corner && man.State != "out" && man.Fled != true);
                    RunOrders(world, player, 5);
                    List<Fighter> foot = men.Where(man => man.Mount == null && man.State == "up").ToList();
                    Dictionary<Fighter, double[]> from = foot.ToDictionary(man => man, At);
                    int red = Up("red"), blue = Up("blue");
                    Command back = CommandFns.GiveOrder(Ai, world, player, "fallback");
                    RunOrders(world, player, 45);
                    double[] way = back?.Heading ?? new double[] { 0, 0 };
                    List<double> went = foot.Where(man => man.State == "up").Select(man => (from[man][0] - At(man)[0]) * way[0] + (from[man][1] - At(man)[1]) * way[1]).OrderBy(x => x).ToList();
                    string told = world.Refused?.Why ?? "-";
                    int redThen = Up("red"), blueThen = Up("blue");
                    if (player.State != "out") CommandFns.GiveOrder(Ai, world, player, "advance");
                    RunOrders(world, player, 100);
                    double Share(double share) => went.Count == 0 ? double.NaN : went[(int)(share * (went.Count - 1))];
                    TestContext.Out.WriteLine("back: " + battle + " " + seed + " | went (tenth, half, nine tenths) " + Share(0.1).ToString("0.0") + " " + Share(0.5).ToString("0.0") + " " + Share(0.9).ToString("0.0") + " m, the order "
                        + (back?.Offset == null ? "none" : Math.Sqrt(back.Offset[0] * back.Offset[0] + back.Offset[1] * back.Offset[1]).ToString("0.0")) + " m, told " + told + " | men " + red + ":" + blue + " at 5 s, " + redThen + ":" + blueThen + " at 50 s, "
                        + Up("red") + ":" + Up("blue") + " at 150 s, " + (player.State == "out" ? "the general down" : "the general up"));
                }
        }
    }
}
