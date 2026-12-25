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
    /// The motion lane: men who wait stand each his own way (Intent.AtEase.cs); a step that is no stride is as long as its way (Feet.Swung), and nobody falls over his own walking feet.
    /// </summary>
    public class MotionTests
    {
        [Test]
        public void MenWhoWaitStandEachHisOwnWay()
        {
            (World world, Fighter player, _) = OrderBattle("sekigahara", 1);
            CommandFns.GiveOrder(Ai, world, player, "hold", null, "all");
            RunOrders(world, player, 6);
            var width = new List<double>(); var split = new List<double>(); var hips = new List<double>(); var lean = new List<double>();
            foreach (Fighter man in world.Fighters)
            {
                if (man.State != "up" || man.Mount != null || man.Desired == null || man.Punch != null || man.Defence != null || man.Weapon == null || !man.Weapon.Held || man.Weapon.Spec.Ranged == true || !string.IsNullOrEmpty(man.ShieldPose)) continue;
                if (JsMath.Hypot(man.RootVelocity[0], man.RootVelocity[1]) > 0.1) continue;
                double foe = world.Fighters.Where(other => other.Corner != man.Corner && other.State != "out").Select(other => Apart(At(other), At(man))).Aggregate(double.PositiveInfinity, Js.Min);
                if (foe < 15) continue;
                double H = (double)man.Body.HeightM;
                List<double[]> d = man.Desired;
                width.Add(System.Math.Abs(d[P.LFoot][2] - d[P.RFoot][2]) / H);
                split.Add((d[P.LFoot][0] - d[P.RFoot][0]) / H);
                hips.Add((d[P.Pelvis][2] - (d[P.LFoot][2] + d[P.RFoot][2]) / 2) / H);
                lean.Add(System.Math.Atan2(d[P.Neck][0] - d[P.Pelvis][0], d[P.Neck][1] - d[P.Pelvis][1]));
            }
            Assert.That(width.Count, Is.GreaterThan(5), "men standing at ease");
            string said = width.Count + " men: feet apart " + width.Min().ToString("F3") + " to " + width.Max().ToString("F3") + " of the height, one ahead by " + split.Min().ToString("F3") + " to " + split.Max().ToString("F3")
                + ", hips aside by " + hips.Min().ToString("F3") + " to " + hips.Max().ToString("F3") + ", stooped " + lean.Min().ToString("F3") + " to " + lean.Max().ToString("F3") + " rad";
            TestContext.Out.WriteLine(said);
            Assert.That(width.Max() - width.Min(), Is.GreaterThan(0.02), said);
            Assert.That(split.Max() - split.Min(), Is.GreaterThan(0.03), said);
            Assert.That(hips.Max(), Is.GreaterThan(0.004), "some rest on the left leg: " + said);
            Assert.That(hips.Min(), Is.LessThan(-0.004), "some on the right: " + said);
            Assert.That(width.Min(), Is.GreaterThan(0.06), "nobody's feet together: " + said);
            Assert.That(lean.Max(), Is.LessThan(0.35), "nobody bent double: " + said);
        }

        [Test]
        public void AStepInHisGuardIsAsLongAsItsWayAndNobodyFallsOverHisFeet()
        {
            World world = Bench.BodyDumpBench.Started("plate:tosei", 1, out var play, out var sim);
            var quick = new List<double>(); var walking = new List<double>();
            int overreached = 0, eventsTo = 0;
            while (world.Time < 12)
            {
                Hacs.Game.SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                if (world.Events.Count < eventsTo) eventsTo = 0;
                for (int e = eventsTo; e < world.Events.Count; e++) if (world.Events[e].Kind == "fell" && world.Events[e].Effects != null && world.Events[e].Effects.Contains("overreached")) overreached++;
                eventsTo = world.Events.Count;
                foreach (Fighter man in world.Fighters)
                {
                    if (man.State != "up" || man.Feet == null || man.RunPose > 0.3) continue;
                    double speed = JsMath.Hypot(man.RootVelocity[0], man.RootVelocity[1]);
                    for (int s = 0; s < 2; s++)
                    {
                        Foot foot = s == 0 ? man.Feet.L : man.Feet.R;
                        if (foot.Step == null || foot.Step.T > 0.2 || foot.Lifted == true) continue;
                        if (speed < 0.25) quick.Add(foot.Step.Seconds);
                        else if (speed > 0.8 && speed < 1.5) walking.Add(foot.Step.Seconds);
                    }
                }
            }
            string said = "a shift of the feet " + (quick.Count > 0 ? quick.Average().ToString("F2") : "-") + " s (" + quick.Count + "), a step at a walk's pace " + (walking.Count > 0 ? walking.Average().ToString("F2") : "-") + " s (" + walking.Count + "), overreached " + overreached;
            TestContext.Out.WriteLine(said);
            Assert.That(walking.Count, Is.GreaterThan(10), said);
            Assert.That(walking.Average(), Is.InRange(0.24, 0.39), said);
            if (quick.Count > 0) Assert.That(quick.Average(), Is.LessThan(0.24), said);
            Assert.That(overreached, Is.EqualTo(0), said);
        }
    }
}
