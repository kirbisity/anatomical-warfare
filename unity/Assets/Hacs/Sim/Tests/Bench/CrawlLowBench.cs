using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// Whether a creeping man of a battle ever comes under something low (Physics/Roots.cs CrawlUnder), where he goes flat: how many man-seconds are crept in each battle of the menu, and how
    /// many of them with something lower than a standing man over him or close before him. HACS_BATTLES (keys, commas), HACS_SEEDS, HACS_SECONDS, HACS_BENCH_OUT.
    /// </summary>
    [Explicit("a reading")]
    public class CrawlLowBench
    {
        [Test]
        public void HowOftenAreTheyUnderSomethingLow()
        {
            string[] battles = (Environment.GetEnvironmentVariable("HACS_BATTLES") ?? "legion,agincourt,pavia,cerignola,rebellion,sekigahara,wokou,qiJiguang,pyongyang,zeelandia,mohi,hattin").Split(',');
            int seeds = int.Parse(Environment.GetEnvironmentVariable("HACS_SEEDS") ?? "3");
            double seconds = double.Parse(Environment.GetEnvironmentVariable("HACS_SECONDS") ?? "180");
            FieldInfo clear = typeof(Fighter).GetField("CrawlClear", BindingFlags.Instance | BindingFlags.NonPublic), low = typeof(Fighter).GetField("CrawlLow", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(clear, Is.Not.Null);
            var rows = new List<string>();
            var jobs = from battle in battles from seed in Enumerable.Range(1, seeds) select (battle, seed);
            Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = 6 }, job =>
            {
                string row;
                try
                {
                    World world;
                    ControlPlay play;
                    SimHost sim;
                    lock (rows) world = BodyDumpBench.Started(job.battle, job.seed, out play, out sim);
                    double next = 0, crept = 0, under = 0, flat = 0;
                    while (world.Time < seconds)
                    {
                        SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                        if (world.Time < next) continue;
                        next = world.Time + 0.1;
                        foreach (Fighter man in world.Fighters)
                        {
                            if (man.Crawling != true || man.State != "up") continue;
                            crept += 0.1;
                            if ((double)clear.GetValue(man) < 1.7) under += 0.1;
                            if ((double)low.GetValue(man) > 0) flat += 0.1;
                        }
                    }
                    row = job.battle + " " + job.seed + ": terrain " + (world.Arena?.Terrain != null ? "yes" : "no") + ", crept " + crept.ToString("0.0") + " s, under something low " + under.ToString("0.0") + " s, flat " + flat.ToString("0.0") + " s";
                }
                catch (Exception e) { row = job.battle + " " + job.seed + ": " + e.GetType().Name + " " + e.Message.Split('\n')[0]; }
                lock (rows) rows.Add(row);
            });
            rows.Sort(StringComparer.Ordinal);
            foreach (string row in rows) TestContext.Out.WriteLine("low: " + row);
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (path != null) File.WriteAllLines(path, rows);
        }
    }
}
