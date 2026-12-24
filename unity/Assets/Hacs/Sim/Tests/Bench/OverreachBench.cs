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
    /// One man of each kind, alone on a battle's ground (every other man put out but one enemy on foot to walk at): standing, walking and turning,
    /// where his hips and his centre of mass are against the line between his feet, over the reach his balance allows, and which moves first when he
    /// sets off, the foot or the trunk. A measurement, never a check. Run by name: <c>--filter Name~SupportIsMeasured</c>, HACS_SCENES, HACS_SEEDS,
    /// HACS_SECONDS, HACS_MEN (men of each kind tried per seed), HACS_BENCH_OUT.
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class OverreachBench
    {
        [Test, Timeout(7200000)]
        public void SupportIsMeasured()
        {
            string[] scenes = (Environment.GetEnvironmentVariable("HACS_SCENES") ?? "agincourt").Split(',');
            int seeds = int.Parse(Environment.GetEnvironmentVariable("HACS_SEEDS") ?? "2", CultureInfo.InvariantCulture);
            double seconds = double.Parse(Environment.GetEnvironmentVariable("HACS_SECONDS") ?? "40", CultureInfo.InvariantCulture);
            int men = int.Parse(Environment.GetEnvironmentVariable("HACS_MEN") ?? "3", CultureInfo.InvariantCulture);
            string F(double v) => v.ToString("0.000", CultureInfo.InvariantCulture);
            double Q(List<double> v, double q) { if (v.Count == 0) return 0; v.Sort(); return v[Math.Min(v.Count - 1, (int)(q * v.Count))]; }
            var o = new StringBuilder("## one man alone: hips and centre of mass against the line between his feet (share of the reach his balance allows)\n| scene | kind | doing | ground | seconds | of them judged | hips p50 | p90 | p99 | most | mass p50 | p90 | p99 | most | lean m p50 | p90 | hips m/s p90 | sunk m p50 | hips height / leg p01 | p50 |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|\n");
            var tail = new StringBuilder("\n| scene | kind | men | seconds up | fell | why | squats (hips under half a leg) | of them stooping for a weapon | turned deg | turn deg/s p90 | sets off | foot before trunk s p10 | p50 | p90 |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|\n");
            var lines = new StringBuilder("\n### each overreach\n");
            foreach (string scene in scenes)
            {
                World first = BodyDumpBench.Started(scene, 1, out _, out _);
                var kinds = first.Fighters.Where(f => f.Mount == null).Select(f => f.Corner + " " + f.Style).Distinct().ToList();
                foreach (string kind in kinds)
                {
                    var hips = new Dictionary<string, List<double>>(); var mass = new Dictionary<string, List<double>>(); var lean = new Dictionary<string, List<double>>();
                    var speed = new Dictionary<string, List<double>>(); var sunkBy = new Dictionary<string, List<double>>(); var time = new Dictionary<string, double>();
                    var why = new SortedDictionary<string, int>(); var leads = new List<double>(); var high = new Dictionary<string, List<double>>(); var rates = new List<double>(); int squats = 0, stoops = 0; double turned = 0;
                    double up = 0; int tried = 0, fell = 0;
                    for (int seed = 1; seed <= seeds; seed++)
                        for (int pick = 0; pick < men; pick++)
                        {
                            World world = BodyDumpBench.Started(scene, seed, out ControlPlay play, out SimHost sim);
                            var mine = world.Fighters.Where(f => f.Mount == null && f.Corner + " " + f.Style == kind).ToList();
                            if (mine.Count == 0) continue;
                            Fighter man = mine[(int)((pick + 0.5) * mine.Count / men)];
                            Fighter foe = world.Fighters.Where(f => f.Mount == null && f.Corner != man.Corner).OrderBy(f => Math.Abs(f.X[P.Pelvis * 3] - man.X[P.Pelvis * 3])).FirstOrDefault();
                            foreach (Fighter other in world.Fighters) if (other != man && other != foe) other.State = FighterStates.Out;
                            tried++;
                            double dt = 1.0 / 60, stood = 0, lastYaw = man.Yaw, startX = 0, startZ = 0, footAt = -1, trunkAt = -1, since = 0;
                            bool setting = false, low = false;
                            int read = world.Events.Count;
                            double legLength = man.Body.Lengths.Thigh + man.Body.Lengths.Shank;
                            for (int step = 0; step < seconds * 60; step++)
                            {
                                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                                if (read > world.Events.Count) read = 0;
                                for (; read < world.Events.Count; read++)
                                {
                                    SimEvent e = world.Events[read];
                                    if (e.Kind != "fell" || e.Fighter != man.Id) continue;
                                    string reason = e.Effects != null && e.Effects.Count > 0 ? e.Effects[0] : "?";
                                    why[reason] = (why.TryGetValue(reason, out int n) ? n : 0) + 1; fell++;
                                    lines.Append("- ").Append(scene).Append(' ').Append(kind).Append(" seed ").Append(seed).Append(" man ").Append(man.Id).Append(" at ").Append(F(world.Time)).Append(": ").Append(reason)
                                        .Append(", sunk ").Append(F(man.Mired?.Sunk ?? 0)).Append(", blow ").Append(man.Punch != null ? "yes" : "no").Append(", hips m/s ").Append(F(Math.Sqrt(man.V[P.Pelvis * 3] * man.V[P.Pelvis * 3] + man.V[P.Pelvis * 3 + 2] * man.V[P.Pelvis * 3 + 2]))).Append('\n');
                                }
                                if (man.State != FighterStates.Up) { stood = 0; setting = false; lastYaw = man.Yaw; continue; }
                                up += dt;
                                double[] x = man.X;
                                double ax = x[P.LFoot * 3], az = x[P.LFoot * 3 + 2], bx = x[P.RFoot * 3] - ax, bz = x[P.RFoot * 3 + 2] - az, l2 = bx * bx + bz * bz;
                                double Outside(double px, double pz) { double s = l2 > 1e-9 ? Math.Max(0, Math.Min(1, ((px - ax) * bx + (pz - az) * bz) / l2)) : 0; double dx = px - (ax + bx * s), dz = pz - (az + bz * s); return Math.Sqrt(dx * dx + dz * dz); }
                                double mx = 0, mz = 0, m = 0;
                                for (int i = 0; i < P.Count; i++) { double w = man.InvMass[i] > 0 ? 1 / man.InvMass[i] : 0; mx += x[i * 3] * w; mz += x[i * 3 + 2] * w; m += w; }
                                double limit = world.Tables.Config.World.Balance.Reach * legLength * man.Body.Gear.Balance * (man.Mired != null ? man.Mired.Footing : 1);
                                bool planted = man.Feet.L.Lifted != true && man.Feet.R.Lifted != true, judged = planted && !((man.RunPose ?? 0) > 0.3);
                                double vh = Math.Sqrt(man.V[P.Pelvis * 3] * man.V[P.Pelvis * 3] + man.V[P.Pelvis * 3 + 2] * man.V[P.Pelvis * 3 + 2]);
                                double turn = man.Yaw - lastYaw; while (turn > Math.PI) turn -= 2 * Math.PI; while (turn < -Math.PI) turn += 2 * Math.PI; lastYaw = man.Yaw;
                                bool still = vh < 0.15 && planted;
                                double sunk = man.Mired?.Sunk ?? 0;
                                string key = (man.Punch != null ? "striking" : man.Pickup != null ? "stooping for a weapon" : Math.Abs(turn) / dt > 0.6 ? "turning" : still ? "standing" : "walking") + "|" + (sunk > 0.05 ? "mud" : "firm");
                                if (!time.ContainsKey(key)) { time[key] = 0; hips[key] = new List<double>(); mass[key] = new List<double>(); lean[key] = new List<double>(); speed[key] = new List<double>(); sunkBy[key] = new List<double>(); high[key] = new List<double>(); }
                                double tall = (x[P.Pelvis * 3 + 1] - (man.Lift ?? 0)) / legLength;
                                high[key].Add(tall); turned += Math.Abs(turn); if (Math.Abs(turn) / dt > 0.6) rates.Add(Math.Abs(turn) / dt * 180 / Math.PI);
                                if (tall < 0.5 && !low && man.Jump == null && man.Crawling != true && man.Pin == null) { low = true; squats++; if (man.Pickup != null) stoops++; } else if (tall > 0.7) low = false;
                                time[key] += dt; speed[key].Add(vh); sunkBy[key].Add(sunk);
                                lean[key].Add(Math.Sqrt((x[P.Neck * 3] - x[P.Pelvis * 3]) * (x[P.Neck * 3] - x[P.Pelvis * 3]) + (x[P.Neck * 3 + 2] - x[P.Pelvis * 3 + 2]) * (x[P.Neck * 3 + 2] - x[P.Pelvis * 3 + 2])));
                                if (judged) { hips[key].Add(Outside(x[P.Pelvis * 3], x[P.Pelvis * 3 + 2]) / limit); mass[key].Add(Outside(mx / m, mz / m) / limit); }
                                // (Setting off: after a third of a second standing, which goes first, a foot off the ground or the hips 3 cm from where they stood.)
                                if (still && !setting) { stood += dt; if (stood >= 0.3) { startX = x[P.Pelvis * 3]; startZ = x[P.Pelvis * 3 + 2]; } }
                                if (stood >= 0.3 && !still && !setting) { setting = true; footAt = trunkAt = -1; since = 0; }
                                if (setting)
                                {
                                    since += dt;
                                    if (footAt < 0 && !planted) footAt = since;
                                    if (trunkAt < 0 && Math.Sqrt((x[P.Pelvis * 3] - startX) * (x[P.Pelvis * 3] - startX) + (x[P.Pelvis * 3 + 2] - startZ) * (x[P.Pelvis * 3 + 2] - startZ)) > 0.03) trunkAt = since;
                                    if (footAt >= 0 && trunkAt >= 0) { leads.Add(trunkAt - footAt); setting = false; stood = 0; }
                                    else if (since > 1.5) { setting = false; stood = 0; }
                                }
                                else if (!still) stood = 0;
                            }
                        }
                    foreach (string key in time.Keys.OrderBy(k => k))
                    {
                        string[] part = key.Split('|');
                        o.Append("| ").Append(scene).Append(" | ").Append(kind).Append(" | ").Append(part[0]).Append(" | ").Append(part[1]).Append(" | ").Append(F(time[key])).Append(" | ").Append(F(hips[key].Count / 60.0)).Append(" | ")
                            .Append(F(Q(hips[key], 0.5))).Append(" | ").Append(F(Q(hips[key], 0.9))).Append(" | ").Append(F(Q(hips[key], 0.99))).Append(" | ").Append(F(Q(hips[key], 1))).Append(" | ")
                            .Append(F(Q(mass[key], 0.5))).Append(" | ").Append(F(Q(mass[key], 0.9))).Append(" | ").Append(F(Q(mass[key], 0.99))).Append(" | ").Append(F(Q(mass[key], 1))).Append(" | ")
                            .Append(F(Q(lean[key], 0.5))).Append(" | ").Append(F(Q(lean[key], 0.9))).Append(" | ").Append(F(Q(speed[key], 0.9))).Append(" | ").Append(F(Q(sunkBy[key], 0.5))).Append(" | ").Append(F(Q(high[key], 0.01))).Append(" | ").Append(F(Q(high[key], 0.5))).Append(" |\n");
                    }
                    tail.Append("| ").Append(scene).Append(" | ").Append(kind).Append(" | ").Append(tried).Append(" | ").Append(F(up)).Append(" | ").Append(fell).Append(" | ").Append(string.Join(", ", why.Select(p => p.Value + " " + p.Key))).Append(" | ").Append(squats).Append(" | ").Append(stoops).Append(" | ").Append(F(turned * 180 / Math.PI)).Append(" | ").Append(F(Q(rates, 0.9))).Append(" | ")
                        .Append(leads.Count).Append(" | ").Append(F(Q(leads, 0.1))).Append(" | ").Append(F(Q(leads, 0.5))).Append(" | ").Append(F(Q(leads, 0.9))).Append(" |\n");
                }
            }
            o.Append(tail).Append(lines);
            TestContext.Out.WriteLine(o.ToString());
            string file = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (!string.IsNullOrEmpty(file)) File.AppendAllText(file, o.ToString());
        }

        [Test, Timeout(7200000)]
        public void OneFallIsTraced()
        {
            int id = int.Parse(Environment.GetEnvironmentVariable("HACS_MAN") ?? "65"), seed = int.Parse(Environment.GetEnvironmentVariable("HACS_SEEDS") ?? "1");
            double from = double.Parse(Environment.GetEnvironmentVariable("HACS_FROM") ?? "1.6", CultureInfo.InvariantCulture), to = double.Parse(Environment.GetEnvironmentVariable("HACS_SECONDS") ?? "2.1", CultureInfo.InvariantCulture);
            World world = BodyDumpBench.Started(Environment.GetEnvironmentVariable("HACS_SCENES") ?? "agincourt", seed, out ControlPlay play, out SimHost sim);
            Fighter man = world.Fighters.First(f => f.Id == id);
            Fighter foe = world.Fighters.Where(f => f.Mount == null && f.Corner != man.Corner).OrderBy(f => Math.Abs(f.X[P.Pelvis * 3] - man.X[P.Pelvis * 3])).FirstOrDefault();
            foreach (Fighter other in world.Fighters) if (other != man && other != foe) other.State = FighterStates.Out;
            var o = new StringBuilder();
            string[] names = { "head", "neck", "lSh", "rSh", "lEl", "rEl", "lHa", "rHa", "pel", "lHip", "rHip", "lKn", "rKn", "lFt", "rFt" };
            while (world.Time < to)
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                if (world.Time < from) continue;
                o.Append(world.Time.ToString("0.000", CultureInfo.InvariantCulture)).Append(' ').Append(man.State).Append(" yaw ").Append(man.Yaw.ToString("0.00", CultureInfo.InvariantCulture)).Append(" sunk ").Append((man.Mired?.Sunk ?? 0).ToString("0.00", CultureInfo.InvariantCulture))
                    .Append(" lift ").Append(man.Feet.L.Lifted == true ? "L" : "-").Append(man.Feet.R.Lifted == true ? "R" : "-").Append(" floors ").Append((man.Feet.L.Floor ?? 0).ToString("0.00", CultureInfo.InvariantCulture)).Append('/').Append((man.Feet.R.Floor ?? 0).ToString("0.00", CultureInfo.InvariantCulture)).Append(" jump ").Append(man.Jump != null ? man.Jump.Phase : "-").Append(" stam ").Append(man.Stamina.ToString("0.00", CultureInfo.InvariantCulture)).Append(" air ").Append(man.Air == true ? "Y" : "n").Append(" lift ").Append((man.Lift ?? 0).ToString("0.00", CultureInfo.InvariantCulture)).Append(" want ").Append(man.Desired[P.Pelvis][1].ToString("0.00", CultureInfo.InvariantCulture)).Append('/').Append(man.Targets[P.Pelvis][1].ToString("0.00", CultureInfo.InvariantCulture)).Append(" root ").Append(man.Root[0].ToString("0.00", CultureInfo.InvariantCulture)).Append(',').Append(man.Root[1].ToString("0.00", CultureInfo.InvariantCulture)).Append(" kneel ").Append(man.Kneel != null ? "Y" : "n").Append(" low ").Append(man.LowStrike.IsNullish ? "n" : "Y").Append(" pick ").Append(man.Pickup != null ? "Y" : "n").Append(" fin ").Append(man.Finisher != null ? "Y" : "n").Append(" dip ").Append((man.Intent?.Dip ?? 0).ToString("0.00", CultureInfo.InvariantCulture)).Append(" punch ").Append(man.Punch != null ? "Y" : "n").Append(" scale ").Append(man.MotorScale.ToString("0.00", CultureInfo.InvariantCulture)).Append(" |");
                for (int i = 0; i < P.Count; i++)
                {
                    double v = Math.Sqrt(man.V[i * 3] * man.V[i * 3] + man.V[i * 3 + 1] * man.V[i * 3 + 1] + man.V[i * 3 + 2] * man.V[i * 3 + 2]);
                    o.Append(' ').Append(names[i]).Append(' ').Append(man.X[i * 3].ToString("0.00", CultureInfo.InvariantCulture)).Append(',').Append(man.X[i * 3 + 1].ToString("0.00", CultureInfo.InvariantCulture)).Append(',').Append(man.X[i * 3 + 2].ToString("0.00", CultureInfo.InvariantCulture)).Append(v > 1.5 ? "!" + v.ToString("0.0", CultureInfo.InvariantCulture) : "");
                }
                o.Append('\n');
            }
            File.WriteAllText(Environment.GetEnvironmentVariable("HACS_BENCH_OUT"), o.ToString());
        }
    }
}
