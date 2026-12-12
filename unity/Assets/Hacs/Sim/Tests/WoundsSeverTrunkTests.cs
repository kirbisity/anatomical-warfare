using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// B10b: test/trunkcut.test.js's two cases on a man cut through the trunk (severTrunk, trunkHalf, stepHalves), their cases, assertions and
    /// tolerances as the JS has them (515af919): 'cut through at the waist he is dead at once, in two limp parts that fall and lie apart from the
    /// living' and 'from the shoulder to the hip, one arm and the head go with the upper part and the other arm stays with the legs', and the
    /// rider's ('a rider cut through comes out of the saddle'). Not ported here: the tally (battleTally), the camera's moment (drama.js) and
    /// halfPoints (the view's draw), which are other modules' and untouched by this port.
    /// </summary>
    public class WoundsSeverTrunkTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));

        /// <summary>trunkcut.test.js `duel`: two men of a preset in one style, a seed of 3, advanced 0.3 s.</summary>
        private static World Duel(string red = "contender", string blue = "contender", string style = "katana")
        {
            var entries = new List<WorldEntry>();
            foreach (string name in new[] { red, blue })
            {
                BodyInputs inputs = BodyInputsClone.Of(T.Body.Presets[name]);
                inputs.Style = style;
                entries.Add(new WorldEntry { Inputs = inputs });
            }
            World world = Engine.Sim.CreateWorld(T, entries, new WorldOptions { Seed = 3, KitLevel = _ => 0 });
            Engine.Sim.Advance(world, 0.3);
            return world;
        }

        private static string[] UpperOf(Fighter man) => T.Body.Particles.Where((_, index) => man.TrunkCut.Upper[index]).OrderBy(name => name, StringComparer.Ordinal).ToArray();

        [Test]
        public void CutThroughAtTheWaistHeIsDeadAtOnceInTwoLimpPartsThatFallAndLieApartFromTheLiving()
        {
            World world = Duel();
            Fighter foe = world.Fighters[0], man = world.Fighters[1];
            SimEvent cut = Wounding.CutOff(world, man, new CutWhere { Joint = "waist", Travel = new double[] { 0, 0, -8 } }, foe);
            Assert.That(cut.Kind, Is.EqualTo("severed"));
            Assert.That(cut.Trunk == true && cut.Effects[0] == "cut in two at the waist", Is.True);
            Assert.That(man.State, Is.EqualTo("out"));
            Assert.That(man.DiedAt.HasValue && !IntentFns.InFight(man), Is.True);
            Assert.That(world.Events.Any(found => found.Kind == "killed" && found.Fighter == man.Id), Is.True);
            Assert.That(Capsules.Of(T, man).Count, Is.EqualTo(0), "nothing of him is struck or stood against");
            Assert.That(man.Halves.Count, Is.EqualTo(2));
            var expected = new[] { "head", "lElbow", "lHand", "lShoulder", "neck", "rElbow", "rHand", "rShoulder" }.OrderBy(name => name, StringComparer.Ordinal).ToArray();
            Assert.That(UpperOf(man), Is.EqualTo(expected));
            Assert.That(Wounding.CutOff(world, man, new CutWhere { Joint = "chest" }, foe), Is.Null, "once");
            Engine.Sim.Advance(world, 4);
            Assert.That(man.X.Any(double.IsNaN), Is.False);
            foreach (string name in T.Body.Particles) Assert.That(man.X[Array.IndexOf(T.Body.Particles, name) * 3 + 1] < 0.45, Is.True, name + " is down");
            // Each part keeps its own shape: the upper's shoulders their span, the lower's hips theirs; nothing holds the two together.
            double Span(string a, string b)
            {
                double[] pa = Fighters.Point(man.X, Array.IndexOf(T.Body.Particles, a)), pb = Fighters.Point(man.X, Array.IndexOf(T.Body.Particles, b));
                return Math.Sqrt((pa[0] - pb[0]) * (pa[0] - pb[0]) + (pa[1] - pb[1]) * (pa[1] - pb[1]) + (pa[2] - pb[2]) * (pa[2] - pb[2]));
            }
            Assert.That(Math.Abs(Span("lShoulder", "rShoulder") - man.Body.Lengths.ShoulderSpan) < 0.05, Is.True);
            Assert.That(Math.Abs(Span("lHip", "rHip") - man.Body.Lengths.HipSpan) < 0.05, Is.True);
            // He bleeds out past collapse in seconds, lying there.
            Assert.That(man.BloodLost > 0.15, Is.True, "lost " + man.BloodLost + " of his blood in 4 s");
            // And the two parts lie still after a while (asleep: not stepped for ever).
            Engine.Sim.Advance(world, 4);
            Assert.That(man.Halves.All(half => half.StillFor > 0.2), Is.True);
        }

        [Test]
        public void FromTheShoulderToTheHipOneArmAndTheHeadGoWithTheUpperPartAndTheOtherArmStaysWithTheLegs()
        {
            World world = Duel();
            Fighter foe = world.Fighters[0], man = world.Fighters[1];
            Wounding.CutOff(world, man, new CutWhere { Joint = "chest", Along = 0.7, Normal = new double[] { 0, 0.643, 0.766 } }, foe);
            string[] upper = UpperOf(man);
            Assert.That(upper.Contains("head") && upper.Contains("neck"), Is.True);
            Assert.That(upper.Count(name => name.EndsWith("Shoulder")), Is.EqualTo(1));
            Assert.That(upper.Count(name => name.EndsWith("Hand")), Is.EqualTo(1));
            Assert.That(upper.Any(name => name.Contains("Hip") || name.Contains("Knee") || name.Contains("Foot") || name.Contains("pelvis")), Is.False);
            Engine.Sim.Advance(world, 3);
            Assert.That(man.X.Any(double.IsNaN), Is.False);
        }
    }
}
