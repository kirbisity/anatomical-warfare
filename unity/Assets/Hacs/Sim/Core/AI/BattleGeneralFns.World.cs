// src/battlegeneral.js's world-bound functions that today's engine types carry (slice C8b part 1), line for line.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static partial class BattleGeneralFns
    {
        // ---- battlegeneral.js:126 freshName ------------------------------------------------------------------------------------------------

        /// <summary>`name`, or `name 2`, `name 3` ... the first no man on the field bears.</summary>
        public static string FreshName(World world, string name)
        {
            var taken = new OrderedSet<string>();
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Body.Inputs.Name != null) taken.Add(world.Fighters[i].Body.Inputs.Name); // (an unnamed man: undefined in the Set, which no name matches)
            string fresh = name;
            for (double count = 2; taken.Contains(fresh); count += 1) fresh = name + " " + Js.NumberToString(count);
            return fresh;
        }
    }
}
