// A blade is in a man no deeper than the wound its blow told (Weapon.WoundDepth): an edge stopped at that depth in the part it cut, a point
// kept in him through the place it went in at and drawn back out no faster than the hands draw it (Contacts.HoldPoint, Lodge.DrawSpeed).
// Read off real duels.
using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public sealed class WoundHeldTests
    {
        private static readonly string[] Duels = { "plate:tosei", "ronin:ronin", "mingEliteSpear:mingEliteSpear" };

        private sealed class Read
        {
            public long In, Deeper;
            public int Points, Blows;
            public double MostOver, FastestDraw;
        }

        private sealed class Wound { public Fighter By, On; public Weapon Weapon; public string Part; public double Depth, At; public bool Was; }

        private static Read Fought()
        {
            var read = new Read();
            foreach (string duel in Duels)
            {
                for (int seed = 1; seed <= 8; seed++)
                {
                    World world = BodyDumpBench.Started(duel, seed, out ControlPlay play, out SimHost sim);
                    var open = new List<Wound>();
                    var sunk = new Dictionary<Weapon, (double At, double Sunk, double Mark)>();
                    var prev = new double[world.Fighters.Count][];
                    int at = 0;
                    while (world.Time < 45 && world.Verdict == null)
                    {
                        double before = world.Time;
                        SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                        BattleEnd.JudgeBattle(play.Ai, world);
                        if (at > world.Events.Count) at = 0;
                        for (; at < world.Events.Count; at++)
                        {
                            SimEvent e = world.Events[at];
                            if (e.Kind != "landed" || e.Haft == true || !e.Attacker.HasValue || !e.Defender.HasValue) continue;
                            Fighter by = world.Fighters.FirstOrDefault(f => f.Id == e.Attacker.Value), on = world.Fighters.FirstOrDefault(f => f.Id == e.Defender.Value);
                            Weapon weapon = by == null ? null : e.Off == true ? by.OffWeapon : by.Weapon;
                            if (weapon == null || on == null || weapon.WoundIn != on.Id || double.IsPositiveInfinity(weapon.WoundDepth)) continue;
                            read.Blows++;
                            if (weapon.WoundThrust) read.Points++;
                            open.RemoveAll(w => w.Weapon == weapon);
                            open.Add(new Wound { By = by, On = on, Weapon = weapon, Part = weapon.WoundPart, Depth = weapon.WoundDepth, At = world.Time });
                        }
                        for (int i = open.Count - 1; i >= 0; i--)
                        {
                            Wound w = open[i];
                            double now = WoundBench.DepthIn(world, w.By, w.Weapon, w.On, w.Part);
                            bool inside = now > 0.005;
                            if (inside)
                            {
                                w.Was = true;
                                read.In++;
                                if (now - w.Depth > 0.03) read.Deeper++;
                            }
                            if (double.IsNaN(now) || (w.Was && !inside) || world.Time - w.At > 2 || (!w.Was && world.Time - w.At > 0.25)) open.RemoveAt(i);
                        }
                        // (A point in him: never further past where it went in than the wound is deep, and back no faster than it is drawn,
                        // but for what the part itself goes from it: `gone`, at most the faster of its two ends' way this step.)
                        foreach (Fighter man in world.Fighters)
                        {
                            Arms.HeldPair(man, out Weapon first, out Weapon second);
                            for (int k = 0; k < 2; k++)
                            {
                                Weapon weapon = k == 0 ? first : second;
                                if (weapon == null) continue;
                                bool held = weapon.WoundThrust && weapon.WoundIn >= 0 && weapon.WoundRef >= 0 && world.Time - weapon.WoundTime < 0.02;
                                if (!held) { sunk.Remove(weapon); continue; }
                                read.MostOver = Math.Max(read.MostOver, weapon.WoundSunk - weapon.WoundDepth);
                                Fighter on = world.Fighters.FirstOrDefault(f => f.Id == weapon.WoundIn);
                                int index = world.Fighters.IndexOf(on);
                                double gone = 0;
                                if (index >= 0 && prev[index] != null)
                                    foreach (int p in new[] { weapon.WoundA, weapon.WoundB })
                                        gone = Math.Max(gone, Math.Sqrt(Math.Pow(on.X[p * 3] - prev[index][p * 3], 2) + Math.Pow(on.X[p * 3 + 1] - prev[index][p * 3 + 1], 2) + Math.Pow(on.X[p * 3 + 2] - prev[index][p * 3 + 2], 2)));
                                if (sunk.TryGetValue(weapon, out var last) && last.Mark == weapon.WoundAtA && weapon.WoundDraw > 0 && index >= 0 && prev[index] != null)
                                    read.FastestDraw = Math.Max(read.FastestDraw, (last.Sunk - weapon.WoundSunk - 1.5 * gone - 0.002) / (weapon.WoundTime - last.At) / weapon.WoundDraw);
                                sunk[weapon] = (weapon.WoundTime, weapon.WoundSunk, weapon.WoundAtA);
                            }
                        }
                        for (int k = 0; k < world.Fighters.Count; k++) prev[k] = (double[])world.Fighters[k].X.Clone();
                    }
                }
            }
            return read;
        }

        private static readonly Lazy<Read> Seen = new Lazy<Read>(Fought);

        [Test]
        public void ABladeLiesNoDeeperThanItsWound()
        {
            Read read = Seen.Value;
            Assert.That(read.Blows, Is.GreaterThan(100), "blade blows told");
            Assert.That(read.In, Is.GreaterThan(100), "steps a blade spent in the part it wounded");
            TestContext.Progress.WriteLine("blows " + read.Blows + ", points " + read.Points + ", steps in " + read.In + ", deeper " + read.Deeper + ", most over " + read.MostOver + ", fastest draw " + read.FastestDraw);
            // (Before the hold, a third to a half of those steps lay 3 cm or more past the wound: plate v tosei 613 of 1730.)
            Assert.That(read.Deeper * 50, Is.LessThanOrEqualTo(read.In), read.Deeper + " of " + read.In + " steps lay 3 cm or more deeper than the wound was told");
        }

        [Test]
        public void APointStaysWithinItsWoundAndIsDrawnNoFasterThanTheHandsDrawIt()
        {
            Read read = Seen.Value;
            Assert.That(read.Points, Is.GreaterThan(10), "points that went in");
            Assert.That(read.MostOver, Is.LessThanOrEqualTo(1e-9), "a point further along its line than its wound is deep, m");
            Assert.That(read.FastestDraw, Is.LessThanOrEqualTo(1 + 1e-6), "the fastest a point came back out, less what the man himself went from it, as a share of its draw speed");
        }
    }
}
