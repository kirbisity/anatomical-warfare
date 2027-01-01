using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// How watched battles end (Game/BattleEnd.cs): each of HACS_BATTLES (comma-separated level keys) for HACS_SEEDS seeds from HACS_FROM, run to its verdict; a line a
    /// fight to HACS_BENCH_OUT: who won, how, when, the men still fighting on each side, the longest quiet. HACS_NO_STANDSTILL: the old naming, for the comparison.
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class VerdictBench
    {
        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;

        private static string Fought(string battle, int seed)
        {
            var errors = new List<string>();
            var host = new LiveHost(BigBattleBench.HostData.Value, () => 0, (kind, payload, length) => { if (kind == LivePackets.Error) errors.Add(Encoding.UTF8.GetString(payload, 0, length)); });
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"battle\",\"key\":\"" + battle + "\"},\"seed\":" + seed + ",\"playAs\":-1}");
            lock (BigBattleBench.HostData) host.Receive(LivePackets.Start, start, start.Length);
            if (errors.Count > 0) return "battle=" + battle + "\tseed=" + seed + "\terror=" + errors[0];
            SimHost sim = host.Host;
            ControlPlay play = BigBattleBench.HostData.Value.Play.Fresh();
            World world = host.World;
            world.NoStandstill = Environment.GetEnvironmentVariable("HACS_NO_STANDSTILL") != null;
            int read = 0;
            double last = 0, quiet = 0;
            while (world.Time < 900 && world.Verdict == null)
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                BattleEnd.JudgeBattle(play.Ai, world);
                if (read > world.Events.Count) read = 0;
                for (; read < world.Events.Count; read++)
                {
                    SimEvent e = world.Events[read];
                    if (e.Kind == "loosed" || e.Kind == "shot" || e.Kind == "thrown" || (e.Harm > 0 && e.Attacker >= 0 && e.Defender >= 0))
                    {
                        quiet = Math.Max(quiet, world.Time - last);
                        last = world.Time;
                    }
                }
            }
            string F(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
            int Fighting(string corner) => world.Fighters.Count(man => man.Corner == corner && AiFns.StillFighting(man));
            return "battle=" + battle + "\tseed=" + seed + "\twon=" + (world.Verdict == null ? "undecided" : world.Verdict.Winner ?? "draw") + "\thow=" + (world.Verdict?.How ?? "none")
                + "\tends=" + F(world.Time) + "\tcontact=" + (world.ContactAt == null ? "-1" : F(world.ContactAt.Value)) + "\tred still fighting=" + Fighting("red") + "\tblue still fighting=" + Fighting("blue")
                + "\tlongest quiet=" + F(quiet) + "\theld ground=" + (world.HeldGround ?? "none") + "\tstandstill would be at=" + (world.StandWouldAt == null ? "-1" : F(world.StandWouldAt.Value));
        }

        [Test]
        public void HowBattlesEnd()
        {
            string[] battles = (Environment.GetEnvironmentVariable("HACS_BATTLES") ?? "agincourt,cerignola").Split(',');
            int seeds = Env("HACS_SEEDS", 8), from = Env("HACS_FROM", 1);
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            (string Battle, int Seed)[] jobs = battles.SelectMany(b => Enumerable.Range(from, seeds).Select(s => (b, s))).ToArray();
            var writing = new object();
            Parallel.ForEach(Partitioner.Create(jobs, EnumerablePartitionerOptions.NoBuffering), new ParallelOptions { MaxDegreeOfParallelism = Env("HACS_THREADS", 3) }, job =>
            {
                string line;
                try { line = Fought(job.Battle, job.Seed); }
                catch (Exception e) { line = "battle=" + job.Battle + "\tseed=" + job.Seed + "\terror=" + e.GetType().Name + ": " + e.Message.Replace('\n', ' '); }
                lock (writing)
                {
                    TestContext.Progress.WriteLine(line);
                    if (!string.IsNullOrEmpty(path)) File.AppendAllText(path, line + "\n");
                }
            });
        }
    }
}
