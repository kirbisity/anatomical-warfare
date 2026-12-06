// Slice C7.3b (intent): the poses a state of his asks for (physics.js 3687-4139). Ported so far: onKnees (:3861), which the solver reads
// (C7.2's SolverPending.OnKnees and RootsFeetPlaceholders.OnKnees are its placeholders; I1 swaps them for this).
using Hacs.Sim.Engine;

namespace Hacs.Sim.Physics
{
    public static partial class IntentFns
    {
        /// <summary>
        /// physics.js:3861 onKnees(fighter): down on his knees (the finisher's kneel, a scene's, a blow at a man on the floor that takes him to
        /// his knees). `fighter.kneel` (a scene's, levelmode/ending.js) is a key the census never saw: read as absent (D19, IntentStandInTests).
        /// `fighter.lowStrike` is an untyped JsValue in the census: absent reads as the source's false; present is not readable yet (needs/c7-3b.md).
        /// </summary>
        public static bool OnKnees(Fighter fighter)
        {
            if (fighter.Finisher != null && JsValueRead.Truthy(fighter.Finisher.Kneeling)) return true;
            if (fighter.LowStrike.IsNullish) return false;
            throw new NotPortedException("physics.js:3861 onKnees reads fighter.lowStrike.kneels and .stoop, an untyped JsValue in the census (needs/c7-3b.md)");
        }
    }
}
