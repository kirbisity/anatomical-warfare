// B-CEN: finisher.js:628-633 executionProfile as `punch.finisher` (:759), the stop at FinisherPending (gone) turned into what the source does.
// An execution's blow with a point is the finisher's own (`{ ...FINISHER.profile, zone }`); one with an edge is drawn across the place, into
// the gap there, all its blunt and nothing leaned on (`{ gap, zone, blunt: 1, lean: 0, depth: 0 }`): no body and no drive, which
// PunchFinisher holds since B-CEN (shape-overrides LATER: optional), and the wound reads `?? ` (physics.js:10371 the body behind it is the
// thrust's own, :10538 nothing driven in past the closing speed). A blow with neither, a fist's, is a blow (null).
using Hacs.Content;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;
using System.Collections.Generic;

namespace Hacs.Sim.Tests
{
    public class FinisherEdgeTests
    {
        private static readonly Tables T = HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly WorldContent Content = WorldContent.Load(T);
        private static readonly AiData D = AiData.Load(name => SimFiles.Read("Data", name));

        private static Fighter Armed(string style) => ArmedWorld(style).Fighters[0];

        private static World ArmedWorld(string style)
        {
            BodyInputs inputs = BodyInputsClone.Of(T.Body.Presets["heavy"]);
            inputs.Style = style;
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = inputs, Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["light"]), Corner = "blue" },
            };
            return Engine.Sim.CreateWorld(T, entries, Content.Given(new WorldOptions { Seed = 1 }));
        }

        private static Finisher State(string mode) => new Finisher { Mode = mode, Entry = new Entry { Zone = "throat" } };

        [Test]
        public void AnEdgesBlowHasNoBodyNorDrive_AllItsBluntIntoTheGap()
        {
            Fighter man = Armed("longsword");
            Assert.That(man.Weapon?.Held == true && (man.Weapon.Spec.Harm.Swing.Cut ?? 0) > 0, Is.True, "a blade with an edge in hand");
            PunchFinisher edge = FinisherFns.PunchFinisherOf(FinisherFns.ExecutionProfileOf(D, man, State("swing")));
            PunchFinisher profile = D.Finisher.Finisher.Profile;
            Assert.That((edge.Body, edge.Drive), Is.EqualTo(((double?)null, (double?)null)), "no body, no drive: the keys absent");
            Assert.That((edge.Gap, edge.Zone, edge.Blunt, edge.Lean, edge.Depth), Is.EqualTo((profile.Gap, "throat", 1.0, 0.0, 0.0)));
        }

        [Test]
        public void APointsBlowIsTheFinishersOwnAtThePlace()
        {
            Fighter man = Armed("longsword");
            PunchFinisher thrust = FinisherFns.PunchFinisherOf(FinisherFns.ExecutionProfileOf(D, man, State("thrust")));
            PunchFinisher profile = D.Finisher.Finisher.Profile;
            Assert.That((thrust.Body, thrust.Lean, thrust.Depth, thrust.Blunt, thrust.Gap, thrust.Drive, thrust.Zone),
                Is.EqualTo((profile.Body, profile.Lean, profile.Depth, profile.Blunt, profile.Gap, profile.Drive, "throat")));
            Assert.That(thrust, Is.Not.SameAs(profile), "`{ ...FINISHER.profile, zone }`: a new object");
        }

        /// <summary>
        /// physics.js:10371 (Wounds.Cuts.cs BladeStrike) with an edge's finisher, its `body` absent: `punch.finisher?.body ?? thrustBodyShare(...)
        /// * bodyPace(...)`, the stroke's own body behind it, as with no finisher at all; a finisher that says nought (`body: 0`) puts none.
        /// </summary>
        [Test]
        public void AnEdgesBlowStrikesWithTheStrokesOwnBodyBehindIt()
        {
            World world = ArmedWorld("longsword");
            Fighter man = world.Fighters[0];
            MoveSpec stroke = T.Moves.All["mordschlag"];
            Assert.That(stroke.Mode == "swing" && (stroke.Mass.Body ?? 0) > 0, Is.True, "a swing with the body behind it");
            double Mass(PunchFinisher finisher) =>
                Hacs.Sim.Physics.Wounding.BladeStrike(world, man, man.Weapon, new Punch { Spec = stroke, Finisher = finisher }, new double[] { 0, 0, -6 }, 0.8).StrikeMass;
            PunchFinisher edge = FinisherFns.PunchFinisherOf(FinisherFns.ExecutionProfileOf(D, man, State("swing")));
            var nought = new PunchFinisher { Body = 0, Lean = 0, Depth = 0, Blunt = 1, Gap = edge.Gap, Drive = 0, Zone = edge.Zone };
            Assert.That(Mass(edge), Is.EqualTo(Mass(null)), "no body in the finisher: the stroke's own");
            Assert.That(Mass(edge), Is.GreaterThan(Mass(nought)), "the stroke's own body is some: more than a finisher's nought");
        }

        [Test]
        public void AFistsBlowIsABlow()
        {
            Fighter man = Armed("boxing");
            Assert.That(FinisherFns.PunchFinisherOf(FinisherFns.ExecutionProfileOf(D, man, State("swing"))), Is.Null);
        }
    }
}
