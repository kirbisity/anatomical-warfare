// Slice B3-LG: what the Last Gate's port reaches that another lane's file holds (the C8 pattern), each to be swapped at the join (needs/b3-lg.md).
//   - sim.js:260, the step's call (`if (world.lastGate) stepLastGate(world, dt, { playerId: played ? played.id : null })`): Game/SimStep.cs:264
//     throws there today and is another lane's. StepLastGate below is the call the lead puts in its place; it takes the run's machinery
//     (LastGateRun: the levels' men, the run's stream), which ThinkStep's ControlPlay is to carry (`k.LastGate`, set by the host that made the
//     Last Gate's world with it).
//   - The run's own stream (lastgate.js:403 `random`): kept by the LastGateRun that made the run (LastGateRun.cs head) until LastGate (Engine
//     World.Fields.g.cs, a census class) has a member of its own to hold it, [NotInSnapshot] as World.Memo is.
//   - The Mongol's `endlessAmmo` (lastgate.js:223): a key BodyInputs does not hold (BodyInputs.Seams.cs: `endlessAmmo` read as undefined until
//     gen-body has it, a census need). gearTraits reads it into his gear when his body is built (outfits.js:4531 `endlessAmmo:
//     Boolean(inputs.endlessAmmo)`), and nothing reads it but his gear (physics/ranged.js:463 ammoCarried). KeepAmmo gives his gear that trait
//     the moment createWorld has built him, before anything reads it: the same arrows, the same fight. His inputs lack the key (a body built
//     from them again would lose it: none is, in a run). (A helmet knocked off remakes his gear and keeps the trait: Physics/Props.cs.)
//   - roster.js:410 STARS and :413 starsOf (squad.js's `stars`): not in RosterCards (gen-roster.mjs took no STARS). StarsOf below is the
//     source's, its bands written out, until the roster has it.
using Hacs.Sim.Engine;

namespace Hacs.Game
{
    public static class LastGatePending
    {
        /// <summary>
        /// sim.js:260 in the played step (SimStep.ThinkStep, in place of its NotPortedException at :264): the Last Gate's step before the AI
        /// thinks, the man played (if any) left to his own control. <paramref name="run"/> is the machinery that made the world's run.
        /// </summary>
        public static void StepLastGate(LastGateRun run, World world, double dt, Fighter played)
        {
            if (world.LastGate == null) return;
            if (run == null) throw new NotPortedException("sim.js:260 lastgate.js stepLastGate: the step was given no LastGateRun (ControlPlay.LastGate, needs/b3-lg.md)");
            run.StepLastGate(world, dt, played != null ? played.Id : (double?)null);
        }

        /// <summary>The Mongol hero's `endlessAmmo: true` (lastgate.js:223), as gearTraits would have read it into his gear (see the head).</summary>
        internal static void KeepAmmo(Fighter hero) => hero.Body.Gear.EndlessAmmo = true;

        /// <summary>
        /// roster.js:413 starsOf(inputs) of his rating (RosterCards.RatingOf): 1-5 stars, `1 + STARS.bands.filter((band) =&gt; rating &gt;= band).length`
        /// over STARS.bands [5, 20, 60, 150] (:410); 0 if unrated (a rating of 0 too: `!rating`).
        /// </summary>
        public static double StarsOf(double? rating)
        {
            if (!(rating is double r) || r == 0 || double.IsNaN(r)) return 0;
            return 1 + (r >= 5 ? 1 : 0) + (r >= 20 ? 1 : 0) + (r >= 60 ? 1 : 0) + (r >= 150 ? 1 : 0);
        }

        /// <summary>A run this LastGateRun did not make: its stream is not here (see the head).</summary>
        internal static NotPortedException NoStream() =>
            new NotPortedException("lastgate.js:403 the run's own stream (seededRandom(seed * 7919 + 17)): kept by the LastGateRun that made the run; a run made by another, or loaded, has none here (needs/b3-lg.md: LastGate's own member)");
    }
}
