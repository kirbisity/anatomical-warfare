using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Hacs.Content;
using Hacs.Game.Control;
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
    /// The man played, knocked down with one enemy or three on their feet about him: how often he is up again, after how long, what is struck at him meanwhile, how often he dies there. Once with a hand
    /// that does nothing, once with one that holds his guard and rolls away (the step out) a quarter of a second after an enemy comes at him. HACS_SEEDS (20); a line a setting to HACS_BENCH_OUT.
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class RisingBench
    {
        private sealed class Got { public bool Up, Out; public double After = double.NaN, Rolled; public int Struck, Warded, Tries; }

        private static BodyInputs Kit(string kit)
        {
            if (kit != "plate") return BodyInputsClone.Of(T.Body.Presets[kit]);
            CastSides cast = Levels.BattleOf("agincourt").Cast(Rng.Seeded(1));
            foreach (BodyInputs inputs in cast["red"]) if (inputs.Mounted != true) return BodyInputsClone.Of(inputs);
            return null;
        }

        private static Got Down(string kit, int foes, bool looksToHimself, int seed)
        {
            var entries = new List<WorldEntry> { new WorldEntry { Inputs = Kit(kit), Corner = "red" } };
            for (int i = 0; i < foes; i++) entries.Add(new WorldEntry { Inputs = Kit(kit), Corner = "blue" });
            // (A comrade far off: he is not the last of his side, whom the source has held down.)
            entries.Add(new WorldEntry { Inputs = Kit(kit), Corner = "red" });
            World world = Engine.Sim.CreateWorld(T, entries, WorldContent.Load(T).Given(new WorldOptions { Seed = Js.ToUint32(seed), Arena = new Arena { HalfX = 40, HalfZ = 40 } }));
            ControlPlay play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai).Fresh();
            Fighter me = world.Fighters[0], far = world.Fighters[foes + 1];
            me.Player = true;
            Engine.Sim.PlaceFighter(me, 0, 0);
            Engine.Sim.PlaceFighter(far, -35, 35);
            for (int i = 0; i < foes; i++) Engine.Sim.PlaceFighter(world.Fighters[i + 1], 1.7 * Math.Cos((i + 1) / 2 * (i % 2 == 0 ? 1.3 : -1.3)), 1.7 * Math.Sin((i + 1) / 2 * (i % 2 == 0 ? 1.3 : -1.3)));
            var orders = new ControlOrders();
            var got = new Got();
            var stand = new OrderedSet<double> { 0, far.Id };
            double[] lay = null;
            double pressed = 0;
            int read = 0;
            void Step(double seconds) => Engine.Sim.Advance(world, seconds, (w, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, w, dt, stand);
                if (looksToHimself && me.State != "up")
                {
                    orders.Guard = true;
                    // (A person's: he sees someone begin to come down on him or strike, and presses a quarter of a second after.)
                    bool coming = w.Fighters.Any(f => f.Corner != me.Corner && f.State == "up" && (f.Punch?.Target == me.Id || f.Finisher?.Target == me.Id || !f.LowStrike.IsNullish));
                    if (!coming) pressed = w.Time;
                    else if (w.Time - pressed > 0.25) { pressed = w.Time + 0.5; orders.StepOut = true; }
                }
                ControlFns.DirectFighter(play, w, me, orders, dt);
                if (read > w.Events.Count) read = 0;
                for (; read < w.Events.Count; read++)
                {
                    SimEvent e = w.Events[read];
                    if (lay == null || e.Defender != 0 || e.Attacker == null) continue;
                    if (e.Kind == "landed") got.Struck++;
                    else if (e.Kind == "blocked" || e.Kind == "deflect") got.Warded++;
                }
            });
            Step(0.1);
            // (What came before the fall is not counted: nobody has struck yet in a tenth of a second.)
            Balance.Fall(world, me, "knocked down");
            lay = At(me);
            double from = world.Time;
            string was = me.State;
            while (world.Time - from < 60 && me.State != "out" && me.State != "up")
            {
                Step(0.05);
                if (was == "down" && me.State == "rising") got.Tries++;
                was = me.State;
            }
            got.Up = me.State == "up" && me.Crawling != true;
            got.Out = me.State == "out";
            got.After = world.Time - from;
            got.Rolled = Apart(At(me), lay);
            return got;
        }

        [Test, Timeout(3600000)]
        public void HowAKnockedDownPlayerFares()
        {
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("HACS_SEEDS"), out int n) ? n : 20;
            var settings = (from kit in new[] { "plate", "samurai", "mingSpear" } from foes in new[] { 0, 1, 3 } from hand in new[] { false, true } select (kit, foes, hand)).ToArray();
            var lines = new string[settings.Length];
            Parallel.For(0, settings.Length, new ParallelOptions { MaxDegreeOfParallelism = 1 }, i =>
            {
                (string kit, int foes, bool hand) = settings[i];
                Got[] all = Enumerable.Range(1, seeds).Select(seed => Down(kit, foes, hand, seed)).ToArray();
                double[] took = all.Where(g => g.Up).Select(g => g.After).OrderBy(t => t).ToArray();
                string F(double x) => x.ToString("0.0", CultureInfo.InvariantCulture);
                lines[i] = kit + "\tfoes " + foes + "\t" + (hand ? "wards and rolls" : "does nothing") + "\tup " + all.Count(g => g.Up) + "/" + seeds + "\tout " + all.Count(g => g.Out) + "\tmedian s " + (took.Length == 0 ? "-" : F(took[took.Length / 2]))
                    + "\tlongest " + (took.Length == 0 ? "-" : F(took[took.Length - 1])) + "\tstruck " + F(all.Average(g => g.Struck)) + "\twarded " + F(all.Average(g => g.Warded)) + "\ttries " + F(all.Average(g => g.Tries)) + "\tmoved m " + F(all.Average(g => g.Rolled));
            });
            string text = string.Join("\n", lines) + "\n", path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            TestContext.Out.WriteLine(text);
            if (!string.IsNullOrEmpty(path)) File.WriteAllText(path, text);
        }
    }
}
