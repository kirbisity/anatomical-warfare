// A probe (Explicit): a man from a stand into a run on flat ground, every step: what jumps, what flips. For the owner's fault "the Bayara glitch when they start running".
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    [Explicit("a measurement: run by name")]
    public class BayaraBench
    {
        private static Tables T => OrdersTool.T;
        private static string F(double v, string f = "0.00") => v.ToString(f, CultureInfo.InvariantCulture);
        private static string V(double[] v) => v == null ? "-" : F(v[0]) + "," + F(v[1]) + "," + F(v[2]);
        private static double D(Fighter m, int a, int b) => Math.Sqrt(Math.Pow(m.X[a * 3] - m.X[b * 3], 2) + Math.Pow(m.X[a * 3 + 1] - m.X[b * 3 + 1], 2) + Math.Pow(m.X[a * 3 + 2] - m.X[b * 3 + 2], 2));

        [Test]
        public void FromAStandIntoARun()
        {
            string asked = Environment.GetEnvironmentVariable("HACS_PRESETS") ?? "bayara,bayaraBow,mingSpear,bannerBow,bannerGuandao";
            var o = new StringBuilder();
            foreach (string preset in asked.Split(','))
                foreach (bool flatOut in Environment.GetEnvironmentVariable("HACS_FLATOUT") == "1" ? new[] { false, true } : new[] { false })
                {
                    string[] parts = preset.Split(':');
                    BodyInputs own = BodyInputsClone.Of(T.Body.Presets[parts[0]]);
                    foreach (string part in parts.Skip(1)) { if (part.StartsWith("style=")) own.Style = part.Substring(6); else if (part.StartsWith("kcal=")) own.Calories = double.Parse(part.Substring(5)); }
                    var solids = new[] { new SolidSpec { Kind = "slab", At = new[] { 0.0, 0 }, Size = new[] { 800.0, 40 }, Top = 0, Bottom = -2, Style = "grass" } };
                    World world = Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = own, Corner = "red" }, new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["mingSpear"]), Corner = "blue" } },
                        WorldContent.Load(T).Given(new WorldOptions { Seed = 1, KitLevel = _ => 0, Arena = new Arena { HalfX = 400, HalfZ = 20, Terrain = Terrain.CreateTerrain(T.Config, solids) } }));
                    Fighter he = world.Fighters[0];
                    Fighters.PlaceFighter(he, 0.5, 0);
                    Fighters.PlaceFighter(world.Fighters[1], -190, 0);
                    double H = (double)he.Body.HeightM;
                    double[] last = null; double lastYaw = 0, lastLean = 0, lastSpeed = 0;
                    string lastFlags = null;
                    var flips = new Dictionary<string, int>();
                    double jumpHips = 0, jumpLean = 0, jumpHand = 0, jumpFoot = 0, jumpSpeed = 0, stretch = 0, jumpYaw = 0, jumpPoint = 0; double tHips = 0, tLean = 0, tHand = 0, tPoint = 0;
                    var rows = new List<string>();
                    int step = 0;
                    Engine.Sim.Advance(world, 8.0, (w, dt) =>
                    {
                        bool go = w.Time > 1.5;
                        if (go) { he.GoTo = new[] { he.Root[0] + 60, 0.0, 0 }; he.Running = true; he.RunMode = flatOut; he.Walking = false; he.Move = 1; he.Strafe = 0; }
                        double v = Math.Sqrt(he.RootVelocity[0] * he.RootVelocity[0] + he.RootVelocity[1] * he.RootVelocity[1]);
                        double lean = Math.Atan2(Math.Sqrt(Math.Pow(he.X[P.Neck * 3] - he.X[P.Pelvis * 3], 2) + Math.Pow(he.X[P.Neck * 3 + 2] - he.X[P.Pelvis * 3 + 2], 2)), he.X[P.Neck * 3 + 1] - he.X[P.Pelvis * 3 + 1]);
                        string flags = he.State + "|arms " + (he.Intent?.WeaponArms != null ? string.Join("", he.Intent.WeaponArms) : "-") + "|two " + (he.Weapon?.TwoHanded == true) + "|held " + (he.Weapon?.Held == true)
                            + "|gaitCarry " + (he.GaitCarry == true) + "|gaitRun " + (he.GaitRun == true) + "|stumble " + (he.StumbleUntil > w.Time) + "|punch " + (he.Punch != null) + "|def " + (he.Defence?.Name) + "|brace " + (he.Brace != null) + "|stepL " + (he.Feet?.L.Step != null) + "|stepR " + (he.Feet?.R.Step != null)
                            + "|roll " + (he.DiveRoll != null) + "|jump " + (he.Jump != null) + "|liftL " + (he.Feet?.L.Lifted == true) + "|liftR " + (he.Feet?.R.Lifted == true) + "|air " + (he.Air == true);
                        if (last != null)
                        {
                            double m;
                            m = Math.Abs(he.X[P.Pelvis * 3 + 1] - last[P.Pelvis * 3 + 1]) / dt; if (m > jumpHips) { jumpHips = m; tHips = w.Time; }
                            m = Math.Abs(lean - lastLean) / dt; if (m > jumpLean) { jumpLean = m; tLean = w.Time; }
                            for (int p = 0; p < 15; p++)
                            {
                                double d = Math.Sqrt(Math.Pow(he.X[p * 3] - last[p * 3], 2) + Math.Pow(he.X[p * 3 + 1] - last[p * 3 + 1], 2) + Math.Pow(he.X[p * 3 + 2] - last[p * 3 + 2], 2)) / dt;
                                if (d > jumpPoint) { jumpPoint = d; tPoint = w.Time + p * 0.0001; }
                                if ((p == P.LHand || p == P.RHand) && d > jumpHand) { jumpHand = d; tHand = w.Time; }
                                if ((p == P.LFoot || p == P.RFoot) && d > jumpFoot) jumpFoot = d;
                            }
                            jumpSpeed = Math.Max(jumpSpeed, Math.Abs(v - lastSpeed) / dt);
                            jumpYaw = Math.Max(jumpYaw, Math.Abs(he.Yaw - lastYaw) / dt);
                            string[] a = flags.Split('|'), b = lastFlags.Split('|');
                            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) { string key = a[i].Split(' ')[0]; flips[key] = (flips.TryGetValue(key, out int n) ? n : 0) + 1; }
                        }
                        Lengths L = he.Body.Lengths;
                        stretch = Math.Max(stretch, Math.Max(Math.Abs(D(he, P.LHip, P.LKnee) / L.Thigh - 1), Math.Max(Math.Abs(D(he, P.RHip, P.RKnee) / L.Thigh - 1), Math.Max(Math.Abs(D(he, P.LShoulder, P.LElbow) / L.UpperArm - 1), Math.Abs(D(he, P.RShoulder, P.RElbow) / L.UpperArm - 1)))));
                        if (step % 6 == 0 && w.Time > 1.0 && w.Time < 6.5)
                            rows.Add("  t " + F(w.Time) + " v " + F(v) + " hips " + F(he.X[P.Pelvis * 3 + 1] / H) + " lean " + F(lean) + " hands apart " + F(D(he, P.LHand, P.RHand) / H) + " lHand y " + F(he.X[P.LHand * 3 + 1] / H) + " rHand y " + F(he.X[P.RHand * 3 + 1] / H)
                                + " feet y " + F(he.X[P.LFoot * 3 + 1]) + "/" + F(he.X[P.RFoot * 3 + 1]) + " runPose " + F(he.RunPose ?? 0) + " wDir " + (he.Weapon?.Dir != null ? F(he.Weapon.Dir[0]) + "," + F(he.Weapon.Dir[1]) + "," + F(he.Weapon.Dir[2]) : "-") + " INTENT lean " + F(he.Intent?.Lean ?? 0) + " dip " + F(he.Intent?.Dip ?? 0) + " twist " + F(he.Intent?.Twist ?? 0) + " crouch " + F(he.Intent?.Stance?.Crouch ?? 0) + " reach " + F(he.Intent?.WeaponReach ?? 0)
                                + " lH " + V(he.Intent?.LHand) + " rH " + V(he.Intent?.RHand) + " bladeDir " + V(he.Intent?.BladeDir) + " DESIRED pelvis " + V(he.Desired?[P.Pelvis]) + " neck " + V(he.Desired?[P.Neck]) + " lH " + V(he.Desired?[P.LHand]) + " rH " + V(he.Desired?[P.RHand]) + " lF " + V(he.Desired?[P.LFoot]) + " rF " + V(he.Desired?[P.RFoot])
                                + " main " + he.Weapon?.Main + " off " + he.Weapon?.Off + " tip " + V(he.Weapon?.Tip) + " " + flags);
                        last = (double[])he.X.Clone(); lastYaw = he.Yaw; lastLean = lean; lastSpeed = v; lastFlags = flags; step++;
                    });
                    o.Append("== " + preset + (flatOut ? " flat out" : " run") + " (" + he.Weapon?.Kind + ", gear " + F(he.Body.GearKg ?? 0, "0.0") + " kg on " + F(he.Body.BodyMassKg ?? 0, "0.0") + "): fastest point " + F(jumpPoint, "0.0") + " m/s at " + F(tPoint, "0.0000") + ", hand " + F(jumpHand, "0.0") + " at " + F(tHand)
                        + ", foot " + F(jumpFoot, "0.0") + ", hips up/down " + F(jumpHips, "0.0") + " at " + F(tHips) + ", trunk " + F(jumpLean, "0.0") + " rad/s at " + F(tLean) + ", yaw " + F(jumpYaw, "0.0") + " rad/s, speed " + F(jumpSpeed, "0.0") + " m/s2, bone stretch " + F(stretch)
                        + "; flips: " + string.Join(" ", flips.OrderBy(k => k.Key).Select(k => k.Key + " " + k.Value)) + (he.State != "up" ? "; ends " + he.State : "") + "\n");
                    foreach (SimEvent e in world.Events) if (e.Fighter == he.Id || e.Kind == "fell" || e.Kind == "land") o.Append("  EVENT t " + F(e.Time) + " " + e.Kind + " man " + e.Fighter + " " + (e.Effects != null ? string.Join("; ", e.Effects) : "") + "\n");
                    foreach (string row in rows) o.Append(row).Append('\n');
                }
            string to = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (to != null) System.IO.File.WriteAllText(to, o.ToString());
            Console.WriteLine(o.ToString());
        }
    }
}
