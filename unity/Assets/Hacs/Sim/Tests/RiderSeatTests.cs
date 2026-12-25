using System;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>Each people sits a horse its own way: by the bend of the knee, where the foot is, and standing up at a gallop.</summary>
    public class RiderSeatTests
    {
        private static World Ridden(string preset, double pace)
        {
            World w = HorseBench.Mounted(null, -100, 0, "bare", preset);
            HorseBench.Ride(w, pace > 0 ? 6 : 0.5, pace);
            return w;
        }

        private static double Knee(Fighter man, bool left)
        {
            double[] hip = Fighters.Point(man.X, left ? P.LHip : P.RHip), knee = Fighters.Point(man.X, left ? P.LKnee : P.RKnee), foot = Fighters.Point(man.X, left ? P.LFoot : P.RFoot);
            return Math.Acos(V3.Dot(V3.Normalize(V3.Sub(hip, knee)), V3.Normalize(V3.Sub(foot, knee)))) * 180 / Math.PI;
        }

        [Test]
        public void ALancerRidesLongAndASteppeRiderShort()
        {
            Fighter knight = Ridden("knight", 0).Fighters[0], steppe = Ridden("steppeBow", 0).Fighters[0];
            TestContext.Out.WriteLine("knee: knight " + Knee(knight, true) + ", steppe " + Knee(steppe, true));
            Assert.That(Knee(knight, true), Is.GreaterThan(140));
            Assert.That(Knee(steppe, true), Is.InRange(85, 110));
            Assert.That(Knee(steppe, false), Is.EqualTo(Knee(steppe, true)).Within(1), "both legs alike");
            double[] hip = Fighters.Point(knight.X, P.LHip), foot = Fighters.Point(knight.X, P.LFoot);
            Assert.That(foot[0] - hip[0], Is.GreaterThan(0.1), "the lancer's feet thrust forward");
        }

        [Test]
        public void ASteppeRiderStandsInHisStirrupsAtAGallop_HisFeetWhereTheyWere()
        {
            World still = Ridden("steppeBow", 0), gallops = Ridden("steppeBow", 20);
            Assert.That(gallops.Horses[0].Speed, Is.GreaterThan(8));
            Assert.That(Knee(gallops.Fighters[0], true), Is.GreaterThan(Knee(still.Fighters[0], true) + 5));
        }

        [Test]
        public void EveryRidersFeetAreBesideHisHorseNotInIt()
        {
            foreach (string preset in new[] { "knight", "steppeBow", "samurai", "mingBow" }) // js-for-of
            {
                World w = Ridden(preset, 0);
                Horse horse = w.Horses[0];
                foreach (int part in new[] { P.LFoot, P.RFoot, P.LKnee, P.RKnee }) // js-for-of
                {
                    double[] at = Fighters.Point(w.Fighters[0].X, part);
                    foreach (Capsule c in horse.Capsules) // js-for-of
                    {
                        if (c.Part != "body" && c.Part != "chest") continue;
                        Closest meet = Contacts.ClosestBetween(at, at, c.A, c.B);
                        Assert.That(V3.Length(V3.Sub(meet.OnFirst, meet.OnSecond)), Is.GreaterThan(c.Radius - 0.02), preset + " part " + part + " in the " + c.Part);
                    }
                }
            }
        }
    }
}
