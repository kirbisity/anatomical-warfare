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

        private static Fighter Armed(string style)
        {
            BodyInputs inputs = BodyInputsClone.Of(T.Body.Presets["heavy"]);
            inputs.Style = style;
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = inputs, Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["light"]), Corner = "blue" },
            };
            return Engine.Sim.CreateWorld(T, entries, Content.Given(new WorldOptions { Seed = 1 })).Fighters[0];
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

        [Test]
        public void AFistsBlowIsABlow()
        {
            Fighter man = Armed("boxing");
            Assert.That(FinisherFns.PunchFinisherOf(FinisherFns.ExecutionProfileOf(D, man, State("swing"))), Is.Null);
        }
    }
}
