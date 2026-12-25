using System.Collections.Generic;
using System.Linq;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;
using static Hacs.Sim.Tests.OrdersTool;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// A man with nothing to do and no foe near stands as one who waits (IntentFns.EaseRest): upright, his feet under him, his weapon at his side. One with a foe near is on his guard.
    /// </summary>
    public class AtEaseTests
    {
        private const double Far = 15, Near = 6;

        private struct Seen { public double Foe, Split, Height, Hand; }

        /// <summary>
        /// The men of a world who stand (go slower than <paramref name="slowerThan"/> m/s) and do nothing: how far the nearest foe is, how split the feet are asked to be fore and aft, how high the head and the weapon's hand (of his height). None in a wall or a roof
        /// of shields: that is asked of him.
        /// </summary>
        private static List<Seen> Standing(World world, double slowerThan = 0.1)
        {
            var seen = new List<Seen>();
            foreach (Fighter man in world.Fighters)
            {
                if (man.State != "up" || man.Mount != null || man.Desired == null || man.Punch != null || man.Defence != null || man.Weapon == null || !man.Weapon.Held || man.Weapon.Spec.Ranged == true || !string.IsNullOrEmpty(man.ShieldPose)) continue;
                if (JsMath.Hypot(man.RootVelocity[0], man.RootVelocity[1]) > slowerThan) continue;
                double H = (double)man.Body.HeightM, foe = world.Fighters.Where(other => other.Corner != man.Corner && other.State != "out").Select(other => Apart(At(other), At(man))).Aggregate(double.PositiveInfinity, Js.Min);
                List<double[]> d = man.Desired;
                seen.Add(new Seen { Foe = foe, Split = System.Math.Abs(d[P.LFoot][0] - d[P.RFoot][0]) / H, Height = d[P.Head][1] / H, Hand = d[man.Weapon.Main == "l" ? P.LHand : P.RHand][1] / H });
            }
            return seen;
        }

        [Test]
        public void WithNoFoeNearHeStandsUprightHisFeetUnderHimHisWeaponAtHisSide()
        {
            (World world, Fighter player, _) = OrderBattle("sekigahara", 1);
            CommandFns.GiveOrder(Ai, world, player, "hold", null, "all");
            RunOrders(world, player, 6);
            List<Seen> easy = Standing(world).Where(man => man.Foe > Far).ToList();
            Assert.That(easy.Count, Is.GreaterThan(5), "men standing with no foe near");
            string said = easy.Count + " men: feet split " + easy.Average(man => man.Split).ToString("F2") + ", head " + easy.Average(man => man.Height).ToString("F2") + ", hand " + easy.Average(man => man.Hand).ToString("F2") + " of the height";
            TestContext.Out.WriteLine(said);
            Assert.That(easy.Average(man => man.Split), Is.LessThan(0.12), said);
            Assert.That(easy.Average(man => man.Height), Is.GreaterThan(0.88), said);
            Assert.That(easy.Average(man => man.Hand), Is.LessThan(0.56), said);
        }

        [Test]
        public void WithAFoeNearHeIsOnHisGuard()
        {
            World world = Bench.BodyDumpBench.Started("plate:tosei", 1, out var play, out var sim);
            var wary = new List<Seen>();
            while (world.Time < 1.5)
            {
                Hacs.Game.SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                wary.AddRange(Standing(world, 1).Where(man => man.Foe < Near));
            }
            Assert.That(wary.Count, Is.GreaterThan(3), "men standing with a foe near");
            string said = wary.Count + " times: feet split " + wary.Average(man => man.Split).ToString("F2") + ", head " + wary.Average(man => man.Height).ToString("F2") + ", hand " + wary.Average(man => man.Hand).ToString("F2");
            TestContext.Out.WriteLine(said);
            Assert.That(wary.Average(man => man.Split), Is.GreaterThan(0.12), said);
        }
    }
}
