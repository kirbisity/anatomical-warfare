// src/battlegeneral.js's world-bound functions that today's engine types carry (slice C8b part 1), line for line.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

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

        /// <summary>battlegeneral.js:79 demote: nobody commands the side again.</summary>
        public static void Demote(World world, string corner) => world.Commanders[corner] = null;

        /// <summary>
        /// Unity only (the page leaves a side whose general has fallen without orders for good, its shot told to hold holding for ever): the man the player plays takes the
        /// command nobody holds. In Battle Mode, where the side's commander has fallen, and he is in the fight; else nothing (false). From then he is the side's commander as
        /// the first one was: he gives its orders, the AI's general is he (keepGenerals), and when he falls the command is free again.
        /// </summary>
        public static bool Inherit(World world, Fighter fighter)
        {
            if (fighter == null || !AiFns.BattleModeOf(world) || world.Commanders == null || !world.Commanders.TryGetValue(fighter.Corner, out double? id) || id != null) return false;
            if (!IntentFns.InFight(fighter) || fighter.Crawling == true) return false;
            world.Commanders[fighter.Corner] = fighter.Id;
            return true;
        }

        /// <summary>
        /// battlegeneral.js:236 keepCommanders: in Battle Mode, a commander fallen (out, or crawling off or broken when not played) is demoted for
        /// good and his guards let go. Out of Battle Mode it does nothing.
        /// </summary>
        public static void KeepCommanders(World world)
        {
            if (!AiFns.BattleModeOf(world)) return;
            string[] corners = { "red", "blue" };
            for (int c = 0; c < corners.Length; c++)
            {
                string corner = corners[c];
                // (A side the map has no key for: `world.fighters[undefined]`, none; `world.fighters[id]` past the list: none.)
                if (!world.Commanders.TryGetValue(corner, out double? id)) continue;
                Fighter commander = id == null || id.Value < 0 || id.Value >= world.Fighters.Count ? null : world.Fighters[(int)id.Value];
                if (commander == null) continue;
                bool fallen = !IntentFns.InFight(commander) || (commander.Player != true && (commander.Crawling == true || commander.Panicked == true));
                if (!fallen) continue;
                Demote(world, corner);
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter fighter = world.Fighters[i];
                    if (fighter.GuardOf == id)
                    {
                        fighter.GuardOf = null;
                        fighter.JsSet("guardOf");
                    }
                }
            }
        }
    }
}
