// src/command.js's part of `decide` (slice C8k, B5's that a foot fight reaches; past orderFor B5's since F5's census, fd0087d3): orderFor
// (command.js:941) with commandOf (:964), hearsOrders (:274) and groupOf (:208); inTheWay (:1019), orderedFocus (:1034), obeyOrder (:1076),
// orderKeepsPlace (:1108), placeFor (:1114) and shootFromPlace (:1160), line for line in the source's order. withinReach (:1014) and goToPlace
// (:1130) are C8b part 1's (CommandFns.World.cs).
// The order is a side's (world.commands) or an arm's (world.groupCommands: the foot's, the shot's, the horse's): one kind, command.js giveOrder's
// literal (Command, the census' MERGE), read through OrderGiven; his record of it is fighter.order (Order). Its keys past the seven are the
// census' since CENSUS-3: `final` (the last charge), `offset`, `base` and `anchor` (a march: marchPlace, :815), `places` (Formation, the
// shapes, To me: placeFor), `engage`, `leash`, `shootWithin` (standingHold's).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    /// <summary>
    /// An order standing (command.js giveOrder's entry): a side's (world.commands) or an arm's (world.groupCommands), one <see cref="Command"/>,
    /// its keys read alike. A view: nothing that reads an order here writes it.
    /// </summary>
    public sealed class OrderGiven
    {
        public string Kind;
        public bool? Final;
        public double? By;
        public double[] At;
        public double[] Dir;
        public double Since;
        public double Serial;
        public string Group;
        public OrderedMap<string, double[]> Base;
        public double[] Offset;
        /// <summary>The way a march goes (Unity reads it for the men on it: CommandFns.MarchAtEase).</summary>
        public double[] Heading;
        public double[] Anchor;
        public OrderedMap<string, double[]> Places;
        public double? Engage;
        public double? Leash;
        public double? ShootWithin;
        /// <summary>Who has fallen back as far as he can, and where he stopped (Unity's own: Command.Stopped).</summary>
        public OrderedMap<double, double[]> Stopped;
        /// <summary>The march's pace now (m/s), and whether an enemy is near any man of it (Unity's own: Command.Pace, FoeNear).</summary>
        public double Pace = double.NaN;
        public bool FoeNear;

        public static OrderGiven Of(Command c) =>
            c == null ? null : new OrderGiven
            {
                Kind = c.Kind, Final = c.Final, By = c.By, At = c.At, Dir = c.Dir, Since = c.Since, Serial = c.Serial, Group = c.Group, Base = c.Base, Offset = c.Offset, Heading = c.Heading,
                Anchor = c.Anchor, Places = c.Places, Engage = c.Engage, Leash = c.Leash, ShootWithin = c.ShootWithin, Stopped = c.Stopped, Pace = c.Pace, FoeNear = c.FoeNear,
            };
    }

    public static partial class CommandFns
    {
        private static double N(double? x) => x ?? double.NaN;

        // ---- the order's keys past the seven (CENSUS-3: the census' since its order fights) -----------------------------------------------

        /// <summary>command.final (giveFinalCharge: the last charge): truthy.</summary>
        private static bool FinalOf(OrderGiven command) => command.Final == true;

        /// <summary>command.offset (startMarch: Advance, Fall back, To me keeping the formation): the march so far, or absent (null).</summary>
        private static double[] OffsetOf(OrderGiven command) => command.Offset;

        /// <summary>command.engage (standingHold): m, or null / absent.</summary>
        private static double? EngageOf(OrderGiven command) => command.Engage;

        /// <summary>command.leash (standingHold): m, or null / absent.</summary>
        private static double? LeashOf(OrderGiven command) => command.Leash;

        /// <summary>command.shootWithin (standingHold): m, or null / absent.</summary>
        private static double? ShootWithinOf(OrderGiven command) => command.ShootWithin;

        // ---- command.js:208 groupOf, :274 hearsOrders, :964 commandOf -----------------------------------------------------------------

        /// <summary>
        /// command.js:208 groupOf: the arm a man fights in: 'horse' while mounted, else his commandArm, set once (`??=`): 'shot' if he holds a
        /// bow or gun, else 'foot'.
        /// </summary>
        public static string GroupOf(Fighter fighter)
        {
            if (fighter.Mount != null) return "horse";
            if (fighter.CommandArm == null)
            {
                Weapon weapon = fighter.Weapon;
                fighter.CommandArm = weapon != null && weapon.Held && (weapon.Spec.Shot != null || weapon.Spec.Ranged == true) ? "shot" : "foot";
            }
            return fighter.CommandArm;
        }

        /// <summary>command.js:274 hearsOrders: everyone, unless his side's orders reach only some (world.commandMen).</summary>
        private static bool HearsOrders(World world, Fighter fighter)
        {
            if (world.CommandMen == null || fighter.Corner == null || !world.CommandMen.TryGetValue(fighter.Corner, out List<JsValue> men) || men == null) return true;
            for (int i = 0; i < men.Count; i++) if (men[i].Kind == JsKind.Number && men[i].Number == fighter.Id) return true; // js-includes
            return false;
        }

        /// <summary>command.js:964 commandOf, read as an OrderGiven: the order over his arm (its own, else his side's; CommandFns.Give.cs CommandOver).</summary>
        private static OrderGiven CommandOf(World world, Fighter fighter) => OrderGiven.Of(CommandOver(world, fighter));

        private static Formation FormationNamed(World world, string key) =>
            world.Formations != null && key != null && world.Formations.TryGetValue(key, out Formation formation) ? formation : null;

        // ---- command.js:941 orderFor ------------------------------------------------------------------------------------------------------

        /// <summary>
        /// command.js:941 orderFor: the order this man is to obey now, or null (none, given by him, one he does not hear, or he is in no state
        /// to hear it). His own record of it (fighter.order) is made fresh for a new order: where it found him, whether he holds in the ranks.
        /// </summary>
        internal static OrderGiven OrderFor(AiData d, World world, Fighter fighter)
        {
            OrderGiven command = CommandOf(world, fighter);
            if (command == null || command.By == fighter.Id || (!FinalOf(command) && !HearsOrders(world, fighter))) return null;
            if (!InStateToHear(fighter)) return null;
            if (fighter.Order == null || fighter.Order.Serial != command.Serial)
            {
                Formation formation = fighter.Slot != null ? FormationNamed(world, fighter.Formation) : null;
                double[] slot = formation != null ? FormationFns.SlotAt(formation, fighter.Slot) : null;
                fighter.Order = new Order
                {
                    Serial = command.Serial,
                    // Where the order found him: his ground for a Hold.
                    Spot = CommandAt(fighter),
                    Ranks = command.Kind == "hold" && slot != null && CommandApart(slot, CommandAt(fighter)) < d.Command.Command.RanksWithin,
                    Target = null,
                    RetargetAt = double.NegativeInfinity,
                    Halted = false,
                    // On the march, a man who was in no state to hear when it was given: his place where he stands now, less the march so far.
                    Joined = OffsetOf(command) != null && PlaceIn(command.Base, fighter) == null
                        ? JsValue.OfObject(new List<JsValue> { JsValue.Of(CommandAt(fighter)[0] - command.Offset[0]), JsValue.Of(CommandAt(fighter)[1] - command.Offset[1]) })
                        : JsValue.Null,
                };
            }
            return command;
        }

        // ---- command.js:1019 inTheWay, :1034 orderedFocus --------------------------------------------------------------------------------

        /// <summary>command.js:1019 inTheWay: whether an enemy stands in the way a charge was given (the last charge: every way).</summary>
        private static bool InTheWay(AiData d, OrderGiven command, Fighter other)
        {
            if (FinalOf(command)) return true;
            var spec = d.Command.Command.Charge;
            double[] offset = { other.X[P.Pelvis * 3] - command.At[0], other.X[P.Pelvis * 3 + 2] - command.At[1] };
            double along = offset[0] * command.Dir[0] + offset[1] * command.Dir[1];
            double across = System.Math.Abs(offset[0] * -command.Dir[1] + offset[1] * command.Dir[0]);
            return along > -spec.Behind && across < spec.Width + Js.Max(0, along) * spec.Spread;
        }

        /// <summary>
        /// command.js:1034 orderedFocus(world, fighter, chosen): the man to fight under the order, after his own choice `chosen`: on a charge,
        /// the man already on him if one is, else the nearest enemy in the way given (fewest of his side on him first); otherwise `chosen`.
        /// </summary>
        public static Fighter OrderedFocus(AiData d, World world, Fighter fighter, Fighter chosen)
        {
            OrderGiven command = OrderFor(d, world, fighter);
            if (command == null || command.Kind != "charge" || chosen == null) return chosen;
            Order record = fighter.Order;
            if (WithinReach(d, fighter, chosen)) return chosen;
            Fighter kept = record.Target == null ? null : world.Fighters[(int)record.Target.Value];
            bool fresh = kept != null && kept.State == "up" && kept.Crawling != true;
            if (!fresh || world.Time >= record.RetargetAt)
            {
                record.RetargetAt = world.Time + d.Command.Command.Charge.RetargetEvery;
                var crowds = new OrderedMap<double, double>();
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter mate = world.Fighters[i];
                    if (mate != fighter && mate.Corner == fighter.Corner && mate.Order != null && mate.Order.Serial == record.Serial && mate.Order.Target != null)
                        crowds[mate.Order.Target.Value] = (crowds.TryGetValue(mate.Order.Target.Value, out double count) ? count : 0) + 1;
                }
                double[] me = CommandAt(fighter);
                Fighter best = null;
                double bestScore = double.PositiveInfinity;
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter other = world.Fighters[i];
                    if (other.Corner == fighter.Corner || other.State != "up" || other.Crawling == true || !InTheWay(d, command, other)) continue;
                    double score = CommandApart(me, CommandAt(other)) + 0.7 * (crowds.TryGetValue(other.Id, out double crowd) ? crowd : 0);
                    if (score < bestScore)
                    {
                        best = other;
                        bestScore = score;
                    }
                }
                record.Target = best != null ? best.Id : (double?)null;
            }
            Fighter target = record.Target == null ? null : world.Fighters[(int)record.Target.Value];
            // Nobody left in the way: he halts where he got to and holds there.
            if (target == null)
            {
                if (!record.Halted) record.Spot = CommandAt(fighter);
                record.Halted = true;
                return chosen;
            }
            record.Halted = false;
            fighter.Focus = target.Id;
            fighter.JsSet("focus");
            return target;
        }

        // ---- command.js:1076 obeyOrder ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// command.js:1076 obeyOrder(world, fighter, opponent, style, dt): what the order has him do this tick: 'obeyed' (it has set his
        /// footwork), 'fight' (fight the man before him, out of the ranks) or null (no order he hears, or one that leaves him to his ranks).
        /// </summary>
        public static string ObeyOrder(AiData d, World world, Fighter fighter, Fighter opponent, StyleSpec style, double dt)
        {
            fighter.MarchesAtEase = false;
            fighter.WayTo = null;
            OrderGiven command = OrderFor(d, world, fighter);
            if (command == null || opponent == null) return null;
            Order record = fighter.Order;
            if (fighter.Clinch != null || fighter.Pin != null || fighter.Pickup != null) return "fight";
            if (command.Kind == "hold" && record.Ranks) return null;
            var spec = d.Command.Command;
            if (command.Kind == "charge" && !record.Halted)
            {
                // A loaded shooter shoots his way in (the ordinary gunfight); anyone else runs at his man, then fights him.
                Weapon weapon = fighter.Weapon;
                // The last charge: the bow or the gun is done with (spent), and he runs in with the rest; a mounted man's piece stays his.
                if (FinalOf(command) && style.Ranged != null && weapon != null && weapon.Held && weapon.Spec.Ranged == true && weapon.Spec.Mounted != true)
                {
                    weapon.Spent = true;
                    weapon.JsSet("spent");
                }
                if (style.Ranged != null && weapon != null && weapon.Held && weapon.Spec.Ranged == true && weapon.Spent != true) return "fight";
                double apart = CommandApart(CommandAt(fighter), CommandAt(opponent));
                if (opponent.State != "up" || apart < Wounding.ReachOf(fighter) + Wounding.ReachOf(opponent) + spec.Charge.RunFrom) return "fight";
                fighter.GoTo = null;
                fighter.JsSet("goTo");
                fighter.Move = 1;
                fighter.JsSet("move");
                fighter.Running = true;
                fighter.JsSet("running");
                fighter.Strafe = 0;
                fighter.JsSet("strafe");
                return "obeyed";
            }
            // A place to keep: round him (To me), or his own ground (Hold, or a charge run out of men).
            double[] place = PlaceFor(d, world, command, fighter);
            if (place == null) return null;
            double away = CommandApart(place, CommandAt(fighter));
            // (Unity's own: from his place, once he has come to it. A man still on the way stopped a leash short of it for an enemy he could not reach.)
            bool come = HasCome(fighter, command, away, LeashOf(command) ?? spec.Leash, spec.Arrive);
            if (come && WithinReach(d, fighter, opponent, EngageOf(command) ?? spec.Engage))
            {
                // (Unity's own: falling back, his feet go back with the line from the first step, not only once it has left him behind by a leash: it gained no ground.)
                if (command.Kind == "fallback" && opponent.Mount == null && !AiFns.ShootsAt(world.Tables, fighter) && !BarsWay(world, fighter, opponent, place)) fighter.WayTo = place;
                return "fight";
            }
            if (SetUponOnTheWay(d, world, fighter, opponent, place)) return "fight";
            if (MarchAtEase(d, world, command, fighter, place, opponent)) return "obeyed";
            GoToPlace(d, fighter, place, opponent);
            // (Unity's own: behind his line in the mud he walks after it; a run there leaves him without breath, and further behind.)
            if (fighter.Running == true && (command.Kind == "fallback" || command.Kind == "advance" && TheMarchSparesItsWind) && fighter.Mired != null && fighter.Mired.Sunk > 0)
            {
                fighter.Running = false;
                fighter.JsSet("running");
            }
            if (away < spec.TurnFrom) ShootFromPlace(d, world, fighter, opponent, style, ShootWithinOf(command) ?? double.PositiveInfinity);
            return "obeyed";
        }

        // ---- command.js:1108 orderKeepsPlace, :1114 placeFor -------------------------------------------------------------------------

        /// <summary>command.js:1108 orderKeepsPlace: whether the order, not his place in the ranks or his standard, decides where he stands.</summary>
        public static bool OrderKeepsPlace(AiData d, World world, Fighter fighter)
        {
            OrderGiven command = OrderFor(d, world, fighter);
            return command != null && !(command.Kind == "hold" && fighter.Order.Ranks);
        }

        /// <summary>
        /// command.js:1114 placeFor(world, command, fighter): his place under the order (x, z): on the march his place in its shape moved on
        /// (marchPlace); his place in the formation or a shape, or his ring's place round the giver (To me): the order's `places`; else his own
        /// ground, where the order found him.
        /// </summary>
        public static double[] PlaceFor(AiData d, World world, OrderGiven command, Fighter fighter)
        {
            if (OffsetOf(command) != null) return MarchPlace(world, command, fighter);
            if (command.Kind == "form" || System.Array.IndexOf(d.Command.OrderShapes, command.Kind) >= 0) return PlaceIn(command.Places, fighter);
            if (command.Kind == "rally")
            {
                double[] offset = PlaceIn(command.Places, fighter);
                if (offset == null) return null;
                double[] centre = CommandAt(world.Fighters[(int)command.By.Value]);
                return new[] { centre[0] + offset[0], centre[1] + offset[1] };
            }
            return fighter.Order.Spot;
        }

        /// <summary>`places[fighter.id]`: a place by his id (undefined: null).</summary>
        private static double[] PlaceIn(OrderedMap<string, double[]> places, Fighter fighter) =>
            places.TryGetValue(Js.NumberToString(fighter.Id), out double[] place) ? place : null;

        /// <summary>`fighter.order.joined`: where he joined the march in its shape ([x, z]), or null.</summary>
        private static double[] JoinedOf(Order record)
        {
            if (!(record.Joined.Object is List<JsValue> joined)) return null;
            var place = new double[joined.Count];
            for (int i = 0; i < joined.Count; i++) place[i] = joined[i].Number;
            return place;
        }

        /// <summary>
        /// command.js:815 marchPlace(world, command, fighter): his place on the march (x, z): his slot where the order moves his formation's
        /// anchor, else his place in its shape (`base`, or where he joined it) moved by its offset.
        /// </summary>
        private static double[] MarchPlace(World world, OrderGiven command, Fighter fighter)
        {
            if (command.Stopped != null && command.Stopped.TryGetValue(fighter.Id, out double[] stopped)) return stopped;
            Formation formation = command.Anchor != null && fighter.Slot != null ? FormationNamed(world, fighter.Formation) : null;
            if (formation != null && System.Array.IndexOf(formation.Members, fighter.Id) >= 0) return FormationFns.SlotAt(formation, fighter.Slot);
            double[] start = PlaceIn(command.Base, fighter) ?? (fighter.Order?.Serial == command.Serial ? JoinedOf(fighter.Order) : null);
            return start != null ? new[] { start[0] + command.Offset[0], start[1] + command.Offset[1] } : null;
        }

        // ---- command.js:1160 shootFromPlace ----------------------------------------------------------------------------------------------

        /// <summary>
        /// command.js:1160 shootFromPlace(world, fighter, opponent, style, within = Infinity): a shooter at his place shoots from it (or spans
        /// again), as a man in the ranks does; not at a man further than `within` m.
        /// </summary>
        public static void ShootFromPlace(AiData d, World world, Fighter fighter, Fighter opponent, StyleSpec style, double within = double.PositiveInfinity)
        {
            Weapon weapon = fighter.Weapon;
            StyleRanged gun = style.Ranged != null && weapon != null && weapon.Held && weapon.Spec.Ranged == true && weapon.Spent != true ? style.Ranged : null;
            if (gun == null || opponent.State != "up" || CommandApart(CommandAt(fighter), CommandAt(opponent)) > within) return;
            if (weapon.Spec.Shot != null && !weapon.Loaded)
            {
                fighter.Reloading = true;
                fighter.JsSet("reloading");
                return;
            }
            fighter.Reloading = false;
            fighter.JsSet("reloading");
            if (fighter.Punch != null || fighter.Cooldown > 0) return;
            fighter.AimAt = opponent.Id;
            fighter.JsSet("aimAt");
            string zone = world.Rng.Next() < N(gun.HeadShare) ? "head" : "body";
            if (IntentFns.ThrowPunch(world, fighter, gun.Move ?? "shoot", zone))
            {
                fighter.Punch.Quick = true;
                fighter.Cooldown = gun.Between[0] + world.Rng.Next() * gun.Between[1];
                fighter.JsSet("cooldown");
            }
        }
    }
}
