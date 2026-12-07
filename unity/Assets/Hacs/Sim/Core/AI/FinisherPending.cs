// What finisher.js writes that the census never saw (slice C8f, A10; THINK-COMMON rule 8, D19): each a named stand-in here, a tripwire test
// (AiFinisherGoldenTests.TheCensusHasNoOrderPickupNorStruck) that fails the day the field exists, and a line in unity/Docs~/lead/needs/c8f.md.
// All three are the played man's execution's (control.js, B1): no fight of the corpus has a played man, so none is reached there.
// The physics the finisher calls is ported on this base (Hands.DrawForFinisher and RestoreAfterFinisher, Feet.PlantFeet, IntentFns.ThrowPunch,
// Arms.ProtectionAt, Gaps, Capsules, WeaponPose.ShieldDisc, CrowdGridFns.CrowdNear, Moves.MoveRange): no physics placeholder is needed.
using Hacs.Sim.Engine;

namespace Hacs.Sim.AI
{
    internal static class FinisherPending
    {
        /// <summary>
        /// finisher.js:462 `fighter.orderPickup = null` (startExecution): Fighter binds no `orderPickup` (control.js's order to pick up, which no
        /// census fight gave), so a man here has none, and the source's write only adds the key with null: a key the codec cannot hold. Done as
        /// nothing; the record after an execution's start lacks that key (the tripwire names this the day Fighter binds it).
        /// </summary>
        public static void ClearOrderPickup(Fighter fighter)
        {
        }

        /// <summary>finisher.js:772, :780 `state.struck` read: Finisher binds no `struck` (an execution's blow home), so it is read as absent (false).</summary>
        public static bool Struck(Finisher state) => false;

        /// <summary>
        /// finisher.js:781 `state.struck = true`: Finisher binds no `struck`, and read as absent it would be false again next step (another
        /// `executionBlow` event each step): not ported until the field exists (census, A6).
        /// </summary>
        public static void SetStruck(Finisher state) =>
            throw new NotPortedException("finisher.js:781 state.struck = true: Finisher binds no `struck` (census, A6)");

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
