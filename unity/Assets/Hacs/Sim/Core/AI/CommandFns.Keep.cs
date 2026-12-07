// src/command.js's and doctrine.js's steps of the think's preamble and of keepPlace (slice C8b6, A10): keepOrders (command.js:974), orderKeepsPlace
// (:1108) over orderFor (:941), keepDoctrine (doctrine.js:187), doctrineKeepsPlace (:904) over podNow (:170). Line for line in the source's order.
// The orders live in keys the census never saw (world.commands, world.groupCommands): read as absent (D19, CommandFns.CommandsOf and
// GroupCommandsOf; AiStandInTests is the tripwire; needs/c8b6.md), so no order lapses, marches or is obeyed, and orderFor finds none. What only a
// side with orders or a doctrine of pods reaches throws NotPorted naming what it waits on: a man played at the first keepOrders (canCommand,
// hasShot: command.js, no lane ports them yet), a side of pods at keepDoctrine (worthOf: armycost.js kitLevel, C9a; podOf is B5's, DoctrineFns.Ride.cs).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static partial class CommandFns
    {
        /// <summary>`world.commands`: a key the census never saw, read as absent: undefined (D19, AiStandInTests). Its entries' type does not exist.</summary>
        internal static bool CommandsOf(World world) => false;

        /// <summary>`world.groupCommands`: a key the census never saw, read as absent: undefined (D19, AiStandInTests).</summary>
        internal static bool GroupCommandsOf(World world) => false;

        /// <summary>
        /// command.js:941 orderFor: the order this man is to obey now, or null. commandOf (command.js:963) reads world.groupCommands and
        /// world.commands, both absent (D19): no order, null, and his record of it (fighter.order) is never made.
        /// </summary>
        internal static bool OrderFor(World world, Fighter fighter)
        {
            if (GroupCommandsOf(world) || CommandsOf(world))
                throw new NotPortedException("command.js:941 orderFor: an order in world.commands or world.groupCommands, keys the census never saw (needs/c8b6.md)");
            return false;
        }

        // ---- command.js:974 keepOrders -------------------------------------------------------------------------------------------------

        /// <summary>
        /// command.js:974 keepOrders: once a step after the formations have moved: the fight's opening hold (WORLD.openingHold, the first time:
        /// a man played who can give a side with shot its orders), an order whose giver is out lapses, the march moves on, a held formation's
        /// anchor stays put, and a man of the ranks out of them on an order is in the fight. With no orders (world.commands and
        /// world.groupCommands absent, D19) only the opening hold is written.
        /// </summary>
        public static void KeepOrders(AiData d, World world, double dt = 0)
        {
            if (world.OpeningHoldUntil == null)
            {
                Fighter giver = null;
                for (int i = 0; i < world.Fighters.Count && giver == null; i++)
                {
                    if (world.Fighters[i].Player == true)
                        throw new NotPortedException("command.js:976 keepOrders: a man played: command.js:248 canCommand and :679 hasShot (no lane ports them yet; world.formPlaces, world.commandMen: census)");
                }
                world.OpeningHoldUntil = giver != null ? world.Time + world.Tables.Config.World.OpeningHold : world.Time;
                world.JsSet("openingHoldUntil");
            }
            // (world.groupCommands and world.commands absent: nothing lapses, nothing marches.)
            if (GroupCommandsOf(world) || CommandsOf(world))
                throw new NotPortedException("command.js:981 keepOrders: world.commands or world.groupCommands, keys the census never saw (needs/c8b6.md)");
            string[] sides = { "red", "blue" };
            for (int s = 0; s < sides.Length; s++)
            {
                Formation formation = world.Formations != null && world.Formations.TryGetValue(sides[s], out Formation found) ? found : null;
                if (formation == null) continue;
                // (The order over the foot, or the side's: none.)
                for (int i = 0; i < formation.Members.Length; i++)
                {
                    Fighter fighter = world.Fighters[(int)formation.Members[i]];
                    if (!OrderFor(world, fighter)) continue;
                }
            }
        }

        // ---- command.js:1108 orderKeepsPlace ------------------------------------------------------------------------------------------

        /// <summary>command.js:1108 orderKeepsPlace: whether the order, not his place in the ranks or his standard, decides where he stands (no order: no).</summary>
        public static bool OrderKeepsPlace(World world, Fighter fighter) => OrderFor(world, fighter);
    }

    public static partial class DoctrineFns
    {
        // ---- doctrine.js:170 podNow, :187 keepDoctrine, :904 doctrineKeepsPlace -------------------------------------------------------

        /// <summary>
        /// doctrine.js:170 podNow: whether a man fights as a pod now (null off a side of pods, played, broken or out; else his podOf, B5's
        /// DoctrineFns.Ride.cs): true where the source's pod is truthy. DoctrineFns.PodNowOf gives its name.
        /// </summary>
        internal static bool PodNow(AiData d, World world, Fighter fighter)
        {
            if (fighter == null || fighter.Player == true || !DocUp(fighter) || SideDoctrine(d, world, fighter.Corner) != "pods") return false;
            return !string.IsNullOrEmpty(PodOf(fighter));
        }

        /// <summary>
        /// doctrine.js:187 keepDoctrine: once a think, each side of pods' picture of the field every DOCTRINE `every` s. No side fights by pods
        /// while inputs.doctrine reads absent (D19); one that does waits (worthOf: armycost.js kitLevel, C9a).
        /// </summary>
        public static void KeepDoctrine(AiData d, World world)
        {
            string[] sides = { "red", "blue" };
            for (int s = 0; s < sides.Length; s++)
            {
                if (SideDoctrine(d, world, sides[s]) != "pods") continue;
                throw new NotPortedException("doctrine.js:189 keepDoctrine for a side of pods: worthOf (armycost.js kitLevel, C9a), podOf");
            }
        }

        /// <summary>doctrine.js:904 doctrineKeepsPlace: whether his pod, not his place in the ranks or a wing, decides where he stands.</summary>
        public static bool DoctrineKeepsPlace(AiData d, World world, Fighter fighter)
        {
            if (!PodNow(d, world, fighter) || fighter.Pod == null) return false;
            string pod = PodOf(fighter);
            if (fighter.Mount != null) return pod == "alpha" || pod == "gamma" || pod == "epsilonHorse";
            return (fighter.Pod.Phase == "hold" || fighter.Pod.Phase == "line") && LinePod(pod) && fighter.Slot == null;
        }
    }
}
