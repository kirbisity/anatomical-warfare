// What finisher.js writes that the census cannot hold yet (slice C8f, A10; THINK-COMMON rule 8, D19): a named stand-in here and a line in
// unity/Docs~/lead/needs/c8f.md. (fighter.orderPickup and finisher.struck, the other two, are the census' since B1b-2's control:sidearm,
// yard:bow and execute:lodged: FinisherFns.StartExecution and UpdateFinisher write and read the fields; the tripwire is
// AiFinisherGoldenTests.TheCensusHasOrderPickupAndStruck.) The played man's execution's (control.js, B1).
// The physics the finisher calls is ported on this base (Hands.DrawForFinisher and RestoreAfterFinisher, Feet.PlantFeet, IntentFns.ThrowPunch,
// Arms.ProtectionAt, Gaps, Capsules, WeaponPose.ShieldDisc, CrowdGridFns.CrowdNear, Moves.MoveRange): no physics placeholder is needed.
using Hacs.Sim.Engine;

namespace Hacs.Sim.AI
{
    internal static class FinisherPending
    {
        /// <summary>
        /// finisher.js:759 `fighter.punch.finisher = executionProfile(fighter, state)` for an execution: null (a blow with no edge or point), the thrust's
        /// `{ ...FINISHER.profile, zone }`, or an edge's `{ gap, zone, blunt: 1, lean: 0, depth: 0 }`, which PunchFinisher (body and drive always
        /// numbers, the census' only form) cannot hold: not ported until it can (census, A6).
        /// </summary>
        public static PunchFinisher PunchFinisherOf(ExecutionProfile profile)
        {
            if (profile == null) return null;
            if (profile.Body == null || profile.Drive == null)
                throw new NotPortedException("finisher.js:632 executionProfile's edge `{ gap, zone, blunt, lean, depth }` as punch.finisher: PunchFinisher has no form without body and drive (census, A6)");
            return new PunchFinisher { Body = profile.Body.Value, Lean = profile.Lean, Depth = profile.Depth, Blunt = profile.Blunt, Gap = profile.Gap, Drive = profile.Drive.Value, Zone = profile.Zone };
        }
    }
}
