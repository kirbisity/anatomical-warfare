// src/command.js's orders as a side's commander gives them (slice B5r: sim.js SIM_ACTIONS order, fire, group; the pad's order bar), line for
// line in the source's order: ordersFor (:202), groupsFor (:215), chosenGroup (:226), chooseGroup (:232), ordersBarred (:256), standingOrder
// (:277), rally (:293), giveOrder (:311), orderHorse (:371), shapePlaces (:393), giveFireOrder (:616), canFinalCharge (:669), holdingFire
// (:674), rallyPlaces (:700), menOf (:727), shapedPlace (:732), keepsFormation (:738), placeInShape (:747) and commandOf (:964, the order
// itself). The march an order starts (startMarch, marchOn, frontOf, becomeCharge) is CommandFns.March.cs; giveFinalCharge is
// CommandFns.FinalCharge.cs. Tables: d.Command (COMMAND, ORDER_SHAPES, COMMAND_GROUPS, COMMAND_ORDERS, MARCH_ORDERS); WORLD.rally and
// SPACING.foot are the world's config. byDoctrine (doctrine.js:167) is DoctrineFns.SideDoctrine's truth; finalChargeMade (finalcharge.js:52)
// is FinalChargeFns'. orderOver (:283) and standingHold (:359) wait on their callers (the order bar and faceexpr.js; sim.js standPosts).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class CommandFns
    {
        /// <summary>doctrine.js:167 byDoctrine: `Boolean(fighter) && Boolean(sideDoctrine(world, fighter.corner))` (sideDoctrine caches the side's).</summary>
        private static bool ByDoctrine(AiData d, World world, Fighter fighter) => fighter != null && !string.IsNullOrEmpty(DoctrineFns.SideDoctrine(d, world, fighter.Corner));

        /// <summary>The side's arms (`world.groupCommands[corner]`), or null.</summary>
        private static GroupCommand ArmsOf(World world, string corner) =>
            world?.GroupCommands != null && corner != null && world.GroupCommands.TryGetValue(corner, out GroupCommand arms) ? arms : null;

        /// <summary>`arms[group]`: the arm's own order (foot, shot or horse), or null (undefined: any other key).</summary>
        private static Command ArmOf(GroupCommand arms, string group) =>
            arms == null ? null : group == "foot" ? arms.Foot : group == "shot" ? arms.Shot : group == "horse" ? arms.Horse : null;

        /// <summary>
        /// `arms[group] = command` (null: `delete arms[group]`): GroupCommand holds the three arms COMMAND_GROUPS names, its keys in the order
        /// they came (its key log: a new arm's last, a set one keeps its place; the setter logs it).
        /// </summary>
        private static void SetArm(GroupCommand arms, string group, Command command)
        {
            if (command == null)
            {
                DeleteArm(arms, group);
                return;
            }
            switch (group)
            {
                case "foot": arms.Foot = command; break;
                case "shot": arms.Shot = command; break;
                case "horse": arms.Horse = command; break;
                default: throw new NotPortedException("command.js:349 `arms[group] = command` for an arm '" + group + "' COMMAND_GROUPS does not name (GroupCommand: foot, shot, horse)");
            }
        }

        /// <summary>`delete arms[group]` (a key it has not, or one COMMAND_GROUPS does not name: nothing).</summary>
        internal static void DeleteArm(GroupCommand arms, string group)
        {
            switch (group)
            {
                case "foot": arms.Foot = null; break;
                case "shot": arms.Shot = null; break;
                case "horse": arms.Horse = null; break;
                default: return;
            }
            arms.JsDelete(group);
        }

        /// <summary>`for (const arm of Object.keys(arms)) delete arms[arm]`.</summary>
        private static void ClearArms(GroupCommand arms)
        {
            DeleteArm(arms, "foot");
            DeleteArm(arms, "shot");
            DeleteArm(arms, "horse");
        }

        /// <summary>A side's arms made empty (`{}`): its key log begun, so the arms given orders after keep the order they came in.</summary>
        internal static GroupCommand NewArms()
        {
            var arms = new GroupCommand();
            arms.JsKeysFrom();
            return arms;
        }

        /// <summary>The side's order (`world.commands[corner]`), or null.</summary>
        private static Command SideCommandOf(World world, string corner) =>
            world?.Commands != null && corner != null && world.Commands.TryGetValue(corner, out Command command) ? command : null;

        // ---- command.js:202 ordersFor ------------------------------------------------------------------------------------------------------

        /// <summary>command.js:202 ordersFor: the orders this side (or one arm of it) may be given: all but Formation where it has no places of its own, Original where no start was kept, and the horse's own few.</summary>
        public static List<CommandOrdersTableItem> OrdersFor(AiData d, World world, string corner, string group = "all")
        {
            string[] allowed = null;
            for (int i = 0; i < d.Command.CommandGroups.Length; i++) if (d.Command.CommandGroups[i].Key == group) { allowed = d.Command.CommandGroups[i].Orders; break; }
            bool places = world?.FormPlaces != null && corner != null && world.FormPlaces.TryGetValue(corner, out OrderedMap<string, double[]> own) && own != null;
            bool start = world?.StartPlaces != null && corner != null && world.StartPlaces.TryGetValue(corner, out OrderedMap<string, double[]> began) && began != null;
            var orders = new List<CommandOrdersTableItem>();
            foreach (CommandOrdersTableItem entry in d.Command.CommandOrders) // js-for-of (COMMAND_ORDERS: read only)
                if ((entry.Places != true || places) && (entry.Start != true || start) && (allowed == null || Array.IndexOf(allowed, entry.Kind) >= 0)) orders.Add(entry);
            return orders;
        }

        // ---- command.js:215 groupsFor, :226 chosenGroup, :232 chooseGroup ---------------------------------------------------------------

        /// <summary>command.js:215 groupsFor: the arms of his side he can order apart: 'all', then each arm with anyone in it who hears him; just 'all' where there is only one.</summary>
        public static List<string> GroupsFor(AiData d, World world, Fighter by)
        {
            if (world == null || by == null) return new List<string> { "all" };
            var present = new OrderedSet<string>();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (!ReferenceEquals(fighter, by) && fighter.Corner == by.Corner && fighter.State != "out" && HearsOrders(world, fighter)) present.Add(GroupOf(fighter));
            }
            var arms = new List<string>();
            foreach (CommandGroupsTableItem entry in d.Command.CommandGroups) if (entry.Key != "all" && present.Contains(entry.Key)) arms.Add(entry.Key); // js-for-of (read only)
            if (arms.Count <= 1) return new List<string> { "all" };
            arms.Insert(0, "all");
            return arms;
        }

        /// <summary>command.js:226 chosenGroup: the arm his orders go to now ('all' unless he chose one that is still there).</summary>
        public static string ChosenGroup(AiData d, World world, Fighter by)
        {
            string chosen = world?.OrderGroups != null && by?.Corner != null && world.OrderGroups.TryGetValue(by.Corner, out string kept) && kept != null ? kept : "all";
            return GroupsFor(d, world, by).Contains(chosen) ? chosen : "all";
        }

        /// <summary>
        /// command.js:232 chooseGroup: choose the arm his orders go to: <paramref name="step"/> +1 or -1 through those he has (a number), else
        /// <paramref name="key"/> a key of COMMAND_GROUPS (one he has not: 'all'). Returns the arm chosen.
        /// </summary>
        public static string ChooseGroup(AiData d, World world, Fighter by, double? step, string key = null)
        {
            List<string> groups = GroupsFor(d, world, by);
            int now = groups.IndexOf(ChosenGroup(d, world, by));
            string next;
            if (step.HasValue)
            {
                // groups[(now + step + groups.length) % groups.length]: JS's remainder keeps the dividend's sign; a fraction or NaN reads undefined.
                double at = (now + step.Value + groups.Count) % groups.Count;
                next = at >= 0 && at < groups.Count && at == Math.Floor(at) ? groups[(int)at] : null;
            }
            else next = key != null && groups.Contains(key) ? key : "all";
            if (world.OrderGroups == null) world.OrderGroups = new OrderedMap<string, string>(jsObjectKeys: true);
            world.OrderGroups[by.Corner] = next;
            return next;
        }

        // ---- command.js:256 ordersBarred -----------------------------------------------------------------------------------------------

        /// <summary>command.js:256 ordersBarred: Battle Mode, a man of a side big enough for orders who is not its commander (his bar greyed); or a side by doctrine.</summary>
        public static bool OrdersBarred(AiData d, World world, Fighter fighter)
        {
            if (ByDoctrine(d, world, fighter) && fighter.State != "out") return true;
            return world?.BattleMode == true && SideTakesOrders(d, world, fighter) && !BattleGeneralFns.IsCommander(world, fighter);
        }

        /// <summary>command.js:283 orderOver: the order standing over this arm (its own, else the side's), or null: what a new call is told by.</summary>
        public static Command OrderOver(World world, string corner, string group = "all") =>
            (group == "all" ? null : ArmOf(ArmsOf(world, corner), group)) ?? SideCommandOf(world, corner);

        // ---- command.js:277 standingOrder ----------------------------------------------------------------------------------------------

        /// <summary>command.js:277 standingOrder: the order his side (or one arm of it) is under, or 'free': an arm's own order over the side's.</summary>
        public static string StandingOrder(World world, string corner, string group = "all")
        {
            Command own = group == "all" ? null : ArmOf(ArmsOf(world, corner), group);
            return (own ?? SideCommandOf(world, corner))?.Kind ?? "free";
        }

        // ---- command.js:293 rally ------------------------------------------------------------------------------------------------------

        /// <summary>
        /// command.js:293 rally: the order's giver, if he commands his side in Battle Mode, raises his weapon overhead a moment (physics.js
        /// rallyPose: WORLD.rally); an order on the heels of another keeps his hand up, and one in its fall eases it up from where it got to.
        /// </summary>
        internal static void Rally(AiData d, World world, Fighter by)
        {
            if (world.BattleMode != true || !CanCommand(d, world, by)) return;
            CfgWorldRally spec = world.Tables.Config.World.Rally;
            double until = world.Time + spec.Seconds;
            RallyState going = by.Rally;
            if (going == null || world.Time >= going.Until) by.Rally = new RallyState { Since = world.Time, Until = until };
            else if (going.Until - world.Time > spec.Fall) going.Until = until;
            // (In its fall: begun again at the share the hand has now, as the rise's ease reads it back from `since`.)
            else by.Rally = new RallyState { Since = world.Time - ((going.Until - world.Time) / spec.Fall) * spec.Rise, Until = until };
            by.JsSet("rally");
        }

        // ---- command.js:311 giveOrder --------------------------------------------------------------------------------------------------

        /// <summary>
        /// command.js:311 giveOrder(world, by, kind, { dir, group }): give his side (or the arm `group`) an order, `dir` ([x, z], for a charge) the
        /// way to go; 'free' takes it back (null). Null where he may not give it.
        /// </summary>
        /// <remarks><paramref name="place"/> ([x, z]; Unity only): a shape is drawn up about it instead of about the man who gives the order; null, as the page.</remarks>
        public static Command GiveOrder(AiData d, World world, Fighter by, string kind, double[] dir = null, string group = "all", double[] place = null)
        {
            if (world.Commands == null) world.Commands = new OrderedMap<string, Command>(jsObjectKeys: true);
            if (world.GroupCommands == null) world.GroupCommands = new OrderedMap<string, GroupCommand>(jsObjectKeys: true);
            // Only his side's commander gives it orders; nobody gives a side that fights by doctrine any (doctrine.js).
            if (!BattleGeneralFns.IsCommander(world, by) || ByDoctrine(d, world, by)) return null;
            // (The last charge made, the men are past hearing another order.)
            if (FinalChargeFns.FinalChargeMade(world, by.Corner)) { Refuse(world, by.Id, kind, "lastCharge"); return null; }
            if (kind == "form" && !(world.FormPlaces != null && world.FormPlaces.TryGetValue(by.Corner, out OrderedMap<string, double[]> own) && own != null)) { Refuse(world, by.Id, kind, "noPlaces"); return null; }
            bool listed = false;
            foreach (CommandOrdersTableItem entry in OrdersFor(d, world, by.Corner, group)) if (entry.Kind == kind) { listed = true; break; } // js-for-of (some)
            if (!listed) { Refuse(world, by.Id, kind, group == "horse" ? "horse" : "noPlaces"); return null; }
            // (It stands all the same: a man who comes to himself hears it then.)
            if (kind != "free" && !AnyHears(world, by, group)) Refuse(world, by.Id, kind, "nobody");
            Rally(d, world, by);
            if ((group == "all" || group == "foot") && kind != "charge") SettleStopped(d, world, by.Corner);
            if (!world.GroupCommands.TryGetValue(by.Corner, out GroupCommand arms) || arms == null) world.GroupCommands[by.Corner] = arms = NewArms();
            if (group == "horse") OrderHorse(d, world, by.Corner, kind);
            // (An order to all is to the horse too: a charge lets a waiting wing go, a hold reins it in, any other gives those held by order back to their wing's own time. It went past them, and
            // they stood on their marks while the foot charged.)
            else if (group == "all") OrderHorse(d, world, by.Corner, kind == "charge" || kind == "hold" ? kind : "free");
            if (kind == "free")
            {
                if (group == "all")
                {
                    world.Commands.Remove(by.Corner);
                    ClearArms(arms);
                }
                else SetArm(arms, group, null);
                return null;
            }
            double[] at = CommandAt(by);
            double length = dir != null ? JsMath.Hypot(dir[0], dir[1]) : 0;
            double[] way = length > 1e-6 ? new[] { dir[0] / length, dir[1] / length } : new[] { JsMath.Cos(by.Yaw), -JsMath.Sin(by.Yaw) };
            world.OrderCount = (world.OrderCount ?? 0) + 1;
            var command = new Command { Kind = kind, By = by.Id, At = at, Dir = way, Since = world.Time, Serial = world.OrderCount.Value, Group = group };
            // Hold to all or to the foot: the formation's anchor (the foot's ranks) stays where it is now.
            Formation formation = FormationNamed(world, by.Corner);
            if (kind == "hold" && formation != null && (group == "all" || group == "foot")) command.Anchor = (double[])formation.Anchor.Clone();
            // The march (and To me with a formation to keep): each man's place in the shape the side stands in now, and one offset.
            if (Array.IndexOf(d.Command.MarchOrders, kind) >= 0 || (kind == "rally" && KeepsFormation(d, world, by, group))) StartMarch(d, world, by, command);
            else if (kind == "rally") command.Places = RallyPlaces(d, world, by, group);
            // Formation: each man's own place, fixed in the world ([x, z] by his id).
            if (kind == "form") command.Places = ClonePlaces(world.FormPlaces[by.Corner]);
            // A shape: each man's place in it, fixed in the world where it was drawn up.
            if (Array.IndexOf(d.Command.OrderShapes, kind) >= 0) command.Places = ShapePlaces(d, world, by, kind, way, group, place);
            if (group == "all")
            {
                world.Commands[by.Corner] = command;
                ClearArms(arms);
            }
            else SetArm(arms, group, command);
            return command;
        }

        /// <summary>An order given and not done, noted for the screen (Unity's own: they were dropped without a word). The same standing order is told once.</summary>
        private static void Refuse(World world, double by, string kind, string why, double serial = 0)
        {
            // (Only the man played is told: a computer general's refused order would have hidden the player's own, and been told as his to whoever then took that general's command.)
            bool played = false;
            for (int i = 0; i < world.Fighters.Count && !played; i++) played = world.Fighters[i].Id == by && world.Fighters[i].Player == true;
            if (!played) return;
            OrderRefusal last = world.Refused;
            if (serial > 0 && last != null && last.Serial == serial && last.Why == why) return;
            world.Refused = new OrderRefusal { Kind = kind, Why = why, By = by, At = world.Time, Serial = serial, Number = (last?.Number ?? 0) + 1 };
        }

        // Whether any man of that arm but himself is in a state to hear him (the horse take theirs in the saddle: OrderHorse).
        private static bool AnyHears(World world, Fighter by, string group)
        {
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter man = world.Fighters[i];
                if (ReferenceEquals(man, by) || man.Corner != by.Corner || !HearsOrders(world, man) || (group != "all" && GroupOf(man) != group)) continue;
                if (InStateToHear(man) || (man.Mount != null && man.State == "up" && man.Panicked != true && man.Fled != true)) return true;
            }
            return false;
        }

        /// <summary>structuredClone of a map of places ([x, z] by id).</summary>
        private static OrderedMap<string, double[]> ClonePlaces(OrderedMap<string, double[]> places)
        {
            var copy = new OrderedMap<string, double[]>(jsObjectKeys: true);
            foreach (KeyValuePair<string, double[]> entry in places) copy[entry.Key] = entry.Value == null ? null : (double[])entry.Value.Clone(); // js-for-of (read only)
            return copy;
        }

        // ---- command.js:371 orderHorse -------------------------------------------------------------------------------------------------

        /// <summary>
        /// command.js:371 orderHorse: an order to the horse, on the riders themselves (their wing): Charge lets every held rider go; Hold reins in
        /// every rider up where he is (byOrder); Free hands those back to their wing's own time if the side still has one waiting.
        /// </summary>
        private static void OrderHorse(AiData d, World world, string corner, string kind)
        {
            // A side with no wing waiting is given one held only by the order (`ordered`: it goes at no time of its own).
            if (kind == "hold" && world.Wings == null) world.Wings = new Wings { Release = 0, By = double.PositiveInfinity, Review = 0, Ordered = true };
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Corner != corner || fighter.Mount == null || fighter.State != "up" || !HearsOrders(world, fighter)) continue;
                if (kind == "charge" && fighter.Wing != null) fighter.Wing.Held = false;
                else if (kind == "hold")
                {
                    fighter.Wing = new Wing { Side = fighter.Wing != null ? fighter.Wing.Side : Js.Or(Js.Sign(fighter.Mount.At[1]), 1), Held = true, ByOrder = true };
                    fighter.JsSet("wing");
                }
                else if (kind == "free" && fighter.Wing != null && fighter.Wing.ByOrder == true)
                {
                    fighter.Wing.ByOrder = false;
                    fighter.Wing.Held = world.Wings != null && world.Wings.Ordered != true;
                }
            }
        }

        // ---- command.js:393 shapePlaces ------------------------------------------------------------------------------------------------

        private sealed class Laid
        {
            public List<double[]> Places;
            public List<double> Fronts;
            public double Off;
        }

        /// <summary>
        /// command.js:393 shapePlaces: the places of a shape (ORDER_SHAPES) for every man of his side who hears him (in `group`), [x, z] in the
        /// world by id: laid out in the frame of `way` from where he stands, each taken by the nearest man still without one, the front first
        /// (a line's, and a deep crescent's, front rank to its shooters first).
        /// </summary>
        private static OrderedMap<string, double[]> ShapePlaces(AiData d, World world, Fighter by, string kind, double[] way, string group = "all", double[] about = null)
        {
            var men = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Corner == by.Corner && !ReferenceEquals(fighter, by) && fighter.State != "out" && fighter.Mount == null && HearsOrders(world, fighter) && (group == "all" || GroupOf(fighter) == group)) men.Add(fighter);
            }
            double[] at = about ?? CommandAt(by);
            double[] left = { -way[1], way[0] };
            // The formation the side began in: each man his own starting place, he himself standing in his.
            if (kind == "original") return StartPlaces(world, by, way, men, about);
            double edge = d.Command.Command.March.Edge;
            Arena arena = world.Arena;
            Laid Placed(double scale)
            {
                ShapeLayout layout = ShapeLayoutOf(d, kind, men.Count, scale);
                var drawn = new List<double[]>(layout.Local.Count);
                foreach (double[] local in layout.Local) drawn.Add(new[] { at[0] + way[0] * local[0] + left[0] * local[1], at[1] + way[1] * local[0] + left[1] * local[1] }); // js-for-of (map)
                double Inward(int axis, double half)
                {
                    double limit = half - edge;
                    double low = double.PositiveInfinity, high = double.NegativeInfinity;
                    foreach (double[] place in drawn) low = Js.Min(low, place[axis]); // js-for-of (Math.min(...drawn.map(...)))
                    foreach (double[] place in drawn) high = Js.Max(high, place[axis]); // js-for-of
                    if (high - low > 2 * limit) return -(high + low) / 2;
                    return high > limit ? limit - high : low < -limit ? -limit - low : 0;
                }
                double[] shift = arena != null && drawn.Count > 0 ? new[] { Inward(0, arena.HalfX), Inward(1, arena.HalfZ) } : new double[] { 0, 0 };
                var places = new List<double[]>(drawn.Count);
                foreach (double[] place in drawn) places.Add(new[] { place[0] + shift[0], place[1] + shift[1] }); // js-for-of (map)
                double Over(double value, double half) => Js.Max(0, Math.Abs(value) - (half - edge));
                double off = 0;
                if (arena != null) foreach (double[] place in places) off = off + Over(place[0], arena.HalfX) + Over(place[1], arena.HalfZ); // js-for-of (reduce)
                return new Laid { Places = places, Fronts = layout.Fronts, Off = off };
            }
            Laid close = Placed(1);
            double foot = world.Tables.Config.Spacing.Foot;
            Laid[] tries = { Placed(foot), Placed((foot + 1) / 2) };
            Laid chosen = null;
            foreach (Laid laid in tries) if (laid.Off <= close.Off + 1e-6) { chosen = laid; break; } // js-for-of (find)
            chosen = chosen ?? close;
            // The front places first; the shooters to the front rank of a line, and of a crescent more than one rank deep.
            var order = new List<(double[] Place, double Ahead)>();
            for (int index = 0; index < chosen.Places.Count; index++) order.Add((chosen.Places[index], chosen.Fronts[index]));
            Js.StableSort(order, (a, b) => b.Ahead - a.Ahead);
            var ranks = new OrderedSet<double>();
            foreach (double front in chosen.Fronts) ranks.Add(front == 0 ? 0 : front); // js-for-of (new Set(fronts): -0 and 0 one rank, as SameValueZero)
            bool shotFirst = kind == "line" || (kind == "crescent" && ranks.Count > 1);
            int Shot(Fighter fighter) => shotFirst && GroupOf(fighter) == "shot" ? 0 : 1;
            var waiting = new List<Fighter>(men);
            Js.StableSort(waiting, (a, b) => (double)(Shot(a) - Shot(b)));
            var result = new OrderedMap<string, double[]>(jsObjectKeys: true);
            foreach ((double[] Place, double Ahead) entry in order) // js-for-of
            {
                double[] place = entry.Place;
                // The nearest man of the first kind still waiting (the shot, for a line's front).
                int kindNow = Shot(waiting[0]);
                int best = -1;
                double bestApart = double.PositiveInfinity;
                for (int index = 0; index < waiting.Count; index++)
                {
                    Fighter fighter = waiting[index];
                    if (Shot(fighter) != kindNow) continue;
                    double apart = CommandApart(CommandAt(fighter), place);
                    if (apart < bestApart)
                    {
                        best = index;
                        bestApart = apart;
                    }
                }
                if (best < 0) break;
                result[Js.NumberToString(waiting[best].Id)] = place;
                waiting.RemoveAt(best);
            }
            return result;
        }

        // ---- command.js:616 giveFireOrder, :669 canFinalCharge, :674 holdingFire ---------------------------------------------------------

        /// <summary>
        /// command.js:616 giveFireOrder: Hold fire (`hold` true) or Fire at will, to every man of his side who hears him, kept on the side
        /// (world.holdFire), its serial (world.fireSerial) and giver (world.fireBy) for the call heard. Returns whether the side holds.
        /// </summary>
        public static bool GiveFireOrder(AiData d, World world, Fighter by, bool hold)
        {
            if (ByDoctrine(d, world, by)) return HoldingFire(world, by.Corner);
            Rally(d, world, by);
            if (world.HoldFire == null) world.HoldFire = new OrderedMap<string, bool>(jsObjectKeys: true);
            world.HoldFire[by.Corner] = hold;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Corner == by.Corner && !ReferenceEquals(fighter, by) && HearsOrders(world, fighter))
                {
                    fighter.HoldFire = hold;
                    fighter.JsSet("holdFire");
                }
            }
            world.OrderCount = (world.OrderCount ?? 0) + 1;
            if (world.FireSerial == null) world.FireSerial = new OrderedMap<string, double>(jsObjectKeys: true);
            world.FireSerial[by.Corner] = world.OrderCount.Value;
            // Who gave it (his id): the word is heard from where he stands (audio/firecall.js); nothing in the simulation reads it.
            if (world.FireBy == null) world.FireBy = new OrderedMap<string, double>(jsObjectKeys: true);
            world.FireBy[by.Corner] = by.Id;
            return world.HoldFire[by.Corner];
        }

        /// <summary>command.js:669 canFinalCharge: whether the man played may order his side's last charge now: he commands it and it has not been made.</summary>
        public static bool CanFinalCharge(AiData d, World world, Fighter by) => world != null && by != null && CanCommand(d, world, by) && !FinalChargeFns.FinalChargeMade(world, by.Corner);

        /// <summary>command.js:674 holdingFire: whether his side's shot is told to hold its fire.</summary>
        public static bool HoldingFire(World world, string corner) => world?.HoldFire != null && corner != null && world.HoldFire.TryGetValue(corner, out bool hold) && hold;

        // ---- command.js:700 rallyPlaces, :727 menOf --------------------------------------------------------------------------------------

        /// <summary>
        /// command.js:700 rallyPlaces: the places round him for every other man of his side (in `group`), as offsets from him ([x, z], fixed in
        /// the world): the nearest men in the nearest ring, each ring's men in the order they stand round him.
        /// </summary>
        private static OrderedMap<string, double[]> RallyPlaces(AiData d, World world, Fighter by, string group = "all")
        {
            var spec = d.Command.Command.Rally;
            double foot = world.Tables.Config.Spacing.Foot;
            double[] centre = CommandAt(by);
            var men = new List<(Fighter Fighter, double[] At)>();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Corner == by.Corner && !ReferenceEquals(fighter, by) && HearsOrders(world, fighter) && (group == "all" || GroupOf(fighter) == group)) men.Add((fighter, CommandAt(fighter)));
            }
            Js.StableSort(men, (a, b) => CommandApart(a.At, centre) - CommandApart(b.At, centre));
            var places = new OrderedMap<string, double[]>(jsObjectKeys: true);
            double ring = 0;
            while (men.Count > 0)
            {
                // (At a man's room, SPACING.foot.)
                double radius = (spec.First + ring * spec.Gap) * foot;
                double room = Js.Max(4, Math.Floor((2 * Math.PI * radius) / (spec.Spacing * foot)));
                int take = (int)Js.Min(room, men.Count);
                List<(Fighter Fighter, double[] At)> these = men.GetRange(0, take);
                men.RemoveRange(0, take);
                double AngleOf((Fighter Fighter, double[] At) entry) => JsMath.Atan2(entry.At[1] - centre[1], entry.At[0] - centre[0]);
                Js.StableSort(these, (a, b) => AngleOf(a) - AngleOf(b));
                // Spread evenly round the ring, starting from the first man's own bearing.
                double start = AngleOf(these[0]);
                for (int index = 0; index < these.Count; index++)
                {
                    double angle = start + ((double)index / these.Count) * 2 * Math.PI;
                    places[Js.NumberToString(these[index].Fighter.Id)] = new[] { JsMath.Cos(angle) * radius, JsMath.Sin(angle) * radius };
                }
                ring += 1;
            }
            return places;
        }

        /// <summary>command.js:727 menOf: the men of his side an order to `group` goes to (who hear him, on foot, not out of the fight), but him.</summary>
        private static List<Fighter> MenOf(World world, Fighter by, string group)
        {
            var men = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Corner == by.Corner && !ReferenceEquals(fighter, by) && fighter.State != "out" && fighter.Mount == null && HearsOrders(world, fighter) && (group == "all" || GroupOf(fighter) == group)) men.Add(fighter);
            }
            return men;
        }

        // ---- command.js:732 shapedPlace, :738 keepsFormation, :747 placeInShape ----------------------------------------------------------

        /// <summary>command.js:732 shapedPlace: whether an order's place for him stands in a shape (a shape's or Formation's places).</summary>
        private static bool ShapedPlace(AiData d, Command command, Fighter fighter) =>
            (command.Kind == "form" || Array.IndexOf(d.Command.OrderShapes, command.Kind) >= 0) && command.Places != null && command.Places.TryGetValue(Js.NumberToString(fighter.Id), out double[] place) && place != null;

        /// <summary>command.js:738 keepsFormation: whether any of the men To me goes to has his slot in the ranks, a place in a shape, or is on the march.</summary>
        private static bool KeepsFormation(AiData d, World world, Fighter by, string group)
        {
            foreach (Fighter fighter in MenOf(world, by, group)) // js-for-of (some)
            {
                if (fighter.Slot != null && FormationNamed(world, fighter.Formation) != null) return true;
                Command standing = CommandOver(world, fighter);
                if (standing != null && standing.By != fighter.Id && (standing.Offset != null || ShapedPlace(d, standing, fighter))) return true;
            }
            return false;
        }

        /// <summary>command.js:747 placeInShape: where a man stands in the shape his side is in now: his place on a march or in a shape, his slot, or where he is.</summary>
        private static double[] PlaceInShape(AiData d, World world, Fighter fighter)
        {
            Command standing = CommandOver(world, fighter);
            if (standing != null && standing.By != fighter.Id)
            {
                if (standing.Offset != null)
                {
                    double[] place = MarchPlace(world, OrderGiven.Of(standing), fighter);
                    if (place != null) return place;
                }
                if (ShapedPlace(d, standing, fighter)) return (double[])standing.Places[Js.NumberToString(fighter.Id)].Clone();
            }
            Formation formation = fighter.Slot != null ? FormationNamed(world, fighter.Formation) : null;
            return formation != null ? FormationFns.SlotAt(formation, fighter.Slot) : CommandAt(fighter);
        }

        /// <summary>
        /// command.js:964 commandOf: the order over his arm (its own, else his side's), whether or not he hears it, as the order itself (marchOn's
        /// `commandOf(world, fighter) !== command` is by identity; CommandFns.Orders.cs CommandOf reads it as an OrderGiven). groupOf is asked
        /// (and his commandArm set) only where world.groupCommands holds his side (the source's `?.` chain).
        /// </summary>
        private static Command CommandOver(World world, Fighter fighter)
        {
            GroupCommand arms = ArmsOf(world, fighter.Corner);
            Command own = arms != null ? ArmOf(arms, GroupOf(fighter)) : null;
            return own ?? SideCommandOf(world, fighter.Corner);
        }
    }
}
