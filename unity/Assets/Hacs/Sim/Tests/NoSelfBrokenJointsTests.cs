using System;
using System.Collections.Generic;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// A range that a man's own muscles, his pose or his own body push against is a stop, never a wrench (Body/Anatomy.cs): no joint breaks on a man
    /// nothing outside him has loaded. Watched over a battle's opening and a duel: every joint broken belongs to a man who was struck, thrown, held,
    /// trodden on, run into or fallen within the two seconds before.
    /// </summary>
    public class NoSelfBrokenJointsTests
    {
        /// <summary>The joints broken with nothing from outside on the man in the <paramref name="within"/> seconds before: "time man state joint".</summary>
        internal static List<string> BrokenUnloaded(string scene, int seed, double seconds, double within, out int broken)
        {
            World world = BodyDumpBench.Started(scene, seed, out ControlPlay play, out SimHost sim);
            var loaded = new Dictionary<double, double>();
            var injury = new Dictionary<double, double>();
            var found = new List<string>();
            int read = 0;
            broken = 0;
            while (world.Time < seconds && world.Verdict == null)
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                // (An injury is always something's doing from outside him: a blow, a tread, the floor he came down on. Not every one is told
                // as an event that names him (the floor's bruises are not), so a part's injury grown is read off him.)
                foreach (Fighter f in world.Fighters)
                {
                    double sum = 0;
                    if (f.Trauma != null) foreach (KeyValuePair<string, double> part in f.Trauma) sum += part.Value;
                    if (f.TraumaDue != null) foreach (KeyValuePair<string, double> part in f.TraumaDue) sum += part.Value;
                    if (injury.TryGetValue(f.Id, out double had) && sum > had + 1e-9) loaded[f.Id] = world.Time;
                    injury[f.Id] = sum;
                }
                if (read > world.Events.Count) read = 0;
                for (; read < world.Events.Count; read++)
                {
                    SimEvent e = world.Events[read];
                    if (e.Kind != "broken")
                    {
                        // (what names him as the one it was done to: a blow, a throw, a crash, a tread; and his own fall or landing)
                        if (e.Defender != null) loaded[e.Defender.Value] = e.Time;
                        if (e.Fighter != null && (e.Kind == "fell" || e.Kind == "trampled" || e.Kind == "unhorsed" || e.Kind == "impact" || e.Kind == "knockdown")) loaded[e.Fighter.Value] = e.Time;
                        continue;
                    }
                    broken++;
                    Fighter man = null;
                    foreach (Fighter f in world.Fighters) if (f.Id == e.Fighter) { man = f; break; }
                    if (man == null) continue;
                    double last = loaded.TryGetValue(man.Id, out double at) ? at : double.NegativeInfinity;
                    for (int k = 0; k < man.HitAt.Length; k++) last = Math.Max(last, man.HitAt[k]);
                    if (man.TrampledAt != null) last = Math.Max(last, man.TrampledAt.Value);
                    if (man.Clinch != null || man.Mount != null) last = world.Time;
                    foreach (Fighter other in world.Fighters)
                        if (other != man && ((other.Clinch != null && other.Clinch.Target == man.Id) || (other.Pin != null && other.Pin.Target == man.Id))) last = world.Time;
                    if (world.Time - last > within)
                    {
                        // (what was said of him in the five seconds before, for the reader of a failure)
                        string said = "";
                        for (int k = 0; k < read; k++)
                        {
                            SimEvent was = world.Events[k];
                            if (was.Time > world.Time - 5 && (was.Fighter == man.Id || was.Defender == man.Id)) said += " " + was.Kind + "@" + was.Time.ToString("0.00") + (was.Effects != null && was.Effects.Count > 0 ? "(" + string.Join(";", was.Effects) + ")" : "");
                        }
                        found.Add(world.Time.ToString("0.00") + " s man " + man.Id + " " + man.State + " " + e.Joint + (man.Crawling == true ? " crawling" : "") + " [" + said.Trim() + "]");
                    }
                }
            }
            return found;
        }

        private static double[] At(Fighter man, int index) => new[] { man.X[index * 3], man.X[index * 3 + 1], man.X[index * 3 + 2] };
        private static double[] Unit(double[] v) { double n = Math.Sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]); return new[] { v[0] / n, v[1] / n, v[2] / n }; }
        private static double[] Cross(double[] a, double[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
        private static void Set(Fighter man, int index, double[] from, double[] a, double sa, double[] b, double sb)
        {
            for (int k = 0; k < 3; k++) man.X[index * 3 + k] = man.Prev[index * 3 + k] = from[k] + a[k] * sa + b[k] * sb;
        }

        // His right elbow held up and over the line from his shoulder to his hand (a hinge bends down and out), his right thigh held far across his
        // left: each put back there every substep for `seconds`, as a pose or his own body in the way would hold them.
        private static void HeldPastItsRanges(World world, Fighter man, double seconds)
        {
            const double h = 1.0 / 480;
            Lengths L = man.Body.Lengths;
            double[] stood = (double[])man.X.Clone();
            for (int step = 0; step < seconds / h; step++)
            {
                // (the rest of him as he stood: only what is held is out of place)
                Array.Copy(stood, man.X, stood.Length);
                Array.Copy(stood, man.Prev, stood.Length);
                double[] up = Unit(new[] { man.X[P.Neck * 3] - man.X[P.Pelvis * 3], man.X[P.Neck * 3 + 1] - man.X[P.Pelvis * 3 + 1], man.X[P.Neck * 3 + 2] - man.X[P.Pelvis * 3 + 2] });
                double[] left = Unit(new[] { man.X[P.LShoulder * 3] - man.X[P.RShoulder * 3], man.X[P.LShoulder * 3 + 1] - man.X[P.RShoulder * 3 + 1], man.X[P.LShoulder * 3 + 2] - man.X[P.RShoulder * 3 + 2] });
                double[] forward = Cross(up, left);
                double reach = 0.4 * (L.UpperArm + L.ForearmToFist);
                double along = (L.UpperArm * L.UpperArm - L.ForearmToFist * L.ForearmToFist + reach * reach) / (2 * reach), off = Math.Sqrt(L.UpperArm * L.UpperArm - along * along);
                double[] shoulder = At(man, P.RShoulder);
                Set(man, P.RHand, shoulder, forward, reach, up, 0);
                Set(man, P.RElbow, shoulder, forward, along, up, off);
                // (the thigh 2 rad from straight down, towards his left; the shank on along it)
                double[] hip = At(man, P.RHip);
                Set(man, P.RKnee, hip, left, Math.Sin(2) * L.Thigh, up, -Math.Cos(2) * L.Thigh);
                Set(man, P.RFoot, hip, left, Math.Sin(2) * (L.Thigh + L.Shank), up, -Math.Cos(2) * (L.Thigh + L.Shank));
                Solver.SolveJointLimits(world, man, h);
            }
        }

        [Test]
        public void AJointHeldPastItsRangeByNothingOutsideHimIsNotBroken_AndWrenchedAfterABlowItIs()
        {
            World world = BodyDumpBench.Started("mingDangpa:mingEliteInfantry", 1, out _, out _);
            Fighter man = world.Fighters[0];
            for (int k = 0; k < man.HitAt.Length; k++) man.HitAt[k] = double.NegativeInfinity;
            HeldPastItsRanges(world, man, 0.5);
            Assert.That(man.Broken.Contains("rElbow") || man.Broken.Contains("rHip") || man.Broken.Contains("lHip") || man.Broken.Contains("rKnee"), Is.False, "his own pose or body holds a joint against its stop: nothing is wrenched");
            // (the same hold just after a blow on that arm: a wrench, and the elbow gives as it always has; a hip's range breaks nothing)
            man.HitAt[P.RElbow] = world.Time;
            HeldPastItsRanges(world, man, 0.5);
            Assert.That(man.Broken.Contains("rElbow"), Is.True, "an elbow bent far back under a load from outside still breaks");
            Assert.That(man.Broken.Contains("rHip") || man.Broken.Contains("lHip"), Is.False, "a thigh past the hip's range is stopped, not broken");
        }

        [TestCase("agincourt", 1, 60)]
        [TestCase("plate:tosei", 1, 60)]
        public void NoJointBreaksOnAManNothingHasLoaded(string scene, int seed, double seconds)
        {
            List<string> found = BrokenUnloaded(scene, seed, seconds, 2, out _);
            Assert.That(found, Is.Empty, "joints broken with no blow, throw, hold, tread, crash or fall in the 2 s before");
        }

        /// <summary>The same count over whole battles: a measurement, run by name with HACS_SCENES, HACS_SEEDS, HACS_SECONDS.</summary>
        [Test, Explicit("a measurement: run by name"), Timeout(3600000)]
        public void JointsBrokenUnloadedAreCounted()
        {
            string[] scenes = (Environment.GetEnvironmentVariable("HACS_SCENES") ?? "agincourt").Split(',');
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("HACS_SEEDS"), out int n) ? n : 6;
            double seconds = double.TryParse(Environment.GetEnvironmentVariable("HACS_SECONDS"), out double s) ? s : 300;
            _ = BigBattleBench.HostData.Value;
            foreach (string scene in scenes)
            {
                var all = new List<string>[seeds];
                var counts = new int[seeds];
                System.Threading.Tasks.Parallel.For(0, seeds, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 6 }, k => all[k] = BrokenUnloaded(scene, k + 1, seconds, 2, out counts[k]));
                int total = 0, unloaded = 0;
                for (int k = 0; k < seeds; k++) { total += counts[k]; unloaded += all[k].Count; foreach (string line in all[k]) TestContext.Out.WriteLine(scene + " seed " + (k + 1) + ": " + line); }
                TestContext.Out.WriteLine("## " + scene + ": " + total + " joints broken in " + seeds + " seeds to " + seconds + " s, " + unloaded + " with nothing on the man in the 2 s before");
            }
        }
    }
}
