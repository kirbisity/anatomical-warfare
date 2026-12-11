// src/command.js's and doctrine.js's steps of the think's preamble and of keepPlace (slice C8b6, A10): keepOrders (command.js:974),
// keepDoctrine (doctrine.js:187), doctrineKeepsPlace (:904) over podNow (:170). Line for line in the source's order. orderFor (:941) and
// orderKeepsPlace (:1108) are B5's (CommandFns.Orders.cs).
// The orders live in world.commands and world.groupCommands, the census' fields since A6 (F5; CommandFns.CommandsOf and GroupCommandsOf):
// with none standing nothing lapses or marches; a world holding an order throws NotPorted at keepOrders (its lapse and march, marchOn,
// needs/c8b6.md). The opening hold's canCommand and hasShot for a man played are CommandFns.Can.cs (B1b-2). What only a side with
// orders or a doctrine of pods reaches throws NotPorted naming what it waits on: a side of pods at keepDoctrine (worthOf: armycost.js
// kitLevel, C9a; podOf is B5's, DoctrineFns.Ride.cs).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static partial class CommandFns
    {
        /// <summary>Whether `world.commands` holds an order (Command): with none, or no key, there is nothing to keep or obey.</summary>
        internal static bool CommandsOf(World world) => world.Commands != null && world.Commands.Count > 0;

        /// <summary>Whether `world.groupCommands` holds an order (an arm's: the foot's, the shot's or the horse's): with none, or no key, nothing to keep or obey.</summary>
        internal static bool GroupCommandsOf(World world)
        {
            if (world.GroupCommands == null) return false;
            foreach (KeyValuePair<string, GroupCommand> arms in world.GroupCommands) if (arms.Value != null && (arms.Value.Foot != null || arms.Value.Shot != null || arms.Value.Horse != null)) return true; // js-for-of (Object.values: a copy, read only)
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
                // world.fighters.find((fighter) => fighter.player && canCommand(world, fighter) && hasShot(world, fighter)): CommandFns.Can.cs.
                for (int i = 0; i < world.Fighters.Count && giver == null; i++)
                {
                    Fighter man = world.Fighters[i];
                    if (man.Player == true && CanCommand(d, world, man) && HasShot(world, man)) giver = man;
                }
                world.OpeningHoldUntil = giver != null ? world.Time + world.Tables.Config.World.OpeningHold : world.Time;
            }
            // (A standing order nobody gave, `by` null, never lapses: standingHold, and the judge's last charge, command.js giveFinalCharge. One a man
            // gave lapses with him (`world.fighters[command.by]` out), marches (marchOn) and is anchored: not ported, and no battle of the corpus
            // holds one, so it stays a throw. A group's command (an arm's) lapses at once where its `by` is null: the final charge leaves none.)
            if (GroupCommandsOf(world)) throw new NotPortedException("command.js:981 keepOrders: an order standing in world.groupCommands (lapse, marchOn, anchor; needs/c8b6.md)");
            if (world.Commands != null)
                foreach (KeyValuePair<string, Command> standing in world.Commands)   // js-for-of (read only)
                    if (standing.Value.By != null) throw new NotPortedException("command.js:981 keepOrders: an order a man gave, standing in world.commands (lapse, marchOn; needs/c8b6.md)");
            string[] sides = { "red", "blue" };
            for (int s = 0; s < sides.Length; s++)
            {
                Formation formation = world.Formations != null && world.Formations.TryGetValue(sides[s], out Formation found) ? found : null;
                if (formation == null) continue;
                // (On the march, the anchor moved by the march's offset: none here, marchOn throws above; else the ranks stand at the order's anchor.)
                Command standingOver = world.GroupCommands != null && world.GroupCommands.TryGetValue(sides[s], out GroupCommand own) && own != null && own.Foot != null
                    ? own.Foot : (world.Commands != null && world.Commands.TryGetValue(sides[s], out Command side) ? side : null);
                if (standingOver != null && standingOver.Anchor != null) formation.Anchor = (double[])standingOver.Anchor.Clone();
                for (int i = 0; i < formation.Members.Length; i++)
                {
                    Fighter fighter = world.Fighters[(int)formation.Members[i]];
                    if (OrderFor(d, world, fighter) == null || fighter.Order.Ranks) continue;
                    fighter.InFront = true;
                    fighter.JsSet("inFront");
                    fighter.ShieldPose = null;
                    fighter.JsSet("shieldPose");
                }
            }
        }

        // (command.js:941 orderFor and :1108 orderKeepsPlace: CommandFns.Orders.cs, B5's.)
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
