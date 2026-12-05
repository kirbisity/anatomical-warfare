using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice C7.5d's census tripwires. The kinds the census never saw are held typed (SiegeLadder, LadderClimb, LadderPost: Ladders.cs; BrushHold:
    /// Brush.cs; Hurdle: FieldWorks.cs) in the engine's JsValue fields; one loaded untyped (an OrderedMap or a List, as the codec reads an
    /// object or an array it has no type for) is refused with a "census:" NotPortedException, never read as if it were typed. LadderQueue has
    /// no field at all (`fighter.ladderQueue` reads undefined): its write is the tripwire. LeapPlan is never held (startJump keeps only its
    /// `over`, on C7.3a's JumpState): stepover.js's read of `fighter.jump.over` is refused by C7.3a's own reader of the jump.
    /// </summary>
    public class FieldCensusTests
    {
        private static JsValue UntypedObject()
        {
            var map = new OrderedMap<string, JsValue>();
            map["index"] = JsValue.Of(0);
            return JsValue.OfObject(map);
        }

        private static JsValue UntypedArray() => JsValue.OfObject(new List<JsValue> { UntypedObject() });

        private static void Refused(TestDelegate read, string place)
        {
            var refused = Assert.Throws<NotPortedException>(read);
            Assert.That(refused.Message, Does.StartWith("not ported: census: " + place));
        }

        [Test]
        public void AnUntypedSiegeLaddersIsRefused() => Refused(() => Ladders.SiegeLaddersOf(new World { SiegeLadders = UntypedArray() }), "world.siegeLadders");

        [Test]
        public void AnUntypedClimbingIsRefused() => Refused(() => Ladders.ClimbingOf(new Fighter { Climbing = UntypedObject() }), "world.fighters[].climbing");

        [Test]
        public void AnUntypedLadderPostIsRefused() => Refused(() => Ladders.LadderPostOf(new Fighter { LadderPost = UntypedObject() }), "world.fighters[].ladderPost");

        [Test]
        public void AnUntypedCaughtIsRefused() => Refused(() => Brush.CaughtOf(new Fighter { Caught = UntypedObject() }), "world.fighters[].caught");

        [Test]
        public void AnUntypedHurdleIsRefused() => Refused(() => FieldWorks.HurdleOf(new Horse { Hurdle = UntypedObject() }), "world.horses[].hurdle");

        /// <summary>
        /// LadderQueue: a man coming up to his side's ladder joins its order (ladders.js:809 ladderApproach writes `fighter.ladderQueue`), which no
        /// Fighter field holds: refused. A ramp of ground (a works field rising 6 m over 20 m along x) puts his man on the wall's height above him.
        /// </summary>
        [Test]
        public void JoiningALaddersOrderIsRefused()
        {
            var ramp = new Ground { At = new double[] { 0, 0 }, Size = new double[] { 20, 20 }, Cells = new double[] { 1, 1 }, Heights = new double[] { 0, 6, 0, 6 } };
            var ladder = new SiegeLadder
            {
                Index = 0, X = -6, Z = 0, Base = 0, Height = 6, Run = 2, U = new double[] { 0, 1 }, Out = new double[] { -1, 0 }, Head = new double[] { -6, 6, 0 },
                Foot = new double[] { -7.5, 0 }, FootOut = 1.5, Attackers = "blue", Queue = new List<List<double>> { new List<double>(), new List<double>() },
            };
            var man = new Fighter { Id = 0, Corner = "blue", State = FighterStates.Up, Root = new double[] { -7, 0 } };
            var foe = new Fighter { Id = 1, Corner = "red", State = FighterStates.Up, Root = new double[] { 8, 0 } };
            var world = new World
            {
                Time = 1, Arena = new Arena { HalfX = 12, HalfZ = 12, Works = new Works { Ground = new List<Ground> { ramp } } }, Fighters = new List<Fighter> { man, foe },
                SiegeLadders = JsValue.OfObject(new List<SiegeLadder> { ladder }),
            };
            Refused(() => Ladders.LadderApproach(world, man, foe), "world.fighters[].ladderQueue");
        }

        [Test]
        public void AnUntypedJumpIsRefusedByItsOwnersReader()
        {
            var refused = Assert.Throws<NotPortedException>(() => StepOver.JumpOver(new Fighter { Jump = UntypedObject() }));
            Assert.That(refused.Message, Does.Contain("census: JsValue"));
        }
    }
}
