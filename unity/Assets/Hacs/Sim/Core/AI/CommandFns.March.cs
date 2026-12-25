// src/command.js's march (slice B5r): startMarch (:767), marchOn (:828), frontOf (:886) and becomeCharge (:911), line for line in the source's
// order. Advance and Fall back, and To me where there is a formation to keep: every man's place in the shape the side stands in, moved by one
// offset the order shares; keepOrders (CommandFns.Keep.cs) moves it on once a step. marchPlace (:815) is CommandFns.Orders.cs', meanOf,
// turnedToward CommandFns.cs', enemyLine, wayToEnemy and shutBehind CommandFns.World.cs'. `command.ref` and `fromAdvance` are ADDED keys
// (needs/b5r.md).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static partial class CommandFns
    {
        // ---- command.js:767 startMarch -----------------------------------------------------------------------------------------------------

        /// <summary>
        /// command.js:767 startMarch: on its command, every man's place in the shape the side stands in (`base`, by id), the offset they share
        /// (`offset`), the way to the enemy (`heading`); the formation's anchor where the order goes to its ranks; To me's `ref`, so the
        /// formation keeps where it stands to him (brought up first till its nearest man's place is COMMAND.march.near m from him).
        /// </summary>
        private static void StartMarch(AiData d, World world, Fighter by, Command command)
        {
            var spec = d.Command.Command.March;
            var marchBase = new OrderedMap<string, double[]>(jsObjectKeys: true);
            foreach (Fighter fighter in MenOf(world, by, command.Group)) marchBase[Js.NumberToString(fighter.Id)] = PlaceInShape(d, world, fighter); // js-for-of
            command.Base = marchBase;
            command.Offset = new double[] { 0, 0 };
            var places = new List<double[]>();
            foreach (KeyValuePair<string, double[]> entry in marchBase) places.Add(entry.Value); // js-for-of (Object.values: the ids' order)
            double[] centre = MeanOf(places) ?? CommandAt(by);
            command.Heading = WayToEnemy(world, by.Corner, centre) ?? (double[])command.Dir.Clone();
            Formation formation = FormationNamed(world, by.Corner);
            if (formation != null && (command.Group == "all" || command.Group == "foot")) command.Anchor = (double[])formation.Anchor.Clone();
            if (command.Kind != "rally") return;
            double[] him = CommandAt(by);
            double[] nearest = null;
            foreach (double[] place in places) if (nearest == null || CommandApart(place, him) < CommandApart(nearest, him)) nearest = place; // js-for-of
            double apart = nearest != null ? CommandApart(nearest, him) : 0;
            double shortOf = apart > spec.Near ? 1 - spec.Near / apart : 0;
            // (The offset is to come to `him now - ref`: nothing, standing at it; the way to him less `near`, from afar.)
            command.Ref = nearest != null ? new[] { him[0] - (him[0] - nearest[0]) * shortOf, him[1] - (him[1] - nearest[1]) * shortOf } : him;
        }

        // ---- command.js:828 marchOn ----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// command.js:828 marchOn: once a step, a march's offset moved on: the men on it, how far on the median each is from his place (the
        /// dressing), then by the order: Advance and Fall back along the way to the enemy (turned toward it at `turn` rad/s), the advance a
        /// charge once its front is within `chargeAt` m of their line, the fall back halted where any man's way back is shut; To me toward
        /// where it should stand to him.
        /// </summary>
        internal static void MarchOn(AiData d, World world, string corner, Command command, double dt)
        {
            var spec = d.Command.Command.March;
            var places = new List<double[]>();
            var lags = new List<double>();
            List<double> ids = command.Marching;
            ids.Clear();
            OrderGiven given = OrderGiven.Of(command);
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Corner != corner || !ReferenceEquals(CommandOver(world, fighter), command) || OrderFor(d, world, fighter) == null) continue;
                double[] place = MarchPlace(world, given, fighter);
                if (place == null) continue;
                places.Add(place);
                ids.Add(fighter.Id);
                // (a man on the march who is before his place waits for it: the line does not wait for him)
                double[] me = CommandAt(fighter);
                bool before = fighter.MarchesAtEase && command.Heading != null && (place[0] - me[0]) * command.Heading[0] + (place[1] - me[1]) * command.Heading[1] < 0;
                lags.Add(before ? System.Math.Abs((place[1] - me[1]) * command.Heading[0] - (place[0] - me[0]) * command.Heading[1]) : CommandApart(place, me));
            }
            if (places.Count == 0 || dt <= 0) return;
            Js.StableSort(lags, (a, b) => a - b);
            double lag = lags[lags.Count / 2];
            double dressing = Js.Max(0, Js.Min(1, (2 * spec.Dressed - lag) / spec.Dressed));
            if (command.Kind == "rally")
            {
                double[] him = CommandAt(world.Fighters[(int)command.By.Value]);
                double[] shortOf = { him[0] - command.Ref[0] - command.Offset[0], him[1] - command.Ref[1] - command.Offset[1] };
                double distance = JsMath.Hypot(shortOf[0], shortOf[1]);
                if (distance < 1e-6) return;
                double stepBy = Js.Min(distance, (distance > spec.RunFrom ? spec.Run : spec.RallyWalk) * dressing * dt);
                command.Offset = new[] { command.Offset[0] + (shortOf[0] / distance) * stepBy, command.Offset[1] + (shortOf[1] / distance) * stepBy };
                return;
            }
            KeepPace(d, world, command);
            double[] centre = MeanOf(places);
            double[] want = WayToEnemy(world, corner, centre);
            if (want == null) return;
            command.Heading = TurnedToward(command.Heading, want, spec.Turn * dt);
            double[] heading = command.Heading;
            if (command.Kind == "advance")
            {
                Front front = FrontOf(d, world, corner, command, places, centre);
                if (front.Gap <= spec.ChargeAt)
                {
                    BecomeCharge(d, world, corner, command, centre, front);
                    return;
                }
                double forward = spec.Advance * command.PaceShare * dressing * dt;
                command.Offset = new[] { command.Offset[0] + heading[0] * forward, command.Offset[1] + heading[1] * forward };
                return;
            }
            double back = spec.FallBack * command.PaceShare * dressing * dt;
            if (back <= 0) return;
            if (!GoOnBack(d, world, command, ids, places, heading))
            {
                if (command.By is double giver) Refuse(world, giver, command.Kind, "noRoom", command.Serial);
                return;
            }
            command.Offset = new[] { command.Offset[0] - heading[0] * back, command.Offset[1] - heading[1] * back };
        }

        /// <summary>How near a man falls back upon one who has stopped behind him (m), and how far to either side of his way back that one counts as behind him (m): the ranks' own spacing, and half of it.</summary>
        private const double StopApart = 1.15, StopAside = 0.6;

        /// <summary>
        /// Who can go no further back stops, and stops only himself (Unity's own; the source halted all of them where any man's way was shut): he whose own way back is shut, and he who has come up
        /// to a man who has stopped behind him. Whether anybody still goes on.
        /// </summary>
        private static bool GoOnBack(AiData d, World world, Command command, List<double> ids, List<double[]> places, double[] heading)
        {
            List<int> going = command.Going;
            going.Clear();
            for (int i = 0; i < ids.Count; i++)
            {
                if (command.Stopped != null && command.Stopped.ContainsKey(ids[i])) continue;
                if (ShutBehind(d, world, places[i], heading)) Stop(command, ids[i], places[i]);
                else going.Add(i);
            }
            if (command.Stopped == null) return true;
            // (One stopped may stop the man before him, and he the next: until nobody more is.)
            for (bool more = true; more;)
            {
                more = false;
                for (int k = going.Count - 1; k >= 0; k--)
                {
                    double[] place = places[going[k]];
                    bool shut = false;
                    foreach (KeyValuePair<double, double[]> stopped in command.Stopped) // js-for-of (some)
                    {
                        double x = place[0] - stopped.Value[0], z = place[1] - stopped.Value[1], along = x * heading[0] + z * heading[1];
                        if (along > 0 && along <= StopApart && System.Math.Abs(z * heading[0] - x * heading[1]) < StopAside) { shut = true; break; }
                    }
                    if (!shut) continue;
                    Stop(command, ids[going[k]], place);
                    going.RemoveAt(k);
                    more = true;
                }
            }
            return going.Count > 0;
        }

        private static void Stop(Command command, double id, double[] place) => (command.Stopped ??= new OrderedMap<double, double[]>())[id] = (double[])place.Clone();

        /// <summary>
        /// Another order after a fall back in which some had stopped at the field's edge: the ranks' anchor comes forward by as much as brings the slots that lie off the field back to where their men
        /// stopped; those who had gone on step up into their ranks again. For those slots alone: a man whom a tree or a wall's corner stopped has open ground behind it by now, and goes to his slot round it
        /// (the whole body is not called up to him, toward the enemy it was ordered away from).
        /// </summary>
        private static void SettleStopped(AiData d, World world, string corner)
        {
            GroupCommand arms = ArmsOf(world, corner);
            Command standing = arms?.Foot ?? SideCommandOf(world, corner);
            Formation formation = FormationNamed(world, corner);
            if (standing?.Stopped == null || standing.Heading == null || formation?.Anchor == null || world.Arena == null) return;
            double forward = 0, edge = d.Command.Command.March.Edge;
            for (int i = 0; i < formation.Members.Length; i++)
            {
                double id = formation.Members[i];
                Fighter man = world.Fighters[(int)id];
                if (man.State != "up" || man.Panicked == true || man.Fled == true || man.Slot == null || !standing.Stopped.TryGetValue(id, out double[] at)) continue;
                double[] slot = FormationFns.SlotAt(formation, man.Slot);
                if (System.Math.Abs(slot[0]) <= world.Arena.HalfX - edge && System.Math.Abs(slot[1]) <= world.Arena.HalfZ - edge) continue;
                forward = Js.Max(forward, (at[0] - slot[0]) * standing.Heading[0] + (at[1] - slot[1]) * standing.Heading[1]);
            }
            formation.Anchor = new[] { formation.Anchor[0] + standing.Heading[0] * forward, formation.Anchor[1] + standing.Heading[1] * forward };
        }

        // ---- the march at ease (Unity's own) -----------------------------------------------------------------------------------------------------

        /// <summary>No enemy nearer than this (m), an advance is a march: the men walk as they walk by themselves, at the order's pace.</summary>
        public const double EaseFrom = 15;
        /// <summary>
        /// How far ahead of him a man on the march looks (m); how much faster than the order he goes for each metre he is behind his place (1/s), and the
        /// most of that (m/s); how much slower for each metre he is before it, and the pace (m/s) under which he stands and waits; how far aside he steps at most to dress his file (m).
        /// </summary>
        private const double EaseLook = 5, EaseDress = 0.35, EaseMore = 0.15, EaseWait = 0.7, EaseLeast = 0.35, EaseAside = 1.2;

        /// <summary>
        /// The most a man on the march wanders: of his pace (a share), in his file fore and aft and to either side of it (m), and of the way he faces (rad). A man's own pace is never quite the
        /// order's, and no two men's alike; what he gains or drifts he gives back, so the march's pace is the order's.
        /// </summary>
        private const double RoamPace = 0.12, RoamAlong = 0.28, RoamAside = 0.4, RoamTurn = 0.06;

        /// <summary>A man's slow wander at a moment, -1 to 1: two unlike swings, 5 to 10 s each times <paramref name="slower"/>, their lengths and beginnings his own (<paramref name="of"/>: which of his wanders).</summary>
        private static double Roam(double id, int of, double time, double slower = 1)
        {
            double Own(int k) { double v = JsMath.Sin((id + 1) * 12.9898 + (of * 7 + k) * 78.233) * 43758.5453; return v - System.Math.Floor(v); }
            double Swing(int k) => JsMath.Sin(2 * System.Math.PI * (time / ((5 + 5 * Own(k)) * slower) + Own(k + 1)));
            return 0.62 * Swing(0) + 0.38 * Swing(2);
        }

        /// <summary>
        /// A man on an Advance with no enemy within <see cref="EaseFrom"/>: he walks the way the march goes, facing it, at its pace, a little faster or slower only to win back his place in it, and does not
        /// shuffle beside his place with his guard up. False: he is not on one, or the enemy is near, or he has his place to win back first.
        /// </summary>
        private static bool MarchAtEase(AiData d, World world, OrderGiven command, Fighter fighter, double[] place, Fighter opponent)
        {
            double[] heading = command.Heading, me = CommandAt(fighter);
            // (a rider's pace is his horse's)
            if (fighter.Mount != null || command.Kind != "advance" || command.Offset == null || heading == null || CommandApart(me, CommandAt(opponent)) <= EaseFrom) return false;
            double x = place[0] - me[0], z = place[1] - me[1];
            double along = x * heading[0] + z * heading[1], aside = x * -heading[1] + z * heading[0];
            if (along > 3 || along < -2.5 || System.Math.Abs(aside) > 3) return false;
            double id = fighter.Id, now = world.Time;
            along += RoamAlong * Roam(id, 0, now, 2);
            aside += RoamAside * Roam(id, 1, now, 1.5);
            aside = Js.Max(-EaseAside, Js.Min(EaseAside, aside));
            // (steered at twice what he is off his line, or his drift, slower than his turning, would hardly show)
            aside = 2 * aside + EaseLook * RoamTurn * Roam(id, 2, now);
            fighter.GoTo = new[] { me[0] + heading[0] * EaseLook - heading[1] * aside, 0, me[1] + heading[1] * EaseLook + heading[0] * aside };
            fighter.JsSet("goTo");
            // (A walk, as the player's own men walk: his feet lift and carry him. The fight's footwork, asked to go this far, dragged them under his upright walk, and men sank to the snow.)
            // (At the line's own pace: what he goes faster or slower by, and under which he waits, are shares of it.)
            double pace = d.Command.Command.March.Advance + (along > 0 ? Js.Min(EaseMore, EaseDress * along) : EaseWait * along);
            pace *= 1 + RoamPace * Roam(id, 3, now);
            bool waits = pace < EaseLeast;
            fighter.WalkSpeed = waits ? (double?)null : pace * command.PaceShare;
            fighter.JsSet("walkSpeed");
            fighter.Move = waits ? 0 : 1;
            fighter.JsSet("move");
            fighter.Strafe = 0;
            fighter.JsSet("strafe");
            fighter.Running = false;
            fighter.JsSet("running");
            fighter.MarchesAtEase = true;
            return true;
        }

        // ---- command.js:886 frontOf, :911 becomeCharge ---------------------------------------------------------------------------------------

        /// <summary>frontOf's answer: how far ahead the march's foremost place stands, how wide it is either side, and the gap to the enemy (Infinity: none).</summary>
        private struct Front
        {
            public double Ahead;
            public double Half;
            public double Gap;
        }

        /// <summary>
        /// command.js:886 frontOf: the march's front against the enemy, along its heading from the middle of its places, and the gap from its
        /// front to the nearest of the enemy's line ahead of it and no further aside than its width and a charge's run.
        /// </summary>
        private static Front FrontOf(AiData d, World world, string corner, Command command, List<double[]> places, double[] centre)
        {
            double[] heading = command.Heading;
            double[] left = { -heading[1], heading[0] };
            double half = 0;
            foreach (double[] place in places) // js-for-of
                half = Js.Max(half, System.Math.Abs((place[0] - centre[0]) * left[0] + (place[1] - centre[1]) * left[1]));
            // (Unity's own: the march's front is where its body's front stands, and the enemy's line where his body stands. Of ten places or more, one in ten may lie before the
            // front, and one in ten of his men before his line: a thrown rider who joined the march where he fell, far ahead among the enemy, or a man run out ahead of his ranks,
            // made a whole side's advance a charge from where it stood, and it arrived strung out. Under ten, the foremost and the nearest, as the page. Found by passes over the
            // places, each taking the next value down (or up), so that the step makes no list.)
            double ahead = double.NegativeInfinity;
            if (places.Count > 0)
            {
                int skip = places.Count / 10;
                double under = double.PositiveInfinity;
                while (true)
                {
                    double best = double.NegativeInfinity;
                    int same = 0;
                    foreach (double[] place in places) // js-for-of
                    {
                        double along = (place[0] - centre[0]) * heading[0] + (place[1] - centre[1]) * heading[1];
                        if (along >= under) continue;
                        if (along > best) { best = along; same = 1; }
                        else if (along == best) same++;
                    }
                    ahead = best;
                    if (same == 0 || skip < same) break;
                    skip -= same;
                    under = best;
                }
            }
            List<Fighter> line = EnemyLine(world, corner);
            double reach = half + d.Command.Command.March.ChargeAt;
            int inWay = 0;
            foreach (Fighter foe in line) // js-for-of
            {
                double x = foe.X[P.Pelvis * 3] - centre[0], z = foe.X[P.Pelvis * 3 + 2] - centre[1];
                if (x * heading[0] + z * heading[1] >= 0 && System.Math.Abs(x * left[0] + z * left[1]) <= reach) inWay++;
            }
            // The enemy's men in the march's way, nearest first: the one after a tenth of his line; fewer in the way than that, the furthest of them if they are all he has, else none.
            int before = line.Count / 10;
            int rank = inWay > before ? before : inWay == line.Count && inWay > 0 ? inWay - 1 : -1;
            double gap = double.PositiveInfinity;
            if (rank >= 0)
            {
                double over = double.NegativeInfinity;
                while (true)
                {
                    double best = double.PositiveInfinity;
                    int same = 0;
                    foreach (Fighter foe in line) // js-for-of
                    {
                        double x = foe.X[P.Pelvis * 3] - centre[0], z = foe.X[P.Pelvis * 3 + 2] - centre[1];
                        double along = x * heading[0] + z * heading[1];
                        if (along < 0 || System.Math.Abs(x * left[0] + z * left[1]) > reach || along <= over) continue;
                        if (along < best) { best = along; same = 1; }
                        else if (along == best) same++;
                    }
                    if (same == 0) break;
                    gap = best - ahead;
                    if (rank < same) break;
                    rank -= same;
                    over = best;
                }
            }
            return new Front { Ahead = ahead, Half = half, Gap = gap };
        }

        /// <summary>
        /// command.js:911 becomeCharge: the advance become a charge the way it was going, a new order of the same giver to the same arm; its
        /// point set back behind the line's middle far enough that the charge's widening way takes in the enemy before the whole of its front.
        /// </summary>
        private static void BecomeCharge(AiData d, World world, string corner, Command command, double[] centre, Front front)
        {
            var spec = d.Command.Command.Charge;
            double back = Js.Max(0, (front.Half - spec.Width) / spec.Spread - Js.Max(0, front.Gap) - front.Ahead);
            world.OrderCount = (world.OrderCount ?? 0) + 1;
            var charge = new Command
            {
                Kind = "charge",
                By = command.By,
                At = new[] { centre[0] - command.Heading[0] * back, centre[1] - command.Heading[1] * back },
                Dir = (double[])command.Heading.Clone(),
                Since = world.Time,
                Serial = world.OrderCount.Value,
                Group = command.Group,
                FromAdvance = command.Serial,
            };
            if (command.Group == "all") world.Commands[corner] = charge;
            else SetArm(world.GroupCommands[corner], command.Group, charge);
            // (Its horse goes with it: a wing still waiting on the flank is let go.)
            if (command.Group == "all" || command.Group == "horse") OrderHorse(d, world, corner, "charge");
        }
    }
}
