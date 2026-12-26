using System.Collections.Generic;
using System.Linq;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// An archer of a line that stands and shoots, his quiver empty and nobody to fill it, joins the fight beside him; not alone into a fresh line in plate, not after one far off, and a man-at-arms of
    /// the same line, given his ground to hold, stays on it.
    /// </summary>
    public class SpentShooterTests
    {
        private static double X(Fighter man) => man.X[P.Pelvis * 3];
        private static double Z(Fighter man) => man.X[P.Pelvis * 3 + 2];
        private static double Apart(Fighter a, Fighter b) => JsMath.Hypot(X(a) - X(b), Z(a) - Z(b));

        /// <summary>
        /// Agincourt as it stands at the start, every quiver empty; `french` of the French on foot stand `off` m before the archers of one wing, the rest are out. One English man-at-arms fights the first
        /// of them, or none. The French only stand there. In those `seconds`: the archers who came within 3.5 m of a Frenchman on his feet, and the men-at-arms who left their places.
        /// </summary>
        private static (int Archers, int Knights) Spent(int french, double off, bool fought, double wind, double seconds)
        {
            World world = BodyDumpBench.Started("agincourt", 1, out ControlPlay play, out SimHost _);
            Formation ranks = world.Formations["blue"];
            List<Fighter> archers = world.Fighters.FindAll(m => m.Corner == "blue" && m.Slot != null && m.Weapon?.Spec.Ranged == true), knights = world.Fighters.FindAll(m => m.Corner == "blue" && m.Slot != null && m.Weapon?.Spec.Ranged != true);
            foreach (Fighter archer in archers)
            {
                archer.Arrows = 0;
                archer.Weapon.Spent = true;
            }
            List<Fighter> foes = world.Fighters.FindAll(m => m.Corner == "red" && m.Mount == null).Take(french).ToList();
            foreach (Fighter man in world.Fighters) if (man.Corner == "red" && !foes.Contains(man)) man.State = "out";
            List<Fighter> wing = archers.FindAll(m => Z(m) > 0);
            double front = wing.Min(X), middle = wing.Average(Z);
            for (int i = 0; i < foes.Count; i++)
            {
                // (Before the stakes, which stand between.)
                Engine.Sim.PlaceFighter(foes[i], front - off - 0.9 * (i / 8), middle - 1.5 + 0.9 * (i % 8 - (System.Math.Min(french, 8) - 1) / 2.0));
                foes[i].Stamina = wind;
            }
            var stand = new OrderedSet<double>();
            foreach (Fighter foe in foes) stand.Add(foe.Id);
            if (fought) Engine.Sim.PlaceFighter(world.Fighters.Find(m => m.Corner == "blue" && m.Slot == null && m.Mount == null), X(foes[0]) + 1.3, Z(foes[0]));
            var from = knights.ToDictionary(m => m, X);
            var came = new HashSet<Fighter>();
            Engine.Sim.Advance(world, seconds, (current, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(play.Ai, current, dt, stand);
                foreach (Fighter still in foes) { still.Move = 0; still.Strafe = 0; still.Stamina = wind; }
                foreach (Fighter archer in archers) if (foes.Any(foe => foe.State == "up" && Apart(archer, foe) < 3.5)) came.Add(archer);
            });
            return (came.Count, knights.Count(m => System.Math.Abs(X(m) - from[m]) > 2));
        }

        [Test]
        public void AnEmptyQuiverAndHisOwnFightingBesideHimHeGoesIn()
        {
            (int archers, int knights) = Spent(2, 7, true, 0.5, 15);
            Assert.That(archers, Is.GreaterThanOrEqualTo(4), "archers at the two Frenchmen");
            Assert.That(knights, Is.Zero, "men-at-arms who left their ground");
        }

        [Test]
        public void ABlownManIsGoneInAtThoughNobodyFightsHimYet()
        {
            Assert.That(Spent(2, 7, false, 0.1, 15).Archers, Is.GreaterThanOrEqualTo(4));
        }

        [Test]
        public void NotIntoAWholeFreshLineInPlate()
        {
            Assert.That(Spent(24, 7, false, 1, 10).Archers, Is.LessThanOrEqualTo(1));
        }

        [Test]
        public void NotAfterOneFarOff()
        {
            Assert.That(Spent(2, 25, false, 0.1, 10).Archers, Is.Zero);
        }

        /// <summary>He has let his weapon fall to wrestle a man in plate who is out of his grasp again: he takes it up from the ground beside him, his man on his feet or not.</summary>
        [Test]
        public void HisManOutOfHisGraspAgainHeTakesHisWeaponUp()
        {
            World world = BodyDumpBench.Started("agincourt", 1, out ControlPlay play, out SimHost _);
            Fighter knight = world.Fighters.Find(m => m.Corner == "blue" && m.Slot != null && m.Weapon?.Spec.Ranged != true), foe = world.Fighters.Find(m => m.Corner == "red" && m.Mount == null);
            foreach (Fighter man in world.Fighters) if (man.Corner == "red" && man != foe) man.State = "out";
            Assert.That(Hands.GoToGrips(world, knight), Is.True);
            Assert.That(knight.Weapon?.Held, Is.Not.True);
            Engine.Sim.PlaceFighter(foe, X(knight) - 9, Z(knight));
            var stand = new OrderedSet<double> { foe.Id };
            Engine.Sim.Advance(world, 12, (current, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(play.Ai, current, dt, stand);
                foe.Move = 0;
                foe.Strafe = 0;
            });
            Assert.That(knight.Weapon?.Held, Is.True);
        }
    }
}
