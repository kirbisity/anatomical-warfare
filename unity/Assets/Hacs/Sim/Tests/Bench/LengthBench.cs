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
    /// <summary>How long watched battles last, by which rule they end, and when the first men break: a line a fight (a measurement laid beside any hash, not part of the repo).</summary>
    [Explicit("a measurement: run by name")]
    public class LengthBench
    {
        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;

        private static string Fought(string battle, int seed)
        {
            var errors = new List<string>();
            var host = new LiveHost(BigBattleBench.HostData.Value, () => 0, (kind, payload, length) => { if (kind == LivePackets.Error) errors.Add(Encoding.UTF8.GetString(payload, 0, length)); });
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"battle\",\"key\":\"" + battle + "\"},\"seed\":" + seed + ",\"playAs\":-1}");
            lock (BigBattleBench.HostData) host.Receive(LivePackets.Start, start, start.Length);
            if (errors.Count > 0) return battle + "\t" + seed + "\terror " + errors[0];
            SimHost sim = host.Host;
            ControlPlay play = BigBattleBench.HostData.Value.Play.Fresh();
            World world = host.World;
            // (enemy-general's switches by name: no field general, as the owner's build has none; HACS_ROUT_MENDS=on: the three rout mends; a line without them says so)
            bool Set(string name)
            {
                System.Reflection.FieldInfo field = typeof(World).GetField(name); System.Reflection.PropertyInfo property = typeof(World).GetProperty(name);
                if (field != null) field.SetValue(world, true); else if (property != null) property.SetValue(world, true); else return false;
                return true;
            }
            world.RoutTry = Env("HACS_ROUT_TRY", 0);
            string mends = Environment.GetEnvironmentVariable("HACS_ROUT_MENDS") ?? "off"; if (mends == "on") mends = "abc"; if (mends != "off") foreach (string name in new[] { "RoutNoLossWhileOnField", "RoutByShare", "RoutNerveByNearness" }.Where((_, i) => mends.IndexOf("abc"[i]) >= 0)) if (!Set(name)) return battle + "\t" + seed + "\terror no switch " + name;
            var broke = new Dictionary<double, bool>(); var struck = new HashSet<double>(); var unstruck = new HashSet<double>(); int read = 0;
            var first = new Dictionary<string, double>(); var rallied = new Dictionary<string, int>();
            void Once(string key) { if (!first.ContainsKey(key)) first[key] = world.Time; }
            while (world.Time < 900 && world.Verdict == null)
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                BattleEnd.JudgeBattle(play.Ai, world);
                if (read > world.Events.Count) read = 0;
                for (; read < world.Events.Count; read++) { SimEvent e = world.Events[read]; if (e.Harm > 0 && e.Defender.HasValue) struck.Add(e.Defender.Value);
                    if (e.Kind == "rally" && e.Fighter.HasValue) { string side = world.Fighters[(int)e.Fighter.Value].Corner; rallied[side] = (rallied.TryGetValue(side, out int r) ? r : 0) + 1; } }
                foreach (string corner in new[] { "red", "blue" })
                {
                    int flee = 0, lost = 0, down = 0;
                    foreach (Fighter man in world.Fighters)
                    {
                        if (man.Corner != corner) continue;
                        if (man.State == "out") lost++;
                        else if (man.Panicked == true || man.Yielded != null) { flee++; if (!broke.ContainsKey(man.Id)) { broke[man.Id] = !(man.NearestFoe < 3); if (!struck.Contains(man.Id)) unstruck.Add(man.Id); } }
                        else if (man.State != "up") down++;
                    }
                    if (flee > 0) Once(corner + " first breaks");
                    if (flee >= 5) Once(corner + " five broken at once");
                    if (lost > 0) Once(corner + " first out");
                    if (lost >= 10) Once(corner + " ten out");
                }
            }
            string F(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
            string At(string key) => first.TryGetValue(key, out double t) ? F(t) : "-";
            string Side(string corner) => corner + "\tmen " + world.Fighters.Count(m => m.Corner == corner) + "\tout " + world.Fighters.Count(m => m.Corner == corner && m.State == "out")
                + "\tfighting " + world.Fighters.Count(m => m.Corner == corner && AiFns.StillFighting(m)) + "\tfirst out " + At(corner + " first out") + "\tten out " + At(corner + " ten out")
                + "\tbroke " + world.Fighters.Count(m => m.Corner == corner && broke.ContainsKey(m.Id)) + "\tbroke far " + world.Fighters.Count(m => m.Corner == corner && broke.TryGetValue(m.Id, out bool far) && far) + "\tbroke unstruck " + world.Fighters.Count(m => m.Corner == corner && unstruck.Contains(m.Id)) + "\tfirst breaks " + At(corner + " first breaks") + "\tfive broken " + At(corner + " five broken at once") + "\trallied " + (rallied.TryGetValue(corner, out int back) ? back : 0) + "\tfled " + world.Fighters.Count(m => m.Corner == corner && m.Fled == true) + "\tdown " + world.Fighters.Count(m => m.Corner == corner && (m.State == "out" || m.Yielded != null) && m.Fled != true);
            return battle + "\t" + seed + "\tends " + F(world.Time) + "\thow " + (world.Verdict?.How ?? "none") + "\twon " + (world.Verdict == null ? "undecided" : world.Verdict.Winner ?? "draw") + "\tcontact " + (world.ContactAt == null ? "-" : F(world.ContactAt.Value)) + "\t" + Side("red") + "\t" + Side("blue");
        }

        [Test, Timeout(7200000)]
        public void HowLongBattlesLast()
        {
            string[] battles = (Environment.GetEnvironmentVariable("HACS_BATTLES") ?? "agincourt,cerignola").Split(',');
            int seeds = Env("HACS_SEEDS", 12), from = Env("HACS_FROM", 1);
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            _ = BigBattleBench.HostData.Value;
            (string Battle, int Seed)[] jobs = battles.SelectMany(b => Enumerable.Range(from, seeds).Select(s => (b, s))).ToArray();
            var writing = new object();
            Parallel.ForEach(Partitioner.Create(jobs, EnumerablePartitionerOptions.NoBuffering), new ParallelOptions { MaxDegreeOfParallelism = Env("HACS_THREADS", 6) }, job =>
            {
                string line;
                try { line = Fought(job.Battle, job.Seed); }
                catch (Exception e) { line = job.Battle + "\t" + job.Seed + "\terror " + e.GetType().Name + ": " + e.Message.Replace('\n', ' '); }
                lock (writing) if (!string.IsNullOrEmpty(path)) File.AppendAllText(path, line + "\n");
            });
        }
    }
}
