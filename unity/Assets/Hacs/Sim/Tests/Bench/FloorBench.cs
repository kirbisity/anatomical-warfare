// What becomes of a man on the floor in a duel (by name; HACS_SCENES, HACS_SEEDS, HACS_THREADS, HACS_BENCH_OUT).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    [Explicit("a measurement: run by name")]
    public class FloorBench
    {
        private static string F(double v, string f = "0.00") => double.IsNaN(v) ? "-" : v.ToString(f, CultureInfo.InvariantCulture);

        /// <summary>
        /// What becomes of a man on the floor in a duel: each time he goes down, what the other makes of it (the knee on him, the dagger, the blows from standing) and how it ends. One row a fall in the file beside.
        /// </summary>
        [Test, Timeout(7200000)]
        public void WhatTheFloorDecides()
        {
            string[] scenes = (Environment.GetEnvironmentVariable("HACS_SCENES") ?? "plate:plate").Split(',');
            int seeds = int.Parse(Environment.GetEnvironmentVariable("HACS_SEEDS") ?? "20"), threads = int.Parse(Environment.GetEnvironmentVariable("HACS_THREADS") ?? "4");
            _ = BigBattleBench.HostData.Value;
            var rows = new List<string>[scenes.Length * seeds];
            System.Threading.Tasks.Parallel.For(0, rows.Length, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = threads }, j => rows[j] = Falls(scenes[j / seeds], j % seeds + 1));
            File.WriteAllLines(Environment.GetEnvironmentVariable("HACS_BENCH_OUT"), new[] { "scene\tseed\tman\tat\tfor\tended\tstamina\tfoe stamina\tfoe stood off m\ttold" }.Concat(rows.SelectMany(r => r)));
        }

        private static List<string> Falls(string scene, int seed)
        {
            World world = BodyDumpBench.Started(scene, seed, out ControlPlay play, out SimHost sim);
            var rows = new List<string>();
            var told = new List<string>[] { null, null };
            var at = new double[2]; var wind = new double[2]; var foeWind = new double[2]; var near = new double[2];
            int read = 0;
            void End(int m, string how)
            {
                rows.Add(string.Join("\t", scene, seed, m, F(at[m]), F(world.Time - at[m]), how, F(wind[m]), F(foeWind[m]), F(near[m]), string.Join(" | ", told[m])));
                told[m] = null;
            }
            while (world.Time < 90 && world.Verdict == null)
            {
                Hacs.Game.SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                Hacs.Game.BattleEnd.JudgeBattle(play.Ai, world);
                for (int m = 0; m < 2; m++)
                {
                    Fighter man = world.Fighters[m], foe = world.Fighters[1 - m];
                    bool floor = man.State == "down" || man.State == "rising" && man.DiveRoll == null || man.State == "out";
                    if (told[m] == null && floor && man.State != "out")
                    {
                        told[m] = new List<string>(); at[m] = world.Time; wind[m] = man.Stamina; foeWind[m] = foe.Stamina; near[m] = 99;
                        for (int i = world.Events.Count - 1; i >= 0 && world.Events[i].Time > world.Time - 0.5; i--) if (world.Events[i].Fighter == m || world.Events[i].Defender == m) { told[m].Add("by " + world.Events[i].Kind + " " + world.Events[i].Punch); break; }
                    }
                    if (told[m] != null) near[m] = Math.Min(near[m], JsMath.Hypot(man.X[P.Pelvis * 3] - foe.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 2] - foe.X[P.Pelvis * 3 + 2]));
                }
                for (; read < world.Events.Count; read++)
                {
                    SimEvent e = world.Events[read];
                    for (int m = 0; m < 2; m++)
                        if (told[m] != null && (e.Defender == m || e.Fighter == m || e.Attacker == m) && e.Kind != "strategy" && e.Kind != "focus" && e.Kind != "clash")
                            told[m].Add(F(e.Time - at[m], "0.0") + " " + (e.Attacker == m ? "HE " : "") + e.Kind + " " + e.Punch + " " + (e.Target.Kind == JsKind.String ? e.Target.Text : "") + " " + (e.Effects == null ? "" : string.Join("; ", e.Effects)));
                }
                for (int m = 0; m < 2; m++)
                {
                    Fighter man = world.Fighters[m];
                    if (told[m] == null) continue;
                    if (man.State == "out") End(m, "dead");
                    else if (man.State == "up") End(m, man.Yielded != null ? "yielded" : man.Crawling == true ? "crawls" : "up");
                }
            }
            for (int m = 0; m < 2; m++) if (told[m] != null) End(m, "time");
            // The whole fight's, by kind and blow.
            rows.Add(string.Join("\t", scene, seed, "all", "0", F(world.Time), "fight", F(world.Fighters[0].Stamina), F(world.Fighters[1].Stamina), "0",
                string.Join(" | ", world.Events.GroupBy(e => e.Kind + " " + e.Punch).Select(g => g.Count() + " " + g.Key))));
            return rows;
        }
    }
}
