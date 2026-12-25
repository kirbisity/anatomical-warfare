using System.Collections.Generic;
using System.Linq;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;
using static Hacs.Sim.Tests.OrdersTool;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// A man who runs with a long weapon and no foe near has it sloped in the one hand and pumps the other arm (IntentFns.EaseSlope); with a foe near he has it in both before him, and his guard levels it. By the numbers of
    /// his own body: x ahead of his hips, y over his feet, z to the side of the free hand, of his height.
    /// </summary>
    public class RunSlopeTests
    {
        private struct Seen { public double Id, Foe, Ahead, Aside, Hand, Rise, Butt, Head; public bool Two; }

        private static readonly List<Seen> Charge = Watched();

        private static List<Seen> Watched()
        {
            (World world, Fighter player, _) = OrderBattle("qiJiguang", 1);
            CommandFns.GiveOrder(Ai, world, player, "charge", null, "all");
            var seen = new List<Seen>();
            for (int k = 0; k < 90; k++)
            {
                RunOrders(world, player, 0.1);
                foreach (Fighter man in world.Fighters)
                {
                    Weapon weapon = man.Weapon;
                    if (k < 12 || man.State != "up" || man.Mount != null || !(man.RunPose > 0.95) || man.Running != true || man.Punch != null || man.Defence != null || man.Shield != null || weapon?.Held != true || man.OffWeapon != null
                        || WeaponIntentFns.CarryKind(world.Tables, weapon.Spec) != "pole" || weapon.Spec.Mass > 4 || weapon.Spec.Length + (weapon.Spec.Handle ?? 0) > 3 || weapon.Tip == null) continue;
                    double H = man.Body.HeightM.Value, cos = JsMath.Cos(man.Yaw), sin = JsMath.Sin(man.Yaw), side = weapon.Off == "l" ? 1 : -1, foot = Js.Min(man.X[P.LFoot * 3 + 1], man.X[P.RFoot * 3 + 1]);
                    int off = weapon.Off == "l" ? P.LHand : P.RHand, main = weapon.Off == "l" ? P.RHand : P.LHand;
                    double x = man.X[off * 3] - man.X[P.Pelvis * 3], z = man.X[off * 3 + 2] - man.X[P.Pelvis * 3 + 2];
                    double dx = weapon.Tip[0] - man.X[main * 3], dy = weapon.Tip[1] - man.X[main * 3 + 1], dz = weapon.Tip[2] - man.X[main * 3 + 2], rise = dy / System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    seen.Add(new Seen
                    {
                        Id = man.Id, Foe = world.Fighters.Where(foe => foe.Corner != man.Corner && foe.State != "out").Min(foe => Apart(At(foe), At(man))), Two = man.Intent.TwoHanded == true, Ahead = (x * cos - z * sin) / H, Aside = side * (x * sin + z * cos) / H,
                        Hand = (man.X[main * 3 + 1] - foot) / H, Rise = rise, Butt = man.X[main * 3 + 1] - (weapon.Spec.Handle ?? 0) * rise - foot, Head = (man.X[P.Head * 3 + 1] - foot) / H,
                    });
                }
            }
            return seen;
        }

        [Test]
        public void WithNoFoeNearHeRunsWithItSlopedInOneHandAndPumpsTheOtherArm()
        {
            List<Seen> far = Charge.Where(s => s.Foe > 20).ToList();
            Assert.That(far.Count, Is.GreaterThan(60), "men running with a long weapon, no foe near");
            string said = far.Count + " times: in one hand " + far.Count(s => !s.Two) + ", free hand aside " + far.Min(s => s.Aside).ToString("F2") + ", main hand up " + far.Average(s => s.Hand).ToString("F2") + ", rise " + far.Average(s => s.Rise).ToString("F2")
                + ", butt least " + far.Min(s => s.Butt).ToString("F2") + " m, head least " + far.Min(s => s.Head).ToString("F2");
            TestContext.Out.WriteLine(said);
            Assert.That(far.Count(s => !s.Two), Is.GreaterThan(far.Count * 0.95), said);
            List<Seen> one = far.Where(s => !s.Two).ToList();
            Assert.That(one.Min(s => s.Aside), Is.GreaterThan(0.02), "the free arm is on its own side, not across his chest: " + said);
            foreach (IGrouping<double, Seen> man in one.GroupBy(s => s.Id).Where(g => g.Count() > 12))
                Assert.That(man.Max(s => s.Ahead) - man.Min(s => s.Ahead), Is.GreaterThan(0.12), "man " + man.Key + "'s free arm swings");
            Assert.That(one.Average(s => s.Rise), Is.InRange(0.3, 0.85), said);
            Assert.That(one.Min(s => s.Butt), Is.GreaterThan(0), "its butt is clear of the ground: " + said);
            Assert.That(one.Min(s => s.Head), Is.GreaterThan(0.7), "nobody sinks: " + said);
        }

        [Test]
        public void WithAFoeNearHeHasItInBothHandsBeforeHim()
        {
            List<Seen> near = Charge.Where(s => s.Foe < 8).ToList();
            Assert.That(near.Count, Is.GreaterThan(5), "men running with a long weapon at a foe near");
            string said = near.Count + " times: in both hands " + near.Count(s => s.Two) + ", rise " + near.Average(s => s.Rise).ToString("F2");
            TestContext.Out.WriteLine(said);
            Assert.That(near.Count(s => s.Two), Is.GreaterThan(near.Count * 0.9), said);
            Assert.That(near.Average(s => s.Rise), Is.LessThan(0.6), said);
        }
    }
}
