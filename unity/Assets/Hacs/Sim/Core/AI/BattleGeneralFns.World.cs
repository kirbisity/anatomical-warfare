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

        // ---- battlegeneral.js:74 isCommander, :79 demote, :236 keepCommanders (C8b part 4: keepGenerals' inputs) ----------------------------

        /// <summary>battlegeneral.js:74 isCommander: out of Battle Mode every man may lead his side; in it, only its commander (world.commanders).</summary>
        public static bool IsCommander(World world, Fighter fighter) => !AiFns.BattleModeOf(world) || AiFns.CommanderOf(world, fighter.Corner) == fighter.Id;

        /// <summary>battlegeneral.js:79 demote: nobody commands the side again. world.commanders has no field (census: never seen).</summary>
        public static void Demote(World world, string corner) =>
            throw new NotPortedException("battlegeneral.js:80 demote sets world.commanders[corner], which has no field (census: never seen; needs/c8b2.md)");

        /// <summary>
        /// battlegeneral.js:236 keepCommanders: in Battle Mode, a commander fallen (out, or crawling off or broken when not played) is demoted for
        /// good and his guards let go. world.battleMode is read as absent (D19): out of Battle Mode it does nothing.
        /// </summary>
        public static void KeepCommanders(World world)
        {
            if (!AiFns.BattleModeOf(world)) return;
            throw new NotPortedException("battlegeneral.js:238 keepCommanders in Battle Mode: world.commanders and fighter.guardOf (census: never seen)");
        }
    }
}
