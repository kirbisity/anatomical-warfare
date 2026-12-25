// src/riding.js's rider (slice B5): ride (riding.js:593) and what it calls that no port had, line for line in the source's order: keepLane
// (:227), reachFromShoulder (:335), contactTime (:344), steerBlow (:359), blowReach (:376), strikeInPassing (:497), styleReach (:564),
// passWidth (:573), robotJumps (:746), couchLance (:1000). The horse archer's (skirmish, resupply and their helpers) are RidingFns.Archer.cs,
// the man on foot's (standToRider) RidingFns.Foot.cs. Tables: d.Riding (RIDING), world.Tables (MOVES, STYLES, WORLD, DOG_JUMP).
// The writes are the source's: a man's and a horse's keys through their key logs (JsSet), a ride's and a blow's on their census fields.
// What the census never saw (D19) is read as absent through a named stand-in and throws where written: a blow's `dodgeSeen`, a horse's
// `hurdle` as an object (robotJumps; both behind mounted.js mountJumpOf, which throws for a robot's legs on this base).
// The player's charge (chargeAt :1029, closeOnHim :454, closeIn :425, saddleBlowAt :392, blowInPassing :1118: control.js's) and reinFrom
// (:207, ai.js keepWithHisMen: C8d's FeetPending) are not called by ride or standToRider: not ported here (b5/LIST.md).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class RidingFns
    {
        private static double N(double? x) => x ?? double.NaN;

        /// <summary>`MOVES[name]`: undefined (null) for a name MOVES lacks.</summary>
        private static MoveSpec MoveOf(Tables t, string name) => name != null && t.Moves.All.TryGetValue(name, out MoveSpec spec) ? spec : null;

        /// <summary>`STYLES[name]`: undefined (null) for a name STYLES lacks.</summary>
        private static StyleSpec StyleOf(Tables t, string name) => name != null && t.Moves.Styles.TryGetValue(name, out StyleSpec style) ? style : null;

        /// <summary>`point(fighter.x, P[`${limb[0]}Shoulder`])`: a limb of neither side has no such part (`P[...]` undefined: every coordinate NaN).</summary>
        private static double[] ShoulderOf(Fighter fighter, string limb)
        {
            char side = string.IsNullOrEmpty(limb) ? '\0' : limb[0];
            if (side == 'l') return Fighters.Point(fighter.X, P.LShoulder);
            if (side == 'r') return Fighters.Point(fighter.X, P.RShoulder);
            return new[] { double.NaN, double.NaN, double.NaN };
        }

        /// <summary>A key the census never saw, written: the record could not hold it (D19).</summary>
        private static NotPortedException Census(string site, string key) => new NotPortedException(site + ": " + key + ", a key the census never saw (needs/b5.md)");

        /// <summary>His horse's goal, set: `horse.goal = { heading, speed }`.</summary>
        private static void GoalOf(Horse horse, double heading, double speed)
        {
            horse.Goal = new Goal { Heading = heading, Speed = speed };
            horse.JsSet("goal");
        }

        // ---- riding.js:227 keepLane ---------------------------------------------------------------------------------------------------------

        /// <summary>
        /// A heading and pace turned clear of his side's other horses: each friend whose path, carried on as it goes now, will pass within
        /// `lane.gap` of his own inside `lane.look` s pushes him across (away from it; to the side he turns to if it is dead ahead) and, if it
        /// is ahead in his lane and on its feet, holds him to its pace; his own men on foot ahead near his line, as they stand, likewise.
        /// </summary>
        public static (double Heading, double Speed) KeepLane(AiData d, World world, Fighter fighter, double heading, double speed)
        {
            Horse horse = fighter.Mount;
            var lane = d.Riding.Riding.Lane;
            // (In numbers, each in its order: every rider asks of every horse and every man of his side, every step.)
            Mounted.Ways(heading, out double wantedX, out double wantedZ, out double leftX, out double leftZ);
            double mineX = 0, mineZ = 0;
            if (horse.Velocity != null) { mineX = horse.Velocity[0]; mineZ = horse.Velocity[2]; }
            double across = 0;
            double pace = speed;
            for (int i = 0; i < world.Horses.Count; i++)
            {
                Horse other = world.Horses[i];
                if (other == horse || other.Corner != horse.Corner) continue;
                double theirsX = 0, theirsZ = 0;
                if (other.Velocity != null) { theirsX = other.Velocity[0]; theirsZ = other.Velocity[2]; }
                double gapX = other.At[0] - horse.At[0], gapZ = other.At[1] - horse.At[1];
                double relativeX = theirsX - mineX, relativeZ = theirsZ - mineZ;
                double closing = relativeX * relativeX + relativeZ * relativeZ;
                double when = closing > 1e-6 ? Js.Max(0, Js.Min(lane.Look, -(gapX * relativeX + gapZ * relativeZ) / closing)) : 0;
                double thereX = gapX + relativeX * when, thereZ = gapZ + relativeZ * when;
                double apart = JsMath.Hypot(thereX, thereZ);
                if (apart >= lane.Gap) continue;
                // Which side of his way it will be: pushed to the other. Dead ahead, the side he has drawn for this pass.
                double sideways = thereX * leftX + thereZ * leftZ;
                double urgency = (1 - apart / lane.Gap) * (1 - 0.5 * when / lane.Look);
                double sign = Math.Abs(sideways) < 0.3 ? fighter.Ride?.Plan?.Side ?? 1 : -Js.Sign(sideways);
                across += sign * urgency;
                // Ahead of him in his lane (not beside): no faster than it goes. (A horse that is down goes nowhere: it is a thing lying in his
                // way, steered round by the push above as his men on foot are, never a horse to keep pace with. Held to a carcass's pace, a
                // rider sat behind it at a walk for as long as it lay ahead of him.)
                double ahead = gapX * wantedX + gapZ * wantedZ;
                if (other.State == FighterStates.Up && ahead > 0 && Math.Abs(sideways) < lane.Gap * 0.5) pace = Js.Min(pace, Js.Max(horse.Paces.Walk, JsMath.Hypot(theirsX, theirsZ) + 0.5 * Js.Max(0, ahead - 2.4)));
            }
            // Men of his own side on foot (a rider unhorsed, the foot of his line) are steered round as well, as they stand.
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter man = world.Fighters[i];
                if (man.Mount != null || man.Corner != horse.Corner || man.State == "out") continue;
                double gapX = man.X[P.Pelvis * 3] - horse.At[0], gapZ = man.X[P.Pelvis * 3 + 2] - horse.At[1];
                double ahead = gapX * wantedX + gapZ * wantedZ;
                double sideways = gapX * leftX + gapZ * leftZ;
                if (ahead < 0 || ahead > lane.Look * Js.Max(4, Math.Abs(horse.Speed)) || Math.Abs(sideways) >= lane.FootGap) continue;
                double sign = Math.Abs(sideways) < 0.3 ? fighter.Ride?.Plan?.Side ?? 1 : -Js.Sign(sideways);
                across += sign * (1 - Math.Abs(sideways) / lane.FootGap) * Js.Max(0, 1 - ahead / (lane.Look * Js.Max(4, Math.Abs(horse.Speed))));
            }
            if (across == 0) return (heading, pace);
            double push = Js.Max(-1, Js.Min(1, across)) * lane.Push;
            return (HeadingOf(wantedX + leftX * push, wantedZ + leftZ * push), pace);
        }

        // ---- riding.js:335 reachFromShoulder, :344 contactTime, :359 steerBlow, :376 blowReach --------------------------------------------------

        /// <summary>From the shoulder, how far a move reaches: the arm and, with a weapon, the weapon.</summary>
        public static double ReachFromShoulder(Fighter fighter, MoveSpec spec)
        {
            Lengths L = fighter.Body.Lengths;
            double arm = L.UpperArm + L.ForearmToFist;
            Weapon blade = spec.Path == "blade" ? Arms.BladeFor(fighter, spec) : null;
            if (spec.Reach == "weapon" && blade != null && blade.Held) return arm + (blade.Spec.Reach ?? N(blade.Spec.Length) * (spec.Mode == "thrust" ? 0.95 : 0.9));
            return arm;
        }

        /// <summary>When a move begun now lands (s), or one `from` s into it has left to land: its windup and part of its extension, at his pace with the weapon.</summary>
        public static double ContactTime(AiData d, Tables t, Fighter fighter, MoveSpec spec, double from = 0)
        {
            Weapon blade = spec.Path == "blade" ? Arms.BladeFor(fighter, spec) : null;
            double pace = blade != null && blade.Held ? (blade.Handling?.Speed ?? 1) : 1;
            double heavy = blade != null && blade.Held ? Js.Max(1, JsMath.Sqrt(N(blade.Spec.Mass) / t.Config.World.Weapons.HeavyFrom)) : 1;
            double windup = N(spec.Windup);
            double at = windup + (spec.Mode == "thrust" ? spec.ExtendShare ?? 0.75 : d.Riding.Riding.ContactAt) * (N(spec.ExtendUntil) - windup);
            return (Js.Max(0, windup - from) * heavy + Js.Max(0, at - Js.Max(from, windup))) / pace;
        }

        /// <summary>
        /// A blow from the saddle steered on while it is in the air: aimed (in his own frame, which the horse carries) at where his man will be
        /// when the blade gets there, reckoned from where he is now and the time it has left.
        /// </summary>
        public static void SteerBlow(AiData d, World world, Fighter fighter, Fighter opponent)
        {
            Punch punch = fighter.Punch;
            MoveSpec spec = punch?.Spec;
            if (spec == null || spec.Path != "blade" || spec.Couched != null || punch.At != null || punch.Target != opponent.Id || punch.Load > 0) return;
            double left = ContactTime(d, world.Tables, fighter, spec, punch.T);
            // (Past the moment the aim is passed through, it is left as it was.)
            if (left <= 0) return;
            double[] ahead = V3.Scale(V3.Sub(GroundVelocity(opponent), GroundVelocity(fighter)), left);
            punch.Aim = Fighters.ToLocal(fighter, V3.Add(V3.Add(Arms.AimPoint(world.Tables, world.Memo, opponent, punch.Zone), ahead), punch.Miss ?? new double[] { 0, 0, 0 }));
        }

        /// <summary>blowReach's `{ mark, gap, reaches }`.</summary>
        public sealed class BlowReachOf
        {
            public double[] Mark;
            public double[] Gap;
            public bool Reaches;
        }

        /// <summary>
        /// Where a blow begun now meets its man (`markOf(target)`, carried on as he goes for the time it takes to land, `t`), and whether it
        /// reaches him then: from his striking shoulder (carried on as he goes), from the saddle as far out as he leans to the mark, within
        /// `share` of the arm and blade's length. `t` null: contactTime's; `share` null: RIDING.reachShare (the source's defaults).
        /// </summary>
        public static BlowReachOf BlowReach(AiData d, World world, Fighter fighter, Fighter target, MoveSpec spec, Func<Fighter, double[]> markOf, double? t = null, double? share = null)
        {
            double time = t ?? ContactTime(d, world.Tables, fighter, spec);
            double part = share ?? d.Riding.Riding.ReachShare;
            double[] mine = GroundVelocity(fighter);
            double[] mark = V3.Add(markOf(target), V3.Scale(GroundVelocity(target), time));
            double[] sitting = ShoulderOf(fighter, spec.Limb);
            bool leaning = fighter.Mount != null && spec.Path == "blade" && spec.Couched == null;
            double[] shoulder = V3.Add(leaning ? Mounted.LeanedShoulder(world, fighter, sitting, V3.Sub(mark, V3.Scale(mine, time))) : sitting, V3.Scale(mine, time));
            double[] gap = V3.Sub(mark, shoulder);
            return new BlowReachOf { Mark = mark, Gap = gap, Reaches = V3.Length(gap) <= ReachFromShoulder(fighter, spec) * part };
        }

        // ---- riding.js:497 strikeInPassing ----------------------------------------------------------------------------------------------------

        /// <summary>
        /// A blow that will land as the two of them pass: for each move of his style, where his shoulder and his mark will be when it lands
        /// (both carried on as they go now), and whether it reaches then, in front of or beside him (not behind). Thrown, it is aimed at where
        /// the mark will be. A rider draws his move for the pass by his style's weights and makes it when its moment comes. True if thrown.
        /// </summary>
        public static bool StrikeInPassing(AiData d, World world, Fighter fighter, Fighter target, OrderedMap<string, double> attacks, Func<Fighter, double[]> markOf, Func<MoveSpec, string> zoneOf, double[] forward)
        {
            if (fighter.Punch != null || fighter.Cooldown > 0) return false;
            Tables t = world.Tables;
            var riding = d.Riding.Riding;
            var usable = new OrderedMap<string, double>();
            var choices = new OrderedMap<string, double>();
            var aims = new OrderedMap<string, double[]>();
            double[] mine = GroundVelocity(fighter);
            double[] theirs = GroundVelocity(target);
            Ride ride = fighter.Mount != null ? fighter.Ride : null;
            var entries = new List<KeyValuePair<string, double>>();
            foreach (KeyValuePair<string, double> entry in attacks) entries.Add(entry); // js-for-of (Object.entries: a copy)
            for (int i = 0; i < entries.Count; i++)
            {
                string name = entries[i].Key;
                double weight = entries[i].Value;
                MoveSpec spec = MoveOf(t, name);
                if (spec == null || spec.Kind != "strike" || !string.IsNullOrEmpty(spec.With) || spec.Path == "aim") continue;
                Weapon blade = spec.Path == "blade" ? Arms.BladeFor(fighter, spec) : null;
                if (spec.Reach == "weapon" && !(blade != null && blade.Held)) continue;
                if (spec.Limb.EndsWith("Foot", StringComparison.Ordinal) || spec.Limb.EndsWith("Knee", StringComparison.Ordinal)) continue;
                double time = ContactTime(d, t, fighter, spec);
                if (time > riding.LookAhead) continue;
                usable[name] = weight;
                BlowReachOf reach = BlowReach(d, world, fighter, target, spec, markOf, time);
                if (!reach.Reaches) continue;
                // Passing fast, the blow is timed to land as they pass nearest (abreast), not at the first moment it could reach.
                double[] relative = V3.Sub(theirs, mine);
                double pace = V3.Length(relative);
                if (pace > riding.Passing)
                {
                    if (spec.Mode == "thrust")
                    {
                        // A point is driven along the line he rides at his man: it lands while the man is still ahead, within `cone` of that line.
                        if (V3.Dot(V3.Normalize(reach.Gap), V3.Scale(relative, -1 / pace)) < JsMath.Cos(riding.Cone)) continue;
                    }
                    else
                    {
                        double[] now = V3.Sub(markOf(target), ShoulderOf(fighter, spec.Limb));
                        double nearest = -V3.Dot(now, relative) / (pace * pace);
                        if (nearest > time + riding.Early) continue;
                    }
                }
                double[] flat = V3.Normalize(new[] { reach.Gap[0], 0, reach.Gap[2] });
                if (forward != null && V3.Dot(flat, forward) < -0.2) continue;
                choices[name] = weight;
                aims[name] = reach.Mark;
            }
            string move;
            if (ride != null)
            {
                // His move for the pass, drawn by his style's weights (not whichever comes into its moment first), made when its moment comes.
                if (ride.Pick == null)
                {
                    ride.Pick = WeightedPick(usable, world.Rng);
                    ride.JsSet("pick");
                }
                // Close and slow (a mêlée, not a pass): a move that cannot be made from here is not waited for; he draws again from those that can.
                if (!Has(choices, ride.Pick) && V3.Length(V3.Sub(theirs, mine)) <= riding.Passing && choices.Count > 0)
                {
                    ride.Pick = WeightedPick(choices, world.Rng);
                    ride.JsSet("pick");
                }
                move = !Has(choices, ride.Pick) ? null : ride.Pick;
            }
            else move = WeightedPick(choices, world.Rng);
            if (string.IsNullOrEmpty(move)) return false;
            MoveSpec made = MoveOf(t, move);
            if (!IntentFns.ThrowPunch(world, fighter, move, zoneOf(made))) return false;
            if (ride != null)
            {
                ride.Pick = null;
                ride.JsSet("pick");
            }
            double[] miss = fighter.Punch.Miss ?? new double[] { 0, 0, 0 };
            if (fighter.Mount != null)
            {
                // From the saddle: aimed where the mark will be relative to him when it lands, in his own frame, which the horse carries on.
                double time = ContactTime(d, t, fighter, made);
                fighter.Punch.Aim = Fighters.ToLocal(fighter, V3.Add(V3.Sub(aims[move], V3.Scale(mine, time)), miss));
                fighter.Punch.RideOffset = fighter.Yaw - fighter.Mount.Yaw;
            }
            else
            {
                // Aimed where the mark will be, in the world (the aim follows as he moves), off it as his hand would be.
                fighter.Punch.At = V3.Add(aims[move], miss);
            }
            fighter.Cooldown = riding.Rest;
            fighter.JsSet("cooldown");
            return true;
        }

        /// <summary>`choices[key] !== undefined` (a key the object has: its weights are numbers).</summary>
        private static bool Has(OrderedMap<string, double> map, string key) => key != null && map.ContainsKey(key);

        // ---- riding.js:564 styleReach, :573 passWidth ---------------------------------------------------------------------------------------

        /// <summary>From the shoulder, the furthest any strike of his style reaches (0.7 m at least).</summary>
        public static double StyleReach(Tables t, Fighter fighter, StyleSpec style)
        {
            double most = double.NegativeInfinity;
            foreach (KeyValuePair<string, double> entry in style.Attacks) // js-for-of (Object.keys)
            {
                MoveSpec spec = MoveOf(t, entry.Key);
                most = Js.Max(most, spec?.Kind == "strike" ? ReachFromShoulder(fighter, spec) : 0);
            }
            return Js.Max(most, 0.7);
        }

        /// <summary>How far to one side of his man (m) a rider rides his line: beside a man on foot within reach from the saddle; a rider, or with a couched lance, the mount's table.</summary>
        public static double PassWidth(World world, Fighter fighter, Fighter opponent, StyleSpec style, StyleCouchedCharge lance)
        {
            var mount = world.Tables.Config.World.Mount;
            // (Two horses must go by each other: against a rider no nearer than their bodies and the men's legs let them. 0.7 m left the barrels five centimetres.)
            if (lance != null) return opponent.Mount != null && fighter.Mount != null ? Js.Max(mount.PassLance, Mounted.PassRoom(fighter.Mount, opponent.Mount)) : mount.PassLance;
            if (opponent.Mount != null) return mount.PassMounted;
            double drop = Fighters.Point(fighter.X, P.RShoulder)[1] - Arms.AimPoint(world.Tables, world.Memo, opponent, MarkZone(opponent, fighter))[1];
            double reach = StyleReach(world.Tables, fighter, style) * mount.PassReach;
            double beside = JsMath.Sqrt(Js.Max(0, JsMath.Pow(reach, 2) - drop * drop)) + fighter.Body.Lengths.ShoulderSpan / 2;
            return Js.Max(mount.Pass, beside);
        }

        // ---- riding.js:593 ride -----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// riding.js:593 ride(world, fighter, opponent, style, dt, { gunfight }): a rider's turn (in place of the AI's footwork and blows on
        /// foot): his horse's goal at his man (charge, past, wheel; beside him in a mêlée), a horse archer's ring and shot, a gun's ring, the
        /// blow in passing or the couched lance. `gunfight` is the AI's shooting. Always handles the turn (true).
        /// </summary>
        public static bool Ride(AiData d, World world, Fighter fighter, Fighter opponent, StyleSpec style, double dt, RideOptions options)
        {
            GunfightFn gunfight = options?.Gunfight;
            Tables t = world.Tables;
            var riding = d.Riding.Riding;
            var mount = t.Config.World.Mount;
            Horse horse = fighter.Mount;
            horse.GoalAt = world.Time;
            horse.JsSet("goalAt");
            fighter.GoTo = null;
            fighter.JsSet("goTo");
            double[] me = { horse.At[0], 0, horse.At[1] };
            // Where he will be when I get there (as he goes now), not where he is.
            double[] now = opponent.Mount != null ? new[] { opponent.Mount.At[0], 0, opponent.Mount.At[1] } : Fighters.Point(opponent.X, P.Pelvis);
            double[] theirs = GroundVelocity(opponent);
            double lead = Js.Min(riding.LeadMost, JsMath.Hypot(now[0] - me[0], now[2] - me[2]) / Js.Max(4, Math.Abs(horse.Speed)));
            double[] target = V3.Add(now, V3.Scale(theirs, lead));
            double[] to = { target[0] - me[0], 0, target[2] - me[2] };
            double distance = JsMath.Hypot(to[0], to[2]);
            double[] along = distance > 1e-6 ? new[] { to[0] / distance, 0, to[2] / distance } : AheadOf(horse.Yaw);
            double[] forward = AheadOf(horse.Yaw);
            // (The way he rides is turned clear of his friends' horses, and from the arena's edge.)
            // Turning towards a point `room` m off, he is slowed to a pace his turning circle fits inside.
            void SetGoal(double heading, double speed, double room = double.PositiveInfinity)
            {
                double off = heading - horse.Yaw;
                off = JsMath.Atan2(JsMath.Sin(off), JsMath.Cos(off));
                if (Math.Abs(off) > riding.Wheel.From) speed = Js.Min(speed, WheelPace(d, t, horse, room));
                (double Heading, double Speed) clear = KeepLane(d, world, fighter, heading, speed);
                GoalOf(horse, Mounted.SteerInside(world, horse, clear.Heading, null, new[] { target[0], target[2] }, opponent.Corner), clear.Speed);
            }
            // A man down (or getting up) is let be: walk on, round him.
            if (opponent.State != "up")
            {
                SetGoal(HeadingOf(-along[2], along[0]), horse.Paces.Walk);
                return true;
            }
            // A robot dog's jumps (RIDING.robot).
            if ((horse.Spec as RobotDog)?.Legs != null) RobotJumps(d, world, fighter, opponent, distance, along, style);
            // A bow (a gun) from the saddle: the horse archer's way of fighting (skirmish).
            StyleRanged gun = style.Ranged != null && fighter.Weapon != null && fighter.Weapon.Held && fighter.Weapon.Spent != true ? style.Ranged : null;
            if (gun != null && fighter.Weapon.Spec.Bow == true)
            {
                Skirmish(d, world, fighter, opponent, gun, distance, along, SetGoal);
                return true;
            }
            if (gun != null)
            {
                // A gun (the three-eyed gun): round him at a canter, his man on the bow side, shooting as on foot.
                gunfight(world, fighter, opponent, distance, gun, dt);
                // (A turret on a robot's back, its man too near to ride round: it stands and turns to face him.)
                if (fighter.Weapon.Spec.Turret != null && distance < riding.Robot.TurretStand)
                {
                    SetGoal(HeadingOf(along[0], along[2]), 0);
                    return true;
                }
                var spec = riding.Archer;
                RideOrNew(fighter);
                if (fighter.Ride.Plan == null) DrawPass(d, world, fighter.Ride, world.Time);
                // On the left: the heading a quarter turn clockwise of the way to him, turned in or out to keep the ring (his own, a little different each).
                double radius = spec.GunRadius * (1 + fighter.Ride.Plan.Aim);
                SetGoal(RingHeading(d, HeadingOf(along[0], along[2]), distance, radius, null, spec.Inward, double.PositiveInfinity), horse.Paces.Canter);
                return true;
            }
            // Out of arrows, with his side's train on the field (a level's `train`: the camels with fresh sheaves): back to it for more.
            if (style.Ranged != null && fighter.Weapon != null && fighter.Weapon.Held && fighter.Weapon.Spec.Bow == true && TrainOf(world, fighter.Corner) != null
                && (ResuppliedOf(fighter) ?? 0) < riding.Archer.Resupply.Loads)
            {
                Resupply(d, world, fighter, SetGoal, dt);
                return true;
            }
            if (style.Ranged != null && fighter.Weapon != null && fighter.Weapon.Held) Arms.DropWeapon(world, fighter, "dropped");
            RideOrNew(fighter);
            Ride ride = fighter.Ride;
            if (ride.Plan == null) DrawPass(d, world, ride, world.Time);
            StyleCouchedCharge lance = style.CouchedCharge != null && fighter.Weapon != null && fighter.Weapon.Held && fighter.Weapon.Kind == style.Weapon ? style.CouchedCharge : null;
            double ahead = V3.Dot(along, forward);
            bool impatient = KeepPatience(d, world, fighter, ride);
            // To one side of him, his weapon side (the right): pass to his left.
            double reach = StyleReach(t, fighter, style);
            double pass = PassWidth(world, fighter, opponent, style, lance);
            double[] leftOfLine = { -along[2], 0, along[0] };
            // Two riders close and going the same way: a mêlée, not a pass; so does a rider who has ridden past his man three times or long
            // enough without striking him: he rides in beside him.
            bool together = lance == null && ((opponent.Mount != null && distance < riding.Melee.Within && V3.Length(V3.Sub(theirs, GroundVelocity(fighter))) < riding.Melee.Closing) || impatient);
            if (together)
            {
                double[] alongside = V3.Add(target, V3.Scale(leftOfLine, pass));
                double[] aim = { alongside[0] - me[0], alongside[2] - me[2] };
                double gap = JsMath.Hypot(aim[0], aim[1]);
                // His man in reach of his blade from where he is: he stops and turns on the spot to put him on his weapon side. Two riders
                // slowly chasing places beside one another take it in turns (drawn, every few seconds) to stand and let the other come.
                double[] shoulder = Fighters.Point(fighter.X, P.RShoulder);
                double[] mark = Arms.AimPoint(t, world.Memo, opponent, MarkZone(opponent, fighter));
                if (opponent.Mount != null && world.Time >= (ride.RollAt ?? 0))
                {
                    ride.Stand = world.Rng.Next() < riding.Melee.Standing;
                    ride.RollAt = world.Time + riding.Melee.Reroll;
                }
                bool stand = opponent.Mount != null && ride.Stand == true && V3.Length(theirs) < riding.Melee.Still;
                if (stand || JsMath.Hypot(mark[0] - shoulder[0], mark[1] - shoulder[1], mark[2] - shoulder[2]) <= reach * riding.ReachShare) SetGoal(JsMath.Atan2(-along[0], -along[2]), 0);
                else SetGoal(gap > 0.3 ? HeadingOf(aim[0], aim[1]) : opponent.Mount?.Yaw ?? horse.Yaw, Js.Max(riding.Melee.Slowest * Js.Min(1, gap), Js.Min(horse.Paces.Canter, V3.Length(theirs) + riding.Melee.CloseIn * gap)), gap);
                ride.Phase = "charge";
                ride.JsSet("phase");
            }
            else if (ride.Phase == "charge")
            {
                // Each charge on a line of its own, a little off the one he would ride, and a little less than flat out.
                double[] passAt = V3.Add(target, V3.Scale(leftOfLine, pass + ride.Plan.Aim * (lance != null ? 0.3 : 1)));
                // His own foot in the way: round the end of them first (RIDING.flank).
                double[] round = RoundOwnFoot(d, world, fighter, me, target);
                double[] aim = round != null ? new[] { round[0] - me[0], round[2] - me[2] } : new[] { passAt[0] - me[0], passAt[2] - me[2] };
                // The line held (WORLD.mount.chargeSteer: his man's side-steps not followed), turned onto him only in the last moment.
                double heading = Mounted.ChargeLine(world, fighter, horse, HeadingOf(aim[0], aim[1]), dt, opponent, true);
                SetGoal(heading, world.Time < ride.HoldUntil ? 0 : ChargePace(d, horse, distance) * ride.Plan.Pace);
                if (ahead < -0.1 || distance < 1)
                {
                    ride.Phase = "past";
                    ride.JsSet("phase");
                    ride.Pick = null;
                    ride.JsSet("pick");
                    ride.Passes = N(ride.Passes) + 1;
                }
            }
            else if (ride.Phase == "past")
            {
                // Ridden past: on, straight, until there is room to turn (at a canter on a horse that has spent its wind: RIDING.wind).
                SetGoal(horse.Yaw, horse.Tire > riding.Wind.Fresh ? horse.Paces.Canter : horse.Paces.Gallop);
                // (Or sooner, with the arena's edge coming.)
                if (distance > mount.WheelAt || horse.Goal.Heading != horse.Yaw)
                {
                    ride.Phase = "wheel";
                    ride.JsSet("phase");
                    DrawPass(d, world, ride, world.Time);
                }
            }
            else if (lance != null && distance < riding.Wheel.Clear && ahead < JsMath.Cos(0.45))
            {
                // A lancer whose man is too near to bring the point round on (inside the circle his horse wheels on): on, straight, for room.
                ride.Phase = "past";
                ride.JsSet("phase");
                SetGoal(horse.Yaw, horse.Paces.Gallop);
            }
            else
            {
                // Wheeling round (to the side he has drawn if his man is behind him): slowed to a pace his turning circle fits the room he has,
                // then the charge again once his man is ahead (and he has made up his mind).
                double[] round = RoundOwnFoot(d, world, fighter, me, target);
                double turning = round != null ? HeadingOf(round[0] - me[0], round[2] - me[2]) : JsMath.Atan2(-along[2], along[0]) - ride.Plan.Side * (ahead < 0 ? riding.Noise.Wheel : 0);
                SetGoal(turning, mount.TurnSpeed, round != null ? JsMath.Hypot(round[0] - me[0], round[2] - me[2]) : distance);
                if (ahead > JsMath.Cos(0.45) && world.Time >= ride.HoldUntil)
                {
                    ride.Phase = "charge";
                    ride.JsSet("phase");
                }
            }
            if (fighter.Punch != null) SteerBlow(d, world, fighter, opponent);
            if (fighter.Punch != null || fighter.Cooldown > 0) return true;
            if (lance != null)
            {
                if (ride.Phase == "charge") CouchLance(d, world, fighter, opponent, lance);
                return true;
            }
            // A blow in passing: at a man on foot, his head or body from above; at a rider, his body.
            string zone = MarkZone(opponent, fighter);
            StrikeInPassing(d, world, fighter, opponent, style.Attacks, who => Arms.AimPoint(t, world.Memo, who, zone), spec => Array.IndexOf(spec.Zones, zone) >= 0 ? zone : spec.Zones[0], forward);
            return true;
        }

        /// <summary>`fighter.ride ??= { phase: 'charge' }`.</summary>
        private static void RideOrNew(Fighter fighter)
        {
            if (fighter.Ride != null) return;
            fighter.Ride = new Ride { Phase = "charge" };
            fighter.Ride.JsKeysFrom("phase");   // (the literal's keys: Ride is key-logged, FIX-M16)
        }

        /// <summary>`world.trains?.[corner]`: his side's train, or null.</summary>
        private static Train TrainOf(World world, string corner) => world.Trains != null && world.Trains.TryGetValue(corner, out Train train) ? train : null;

        /// <summary>`fighter.resupplied`: the fresh quivers he has had from the train (absent: none).</summary>
        internal static double? ResuppliedOf(Fighter fighter) => fighter.Resupplied;

        // ---- riding.js:746 robotJumps -------------------------------------------------------------------------------------------------------

        /// <summary>A robot dog's jumps (RIDING.robot): over a hurdle in its way, aside from a blow wound up at it, at its man in a charge with nothing but its body.</summary>
        public static void RobotJumps(AiData d, World world, Fighter fighter, Fighter opponent, double distance, double[] along, StyleSpec style)
        {
            Horse horse = fighter.Mount;
            if (Mounted.MountJumpBlocked(world, horse) != null) return;
            var spec = d.Riding.Riding.Robot;
            MountJumpModel model = Mounted.MountJumpOf(world, horse);
            DogJump dogJump = world.Tables.RobotDogs.DogJump;
            // Over what is in its way: from where it is off and rising by the time it gets there (at a run, it keeps its run and pushes up; slower, it leaps).
            HorseHurdle hurdle = horse.Hurdle;
            if (hurdle != null && hurdle.Distance <= Mounted.MountJumpLead(world, horse))
            {
                Mounted.MountJump(world, horse, System.Math.Abs(horse.Speed) > model.V * JsMath.Cos(dogJump.Angle.Leap) ? "up" : "leap", horse.Yaw);
                return;
            }
            // A blow wound up at it, by a man near enough to land it: aside and away (once a blow, by a chance).
            Punch blow = opponent.Punch;
            // (Only if it can be off the ground before the blow comes: its crouch and push take a moment, standing there.)
            double offIn = dogJump.Crouch + (2 * model.Stroke) / Js.Max(0.1, model.V);
            if (blow != null && blow.Spec.Path != "aim" && blow.Target == fighter.Id && (blow.Spec.Windup ?? 0) - blow.T > offIn && PunchDodgeSeenOf(blow) != fighter.Id)
            {
                blow.DodgeSeen = fighter.Id;
                WeaponSpec weapon = opponent.Weapon != null && opponent.Weapon.Held ? opponent.Weapon.Spec : null;
                double reach = (weapon != null && weapon.Ranged != true ? (weapon.Length ?? double.NaN) : 0) + opponent.Body.Lengths.UpperArm + opponent.Body.Lengths.ForearmToFist + spec.DodgeReach;
                if (distance < reach && world.Rng.Next() < spec.Dodge)
                {
                    // Off his line: away from him and to one side (the side it is already turned to), at the dodge's angle.
                    double away = HeadingOf(-along[0], -along[2]);
                    double side = Js.Or(Js.Sign(JsMath.Sin(horse.Yaw - away)), 1);
                    Mounted.MountJump(world, horse, "aside", away + side * (System.Math.PI / 3));
                    return;
                }
            }
            // Its body its only weapon (no blow in its style): in its charge, at him from a leap's reach off.
            bool unarmed = (style.Attacks == null || style.Attacks.Count == 0) && style.Ranged == null;
            double ahead = V3.Dot(along, AheadOf(horse.Yaw));
            if (unarmed && fighter.Ride?.Phase == "charge" && ahead > 0.9 && distance >= spec.Leap[0] * model.Reach && distance <= spec.Leap[1] * model.Reach)
                Mounted.MountJump(world, horse, "leap", HeadingOf(along[0], along[2]));
        }

        /// <summary>`blow.dodgeSeen`: the robot dog that has seen this blow coming (once a blow, it dodges).</summary>
        internal static double? PunchDodgeSeenOf(Punch blow) => blow.DodgeSeen;

        // ---- riding.js:1000 couchLance ------------------------------------------------------------------------------------------------------

        /// <summary>The lance couched when the point is about to meet him: its carry and drive do the rest (MOVES couched). True if it was.</summary>
        public static bool CouchLance(AiData d, World world, Fighter fighter, Fighter opponent, StyleCouchedCharge lance)
        {
            MoveSpec spec = MoveOf(world.Tables, lance.Move);
            double[] mine = GroundVelocity(fighter);
            double[] theirs = GroundVelocity(opponent);
            double time = d.Riding.Riding.CouchAhead;
            double[] shoulder = V3.Add(Fighters.Point(fighter.X, P.RShoulder), V3.Scale(mine, time));
            double[] mark = V3.Add(Arms.AimPoint(world.Tables, world.Memo, opponent, "body"), V3.Scale(theirs, time));
            if (V3.Length(V3.Sub(mark, shoulder)) > ReachFromShoulder(fighter, spec) || !IntentFns.ThrowPunch(world, fighter, lance.Move, "body")) return false;
            fighter.Cooldown = d.Riding.Riding.Rest;
            fighter.JsSet("cooldown");
            return true;
        }
    }
}
