using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;
using static Hacs.Sim.Tests.OrdersTool;

namespace Hacs.Sim.Tests
{
    /// <summary>A side with no order and no foe near waits on its line while its general stands, and goes when he does (AiFns.WaitsForLeader).</summary>
    public class WaitForLeaderTests
    {
        private static (World World, SimHost Host, int General) Battle(bool played)
        {
            const string man = "{\"unit\":\"ming.elite.guandao\",\"at\":[";
            string men = string.Join(",", Enumerable.Range(0, 8).Select(i => man + (-50 - 2 * (i / 4)) + "," + (-4.5 + 3 * (i % 4)) + "]}"));
            string battle = "{\"version\":1,\"map\":\"pyongyang\",\"weather\":\"snow\",\"factions\":{\"red\":\"ming\",\"blue\":\"ming\"},\"allies\":{\"red\":[],\"blue\":[]},\"sides\":{\"red\":{\"men\":[" + man + "-56,0],\"leads\":true}," + men
                + "],\"formation\":\"hand\"},\"blue\":{\"men\":[" + man + "-8,0],\"leads\":true}],\"formation\":\"hand\"}},\"lead\":{\"corner\":\"red\",\"index\":0},\"rolls\":0,\"tier\":0.5,\"budgetScale\":1}";
            var data = EraWorlds.HostData.Value;
            var made = GameEntries.Create(GameEntry.Parse("{\"mode\":\"custom\",\"still\":\"blue\",\"battle\":" + battle + "}"), 1, data.Game, data.Modes.Of("custom"), played ? 0 : -1);
            int general = made.PlayerOf(0);
            var host = new SimHost(data.Play.Fresh(), made.World, () => 0, made.Setup.Mode, Data.ParseJson("{" + (played ? "\"player\":" + general + "," : "") + "\"standStill\":\"blue\"}", "test"), null, 600);
            return (made.World, host, general);
        }

        /// <summary>How far each man of red but the general has gone in <paramref name="seconds"/> (m).</summary>
        private static List<double> Gone(World world, SimHost host, int general, double seconds)
        {
            List<Fighter> men = world.Fighters.Where(f => f.Corner == "red" && f.Id != general).ToList();
            List<double[]> from = men.Select(At).ToList();
            for (int t = 0; t < seconds * 60; t++) host.Tick(new HostTick { Dt = 1 / 60.0, Speed = 1, RealNow = t / 60.0, Actions = new List<DataNode>(), View = new PadView { Eye = new double[] { -3, 0 }, At = new double[] { -7, 0 }, Half = 0.6 } });
            return men.Select((f, i) => Apart(At(f), from[i])).ToList();
        }

        [Test]
        public void WithNoOrderAndTheirGeneralStandingTheMenStandOnTheirLine()
        {
            (World world, SimHost host, int general) = Battle(true);
            List<double> gone = Gone(world, host, general, 20);
            Assert.That(gone.Max(), Is.LessThan(0.7), "how far they went: " + string.Join(", ", gone.Select(m => m.ToString("F2"))));
        }

        [Test]
        public void TheyGoWithAGeneralWhoGoes()
        {
            (World world, SimHost host, int general) = Battle(false);
            List<double> gone = Gone(world, host, general, 20);
            Assert.That(gone.Average(), Is.GreaterThan(5), "how far they went: " + string.Join(", ", gone.Select(m => m.ToString("F2"))));
        }

        /// <summary>
        /// The villagers of Sanyuanli, led by a man nobody plays, go for the sepoys, more than half of them within a minute and a half. (He goes no nearer the enemy than his men are; they waited for him, and
        /// thirty-seven of them stood and watched sixteen for five minutes.)
        /// </summary>
        [Test, Timeout(600000)]
        public void ASideWhoseGeneralNobodyPlaysGoesForTheEnemy()
        {
            World world = BodyDumpBench.Started("sanyuanli", 3, out ControlPlay play, out SimHost sim);
            List<Fighter> men = world.Fighters.Where(f => f.Corner == "blue").ToList(), foes = world.Fighters.Where(f => f.Corner == "red").ToList();
            var met = new HashSet<double>();
            for (int step = 0; step < 90 * 60 && met.Count <= men.Count / 2; step++)
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                if (step % 30 == 0) foreach (Fighter man in men) if (man.State == "up" && foes.Any(foe => foe.State != "out" && Apart(At(man), At(foe)) < 4)) met.Add(man.Id);
            }
            Assert.That(met.Count, Is.GreaterThan(men.Count / 2), "villagers who came within 4 m of a sepoy, of " + men.Count + ", by " + world.Time.ToString("F0") + " s");
        }
    }
}
