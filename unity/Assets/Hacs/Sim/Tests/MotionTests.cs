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
    /// Men who wait stand each his own way (Intent.AtEase.cs).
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
            string stooped = "";
            // (his own, not public: read as a probe reads)
            var restField = typeof(Fighter).GetField("Rest", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            foreach (Fighter man in world.Fighters)
            {
                if (man.State != "up" || man.Mount != null || man.Desired == null || man.Punch != null || man.Defence != null || man.Weapon == null || !man.Weapon.Held || man.Weapon.Spec.Ranged == true || !string.IsNullOrEmpty(man.ShieldPose)) continue;
                if (JsMath.Hypot(man.RootVelocity[0], man.RootVelocity[1]) > 0.1) continue;
                double foe = world.Fighters.Where(other => other.Corner != man.Corner && other.State != "out").Select(other => Apart(At(other), At(man))).Aggregate(double.PositiveInfinity, Js.Min);
                if (foe < 15) continue;
                // (At ease as the intent has him, and on his feet: a man crawling off with a ball in his leg is up, and bent to the floor.)
                if ((double)restField.GetValue(man) < 0.9 || man.Crawling == true || man.Running == true || man.Move != 0) continue;
                double H = (double)man.Body.HeightM;
                List<double[]> d = man.Desired;
                width.Add(System.Math.Abs(d[P.LFoot][2] - d[P.RFoot][2]) / H);
                split.Add((d[P.LFoot][0] - d[P.RFoot][0]) / H);
                hips.Add((d[P.Pelvis][2] - (d[P.LFoot][2] + d[P.RFoot][2]) / 2) / H);
                double bent = System.Math.Atan2(d[P.Neck][0] - d[P.Pelvis][0], d[P.Neck][1] - d[P.Pelvis][1]);
                lean.Add(bent);
                if (bent > 0.35) stooped += " [" + man.Id + " " + man.Body.Inputs?.Style + "/" + man.Weapon.Kind + " rest " + ((double)restField.GetValue(man)).ToString("F2") + " stamina " + man.Stamina.ToString("F2") + " age " + man.Body.Inputs?.Age
                    + " gear " + man.Body.GearKg + " of " + man.Body.BodyMassKg + (man.Kneel != null ? " kneels" : "") + (man.Brace != null ? " braced" : "") + (!man.Tending.IsNullish ? " tending" : "") + (man.Reloading == true ? " reloading" : "")
                    + (man.Pickup != null ? " picking up" : "") + " stun " + man.Stun + " intent lean " + man.Intent?.Lean + " dip " + man.Intent?.Dip + " stance lean " + man.Intent?.Stance?.Lean + "]";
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
            Assert.That(lean.Max(), Is.LessThan(0.35), "nobody bent double: " + said + stooped);
        }
    }
}
