// Unity's own: a hand said to hold a weapon is DRAWN on it (Physics/HandsDrawn.cs). For every man there is with a weapon for two hands, as he runs, stops, turns and fights.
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
    public class HandsDrawnTests
    {
        private static Tables T => OrdersTool.T;
        /// <summary>A hand this far from the handle is seen beside it (m): a palm's width.</summary>
        private const double Beside = 0.06;

        private sealed class Held
        {
            internal string Who, Kind, Way;
            internal int Steps, Asked, Both, Off, Longest, Loose, LongestLoose, Changes, Strokes;
            internal double Worst, Stretch;
            internal int Coming;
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
                    LongestLoose = Math.Max(LongestLoose, loose);
                    return;
                }
                loose = 0; Both++;
                double off = From(he, weapon);
                // (On its way to it, or its arm too short for it: drawn beside it with the hand open, HandView.)
                if ((double)RunAsSeenTests.Inner(he, "HandDrawn") < 1) { Coming++; run = 0; return; }
                Worst = Math.Max(Worst, off);
                run = off > Beside ? run + 1 : 0;
                if (run > 0) Off++;
                Longest = Math.Max(Longest, run);
                Stretch = Math.Max(Stretch, Math.Max(Long(he, P.LShoulder, P.LElbow, he.Body.Lengths.UpperArm) + Long(he, P.LElbow, P.LHand, he.Body.Lengths.ForearmToFist), Long(he, P.RShoulder, P.RElbow, he.Body.Lengths.UpperArm) + Long(he, P.RElbow, P.RHand, he.Body.Lengths.ForearmToFist)));
            }

            public override string ToString() => string.Format(CultureInfo.InvariantCulture, "{0,-8} {1,-18} {2,-34} worst {3:0.000} beside {4:0.0}% longest {5:0.00} s; asked {6:0}% held {7:0}% loose longest {8:0.00} s changes {9} strokes {10} stretch {11:0.000}",
                Way, Kind, Who, Worst, 100.0 * Off / Math.Max(1, Both), Longest / 60.0, 100.0 * Asked / Math.Max(1, Steps), 100.0 * Both / Math.Max(1, Asked), LongestLoose / 60.0, Changes, Strokes, Stretch);
        }

        /// <summary>How much longer than its bone the way between two joints is (m).</summary>
        private static double Long(Fighter he, int a, int b, double bone)
        {
            IReadOnlyList<double> j = ((IFighterView)he).Joints;
            double x = j[a * 3] - j[b * 3], y = j[a * 3 + 1] - j[b * 3 + 1], z = j[a * 3 + 2] - j[b * 3 + 2];
            return Math.Max(0, Math.Sqrt(x * x + y * y + z * z) - bone);
        }

        /// <summary>How far his other hand, as drawn, is from the weapon (m): from its line, and past its butt or its point.</summary>
        internal static double From(Fighter he, Weapon weapon)
        {
            IReadOnlyList<double> x = ((IFighterView)he).Joints;
            int m = (weapon.Main == "l" ? P.LHand : P.RHand) * 3, o = (weapon.Main == "l" ? P.RHand : P.LHand) * 3;
            double[] d = weapon.Dir, r = { x[o] - x[m], x[o + 1] - x[m + 1], x[o + 2] - x[m + 2] };
            double along = Math.Max(-Math.Max(weapon.Spec.Spacing ?? 0, weapon.Spec.Handle ?? 0), Math.Min(weapon.Spec.Length ?? 0, r[0] * d[0] + r[1] * d[1] + r[2] * d[2]));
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

        /// <summary>A wound on the arm that is drawn elsewhere goes with the arm; one on his trunk, or on his other arm, stays; his hand does not fly after a weapon he drops, and fallen he is drawn as he lies.</summary>
        [Test]
        public void AWoundGoesWithTheDrawnArm_ADroppedWeaponDoesNot_AndAFallenManIsDrawnAsHeLies()
        {
            World world = Bench.BodyDumpBench.Started("odachi:ronin", 1, out ControlPlay play, out SimHost sim);
            Fighter he = world.Fighters[0];
            double moved = 0;
            void Step() => SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
            while (world.Time < 20 && moved < 0.1 && he.State == "up")
            {
                Step();
                if (!((double)RunAsSeenTests.Inner(he, "HandDrawn") >= 1)) continue;
                IReadOnlyList<double> x = ((IFighterView)he).Joints;
                int e = (he.Weapon.Off == "l" ? P.LElbow : P.RElbow) * 3, h = (he.Weapon.Off == "l" ? P.LHand : P.RHand) * 3;
                double[] mid(IReadOnlyList<double> j) => new[] { (j[e] + j[h]) / 2, (j[e + 1] + j[h + 1]) / 2, (j[e + 2] + j[h + 2]) / 2 };
                double[] was = mid(he.X), drawn = mid(x), placed = HandsDrawn.Place(he, he.Weapon.Off + "Forearm", was);
                moved = Math.Max(moved, Math.Abs(drawn[0] - was[0]) + Math.Abs(drawn[1] - was[1]) + Math.Abs(drawn[2] - was[2]));
                for (int i = 0; i < 3; i++) Assert.That(placed[i], Is.EqualTo(drawn[i]).Within(0.03));
                Assert.That(HandsDrawn.Place(he, "trunk", was), Is.SameAs(was));
                Assert.That(HandsDrawn.Place(he, he.Weapon.Main + "Forearm", was), Is.SameAs(was));
            }
            Assert.That(moved, Is.GreaterThan(0.1), "an arm drawn elsewhere was met");
            Arms.DropWeapon(world, he, "dropped in the test");
            // (He draws another at once; whatever he holds, no hand flies after the one he dropped.)
            int hand = (he.Weapon?.Off == "r" ? P.RHand : P.LHand) * 3, root = (he.Weapon?.Off == "r" ? P.RShoulder : P.LShoulder) * 3;
            double[] last = null;
            for (int i = 0; i < 30 && he.State == "up"; i++)
            {
                IReadOnlyList<double> x = ((IFighterView)he).Joints;
                var now = new[] { x[hand] - x[root], x[hand + 1] - x[root + 1], x[hand + 2] - x[root + 2] };
                if (last != null) Assert.That(Math.Sqrt(Math.Pow(now[0] - last[0], 2) + Math.Pow(now[1] - last[1], 2) + Math.Pow(now[2] - last[2], 2)), Is.LessThan(0.3), "a hand goes no faster than an arm moves it, step " + i);
                last = now;
                Step();
            }
            Balance.Fall(world, he, "put down in the test");
            Step();
            Assert.That(((IFighterView)he).Joints, Is.SameAs(he.X), "fallen, his body's own points");
        }

        /// <summary>
        /// Every preset, unit and style's weapon that two hands hold, over the four ways of running (RunAsSeenTests), and every such preset in a fight with a swordsman and with one of his own
        /// kind: a hand is drawn on the weapon or has let it go. HACS_ONLY, HACS_OUT as there.
        /// </summary>
        [Test]
        public void AHandSaidToHoldTheWeaponIsDrawnOnIt()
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
            List<Held> off = list.Where(h => h.Worst > 0.02 || h.Stretch > 0.03).OrderByDescending(h => h.Worst).ToList(), fights = list.Where(h => h.Way == "fight").ToList();
            double coming = (double)fights.Sum(h => h.Coming) / fights.Sum(h => h.Both);
            TestContext.Out.WriteLine(list.Count + " runs and fights, " + list.Select(h => h.Kind).Distinct().Count() + " weapons; drawn on its weapon, a hand is at most " + list.Max(h => h.Worst).ToString("0.000", CultureInfo.InvariantCulture)
                + " m from it, its arm at most " + list.Max(h => h.Stretch).ToString("0.000", CultureInfo.InvariantCulture) + " m too long; coming to it or out of its reach " + (100 * coming).ToString("0.0", CultureInfo.InvariantCulture) + "% of the time in a fight");
            Assert.That(off, Is.Empty, string.Join("\n", off.Take(40)));
            Assert.That(coming, Is.LessThan(0.1));
        }
    }
}
