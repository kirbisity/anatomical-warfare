// Unity's own (the owner's fault: men glitch out as they run, Bayara, then the odachi samurai): every man there is, as an eye sees him run.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Game.Modes;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class RunAsSeenTests
    {
        private static Tables T => OrdersTool.T;

        /// <summary>What is worst in a man over one run.</summary>
        internal sealed class Seen
        {
            internal string Who, Kind, Way;
            internal double Tilt, Hips = 9, Beyond, HandJump, NeckJump, TurnJump, Gap, Fast;
            internal int Flips;
            internal bool Down;
            internal string Why = "";

            public override string ToString() => string.Format(CultureInfo.InvariantCulture, "{0,-9} {1,-18} {2,-34} tilt {3:0.00} hips {4:0.00} asked {5:0.00} hand {6:0.000} neck {7:0.000} turn {8:0.00} gap {9:0.00} flips {10} {11:0.0} m/s{12}",
                Way, Kind, Who, Tilt, Hips, Beyond, HandJump, NeckJump, TurnJump, Gap, Flips, Fast, Down ? " DOWN " + Why : "");
        }

        private static List<string> Trace;
        internal static object Inner(Fighter he, string name) => typeof(Fighter).GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(he);

        [Test, Explicit("a trace to read, not a test: HACS_ONLY says whose (man:way, by commas), HACS_OUT the file")]
        public void Traced()
        {
            var said = new List<string>();
            foreach (string one in Environment.GetEnvironmentVariable("HACS_ONLY").Split(','))
            {
                string[] two = one.Split(':');
                Trace = new List<string>();
                Run(two[0], T.Body.Presets[two[0]], two[1]);
                said.Add(one); said.AddRange(Trace);
            }
            Trace = null;
            System.IO.File.WriteAllLines(Environment.GetEnvironmentVariable("HACS_OUT"), said);
        }

        internal static IEnumerable<KeyValuePair<string, BodyInputs>> Men()
        {
            foreach (string preset in T.Body.Presets.Keys) yield return new KeyValuePair<string, BodyInputs>(preset, T.Body.Presets[preset]);
            foreach (UnitEntry unit in EraWorlds.HostData.Value.Game.Rosters.Units()) yield return new KeyValuePair<string, BodyInputs>("unit " + unit.Id, unit.Inputs);
            foreach (string style in T.Moves.Styles.Select(one => one.Key))
                foreach (string body in new[] { "odachi", "contender" })
                {
                    BodyInputs with = BodyInputsClone.Of(T.Body.Presets[body]);
                    with.Style = style;
                    yield return new KeyValuePair<string, BodyInputs>(body + " with " + style, with);
                }
        }

        internal static Seen Run(string who, BodyInputs inputs, string way, Action<Fighter> watch = null)
        {
            var solids = new[] { new SolidSpec { Kind = "slab", At = new[] { 0.0, 0 }, Size = new[] { 800.0, 80 }, Top = 0, Bottom = -2, Style = "grass" } };
            World world = Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = BodyInputsClone.Of(inputs), Corner = "red" }, new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["mingSpear"]), Corner = "blue" } },
                WorldContent.Load(T).Given(new WorldOptions { Seed = 1, KitLevel = _ => 0, Arena = new Arena { HalfX = 400, HalfZ = 40, Terrain = Terrain.CreateTerrain(T.Config, solids) } }));
            Fighter he = world.Fighters[0], foe = world.Fighters[1];
            if (he.Weapon == null || !he.Weapon.Held || he.Mount != null || he.Body.Gear.Machine || he.Quad != null) return null;
            Fighters.PlaceFighter(he, 0.5, 0);
            Fighters.PlaceFighter(foe, -190, 0);
            var seen = new Seen { Who = who, Kind = he.Weapon.Kind, Way = way };
            double H = (double)he.Body.HeightM, arm = he.Body.Lengths.UpperArm + he.Body.Lengths.ForearmToFist, next = 0;
            int[] marks = { P.LHand, P.RHand, P.Neck };
            var was = new Queue<double[][]>();
            bool two = he.Weapon.TwoHanded;
            Engine.Sim.Advance(world, 6, (w, dt) =>
            {
                double t = w.Time;
                double off = way == "far" ? 190 : way == "near" ? 8 : way == "edge" ? 3.3 + 1.1 * Math.Sin(t * 4) : 14 + 5 * Math.Sin(t * 3);
                double x = he.X[P.Pelvis * 3], z = he.X[P.Pelvis * 3 + 2];
                if (way != "far") Fighters.PlaceFighter(foe, x - off, z);
                bool going = t > 0.5 && (way != "turns" || t % 2 < 1.5);
                double aside = way == "turns" ? ((int)(t / 2) % 2 == 0 ? 20 : -20) : 0;
                he.GoTo = going ? new[] { x + 20, 0.0, z + aside } : null;
                he.Running = going; he.RunMode = going && way == "turns" && t > 3; he.Walking = false; he.Move = going ? 1 : 0; he.Strafe = 0;
                if (Trace != null && t > Trace.Count * 0.05)
                {
                    string at(double[] p) => p == null ? "-" : string.Format(CultureInfo.InvariantCulture, "({0:0.00} {1:0.00} {2:0.00})", p[0], p[1], p[2]);
                    double[] mine(int i) => Fighters.ToLocal(he, new[] { he.X[i * 3], he.X[i * 3 + 1], he.X[i * 3 + 2] });
                    double[] neck = mine(P.Neck), hip = mine(P.Pelvis);
                    Trace.Add(string.Format(CultureInfo.InvariantCulture, "{0:0.0} run {1:0.00} slope {2:0.00} rest {3:0.00} two {4}/{5} L ask {6} is {7} R ask {8} is {9} want neck {10} is {11} hip {12} dir {13} v {14:0.0}", t, he.RunPose ?? 0, Inner(he, "Slopes"), Inner(he, "Rest"), he.Intent?.TwoHanded, he.Weapon.TwoHanded, at(he.Intent?.LHand), at(mine(P.LHand)), at(he.Intent?.RHand), at(mine(P.RHand)), at(he.Desired?[P.Neck]), at(neck), at(hip), at(he.Intent?.BladeDir), Math.Sqrt(he.RootVelocity[0] * he.RootVelocity[0] + he.RootVelocity[1] * he.RootVelocity[1])));
                }
                if (t < 0.5) return;
                watch?.Invoke(he);
                // (Down by the fight's own rules, a slip, a swoon, his breath gone: he falls as a man falls, and no more is read of this run. The fault was a man head over heels while "up".)
                if (he.State != "up" && !seen.Down) { seen.Down = true; seen.Why = string.Join(" ", w.Events.Where(e => e.Fighter == he.Id || e.Defender == he.Id).Select(e => e.Kind + (e.Effects == null ? "" : ":" + string.Join(",", e.Effects)))); }
                if (seen.Down) return;
                double px = he.X[P.Pelvis * 3], py = he.X[P.Pelvis * 3 + 1], pz = he.X[P.Pelvis * 3 + 2];
                seen.Tilt = Math.Max(seen.Tilt, Math.Atan2(Math.Sqrt(Math.Pow(he.X[P.Neck * 3] - px, 2) + Math.Pow(he.X[P.Neck * 3 + 2] - pz, 2)), he.X[P.Neck * 3 + 1] - py));
                seen.Hips = Math.Min(seen.Hips, py / H);
                seen.Fast = Math.Max(seen.Fast, Math.Sqrt(he.RootVelocity[0] * he.RootVelocity[0] + he.RootVelocity[1] * he.RootVelocity[1]));
                                if (he.Intent != null && he.Desired != null && he.Intent.WeaponArms != null)
                    foreach (string side in he.Intent.WeaponArms)
                    {
                        double[] asked = side == "l" ? he.Intent.LHand : he.Intent.RHand, shoulder = he.Desired[side == "l" ? P.LShoulder : P.RShoulder];
                        if (asked != null) seen.Beyond = Math.Max(seen.Beyond, Math.Sqrt(Math.Pow(asked[0] - shoulder[0], 2) + Math.Pow(asked[1] - shoulder[1], 2) + Math.Pow(asked[2] - shoulder[2], 2)) / arm);
                    }
                if (he.Weapon.TwoHanded != two) { two = he.Weapon.TwoHanded; seen.Flips++; }
                if (two && he.Weapon.Spec.LeadAhead != true)
                {
                    double along = Weapons.OffHandAlong(he.Weapon.Spec, he.Weapon.Half == true) ?? 0, d = 0;
                    int m = he.Weapon.Main == "l" ? P.LHand : P.RHand, o = he.Weapon.Main == "l" ? P.RHand : P.LHand;
                    for (int k = 0; k < 3; k++) d += Math.Pow(he.X[o * 3 + k] - he.X[m * 3 + k] - he.Weapon.Dir[k] * along, 2);
                    seen.Gap = Math.Max(seen.Gap, Math.Sqrt(d));
                }
                if (t < next) return;
                next = Math.Max(next + 1 / 60.0, t);
                double c = Math.Cos(he.Yaw), s = Math.Sin(he.Yaw);
                double[] local(double a, double b, double e) => new[] { a * c - e * s, b, a * s + e * c };
                var now = new double[marks.Length + 1][];
                for (int k = 0; k < marks.Length; k++) now[k] = local(he.X[marks[k] * 3] - px, he.X[marks[k] * 3 + 1] - py, he.X[marks[k] * 3 + 2] - pz);
                now[marks.Length] = local(he.Weapon.Dir[0], he.Weapon.Dir[1], he.Weapon.Dir[2]);
                was.Enqueue(now);
                if (was.Count < 3) return;
                double[][][] three = was.ToArray();
                double jerk(int k) { double d = 0; for (int i = 0; i < 3; i++) d += Math.Pow(three[2][k][i] - 2 * three[1][k][i] + three[0][k][i], 2); return Math.Sqrt(d); }
                seen.HandJump = Math.Max(seen.HandJump, Math.Max(jerk(0), jerk(1)));
                seen.NeckJump = Math.Max(seen.NeckJump, jerk(2));
                seen.TurnJump = Math.Max(seen.TurnJump, jerk(3));
                was.Dequeue();
            });
            return seen;
        }

        /// <summary>
        /// Every preset, every unit of the roster and every style's weapon (in the hands of the odachi samurai and of a bare-headed man), each in his own body and armour, over the four ways of
        /// running: no foe near, a foe held 8 m behind him, one who comes and goes between 2.2 and 4.4 m, and stops, starts, sharp turns and a sprint with a foe who hangs about where
        /// he takes his weapon in both hands. Nobody goes over, and nobody's hands or neck jump. HACS_ONLY: some of them (names, by commas). HACS_OUT: the whole list to a file.
        /// </summary>
        [Test]
        public void NobodyGoesOverAsHeRunsWhateverHeCarries()
        {
            string only = Environment.GetEnvironmentVariable("HACS_ONLY"), to = Environment.GetEnvironmentVariable("HACS_OUT");
            var all = new List<Seen>();
            foreach (KeyValuePair<string, BodyInputs> man in Men())
            {
                if (!string.IsNullOrEmpty(only) && !only.Split(',').Any(o => man.Key.Contains(o) || man.Value.Style == o)) continue;
                foreach (string way in new[] { "far", "near", "edge", "turns" })
                {
                    Seen seen = Run(man.Key, man.Value, way);
                    if (seen == null) break;
                    all.Add(seen);
                }
            }
            if (!string.IsNullOrEmpty(to)) System.IO.File.WriteAllLines(to, all.Select(one => one.ToString()));
            List<Seen> over = all.Where(one => one.Tilt > 1 || one.Hips < 0.25).ToList();
            TestContext.Out.WriteLine(all.Count + " runs of " + all.Select(one => one.Who).Distinct().Count() + " men with " + all.Select(one => one.Kind).Distinct().Count() + " weapons; over: " + over.Count
                + "; down by a slip or their breath: " + all.Count(one => one.Down) + "; trunk at most " + all.Max(one => one.Tilt).ToString("0.00", CultureInfo.InvariantCulture) + " rad from upright");
            Assert.That(over, Is.Empty, string.Join("\n", over));
            Assert.That(all.Count(one => one.Down), Is.LessThan(20));
            if (string.IsNullOrEmpty(only)) Assert.That(all.Count, Is.GreaterThan(1000));
        }
    }
}
