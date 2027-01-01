// Unity's own: a hand said to hold a weapon is on it. For every man there is with a weapon for two hands, as he runs, stops, turns and fights.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class HandOnHaftTests
    {
        private static Tables T => OrdersTool.T;
        /// <summary>A hand this far from the handle is seen beside it (m): a palm's width.</summary>
        private const double Beside = 0.06;

        private sealed class Held
        {
            internal string Who, Kind, Way;
            internal int Steps, Asked, Both, Off, Longest, Loose, LongestLoose, Changes, Strokes;
            internal double Worst, Stretch;
            internal string Why = "", WhyLoose = "";
            private int run, loose;
            private bool? was;
            private object stroke;

            internal void Look(Fighter he)
            {
                Weapon weapon = he.Weapon;
                if (weapon == null || !weapon.Held || he.State != "up" || he.Mount != null) { run = loose = 0; return; }
                Steps++;
                if (he.Punch != null && he.Punch != stroke) Strokes++;
                stroke = he.Punch;
                bool asked = he.Intent?.TwoHanded == true;
                if (asked) Asked++;
                if (was != weapon.TwoHanded) { if (was != null) Changes++; was = weapon.TwoHanded; }
                if (!weapon.TwoHanded)
                {
                    run = 0;
                    loose = asked ? loose + 1 : 0;
                    if (asked) Loose++;
                    if (loose > LongestLoose) WhyLoose = Told(he, weapon);
                    LongestLoose = Math.Max(LongestLoose, loose);
                    return;
                }
                loose = 0; Both++;
                double off = From(he, weapon);
                if (off > Worst) Why = Told(he, weapon);
                Worst = Math.Max(Worst, off);
                run = off > Beside ? run + 1 : 0;
                if (run > 0) Off++;
                Longest = Math.Max(Longest, run);
                Stretch = Math.Max(Stretch, Math.Max(Long(he, P.LShoulder, P.LElbow, he.Body.Lengths.UpperArm) + Long(he, P.LElbow, P.LHand, he.Body.Lengths.ForearmToFist), Long(he, P.RShoulder, P.RElbow, he.Body.Lengths.UpperArm) + Long(he, P.RElbow, P.RHand, he.Body.Lengths.ForearmToFist)));
            }

            public override string ToString() => string.Format(CultureInfo.InvariantCulture, "{0,-8} {1,-18} {2,-34} worst {3:0.000} beside {4:0.0}% longest {5:0.00} s; asked {6:0}% held {7:0}% loose longest {8:0.00} s changes {9} strokes {10} stretch {11:0.000} | {12} | {13}",
                Way, Kind, Who, Worst, 100.0 * Off / Math.Max(1, Both), Longest / 60.0, 100.0 * Asked / Math.Max(1, Steps), 100.0 * Both / Math.Max(1, Asked), LongestLoose / 60.0, Changes, Strokes, Stretch, Why, WhyLoose);
        }

        /// <summary>His hands as they are and as they are asked, about the weapon (along it and off it), for the one who mends it.</summary>
        private static string Told(Fighter he, Weapon weapon)
        {
            int m = (weapon.Main == "l" ? P.LHand : P.RHand) * 3, o = (weapon.Main == "l" ? P.RHand : P.LHand) * 3, sh = (weapon.Main == "l" ? P.RShoulder : P.LShoulder) * 3;
            double[] d = weapon.Dir, r = { he.X[o] - he.X[m], he.X[o + 1] - he.X[m + 1], he.X[o + 2] - he.X[m + 2] };
            double along = r[0] * d[0] + r[1] * d[1] + r[2] * d[2], off = Math.Sqrt(Math.Max(0, r[0] * r[0] + r[1] * r[1] + r[2] * r[2] - along * along));
            double[] ask = weapon.Main == "l" ? he.Intent.RHand : he.Intent.LHand, askMain = weapon.Main == "l" ? he.Intent.LHand : he.Intent.RHand;
            double[] to = ask == null ? null : Fighters.ToWorld(he, ask), toMain = askMain == null ? null : Fighters.ToWorld(he, askMain);
            double[] posed = he.Desired?[o / 3] == null ? null : Fighters.ToWorld(he, he.Desired[o / 3]);
            double far(double[] p, int i) => p == null ? -1 : Math.Sqrt(Math.Pow(p[0] - he.X[i], 2) + Math.Pow(p[1] - he.X[i + 1], 2) + Math.Pow(p[2] - he.X[i + 2], 2));
            return string.Format(CultureInfo.InvariantCulture, "t {0} along {1:0.00} off {2:0.00} place {3:0.00} from ask {4:0.00} from pose {5:0.00} main from ask {6:0.00} ask from shoulder {7:0.00} arm {8:0.00} stroke {9} grip {10} run {11:0.00} rest {12:0.00}",
                he.Id, along, off, WeaponPose.OtherHandAlong(T.Config.World.Grip, he, weapon, along), far(to, o), far(posed, o), far(toMain, m), far(to, sh), he.Body.Lengths.UpperArm + he.Body.Lengths.ForearmToFist,
                Arms.StrokeOf(he, weapon)?.TypeValue, weapon.Gripped, he.RunPose ?? 0, RunAsSeenTests.Inner(he, "Rest"));
        }

        /// <summary>How much longer than its bone the way between two joints is (m).</summary>
        private static double Long(Fighter he, int a, int b, double bone)
        {
            double x = he.X[a * 3] - he.X[b * 3], y = he.X[a * 3 + 1] - he.X[b * 3 + 1], z = he.X[a * 3 + 2] - he.X[b * 3 + 2];
            return Math.Max(0, Math.Sqrt(x * x + y * y + z * z) - bone);
        }

        /// <summary>How far his other hand is from the weapon (m): from its line, and past its butt or, where the head begins, its shaft; on a blade (the half-sword, a ricasso) from its place there.</summary>
        internal static double From(Fighter he, Weapon weapon)
        {
            int m = (weapon.Main == "l" ? P.LHand : P.RHand) * 3, o = (weapon.Main == "l" ? P.RHand : P.LHand) * 3;
            double[] d = weapon.Dir, r = { he.X[o] - he.X[m], he.X[o + 1] - he.X[m + 1], he.X[o + 2] - he.X[m + 2] };
            double along = r[0] * d[0] + r[1] * d[1] + r[2] * d[2], place = WeaponPose.OtherHandAlong(T.Config.World.Grip, he, weapon, along);
            along = Math.Max(Math.Min(place, -(weapon.Spec.Handle ?? 0)), Math.Min(Math.Max(place, 0), along));
            return Math.Sqrt(Math.Pow(r[0] - d[0] * along, 2) + Math.Pow(r[1] - d[1] * along, 2) + Math.Pow(r[2] - d[2] * along, 2));
        }

        private static List<Held> Fought(string red, string blue, int seed)
        {
            World world = Bench.BodyDumpBench.Started(red + ":" + blue, seed, out ControlPlay play, out SimHost sim);
            var two = new List<Held>();
            for (int i = 0; i < 2; i++) two.Add(new Held { Who = i == 0 ? red : blue, Way = "fight", Kind = world.Fighters[i].Weapon?.Kind });
            while (world.Time < 25 && world.Verdict == null)
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                BattleEnd.JudgeBattle(play.Ai, world);
                for (int i = 0; i < 2; i++) two[i].Look(world.Fighters[i]);
            }
            return two;
        }

        /// <summary>
        /// Every preset, unit and style's weapon that two hands hold, over the four ways of running (RunAsSeenTests), and every such preset in a fight with a swordsman and with one of his own
        /// kind: a hand is on the weapon or has let it go. HACS_ONLY, HACS_OUT as there.
        /// </summary>
        [Test]
        public void AHandSaidToHoldTheWeaponIsOnIt()
        {
            string only = Environment.GetEnvironmentVariable("HACS_ONLY"), to = Environment.GetEnvironmentVariable("HACS_OUT");
            bool asked(string who) => string.IsNullOrEmpty(only) || only.Split(',').Any(who.Contains);
            var all = new ConcurrentBag<Held>();
            var few = new ParallelOptions { MaxDegreeOfParallelism = 4 };
            _ = T; _ = EraWorlds.HostData.Value;
            Parallel.ForEach(RunAsSeenTests.Men().Where(man => asked(man.Key)).ToList(), few, man =>
            {
                foreach (string way in new[] { "far", "near", "edge", "turns" })
                {
                    var held = new Held { Who = man.Key, Way = way };
                    if (RunAsSeenTests.Run(man.Key, man.Value, way, he => { held.Kind = he.Weapon?.Kind; held.Look(he); }) == null) break;
                    if (held.Both > 0) all.Add(held);
                }
            });
            Parallel.ForEach(Bench.BigBattleBench.HostData.Value.Game.Roster.Warriors.Select(w => w.Key).Where(asked).ToList(), few, who =>
            {
                foreach (Held held in Fought(who, "ronin", 1).Take(1).Concat(Fought(who, who, 2).Take(1))) if (held.Both > 0) all.Add(held);
            });
            List<Held> list = all.OrderBy(h => h.Who).ThenBy(h => h.Way).ToList();
            if (!string.IsNullOrEmpty(to)) System.IO.File.WriteAllLines(to + ".hands", list.Select(h => h.ToString()));
            // (A hand may be knocked along its weapon or off it for a moment before it lets go or has it again; it may not stay beside it.)
            List<Held> off = list.Where(h => h.Longest > 24 || h.Both > 60 && h.Off > 0.1 * h.Both).OrderByDescending(h => h.Longest).ToList();
            double share = (double)list.Sum(h => h.Off) / list.Sum(h => h.Both);
            TestContext.Out.WriteLine(list.Count + " runs and fights, " + list.Select(h => h.Kind).Distinct().Count() + " weapons, a hand beside its weapon " + (100 * share).ToString("0.0", CultureInfo.InvariantCulture) + "% of the time it is said to hold it, at most " + list.Max(h => h.Worst).ToString("0.000", CultureInfo.InvariantCulture)
                + " m and " + (list.Max(h => h.Longest) / 60.0).ToString("0.00", CultureInfo.InvariantCulture) + " s");
            Assert.That(off, Is.Empty, string.Join("\n", off.Take(40)));
            Assert.That(share, Is.LessThan(0.01));
        }
    }
}
