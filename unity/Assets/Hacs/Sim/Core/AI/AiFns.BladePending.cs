// C8e (the blade, A10): the callees the blade's functions need that another lane, or another slice, owns and that are not ported on this
// lane's base (37d5b164) nor on pilot-next as merged (94d5a871). Each is a private placeholder with the callee's C# signature, throwing NotPorted with its source line and owner:
// the join (C8j) swaps each for the owner's port. And the one key the census lacks that the blade reads (D19): fighter.mayTarget.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        // ---- other think lanes' functions --------------------------------------------------------------------------------------------------

        /// <summary>ai.js:3245 pastFighting(fighter) (C8c): crawling away, or yielded and spared.</summary>
        private static bool BladePastFighting(Fighter fighter) => throw new NotPortedException("ai.js:3245 pastFighting (C8c)");

        /// <summary>ai.js:1297 guardingAgainst(world, fighter) (C8b6): the enemy he goes for to guard his general, or null.</summary>
        private static Fighter BladeGuardingAgainst(World world, Fighter fighter) => throw new NotPortedException("ai.js:1297 guardingAgainst (C8b6)");

        /// <summary>ai.js:981 farFromFoes(world, fighter) (C8b6): a man not perceived, far from the fighting by the map.</summary>
        private static bool BladeFarFromFoes(World world, Fighter fighter) => throw new NotPortedException("ai.js:981 farFromFoes (C8b6)");

        // (Joined at the pilot-next merge: C8d's PlantNearPoint and NextGap (AiFns.Feet.Cadence.cs), A2's WeaponIntentFns.LongPoint and
        // GuardReading (Physics/WeaponIntent.cs), RiderReach.NearestOpponent (Physics/RiderReach.cs): the callers call them.)

        // ---- a key the census lacks (D19) --------------------------------------------------------------------------------------------------

        /// <summary>
        /// `fighter.mayTarget`: level mode's awareness (levelmode/awareness.js) sets a function on a man that says whom he may fight. The census
        /// never saw it (no Fighter field binds it, and a record holding it would not load), so it is read as absent: every man may be
        /// fought. AiBladeGoldenTests.TheCensusHasNoMayTarget fails the day a field binds it; then read it here (needs/c8e.md).
        /// </summary>
        private static bool MayTargetAbsent(Fighter fighter) => true;
    }
}
