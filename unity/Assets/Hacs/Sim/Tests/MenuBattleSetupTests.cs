using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;
using static Hacs.Sim.Tests.OrdersTool;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// What the day was, in the battles of the menu whose setting was mended because of how they played (BattlePlayBench): who stood where, and how many. No test here says who wins.
    /// </summary>
    public class MenuBattleSetupTests
    {
        private static List<Fighter> Side(string battle, string corner)
        {
            World world = BodyDumpBench.Started(battle, 1, out ControlPlay _, out SimHost _);
            return world.Fighters.FindAll(f => f.Corner == corner);
        }

        private static bool Shoots(Fighter f) => f.Weapon?.Spec.Ranged == true;

        /// <summary>The company cut off in the rain stands in a square, a face to every side and nobody in the middle.</summary>
        [Test]
        public void AtSanyuanliTheSepoysStandInASquare()
        {
            List<double[]> at = Side("sanyuanli", "red").Select(At).ToList();
            double x = at.Average(p => p[0]), z = at.Average(p => p[1]);
            Assert.That(at.All(p => Math.Max(Math.Abs(p[0] - x), Math.Abs(p[1] - z)) > 1.3), Is.True, "the middle is empty");
            for (int side = 0; side < 4; side++)
                Assert.That(at.Count(p => (side < 2 ? p[0] - x : p[1] - z) * (side % 2 == 0 ? 1 : -1) > 1.3), Is.EqualTo(5), "five to a face");
        }

        /// <summary>The chanyu saw that the Han were many (Shiji 111, 視漢兵多); the Han horse is half their army.</summary>
        [Test]
        public void AtMobeiTheHanAreTheMore()
        {
            List<Fighter> han = Side("mobei", "red"), xiongnu = Side("mobei", "blue");
            Assert.That(han.Count, Is.InRange(1.1 * xiongnu.Count, 1.5 * xiongnu.Count));
            Assert.That(han.Count(f => f.Mount != null), Is.InRange(0.4 * han.Count, 0.6 * han.Count));
            Assert.That(xiongnu.All(f => f.Mount != null), Is.True);
        }

        /// <summary>The arquebusiers were drawn off to the flanks when the foot came on, and shot into it from there: no pikeman stands before a gun.</summary>
        [Test]
        public void AtCerignolaNoPikeStandsBeforeAGun()
        {
            List<Fighter> spanish = Side("cerignola", "blue"), guns = spanish.FindAll(Shoots), others = spanish.FindAll(f => !Shoots(f));
            Assert.That(guns.Count(f => At(f)[1] > 0), Is.EqualTo(guns.Count / 2), "half on each side of the pikes");
            foreach (Fighter gun in guns) // js-for-of
                Assert.That(others.Any(f => At(f)[0] < At(gun)[0] && Math.Abs(At(f)[1] - At(gun)[1]) < 0.7), Is.False, "nobody of his own but another gunner before him, " + At(gun)[1].ToString("F1") + " m from the middle");
        }

        /// <summary>Pescara's men shot from the hedges each as he was ready, not by ranks; and the Landsknechts who met the French foot were the more.</summary>
        [Test]
        public void AtPaviaTheArquebusiersShootAsTheyAreReady()
        {
            World world = BodyDumpBench.Started("pavia", 1, out ControlPlay _, out SimHost _);
            Assert.That(world.Formations["blue"].Drill.AtWill, Is.True);
            int french = world.Fighters.Count(f => f.Corner == "red" && f.Mount == null), landsknechts = world.Fighters.Count(f => f.Corner == "blue" && f.Mount == null && !Shoots(f));
            Assert.That(landsknechts, Is.GreaterThanOrEqualTo(french));
        }

        /// <summary>A wave sent into a breach goes in with the hand weapon: two in three of it azaps, and one man in five shoots.</summary>
        [Test]
        public void AtRhodesTheWaveIsMostlyMenWhoGoIn()
        {
            List<Fighter> wave = Side("rhodes", "blue");
            Assert.That(wave.Count, Is.EqualTo(50));
            Assert.That(wave.Count(Shoots), Is.LessThanOrEqualTo(wave.Count / 5));
        }
    }
}
