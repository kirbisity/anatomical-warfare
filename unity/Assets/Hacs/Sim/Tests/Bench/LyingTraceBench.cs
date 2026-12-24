using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// One man of one battle, followed while he is not on his feet: the step at which an arm of his goes over 2 cm into his trunk, the steps before
    /// and after it, which of his parts moved in them and who was by him. A measurement. <c>--filter Name~ASleepersArmIsTraced</c>, HACS_SCENES (one),
    /// HACS_SEEDS (the seed itself), HACS_MAN (his id), HACS_SECONDS, HACS_BENCH_OUT.
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class LyingTraceBench
    {
        private static string F(double v, string f = "0.000") => v.ToString(f, CultureInfo.InvariantCulture);

        [Test, Timeout(7200000)]
        public void ASleepersArmIsTraced()
        {
            string scene = Environment.GetEnvironmentVariable("HACS_SCENES") ?? "agincourt";
            int seed = int.Parse(Environment.GetEnvironmentVariable("HACS_SEEDS") ?? "2", CultureInfo.InvariantCulture);
            int id = int.Parse(Environment.GetEnvironmentVariable("HACS_MAN") ?? "25", CultureInfo.InvariantCulture);
            double most = double.Parse(Environment.GetEnvironmentVariable("HACS_SECONDS") ?? "120", CultureInfo.InvariantCulture);
            World world = BodyDumpBench.Started(scene, seed, out ControlPlay play, out SimHost sim);
            Fighter man = world.Fighters.First(f => f.Id == id);
            var o = new StringBuilder();
            o.Append("## ").Append(scene).Append(" seed ").Append(seed).Append(" man ").Append(id).Append(' ').Append(man.Style).Append(' ').Append(man.Corner).Append('\n');
            var ring = new Queue<string>();
            var x = new double[P.Count * 3];
            Array.Copy(man.X, x, x.Length);
            double depthWas = 0;
            int after = 0, crossings = 0, read = 0;
            string stateWas = man.State;
            bool asleepWas = false;
            double? decided = null;
            string[] names = { "head", "neck", "lSh", "rSh", "lEl", "rEl", "lHa", "rHa", "pel", "lHi", "rHi", "lKn", "rKn", "lFo", "rFo" };
            while (world.Time < most && (decided == null || world.Time < decided + 4))
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                BattleEnd.JudgeBattle(play.Ai, world);
                if (world.Verdict != null && decided == null) decided = world.Time;
                var events = new StringBuilder();
                if (read > world.Events.Count) read = 0;
                for (; read < world.Events.Count; read++)
                {
                    SimEvent e = world.Events[read];
                    string mine = id.ToString(CultureInfo.InvariantCulture);
                    if (string.Format(CultureInfo.InvariantCulture, "{0}", e.Fighter) == mine || string.Format(CultureInfo.InvariantCulture, "{0}", e.Defender) == mine)
                        events.Append(' ').Append(e.Kind).Append(e.Effects != null && e.Effects.Count > 0 ? "(" + e.Effects[0] + ")" : "");
                }
                bool asleep = Solver.Asleep(world.Tables, man);
                double depth = 0;
                int bone = -1;
                double side = 0;
                BodyFault f = default; bool measured = man.State != FighterStates.Up && BodyFaults.Measure(world, man, out f);
                if (measured) { depth = f.ArmInTrunk; bone = f.ArmBone; side = f.ArmSide; }
                // The step's line: what he is, how deep, which of his parts moved and how far (mm), who is by him.
                var line = new StringBuilder();
                line.Append("t=").Append(F(world.Time)).Append(' ').Append(man.State).Append(asleep ? " asleep" : " awake").Append(" still ").Append(F(man.StillFor ?? 0, "0.00")).Append(" detail ").Append(man.Detail)
                    .Append(" arm in trunk mm ").Append(F(depth * 1000, "0")).Append(" bone ").Append(bone).Append(" side ").Append(F(side, "0.0")).Append(" hips y ").Append(F(man.X[P.Pelvis * 3 + 1] - (man.Lift ?? 0), "0.00")).Append("; moved mm:");
                double mostMoved = 0;
                for (int k = 0; k < P.Count; k++)
                {
                    double dx = man.X[k * 3] - x[k * 3], dy = man.X[k * 3 + 1] - x[k * 3 + 1], dz = man.X[k * 3 + 2] - x[k * 3 + 2], d = Math.Sqrt(dx * dx + dy * dy + dz * dz) * 1000;
                    mostMoved = Math.Max(mostMoved, d);
                    if (d >= 0.5) line.Append(' ').Append(names[k]).Append(' ').Append(F(d, "0.0")).Append(dy < -0.0005 ? "v" : dy > 0.0005 ? "^" : "");
                }
                line.Append("; by him:");
                foreach (Fighter other in world.Fighters)
                {
                    if (other == man) continue;
                    double ex = other.X[P.Pelvis * 3] - man.X[P.Pelvis * 3], ez = other.X[P.Pelvis * 3 + 2] - man.X[P.Pelvis * 3 + 2], apart = Math.Sqrt(ex * ex + ez * ez);
                    if (apart > 1.6) continue;
                    double vx = other.V[P.Pelvis * 3], vz = other.V[P.Pelvis * 3 + 2];
                    line.Append(' ').Append(other.Id).Append(' ').Append(other.Style).Append(' ').Append(other.State).Append(other.Mount != null ? " rider" : "").Append(" at ").Append(F(apart, "0.00")).Append(" m, ").Append(F(Math.Sqrt(vx * vx + vz * vz), "0.0")).Append(" m/s, hips y ").Append(F(other.X[P.Pelvis * 3 + 1], "0.00")).Append(';');
                }
                if (events.Length > 0) line.Append(" events:").Append(events);
                bool crossed = measured && depth > 0.02 && depthWas <= 0.02 && stateWas != FighterStates.Up;
                // (Kept: a step in which he woke, slept, changed state, or moved while asleep; and the steps round a crossing.)
                bool notable = asleep != asleepWas || man.State != stateWas || (asleepWas && mostMoved >= 0.5) || events.Length > 0;
                ring.Enqueue((notable ? "* " : "  ") + line);
                while (ring.Count > 14) ring.Dequeue();
                if (crossed && crossings < 4)
                {
                    crossings++;
                    o.Append("\n### the arm goes in at t=").Append(F(world.Time)).Append(" (was ").Append(F(depthWas * 1000, "0")).Append(" mm, now ").Append(F(depth * 1000, "0")).Append(" mm)\n");
                    foreach (string l in ring) o.Append(l).Append('\n');
                    o.Append("his parts now (x y z):");
                    for (int k = 0; k < P.Count; k++) o.Append(' ').Append(names[k]).Append(' ').Append(F(man.X[k * 3], "0.00")).Append(' ').Append(F(man.X[k * 3 + 1] - (man.Lift ?? 0), "0.00")).Append(' ').Append(F(man.X[k * 3 + 2], "0.00")).Append(';');
                    o.Append('\n');
                    ring.Clear();
                    after = 8;
                }
                else if (after > 0)
                {
                    after--;
                    o.Append("+ ").Append(line).Append('\n');
                    ring.Clear();
                }
                Array.Copy(man.X, x, x.Length);
                depthWas = measured ? depth : 0;
                stateWas = man.State;
                asleepWas = asleep;
            }
            o.Append("\ncrossings: ").Append(crossings).Append("; ended at t=").Append(F(world.Time)).Append(", he is ").Append(man.State).Append(", arm in trunk mm ").Append(F(depthWas * 1000, "0")).Append('\n');
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (!string.IsNullOrEmpty(path)) File.AppendAllText(path, o.ToString());
            TestContext.Progress.WriteLine(o.ToString());
        }
    }
}
