// src/command.js's and doctrine.js's steps of the think's preamble and of keepPlace (slice C8b6, A10): keepOrders (command.js:974), orderKeepsPlace
// (:1108) over orderFor (:941), keepDoctrine (doctrine.js:187), doctrineKeepsPlace (:904) over podNow (:170). Line for line in the source's order.
// The orders live in world.commands and world.groupCommands, the census' fields since A6 (F5; CommandFns.CommandsOf and GroupCommandsOf):
// with none standing nothing lapses, marches or is obeyed, and orderFor finds none; a world holding an order throws NotPorted at keepOrders
// (command.js's orders, needs/c8b6.md). What only a side with orders or a doctrine of pods reaches throws NotPorted naming what it waits on:
// a man played at the first keepOrders (canCommand,
// hasShot: command.js, no lane ports them yet), a side of pods at keepDoctrine (worthOf: armycost.js kitLevel, C9a; podOf is B5's, DoctrineFns.Ride.cs).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static partial class CommandFns
    {
        /// <summary>Whether `world.commands` holds an order (Command): with none, or no key, there is nothing to keep or obey.</summary>
        internal static bool CommandsOf(World world) => world.Commands != null && world.Commands.Count > 0;

        /// <summary>Whether `world.groupCommands` holds an order (an arm's, GroupCommand): with none, or no key, nothing to keep or obey.</summary>
        internal static bool GroupCommandsOf(World world)
        {
            if (world.GroupCommands == null) return false;
            foreach (KeyValuePair<string, GroupCommand> arms in world.GroupCommands) if (arms.Value?.Foot != null) return true; // js-for-of (Object.values: a copy, read only)
            return false;
        }

        /// <summary>
        /// command.js:941 orderFor: the order this man is to obey now, or null. commandOf (command.js:963) reads world.groupCommands and
        /// world.commands: with no order standing, null, and his record of it (fighter.order) is never made; an order standing is not ported.
        /// </summary>
        internal static bool OrderFor(World world, Fighter fighter)
        {
            if (GroupCommandsOf(world) || CommandsOf(world))
                throw new NotPortedException("command.js:941 orderFor: an order in world.commands or world.groupCommands (commandOf, hearsOrders, fighter.order; needs/c8b6.md)");
            return false;
        }

        // ---- command.js:974 keepOrders -------------------------------------------------------------------------------------------------

        /// <summary>
        /// command.js:974 keepOrders: once a step after the formations have moved: the fight's opening hold (WORLD.openingHold, the first time:
        /// a man played who can give a side with shot its orders), an order whose giver is out lapses, the march moves on, a held formation's
        /// anchor stays put, and a man of the ranks out of them on an order is in the fight. With no order standing (world.commands and
        /// world.groupCommands absent or empty) only the opening hold is written; with one, the rest is not ported.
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
            // (No order standing: nothing lapses, nothing marches.)
            if (GroupCommandsOf(world) || CommandsOf(world))
                throw new NotPortedException("command.js:981 keepOrders: an order standing in world.commands or world.groupCommands (lapse, marchOn, anchor; needs/c8b6.md)");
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
