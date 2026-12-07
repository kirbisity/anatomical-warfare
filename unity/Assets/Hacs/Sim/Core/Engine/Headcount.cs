// TEMPORARY (slice C8j): this file goes at A6's merge (unity-port/a6-census-keys-2, 9d7b9feb), when the generated partial
// (Engine.Fields.g.cs) gains these same four declarations from the census' override (shape-overrides.mjs 'engine.ai.headcount', REVIEW-3 G7)
// and these collide (CS0102): delete this file then, nothing else.
//
// ai.js:932 `let headcount`: the think's count of each side's men in the fight, countHeads' literal `{ world, counts, was, thinking }`
// (ai.js:942), module state set in thinkEachMan and cleared in thinkEach's finally, so null at every step boundary. AiFns.CountHeads makes
// it, Think.ThinkEachMan keeps it in world.Engine.Ai.Headcount, AiFns.RecountHead and AiFns.StandingOf read it there. The four names and
// types are A6's, exactly.
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Engine
{
    public sealed partial class Headcount
    {
        public World World;
        public OrderedMap<string, double> Counts;
        public byte[] Was;
        public Fighter Thinking;
    }
}
