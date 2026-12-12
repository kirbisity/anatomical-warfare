// src/command.js's and doctrine.js's steps of the think's preamble and of keepPlace (slice C8b6, A10): keepOrders (command.js:974),
// keepDoctrine (doctrine.js:187), doctrineKeepsPlace (:904) over podNow (:170). Line for line in the source's order. orderFor (:941) and
// orderKeepsPlace (:1108) are B5's (CommandFns.Orders.cs).
// The orders live in world.commands and world.groupCommands, the census' fields since A6 (F5): with none standing nothing lapses or
// marches; an order on the march moves on by marchOn (B5r: CommandFns.March.cs). The opening hold's canCommand and hasShot for a man played are CommandFns.Can.cs (B1b-2). What only a side with
// orders reaches throws NotPorted naming what it waits on. A side of pods keeps its picture by keepDoctrine since B-CEN (worthOf's kitLevel
// is the world's, World.KitLevel; podOf is B5's, DoctrineFns.Ride.cs).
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
        /// doctrine.js:187 keepDoctrine: once a think, each side of pods' picture of the field every DOCTRINE `every` s: its middle and the
        /// enemy's (`at`, `foe`), the way to him (`axis`), the reserve, the enemy's dearest men stuck in a fight (`prizes`, by worthOf), the
        /// enemy stuck on its epsilons' or betas' points (`pinned`), his men by kind (`shot`, `gun`, `bow`, `horse`, `foot`), the line's halt
        /// and charge, a rider loose near our foot, the shot's ranks, the enemy worn down. (B-CEN: a side of pods, inputs.doctrine BodyInputs'.)
        /// </summary>
        public static void KeepDoctrine(AiData d, World world)
        {
            string[] sides = { "red", "blue" };
            var doctrine = d.Doctrine.Doctrine;
            for (int s = 0; s < sides.Length; s++)
            {
                string corner = sides[s];
                if (SideDoctrine(d, world, corner) != "pods") continue;
                world.Doctrine ??= new OrderedMap<string, Doctrine>(true);
                Doctrine known = world.Doctrine.TryGetValue(corner, out Doctrine was) ? was : null;
                if (known != null && world.Time - known.At < doctrine.Every && world.Time >= known.At) continue;
                var ours = new List<Fighter>();
                var theirs = new List<Fighter>();
                foreach (Fighter fighter in world.Fighters) // js-for-of
                {
                    if (!DocUp(fighter) || fighter.Dormant == true || fighter.Corner == "grey") continue;
                    (fighter.Corner == corner ? ours : theirs).Add(fighter);
                }
                double[] mid = Middle(ours.FindAll(man => man.Mount == null)) ?? Middle(ours);
                double[] foe = Middle(theirs);
                if (mid == null || foe == null)
                {
                    world.Doctrine[corner] = new Doctrine
                    {
                        At = world.Time, Mid = mid, Foe = foe, Axis = new double[] { 1, 0 }, Reserve = mid, Prizes = new double[0], Worn = new double[0], Pinned = new double[0],
                        Shot = new double[0], Gun = new double[0], Bow = new List<JsValue>(), Horse = new List<JsValue>(), Foot = new double[0], Hold = false,
                    };
                    continue;
                }
                double length = DocApart(mid, foe);
                if (!(length != 0)) length = 1;   // (`|| 1`: nought or NaN)
                double[] axis = { (foe[0] - mid[0]) / length, (foe[1] - mid[1]) / length };
                var spec = doctrine.Pods.Alpha;
                // (Behind the side's rearmost man on foot, if that is further back.)
                double rear = 0;
                foreach (Fighter man in ours) if (man.Mount == null) rear = Js.Min(rear, (DocAt(man)[0] - mid[0]) * axis[0] + (DocAt(man)[1] - mid[1]) * axis[1]); // js-for-of
                double back = Js.Max(spec.Behind, -rear + 6);
                double[] reserve = { mid[0] - axis[0] * back, mid[1] - axis[1] * back };
                List<double[]> ourAt = ours.ConvertAll(DocAt);
                bool EngagedWith(Fighter man, string[] pods = null)
                {
                    double[] at = DocAt(man);
                    for (int index = 0; index < ours.Count; index += 1)
                    {
                        if (pods != null && System.Array.IndexOf(pods, PodOf(ours[index])) < 0) continue;
                        if (DocApart(ourAt[index], at) < doctrine.Engaged) return true;
                    }
                    return false;
                }
                List<Fighter> engaged = theirs.FindAll(man => EngagedWith(man));
                Js.StableSort(engaged, (a, b) => WorthOf(world, b) - WorthOf(world, a));
                var prizes = new List<double>();
                for (int i = 0; i < engaged.Count && i < spec.Worthiest; i++) prizes.Add(engaged[i].Id);
                var podsOnPoints = new[] { "epsilon", "beta" };
                var pinned = new List<double>();
                foreach (Fighter man in theirs) if (EngagedWith(man, podsOnPoints)) pinned.Add(man.Id); // js-for-of (Array.prototype.filter: read only)
                var shot = new List<double>();
                var gun = new List<double>();
                var bow = new List<JsValue>();
                var horse = new List<JsValue>();
                var foot = new List<double>();
                foreach (Fighter man in theirs) // js-for-of
                {
                    Weapon weapon = man.Weapon;
                    if (weapon != null && weapon.Held && weapon.Spec.Ranged == true && weapon.Spent != true && weapon.Spec.FiresOnce != true)
                    {
                        shot.Add(man.Id);
                        if (weapon.Spec.Shot != null) gun.Add(man.Id);
                        else bow.Add(JsValue.Of(man.Id));
                    }
                    else if (man.Mount != null) horse.Add(JsValue.Of(man.Id));
                    else foot.Add(man.Id);
                }
                // The gap between the nearest of his foot and the nearest of ours: the line halts inside `halt`, goes on again past `release`.
                double gap = double.PositiveInfinity;
                List<double[]> theirAt = theirs.ConvertAll(DocAt);
                for (int index = 0; index < ours.Count; index += 1)
                {
                    if (ours[index].Mount != null) continue;
                    foreach (double[] there in theirAt) gap = Js.Min(gap, DocApart(ourAt[index], there)); // js-for-of
                }
                var line = doctrine.Line;
                bool knownHold = known?.Hold == true;
                bool hold = line.Hold && (knownHold ? gap < line.Release : gap < line.Halt);
                JsValue heldSince = hold ? (knownHold ? known.HeldSince : JsValue.Of(world.Time)) : JsValue.Null;
                DoctrineVolley volley = world.DoctrineVolley != null && world.DoctrineVolley.TryGetValue(corner, out DoctrineVolley v) ? v : null;
                if (hold && !knownHold && volley != null) volley.Count = 0;
                bool fighting = engaged.Count > 0;
                bool closing = gap < (known?.Charge == true ? line.Release : line.Halt);
                bool charge = line.Charge && (line.Hold
                    ? hold && (known?.Charge == true || fighting || (volley?.Count ?? 0) >= line.Volleys || world.Time - NumberOf(heldSince) >= line.Wait)
                    : closing);
                // An enemy rider loose (in no fight) near our foot: the pikes stay set.
                bool horseLoose = false;
                for (int index = 0; index < theirs.Count && !horseLoose; index += 1)
                {
                    Fighter man = theirs[index];
                    if (man.Mount == null || EngagedWith(man)) continue;
                    for (int at = 0; at < ours.Count; at += 1) if (ours[at].Mount == null && DocApart(ourAt[at], theirAt[index]) < line.HorseNear) { horseLoose = true; break; }
                }
                // The shot counted off into ranks along the line (DOCTRINE.pods.deltaShot `ranks`), the foremost 0.
                var shooters = new List<(double Id, double Along)>();
                foreach (Fighter man in ours) if (PodOf(man) == "deltaShot") shooters.Add((man.Id, (DocAt(man)[0] - mid[0]) * axis[0] + (DocAt(man)[1] - mid[1]) * axis[1])); // js-for-of (filter, then map: read only)
                Js.StableSort(shooters, (a, b) => b.Along - a.Along);
                double ranks = Js.Max(1, Js.Min(doctrine.Pods.DeltaShot.Ranks, shooters.Count));
                var shotRank = new OrderedMap<double, double>();
                for (int index = 0; index < shooters.Count; index += 1) shotRank[shooters[index].Id] = System.Math.Floor(index * ranks / shooters.Count);
                // The enemy worn down: in a fight with ours, wounded, or unhorsed (a knight so is the light horse's and the alpha's too).
                var worn = new List<double>();
                foreach (Fighter man in theirs) if (EngagedWith(man) || man.LastWoundedBy != null || (man.Body?.Inputs?.Mounted == true && man.Mount == null)) worn.Add(man.Id); // js-for-of (Array.prototype.filter: read only)
                world.Doctrine[corner] = new Doctrine
                {
                    At = world.Time, Mid = mid, Foe = foe, Axis = axis, Reserve = reserve, Prizes = prizes.ToArray(), Worn = worn.ToArray(), Pinned = pinned.ToArray(),
                    Shot = shot.ToArray(), Gun = gun.ToArray(), Bow = bow, Horse = horse, Foot = foot.ToArray(), Gap = gap, Hold = hold, HeldSince = heldSince,
                    Charge = charge, HorseLoose = horseLoose, ShotRank = shotRank, Ranks = ranks,
                };
            }
        }

        /// <summary>keepDoctrine's `middle(men)`: the mean of their places on the floor, or null for none.</summary>
        private static double[] Middle(List<Fighter> men)
        {
            if (men.Count == 0) return null;
            double x = 0;
            double z = 0;
            foreach (Fighter man in men) // js-for-of
            {
                double[] at = DocAt(man);
                x += at[0];
                z += at[1];
            }
            return new[] { x / men.Count, z / men.Count };
        }

        /// <summary>`world.time - heldSince`'s heldSince as a number: a time, null as 0, else NaN.</summary>
        private static double NumberOf(JsValue value) => value.Kind == JsKind.Number ? value.Number : value.Kind == JsKind.Null ? 0 : double.NaN;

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
