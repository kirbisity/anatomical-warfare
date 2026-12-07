// C8e (the blade, A10): the callees the blade's functions need that another lane, or another slice, owns and that are not ported on this
// lane's base (37d5b164). Each is a private placeholder with the callee's C# signature, throwing NotPorted with its source line and owner:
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

        /// <summary>ai.js:2921 plantNearPoint(fighter, opponent) (C8d): his stroke planted when his man is inside its point's room.</summary>
        private static void BladePlantNearPoint(Fighter fighter, Fighter opponent) => throw new NotPortedException("ai.js:2921 plantNearPoint (C8d)");

        /// <summary>ai.js:2932 nextGap(world, fighter, style, plan, cadence) (C8d): the wait before his next blow.</summary>
        private static double BladeNextGap(World world, Fighter fighter, StyleSpec style, StrategySpec plan, CadenceRates cadence) =>
            throw new NotPortedException("ai.js:2932 nextGap (C8d)");

        // ---- the physics' functions A2 ports (A2c, not on this base) ------------------------------------------------------------------------

        /// <summary>physics.js:1346 longPoint(striker, punch) (A2): a long point coming (a couched lance, a long thrust).</summary>
        private static bool BladeLongPoint(World world, Fighter striker, Punch punch) => throw new NotPortedException("physics.js:1346 longPoint (A2)");

        /// <summary>physics.js:1252 guardReading(fighter) (A2): how well he reads blows to guard them, or null (undefined) for an untrained man.</summary>
        private static double? BladeGuardReading(World world, Fighter fighter) => throw new NotPortedException("physics.js:1252 guardReading (A2)");

        /// <summary>physics.js:2835 nearestOpponent(world, fighter) (A2): the nearest man of the other side still in the fight.</summary>
        private static Fighter BladeNearestOpponent(World world, Fighter fighter) => throw new NotPortedException("physics.js:2835 nearestOpponent (A2)");

        // ---- a key the census lacks (D19) --------------------------------------------------------------------------------------------------

        /// <summary>
        /// `fighter.mayTarget`: level mode's awareness (levelmode/awareness.js) sets a function on a man that says whom he may fight. The census
        /// never saw it (no Fighter field binds it, and a record holding it would not load), so it is read as absent: every man may be
        /// fought. AiBladeGoldenTests.TheCensusHasNoMayTarget fails the day a field binds it; then read it here (needs/c8e.md).
        /// </summary>
        private static bool MayTargetAbsent(Fighter fighter) => true;
    }
}
