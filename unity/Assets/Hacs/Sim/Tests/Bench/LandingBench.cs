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
    /// One man falling many ways: pushed over eight ways at three speeds, standing in his guard, alone (the other man put out). For each fall, how fast
    /// each hand, each elbow, his hips and his head first met the floor, the fastest any hand went on the way down, and what broke. A measurement,
    /// never a check. Run by name: <c>--filter Name~FallsAreMeasured</c>, HACS_SCENES (duels; the first man falls), HACS_BENCH_OUT.
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class LandingBench
    {
        [Test, Timeout(3600000)]
        public void FallsAreMeasured()
        {
            string[] scenes = (Environment.GetEnvironmentVariable("HACS_SCENES") ?? "boxer:muayThai,plate:tosei,mingDangpa:mingEliteInfantry,archer:footBow,halberdier:naginata").Split(',');
            double[] speeds = { 1, 2.5, 4 };
            int[] parts = { P.LHand, P.RHand, P.LElbow, P.RElbow, P.Pelvis, P.Head };
            string[] names = { "hand", "hand", "elbow", "elbow", "hips", "head" };
            string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
            var o = new StringBuilder("## falls: a man pushed over 8 ways at 1, 2.5 and 4 m/s\n| scene | falls | hand meets floor m/s p50 | p90 | most | hand's top speed falling p50 | p90 | most | elbow meets p50 | p90 | hips meet p50 | head meets p50 | p90 | joints broken | impacts |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|\n");
            foreach (string scene in scenes)
            {
                var met = new Dictionary<string, List<double>> { ["hand"] = new List<double>(), ["elbow"] = new List<double>(), ["hips"] = new List<double>(), ["head"] = new List<double>() };
                var top = new List<double>();
                var broke = new SortedDictionary<string, int>();
                int falls = 0, impacts = 0;
                foreach (double speed in speeds)
                    for (int way = 0; way < 8; way++)
                    {
                        World world = BodyDumpBench.Started(scene, 1, out ControlPlay play, out SimHost sim);
                        Fighter man = world.Fighters[0];
                        for (int k = 1; k < world.Fighters.Count; k++) world.Fighters[k].State = FighterStates.Out;
                        for (int step = 0; step < 30; step++) SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                        double angle = way * Math.PI / 4, px = Math.Cos(angle) * speed, pz = Math.Sin(angle) * speed;
                        const double h = 1.0 / 480;
                        for (int i = 0; i < P.Count; i++)
                        {
                            // (pushed at the shoulders more than at the feet: he goes over)
                            double share = Math.Min(1, Math.Max(0, man.X[i * 3 + 1] / man.X[P.Neck * 3 + 1]));
                            man.V[i * 3] += px * share; man.V[i * 3 + 2] += pz * share;
                            man.Prev[i * 3] -= px * share * h; man.Prev[i * 3 + 2] -= pz * share * h;
                        }
                        Balance.Fall(world, man, "pushed over");
                        falls++;
                        var seen = new bool[parts.Length];
                        var was = new double[parts.Length];
                        double fastest = 0;
                        int read = world.Events.Count;
                        for (int step = 0; step < 180; step++)
                        {
                            SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                            for (int q = 0; q < parts.Length; q++)
                            {
                                int at = parts[q] * 3;
                                double v = Math.Sqrt(man.V[at] * man.V[at] + man.V[at + 1] * man.V[at + 1] + man.V[at + 2] * man.V[at + 2]);
                                if (q < 2 && !seen[q] && v > fastest) fastest = v;
                                if (!seen[q] && man.X[at + 1] - man.Radius[parts[q]] < 0.02) { seen[q] = true; met[names[q]].Add(Math.Max(v, was[q])); }
                                was[q] = v;
                            }
                            if (read > world.Events.Count) read = 0;
                            for (; read < world.Events.Count; read++)
                            {
                                SimEvent e = world.Events[read];
                                if (e.Kind == "broken" && e.Fighter == man.Id) broke[e.Joint.Substring(1)] = (broke.TryGetValue(e.Joint.Substring(1), out int n) ? n : 0) + 1;
                                if (e.Kind == "impact" && e.Fighter == man.Id) impacts++;
                            }
                        }
                        top.Add(fastest);
                    }
                double Q(List<double> v, double q) { if (v.Count == 0) return 0; v.Sort(); return v[Math.Min(v.Count - 1, (int)(q * v.Count))]; }
                o.Append("| ").Append(scene).Append(" | ").Append(falls).Append(" | ").Append(F(Q(met["hand"], 0.5))).Append(" | ").Append(F(Q(met["hand"], 0.9))).Append(" | ").Append(F(Q(met["hand"], 1))).Append(" | ")
                    .Append(F(Q(top, 0.5))).Append(" | ").Append(F(Q(top, 0.9))).Append(" | ").Append(F(Q(top, 1))).Append(" | ").Append(F(Q(met["elbow"], 0.5))).Append(" | ").Append(F(Q(met["elbow"], 0.9))).Append(" | ")
                    .Append(F(Q(met["hips"], 0.5))).Append(" | ").Append(F(Q(met["head"], 0.5))).Append(" | ").Append(F(Q(met["head"], 0.9))).Append(" | ")
                    .Append(broke.Count == 0 ? "none" : string.Join(", ", broke.Select(b => b.Value + " " + b.Key))).Append(" | ").Append(impacts).Append(" |\n");
            }
            TestContext.Out.WriteLine(o.ToString());
            string file = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (!string.IsNullOrEmpty(file)) File.AppendAllText(file, o.ToString());
        }
    }
}
