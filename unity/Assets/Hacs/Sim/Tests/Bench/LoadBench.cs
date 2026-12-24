using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// What a kit's weight costs the same man (the knight's body, a longsword): the power to walk and run in it, a run, a stroke, getting up, a minute's fight, a march. A
    /// measurement, never a check and never a target. Run by name (Name~WhatAKitCostsTheSameMan, Name~AMarchThenAFight); HACS_BENCH_OUT for the file the lines are added to.
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class LoadBench
    {
        private static readonly (string Name, string Kind, double Design)[] Kits =
        {
            ("bare man", "sports", 0), ("Ming regular", "mingBrigandine", 0), ("Ming elite", "mingElite", 0), ("knight c.1390", "knight", 8), ("knight c.1415", "knight", 10), ("knight c.1480", "knight", 0),
            ("tosei samurai", "samuraiTosei", 0), ("ashigaru", "ashigaru", 0),
        };

        private static Tables T => OrdersTool.T;

        private static BodyInputs Man(string kind, double design, bool mounted = false)
        {
            BodyInputs man = BodyInputs.JsWith(BodyInputsClone.Of(T.Body.Presets["knight"]), ("outfit", BodyOutfit.JsLiteral(("kind", kind), ("design", design))), ("skill", (double?)0.6));
            return mounted ? BodyInputs.JsWith(man, ("mounted", (bool?)true)) : man;
        }

        private static World Made(BodyInputs one, BodyInputs other, int seed, double apart)
        {
            var entries = new List<WorldEntry> { new WorldEntry { Inputs = one, Corner = "red" }, new WorldEntry { Inputs = other, Corner = "blue" } };
            World world = Engine.Sim.CreateWorld(T, entries, Hacs.Content.WorldContent.Load(T).Given(new WorldOptions { Seed = (uint)seed, KitLevel = _ => 0, Arena = new Arena { HalfX = 150, HalfZ = 40 } }));
            Fighters.PlaceFighter(world.Fighters[0], -apart / 2, 0);
            Fighters.PlaceFighter(world.Fighters[1], apart / 2, 0);
            return world;
        }

        private static double Watts(Fighter man, double speed)
        {
            man.RootVelocity = new[] { speed, 0.0 };
            double watts = HeatFns.LoadWatts(T.Config, man);
            man.RootVelocity = new[] { 0.0, 0 };
            return watts;
        }

        private static string F(double v, string f = "0.00") => v.ToString(f, CultureInfo.InvariantCulture);

        private static void Out(StringBuilder o)
        {
            Console.WriteLine(o.ToString());
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (!string.IsNullOrEmpty(path)) File.AppendAllText(path, o + "\n");
        }

        // (a stroke at the air before him: the hand's top speed and what it drew)
        private static (double Speed, double Cost, double Seconds) Stroke(BodyInputs inputs)
        {
            World world = Made(inputs, Man("sports", 0), 1, 20);
            Fighter man = world.Fighters[0];
            Engine.Sim.Advance(world, 1);
            string cut = T.Moves.Styles[man.Style].Attacks.Where(a => T.Moves.All[a.Key].Path == "blade" && T.Moves.All[a.Key].Mode != "thrust").OrderByDescending(a => a.Value).First().Key;
            double before = man.Stamina, top = 0, began = world.Time, at = began;
            Assert.That(IntentFns.ThrowPunch(world, man, cut, "head", at: new[] { man.Root[0] + 1.1, 1.5, man.Root[1] }), Is.True, cut);
            double cost = before - man.Stamina;
            int hand = man.Weapon.Main == "l" ? P.LHand : P.RHand;
            while (man.Punch != null && world.Time < began + 4)
            {
                Engine.Sim.Step(world, 1.0 / 60);
                double speed = Math.Sqrt(Enumerable.Range(0, 3).Sum(k => man.V[hand * 3 + k] * man.V[hand * 3 + k]));
                if (speed > top) { top = speed; at = world.Time; }
            }
            return (top, cost, at - began);
        }

        // (standing, told to face what is behind him: till he is within 20 degrees of it)
        private static double Turn(BodyInputs inputs)
        {
            World world = Made(inputs, Man("sports", 0), 1, 40);
            Fighter man = world.Fighters[0];
            Engine.Sim.Advance(world, 0.5);
            double began = world.Time, start = man.Yaw;
            var behind = new[] { man.Root[0] - 10 * Math.Cos(start), 1.0, man.Root[1] + 10 * Math.Sin(start) + 0.2 };
            man.FaceAt = new FaceAt { At = behind, Until = began + 60 };
            while (Math.Cos(man.Yaw - start - Math.PI) < Math.Cos(Math.PI / 9) && world.Time < began + 20) Engine.Sim.Step(world, 1.0 / 60);
            return world.Time - began;
        }

        private static double Rise(BodyInputs inputs)
        {
            World world = Made(inputs, Man("sports", 0), 1, 20);
            Fighter man = world.Fighters[0];
            Engine.Sim.Advance(world, 1);
            Balance.Fall(world, man, "bench");
            double began = world.Time;
            while (man.State != FighterStates.Up && world.Time < began + 60) Engine.Sim.Step(world, 1.0 / 60);
            return world.Time - began;
        }

        private static (double Speed, double Stamina) Run(BodyInputs inputs)
        {
            World world = Made(inputs, Man("sports", 0), 1, 280);
            Fighter man = world.Fighters[0];
            double from = man.Root[0], began = world.Time;
            Engine.Sim.Advance(world, 20, (w, dt) => { man.GoTo = new[] { man.Root[0] + 60, 0.0, 0 }; man.Running = true; man.Move = 1; man.Strafe = 0; });
            return ((man.Root[0] - from) / (world.Time - began), man.Stamina);
        }

        // (what of his bar `metres` at `speed` take, his pace over the ground given him; and how far he goes at it before it is empty)
        private static (double Spent, double Far) Over(BodyInputs inputs, double speed, double metres)
        {
            World world = Made(inputs, Man("sports", 0), 1, 20);
            Fighter man = world.Fighters[0];
            double gone = 0, spent = double.NaN;
            while (man.Stamina > 0.001 && gone < 5000)
            {
                man.RootVelocity = new[] { speed, 0.0 };
                Timers.UpdateTimers(world, man, 0.1);
                gone += speed * 0.1;
                if (double.IsNaN(spent) && gone >= metres) spent = 1 - man.Stamina;
            }
            return (spent, gone);
        }

        private static (double Stamina, double Strokes, double Spent) Minute(string kind, double design)
        {
            var all = new (double, double, double)[24];
            Parallel.For(0, all.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
            {
                World world;
                lock (Kits) world = Made(Man(kind, design), Man(kind, design), i + 1, 5);
                double sum = 0, spent = 0;
                int steps = 0, read = 0, strokes = 0;
                Punch[] was = new Punch[2];
                Engine.Sim.Advance(world, 60, (w, dt) =>
                {
                    Hacs.Sim.AI.Think.ThinkAll(OrdersTool.Ai, w, dt);
                    for (int k = 0; k < 2; k++)
                    {
                        Fighter f = w.Fighters[k];
                        if (f.State == FighterStates.Out) continue;
                        steps++;
                        sum += f.Stamina;
                        if (f.Stamina < 0.2) spent++;
                        if (f.Punch != null && f.Punch != was[k]) strokes++;
                        was[k] = f.Punch;
                    }
                });
                _ = read;
                all[i] = (sum / steps, strokes * 3600.0 / steps, spent / steps);
            });
            return (all.Average(x => x.Item1), all.Average(x => x.Item2), all.Average(x => x.Item3));
        }

        [Test, Timeout(3600000)]
        public void WhatAKitCostsTheSameMan()
        {
            var o = new StringBuilder("| kit | kg | walk 1.3 m/s, W | per kg over his own | run 3 m/s, W | per kg over his own | 20 s run m/s | bar left | 100 m at that pace takes | 100 m at 3.2 m/s takes | empty at 3.2 m/s after, m | stroke m/s | to top s | stroke cost | up again s | turn about s | minute: mean bar | strokes a man | share under 0.2 |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|\n");
            foreach ((string name, string kind, double design) in Kits)
            {
                Fighter man = Made(Man(kind, design), Man("sports", 0), 1, 20).Fighters[0];
                double kg = man.Body.GearKg ?? 0, walk = Watts(man, 1.3), run = Watts(man, 3);
                CfgWorldHeat heat = T.Config.World.Heat;
                (double speed, double left) = Run(Man(kind, design));
                (double stroke, double cost, double seconds) = Stroke(Man(kind, design));
                (double bar, double strokes, double spent) = Minute(kind, design);
                o.Append("| ").Append(name).Append(" | ").Append(F(kg, "0.0")).Append(" | ").Append(F(walk, "0")).Append(" | ").Append(kg > 0 ? F(walk / kg / (heat.Walk * 1.3)) : "-").Append(" | ").Append(F(run, "0")).Append(" | ")
                    .Append(kg > 0 ? F(run / kg / (heat.Run * 3)) : "-").Append(" | ").Append(F(speed)).Append(" | ").Append(F(left)).Append(" | ").Append(F(Over(Man(kind, design), speed, 100).Spent)).Append(" | ").Append(F(Over(Man(kind, design), 3.2, 100).Spent)).Append(" | ").Append(F(Over(Man(kind, design), 3.2, 100).Far, "0")).Append(" | ").Append(F(stroke)).Append(" | ").Append(F(seconds)).Append(" | ").Append(F(cost, "0.000")).Append(" | ")
                    .Append(F(Rise(Man(kind, design)))).Append(" | ").Append(F(Turn(Man(kind, design)))).Append(" | ").Append(F(bar)).Append(" | ").Append(F(strokes, "0.0")).Append(" | ").Append(F(spent)).Append(" |\n");
            }
            Out(o);
        }

        private static readonly (string Name, MarchOrder March, bool Rides)[] Marches =
        {
            ("4 km road", new MarchOrder { Metres = 4000, Pace = 1.3, Ground = 1 }, false),
            ("8 km road", new MarchOrder { Metres = 8000, Pace = 1.3, Ground = 1 }, false),
            ("20 km road", new MarchOrder { Metres = 20000, Pace = 1.3, Ground = 1 }, false),
            ("20 km ridden", new MarchOrder { Metres = 20000, Pace = 1.3, Ground = 1 }, true),
            ("20 km mud, dry", new MarchOrder { Metres = 20000, Pace = 1, Ground = 1.8, Drank = 0 }, false),
            ("20 km road, a night's rest, fed", new MarchOrder { Metres = 20000, Pace = 1.3, Ground = 1, RestHours = 10 }, false),
        };

        /// <summary>
        /// What a march leaves of each kit's man (18 degrees, a road, water to hand unless said), then his fight on foot against his own like come fresh: HACS_SEEDS of them after 20 km.
        /// </summary>
        [Test, Timeout(7200000)]
        public void AMarchThenAFight()
        {
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("HACS_SEEDS"), out int n) ? n : 40;
            var o = new StringBuilder("| kit | march | store left | water lost, % of him | core | bar comes back at | bar at most |\n|---|---|---|---|---|---|---|\n");
            foreach ((string name, string kind, double design) in Kits)
                foreach ((string way, MarchOrder march, bool rides) in Marches)
                {
                    World world = Made(Man(kind, design, rides), Man("sports", 0), 1, 20);
                    Fighter man = world.Fighters[0];
                    Reserves.March(world, man, march);
                    o.Append("| ").Append(name).Append(" | ").Append(way).Append(" | ").Append(F(man.Heat.Stores)).Append(" | ").Append(F(100 * man.Heat.Dry, "0.0")).Append(" | ").Append(F(man.Heat.Core, "0.0")).Append(" | ")
                        .Append(F(HeatFns.HeatRecovery(T.Config, man) / man.Heat.Kit.Breath)).Append(" | ").Append(F(Reserves.BarOf(man))).Append(" |\n");
                }
            o.Append("\n| kit | came | won, of " + seeds + " | lost | neither in 120 s |\n|---|---|---|---|---|\n");
            foreach ((string name, string kind, double design) in Kits)
                foreach ((string way, MarchOrder march) in new[] { ("fresh", null), ("20 km road", Marches[2].March), ("20 km mud, dry", Marches[4].March) })
                {
                    var end = new int[seeds];
                    Parallel.For(0, seeds, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
                    {
                        World world;
                        lock (Kits) world = Made(Man(kind, design), Man(kind, design), i + 1, 5);
                        if (march != null) Reserves.March(world, world.Fighters[0], march);
                        for (int k = 0; k < 120 * 60 && world.Fighters.TrueForAll(f => f.State != FighterStates.Out); k++)
                        {
                            Hacs.Sim.AI.Think.ThinkAll(OrdersTool.Ai, world, 1.0 / 60);
                            Engine.Sim.Step(world, 1.0 / 60);
                        }
                        bool out0 = world.Fighters[0].State == FighterStates.Out, out1 = world.Fighters[1].State == FighterStates.Out;
                        end[i] = out0 == out1 ? 0 : out1 ? 1 : -1;
                    });
                    o.Append("| ").Append(name).Append(" | ").Append(way).Append(" | ").Append(end.Count(x => x > 0)).Append(" | ").Append(end.Count(x => x < 0)).Append(" | ").Append(end.Count(x => x == 0)).Append(" |\n");
                }
            Out(o);
        }
    }
}
