// src/command.js's and doctrine.js's steps of the think's preamble and of keepPlace (slice C8b6, A10): keepOrders (command.js:974),
// keepDoctrine (doctrine.js:187), doctrineKeepsPlace (:904) over podNow (:170). Line for line in the source's order. orderFor (:941) and
// orderKeepsPlace (:1108) are B5's (CommandFns.Orders.cs).
// The orders live in world.commands and world.groupCommands, the census' fields since A6 (F5): with none standing nothing lapses or
// marches; an order on the march moves on by marchOn (B5r: CommandFns.March.cs). The opening hold's canCommand and hasShot for a man played are CommandFns.Can.cs (B1b-2). What only a side with
// orders or a doctrine of pods reaches throws NotPorted naming what it waits on: a side of pods at keepDoctrine (worthOf: armycost.js
// kitLevel, C9a; podOf is B5's, DoctrineFns.Ride.cs).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static partial class CommandFns
    {
        // ---- command.js:974 keepOrders -------------------------------------------------------------------------------------------------

        /// <summary>
        /// command.js:974 keepOrders: once a step after the formations have moved: the fight's opening hold (WORLD.openingHold, the first time:
        /// a man played who can give a side with shot its orders), an order whose giver is out lapses, the march moves on, a held formation's
        /// anchor stays put (moved by a march's offset), and a man of the ranks out of them on an order is in the fight.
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
            // An order whose giver is out of the fight lapses (`world.fighters[command.by]`: by null or a number naming no man reads undefined).
            // (Whether any order left marches is noted as they are walked: the march's copies below are made only then, so a step with no
            // march allocates none. No lapse and no march adds a key: becomeCharge sets one that is there.)
            bool armsMarch = false, sidesMarch = false;
            if (world.GroupCommands != null && world.GroupCommands.Count > 0)
                foreach (KeyValuePair<string, GroupCommand> entry in world.GroupCommands)   // js-for-of (Object.values: read only; the deletes are the arm's own keys)
                {
                    GroupCommand arms = entry.Value;
                    if (arms == null) continue;
                    if (GiverGone(world, arms.Foot)) DeleteArm(arms, "foot");
                    if (GiverGone(world, arms.Shot)) DeleteArm(arms, "shot");
                    if (GiverGone(world, arms.Horse)) DeleteArm(arms, "horse");
                    armsMarch |= arms.Foot?.Offset != null || arms.Shot?.Offset != null || arms.Horse?.Offset != null;
                }
            if (world.Commands != null && world.Commands.Count > 0)
            {
                // (A standing order nobody gave, `by` null, never lapses: standingHold.)
                List<string> lapsed = null;
                foreach (KeyValuePair<string, Command> standing in world.Commands) // js-for-of (Object.entries: a copy, read only)
                {
                    if (standing.Value.By != null && GiverGone(world, standing.Value)) (lapsed ??= new List<string>()).Add(standing.Key);
                    else sidesMarch |= standing.Value.Offset != null;
                }
                if (lapsed != null) for (int i = 0; i < lapsed.Count; i++) world.Commands.Remove(lapsed[i]);
            }
            // The march: each standing one's offset moved on (an advance may become a charge: marchOn, B5r's CommandFns.March.cs).
            // (Object.entries and Object.values are copies: becomeCharge writes world.commands[corner] or arms[group] while they are walked.)
            if (sidesMarch)
                foreach (KeyValuePair<string, Command> standing in new List<KeyValuePair<string, Command>>(world.Commands)) // js-for-of (Object.entries: a copy)
                    if (standing.Value.Offset != null) MarchOn(d, world, standing.Key, standing.Value, dt);
            if (armsMarch)
                foreach (KeyValuePair<string, GroupCommand> entry in new List<KeyValuePair<string, GroupCommand>>(world.GroupCommands)) // js-for-of (Object.entries: a copy)
                {
                    GroupCommand arms = entry.Value;
                    if (arms == null) continue;
                    // (Object.values(arms): the arms in the order they were given orders, the key log's; becomeCharge sets the arm it marches
                    // and no other, so the log walked as it stands is the copy's order and values.)
                    JsKeyLog log = ((IJsKeyLogged)arms).KeyLog;
                    int count = log?.Count ?? 3;
                    for (int i = 0; i < count; i++)
                    {
                        Command marching = ArmOf(arms, log != null ? log.KeyAt(i) : i == 0 ? "foot" : i == 1 ? "shot" : "horse");
                        if (marching != null && marching.Offset != null) MarchOn(d, world, entry.Key, marching, dt);
                    }
                }
            for (int s = 0; s < 2; s++)
            {
                string corner = s == 0 ? "red" : "blue";
                Formation formation = world.Formations != null && world.Formations.TryGetValue(corner, out Formation found) ? found : null;
                if (formation == null) continue;
                // (On the march, the anchor moved by the march's offset: the ranks go with it, and stand there when it is taken back.)
                Command standingOver = world.GroupCommands != null && world.GroupCommands.TryGetValue(corner, out GroupCommand own) && own != null && own.Foot != null
                    ? own.Foot : (world.Commands != null && world.Commands.TryGetValue(corner, out Command side) ? side : null);
                if (standingOver != null && standingOver.Anchor != null)
                    formation.Anchor = standingOver.Offset != null
                        ? new[] { standingOver.Anchor[0] + standingOver.Offset[0], standingOver.Anchor[1] + standingOver.Offset[1] }
                        : (double[])standingOver.Anchor.Clone();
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

        /// <summary>`const giver = world.fighters[command.by]; !giver || giver.state === 'out'`: an order's giver gone (none to give: by null).</summary>
        private static bool GiverGone(World world, Command command)
        {
            if (command == null) return false;
            if (command.By == null || command.By < 0 || command.By >= world.Fighters.Count || command.By != System.Math.Floor(command.By.Value)) return true;
            return world.Fighters[(int)command.By.Value].State == "out";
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
