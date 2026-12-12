// What the story's battles call that other lanes hold (slice B3-S2's own placeholders, the C8 pattern): each throws NotPortedException naming the source
// line and the lane that ports it, so a battle that reaches one stops by name and is never made without it. The lane that lands swaps the call.
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Story
{
    internal static class StoryPending
    {
        /// <summary>cast.js:288 starvedRebel(random): a starving man of a famine column (a BMI of 14-15.5). Lane B3-S (Cast.Makers.Rebels.cs).</summary>
        public static BodyInputs StarvedRebel(Rng random) => throw new NotPortedException("cast.js:288 starvedRebel (lane B3-S: Cast.Makers.Rebels.cs)");

        /// <summary>places/pyongyang.js pyongyangPlan().outside: the ground the storming columns cross. Lane B7 (Content/Places/Pyongyang).</summary>
        public static Ground PyongyangOutside() => throw new NotPortedException("places/pyongyang.js pyongyangPlan().outside (lane B7: Content/Places/Pyongyang)");
    }
}
