// src/physics/mounted.js:500-778 (slice C7.5b; the state ported whole by B9r): a robot dog's jump and the turret on its back. Their state (a
// robot's spec keys, `horse.air`, `horse.lift`, `horse.jumpReadyAt`, `horse.kick`, `weapon.turret`) is E4a's census types (Air, Model, Kick,
// Turret), written here as the source writes it: the jump (mountJump, stepMountJump), the turret laid by its motors (stepTurret, turretLaid)
// and its recoil into the gun and the robot (turretRecoil). The frame functions (turretPivot, robotDirection, turretLine) as the source has
// them. See Mounted.cs for the file's plan.
using System;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>
    /// mounted.js:510 mountJumpOf's result `{ v, stroke, push, height, reach }` (m/s, m, body weights, m, m): a fresh object each call. A jump
    /// keeps it in `horse.air.model` (the census' Model, <see cref="Mounted.ModelOf"/>: the same five numbers).
    /// </summary>
    public sealed class MountJumpModel
    {
        public double V;
        public double Stroke;
        public double Push;
        public double Height;
        public double Reach;
    }

    public static partial class Mounted
    {
        // Math.SQRT1_2 (mounted.js:516), the correctly rounded √½ (as Weapons.Sqrt1Over2).
        private const double Sqrt1Over2 = 0.7071067811865476;

        // ---- a robot's jump (:500-626) ------------------------------------------------------------------------------------------------------

        /// <summary>:510 mountJumpOf: what a robot's legs give a jump now; null: it has no legs for one (`horse.spec?.legs`: a horse has none).</summary>
        public static MountJumpModel MountJumpOf(World world, Horse horse)
        {
            if (!SpecHasLegs(horse)) return null;
            DogKnees legs = Dog(horse).Legs;
            double gravity = Cfg(world).Gravity;
            double W = horse.Withers;
            double thigh = horse.Shape.UpperLeg * W;
            double stroke = world.Tables.RobotDogs.DogJump.Stroke * (horse.Shape.UpperLeg + horse.Shape.LowerLeg) * W;
            double mass = LadenMass(world, horse);
            double lever = thigh * Sqrt1Over2;
            int sound = 0;
            DogLeg[] shapeLegs = horse.Shape.Legs;
            for (int i = 0; i < shapeLegs.Length; i++) if (!Severed(horse, shapeLegs[i].Key)) sound += 1;
            double push = (sound * legs.Knee) / lever / (mass * gravity);
            double forceSpeed = JsMath.Sqrt(Js.Max(0, 2 * (push - 1) * gravity * stroke));
            double legSpeed = legs.Speed * lever;
            double v = forceSpeed > 0 ? (forceSpeed * legSpeed) / JsMath.Hypot(forceSpeed, legSpeed) : 0;
            return new MountJumpModel { V = v, Stroke = stroke, Push = push, Height = stroke / 2 + (v * v) / (2 * gravity), Reach = stroke + (v * v) / gravity };
        }

        /// <summary>The census' `horse.air.model` (Model) holding a mountJumpOf result: the object the source keeps there (nothing else holds it).</summary>
        internal static Model ModelOf(MountJumpModel model) =>
            new Model { V = model.V, Stroke = model.Stroke, Push = model.Push, Height = model.Height, Reach = model.Reach };

        /// <summary>:530 mountJumpLead: how far ahead (m) a robot running at its pace must start a jump to be off the ground and rising over something there.</summary>
        public static double MountJumpLead(World world, Horse horse)
        {
            MountJumpModel model = MountJumpOf(world, horse);
            if (model == null || model.V <= 0) return 0;
            DogJump jump = world.Tables.RobotDogs.DogJump;
            return Math.Abs(horse.Speed) * (jump.Crouch + (2 * model.Stroke) / model.V + 0.06) + 0.1;
        }

        /// <summary>:537 mountJumpBlocked: why a robot cannot jump now (a word), or null.</summary>
        public static string MountJumpBlocked(World world, Horse horse)
        {
            if (horse == null || !SpecHasLegs(horse)) return "no legs for it";
            if (horse.State != "up") return "down";
            if (AirPhase(horse) != null) return "air";
            if (world.Time < (JumpReadyAt(horse) ?? double.NegativeInfinity)) return "recovering";
            if (horse.Lame == true) return "hurt";
            return null;
        }

        /// <summary>`horse.jumpReadyAt` (a robot's, after a landing).</summary>
        private static double? JumpReadyAt(Horse horse) => horse.JumpReadyAt;

        /// <summary>`DOG_JUMP.angle[kind] ?? DOG_JUMP.angle.up` (rad above the level): 'up', 'leap', 'aside'; any other kind is 'up'.</summary>
        private static double JumpAngle(DogJumpAngle angle, string kind)
        {
            switch (kind)
            {
                case "leap": return angle.Leap;
                case "aside": return angle.Aside;
                default: return angle.Up;
            }
        }

        /// <summary>
        /// :550 mountJump: a robot dog jumps (its rider, or the man playing it, asks): `kind` 'up', 'leap' or 'aside', along `heading` (rad, the
        /// world's; null: its own way), on top of how it is going. False if it cannot.
        /// </summary>
        public static bool MountJump(World world, Horse horse, string kind = "up", double? heading = null)
        {
            double way = heading ?? horse.Yaw;
            if (MountJumpBlocked(world, horse) != null) return false;
            MountJumpModel model = MountJumpOf(world, horse);
            if (model == null || model.V <= 0) return false;
            double angle = JumpAngle(world.Tables.RobotDogs.DogJump.Angle, kind);
            horse.Air = new Air
            {
                Phase = "crouch", T = 0, Kind = kind, Heading = way, Model = ModelOf(model), Vy = model.V * JsMath.Sin(angle), Along = model.V * JsMath.Cos(angle),
                From = new[] { horse.At[0], horse.At[1] }, Top = 0,
            };
            return true;
        }

        /// <summary>:560 stepMountJump: each substep of a jump: the crouch, the push off (the body rising through the stroke), the flight, the landing.</summary>
        private static void StepMountJump(World world, Horse horse, double h)
        {
            DogJump spec = world.Tables.RobotDogs.DogJump;
            double gravity = Cfg(world).Gravity;
            Air jump = horse.Air;
            double half = jump.Model.Stroke / 2;
            jump.T += h;
            // (Brought down before it was off: it was never off.)
            if (horse.State != "up" && (jump.Phase == "crouch" || jump.Phase == "push"))
            {
                jump.Phase = "flight";
                jump.Vy = 0;
            }
            if (jump.Phase == "crouch")
            {
                double share = Js.Min(1, jump.T / spec.Crouch);
                horse.Lift = -half * share * share * (3 - 2 * share);
                if (jump.T >= spec.Crouch)
                {
                    jump.Phase = "push";
                    jump.T = 0;
                }
                return;
            }
            if (jump.Phase == "push")
            {
                // Through the stroke at an even push, from the crouch to the legs straight: off at the takeoff speed.
                double pushSeconds = (2 * jump.Model.Stroke) / jump.Model.V;
                double share = Js.Min(1, jump.T / pushSeconds);
                horse.Lift = -half + jump.Model.Stroke * share * share;
                if (share >= 1)
                {
                    // Off: up, and along the way it meant at the push's speed that way, or its run's if that is faster (its feet on the ground,
                    // its legs cannot push it on faster than they straighten: a running jump keeps its run, and rises).
                    double[] forward = ForwardOf(horse.Yaw);
                    double[] velocity = { forward[0] * horse.Speed + horse.Shove[0], forward[2] * horse.Speed + horse.Shove[1] };
                    double[] way = { JsMath.Cos(jump.Heading), -JsMath.Sin(jump.Heading) };
                    double already = velocity[0] * way[0] + velocity[1] * way[1];
                    double added = Js.Max(0, jump.Along - already);
                    velocity[0] += way[0] * added;
                    velocity[1] += way[1] * added;
                    horse.Speed = velocity[0] * forward[0] + velocity[1] * forward[2];
                    horse.Shove = new[] { velocity[0] - forward[0] * horse.Speed, velocity[1] - forward[2] * horse.Speed };
                    jump.Phase = "flight";
                    jump.T = 0;
                    jump.From = new[] { horse.At[0], horse.At[1] };
                    world.Events.Add(new SimEvent
                    {
                        Time = world.Time, Kind = "jump", Horse = horse.Id, Rider = horse.Rider, JumpKind = jump.Kind, Height = jump.Model.Height,
                        Effects = new System.Collections.Generic.List<string> { "jumps (" + jump.Kind + ")" },
                    });
                }
                return;
            }
            if (jump.Phase == "flight")
            {
                jump.Vy -= gravity * h;
                // (`horse.lift += ...`: undefined + a number is NaN in the source, for a jump brought down before its first substep.)
                horse.Lift = (horse.Lift ?? double.NaN) + jump.Vy * h;
                jump.Top = Js.Max(jump.Top, horse.Lift.Value);
                // Its feet (the legs straight under it) meet the ground.
                if (horse.Lift.Value <= half && jump.Vy < 0)
                {
                    double impact = -jump.Vy;
                    // Its legs stop it over their stroke: the force that takes, in body weights, against what they push with.
                    double asked = (impact * impact) / (2 * gravity * jump.Model.Stroke) + 1;
                    double ratio = asked / Js.Max(1, jump.Model.Push);
                    jump.Phase = "land";
                    jump.T = 0;
                    jump.Impact = impact;
                    jump.Ratio = ratio;
                    jump.Dip = half * Js.Min(1.6, 0.3 + ratio);
                    jump.Start = horse.Lift;
                    world.Events.Add(new SimEvent
                    {
                        Time = world.Time, Kind = "touchdown", Horse = horse.Id, Rider = horse.Rider, Speed = impact, Ratio = ratio,
                        Distance = JsMath.Hypot(horse.At[0] - jump.From[0], horse.At[1] - jump.From[1]), Height = jump.Top,
                        Effects = new System.Collections.Generic.List<string> { ratio > 1 ? "lands hard" : "lands" },
                    });
                    if (horse.State != "up")
                    {
                        horse.Lift = 0;
                        horse.Air = null;
                    }
                }
                return;
            }
            // Landed: down through the dip as its legs take it, and up again to stand (`land` s).
            double landShare = Js.Min(1, jump.T / spec.Land);
            double down = Js.Min(1, landShare * 3);
            double up = Js.Max(0, (landShare - 1.0 / 3) * 1.5);
            double dip = jump.Dip ?? double.NaN, start = jump.Start ?? double.NaN;
            horse.Lift = landShare < 1.0 / 3 ? start + (-dip - start) * down * (2 - down) : -dip * (1 - up * up * (3 - 2 * up));
            if (landShare >= 1)
            {
                horse.Lift = 0;
                horse.Air = null;
                horse.JumpReadyAt = world.Time + spec.Recover;
            }
        }

        // ---- a robot's leg cut off (:1603-1631, beside harmHorse in the source) ------------------------------------------------------------

        /// <summary>
        /// :1607 severMountLeg: a robot's leg cut off at the hip by `evt`'s blow (harmHorse, past its `legSever`): no capsule there now (poseHorse
        /// leaves it out), the piece (its two links) thrown off as debris (`dogLeg`), a 'legSevered' event (at the hip: where its stump shorts out,
        /// machinefx.js); on three legs it goes down.
        /// </summary>
        private static void SeverMountLeg(World world, Horse horse, string key, SimEvent evt, Fighter attacker)
        {
            HorseLeg leg = horse.Legs[key];
            OrderedSet<string> severed = horse.Severed ?? (horse.Severed = new OrderedSet<string>());
            severed.Add(key);
            horse.Lame = true;
            double W = horse.Withers;
            DogShape shape = horse.Shape ?? world.Tables.HorseShape;
            double length = (shape.UpperLeg + shape.LowerLeg) * W * 0.9;
            double[] axis = V3.Length(V3.Sub(leg.Hoof, leg.Root)) > 1e-4 ? V3.Normalize(V3.Sub(leg.Hoof, leg.Root)) : new double[] { 0, -1, 0 };
            double[] centre = V3.Add(leg.Root, V3.Scale(axis, length / 2));
            double[] carried = HorseVelocityAt(horse, centre);
            double[] away = evt?.Normal != null ? V3.Scale(evt.Normal, -1.2) : new double[] { 0, 0, 0 };
            // (`random() * 6 - 3, random() * 4 - 2, random() * 6 - 3`: three draws, in that order.)
            double s0 = world.Rng.Next() * 6 - 3, s1 = world.Rng.Next() * 4 - 2, s2 = world.Rng.Next() * 6 - 3;
            var debris = new Debris
            {
                Id = world.Debris.Count, Kind = "dogLeg", Horse = horse.Id, Breed = horse.Breed, Leg = key, Owner = horse.Rider ?? -1, X = centre,
                V = V3.Add(V3.Add(carried, away), new double[] { 0, 1.2, 0 }), Q = new double[] { 0, 0, 0, 1 }, Spin = new[] { s0, s1, s2 },
                Radius = shape.LegRadius * W * 1.2, Axis = axis, Half = length / 2, Resting = false,
            };
            world.Debris.Add(debris);
            OrderedMap<string, double> pieces = horse.SeveredDebris ?? (horse.SeveredDebris = new OrderedMap<string, double>());
            pieces[key] = debris.Id;
            evt?.Effects?.Add("its leg cut off");
            world.Events.Add(new SimEvent
            {
                Time = world.Time, Kind = "legSevered", Horse = horse.Id, Rider = horse.Rider, Fighter = horse.Rider, Attacker = attacker?.Id, Leg = key,
                Point = new[] { leg.Root[0], leg.Root[1], leg.Root[2] }, Debris = debris.Id, Effects = new System.Collections.Generic.List<string> { "a leg cut off" },
            });
            PoseHorse(world, horse);
            BringDown(world, horse, "goes down on three legs");
        }

        // ---- a turret on a robot's back (:628-778) ------------------------------------------------------------------------------------------

        /// <summary>:641 turretPivot: the turret's trunnion (world), over the robot's seat.</summary>
        private static double[] TurretPivot(World world, Fighter fighter, Weapon weapon)
        {
            Horse horse = fighter.Mount;
            double[] seat = (horse.Shape ?? world.Tables.HorseShape).Seat;
            return HorsePoint(horse, new[] { seat[0] * horse.Withers, seat[1] * horse.Withers + weapon.Spec.Turret.Height, 0 });
        }

        /// <summary>:648 robotDirection: a direction in the robot's frame (x ahead, y up, z its left), in the world: turned, pitched and rocked with it.</summary>
        private static double[] RobotDirection(Horse horse, double[] local)
        {
            double[] origin = HorsePoint(horse, new[] { 0, 0.76 * horse.Withers, 0 });
            return V3.Sub(HorsePoint(horse, new[] { local[0], 0.76 * horse.Withers + local[1], local[2] }), origin);
        }

        /// <summary>:654 turretLine: the barrel's line at a pan and tilt (rad, the robot's frame) in the world.</summary>
        public static double[] TurretLine(Horse horse, double pan, double tilt) =>
            V3.Normalize(RobotDirection(horse, new[] { JsMath.Cos(tilt) * JsMath.Cos(pan), JsMath.Sin(tilt), -JsMath.Cos(tilt) * JsMath.Sin(pan) }));

        /// <summary>
        /// :662 stepTurret: each substep, lay the turret toward `mark` (a world point; null: level, ahead), its gun on its cradle, and hold the
        /// rider's gun hand to the receiver. Sets the weapon's line (`dir`), its turning (`spin`), its tip and the tip's speed.
        /// </summary>
        public static void StepTurret(World world, Fighter fighter, Weapon weapon, double[] mark, double h)
        {
            Horse horse = fighter.Mount;
            WeaponTurret spec = weapon.Spec.Turret;
            Turret turret = weapon.Turret ?? (weapon.Turret = new Turret
            {
                Pan = 0, Tilt = spec.Rest, PanV = 0, TiltV = 0, Climb = 0, ClimbV = 0, Swing = 0, SwingV = 0, Rate = 0, PanWanted = 0, TiltWanted = spec.Rest,
                PanLead = 0, TiltLead = 0, Seen = false,
            });
            double[] pivot = TurretPivot(world, fighter, weapon);
            // (Down, its motors are dead: it stays as it was.)
            bool live = fighter.State == "up" && horse.State == "up";
            // The line to the mark, in the robot's frame (none: level, ahead).
            double panWanted = 0;
            double tiltWanted = spec.Rest;
            if (mark != null && live)
            {
                double[] want = V3.Normalize(V3.Sub(mark, pivot));
                double[] ahead = V3.Normalize(RobotDirection(horse, new double[] { 1, 0, 0 }));
                double[] upward = V3.Normalize(RobotDirection(horse, new double[] { 0, 1, 0 }));
                double[] left = V3.Normalize(RobotDirection(horse, new double[] { 0, 0, 1 }));
                double[] local = { V3.Dot(want, ahead), V3.Dot(want, upward), V3.Dot(want, left) };
                panWanted = JsMath.Atan2(-local[2], local[0]);
                tiltWanted = JsMath.Asin(Js.Max(-1, Js.Min(1, local[1])));
            }
            // How fast that line is moving across the robot (its own turning and rocking, the mark's going): the servo leads by it (a stabilised
            // mount's rate loop), so it holds a moving line without lagging behind it; smoothed over `lead` s, and nothing when the mark is new, or
            // behind a stop.
            double leadShare = Js.Min(1, h / spec.Lead);
            bool seen = mark != null && live && turret.Seen;
            double panMoving = seen ? JsMath.Atan2(JsMath.Sin(panWanted - turret.PanWanted), JsMath.Cos(panWanted - turret.PanWanted)) / h : 0;
            double tiltMoving = seen ? (tiltWanted - turret.TiltWanted) / h : 0;
            turret.PanLead = seen ? turret.PanLead + (panMoving - turret.PanLead) * leadShare : 0;
            turret.TiltLead = seen ? turret.TiltLead + (tiltMoving - turret.TiltLead) * leadShare : 0;
            turret.PanWanted = panWanted;
            turret.TiltWanted = tiltWanted;
            turret.Seen = mark != null && live;
            Lay(spec, live, h, turret.Pan, turret.PanV, panWanted, turret.PanLead, -spec.Pan, spec.Pan, out double pan, out double panV);
            turret.Pan = pan;
            turret.PanV = panV;
            Lay(spec, live, h, turret.Tilt, turret.TiltV, tiltWanted, turret.TiltLead, spec.Tilt[0], spec.Tilt[1], out double tilt, out double tiltV);
            turret.Tilt = tilt;
            turret.TiltV = tiltV;
            // The gun's give on its cradle, ringing down.
            double omega = Math.PI * 2 * spec.Mount.Hz;
            double damping = 2 * spec.Mount.Zeta * omega;
            turret.ClimbV += (-omega * omega * turret.Climb - damping * turret.ClimbV) * h;
            turret.Climb += turret.ClimbV * h;
            turret.SwingV += (-omega * omega * turret.Swing - damping * turret.SwingV) * h;
            turret.Swing += turret.SwingV * h;
            double[] dir = TurretLine(horse, turret.Pan + turret.Swing, turret.Tilt + turret.Climb);
            double[] up = V3.Normalize(RobotDirection(horse, new double[] { 0, 1, 0 }));
            double[] across = V3.Cross(dir, up);
            double[] acrossUnit = V3.Length(across) > 1e-6 ? V3.Normalize(across) : new double[] { 0, 0, 1 };
            // Its turning: the robot's own about the vertical, the pan's about the robot's up, the tilt's across the barrel.
            weapon.Spin = V3.Add(V3.Scale(new double[] { 0, 1, 0 }, horse.YawRate), V3.Add(V3.Scale(up, turret.PanV + turret.SwingV), V3.Scale(acrossUnit, turret.TiltV + turret.ClimbV)));
            turret.Rate = JsMath.Hypot(turret.PanV + turret.SwingV, turret.TiltV + turret.ClimbV);
            turret.Pivot = pivot;
            weapon.Dir = dir;
            // The receiver over the trunnion: the rider's gun hand held to it, carried at the robot's speed there.
            int main = HandOf(weapon.Main);
            double[] receiver = V3.Add(pivot, V3.Scale(dir, spec.Grip));
            turret.Receiver = receiver;
            double[] velocity = HorseVelocityAt(horse, receiver);
            for (int axis = 0; axis < 3; axis += 1)
            {
                fighter.X[main * 3 + axis] = receiver[axis];
                fighter.V[main * 3 + axis] = velocity[axis];
                fighter.Prev[main * 3 + axis] = receiver[axis] - velocity[axis] * h;
            }
            double length = weapon.Spec.Length ?? double.NaN;
            weapon.Tip = V3.Add(receiver, V3.Scale(dir, length));
            weapon.TipVelocity = V3.Add(velocity, V3.Cross(weapon.Spin, V3.Scale(dir, length)));
        }

        /// <summary>
        /// stepTurret's `lay(angle, rate, target, lead, low, high)` (:697): an axis driven toward `target` (held within its stops) at a rate
        /// proportional to how far off it is (`servo`), led by the line's own motion, no faster than it slews, its rate changing no faster than it
        /// accelerates; at a stop it stops. `at` and `next`: the angle and rate after `h`.
        /// </summary>
        private static void Lay(WeaponTurret spec, bool live, double h, double angle, double rate, double target, double lead, double low, double high, out double at, out double next)
        {
            double goal = Js.Max(low, Js.Min(high, target));
            double leading = goal == target ? lead : 0;
            double wanted = live ? Js.Max(-spec.Slew, Js.Min(spec.Slew, leading + (goal - angle) * spec.Servo)) : 0;
            next = rate + Js.Max(-spec.Accel * h, Js.Min(spec.Accel * h, wanted - rate));
            at = angle + next * h;
            if (at < low || at > high)
            {
                at = Js.Max(low, Js.Min(high, at));
                next = 0;
            }
        }

        /// <summary>
        /// :741 turretLaid: whether the turret lies on `mark` (a world point) as its sight sees it (on the receiver), within `within` rad (null:
        /// its `lay`; a weapon with no turret spec throws there, as the source's default does): its fire control looses then, and not before.
        /// </summary>
        public static bool TurretLaid(Weapon weapon, double[] mark, double? within = null)
        {
            double angle = within ?? weapon.Spec.Turret.Lay;
            Turret turret = weapon.Turret;
            if (turret?.Receiver == null || mark == null) return true;
            double[] toMark = V3.Normalize(V3.Sub(mark, turret.Receiver));
            return V3.Dot(toMark, weapon.Dir) >= JsMath.Cos(angle);
        }

        /// <summary>
        /// :754 turretRecoil: a round fired from the turret: its recoil (N·s) back along the barrel. On the cradle it climbs the muzzle (recoil ×
        /// bore on the gun's inertia); through the mount it pushes the robot back (on its laden mass) and tips it on its legs, forward and back or
        /// side to side as the gun points; its legs spring it back level (stepHorse). Nothing without a horse or turret state.
        /// </summary>
        public static void TurretRecoil(World world, Fighter fighter, Weapon weapon, double impulse)
        {
            Horse horse = fighter.Mount;
            WeaponTurret spec = weapon.Spec.Turret;
            Turret turret = weapon.Turret;
            if (horse == null || turret == null) return;
            turret.ClimbV += (impulse * spec.Bore) / spec.Inertia;
            double mass = LadenMass(world, horse);
            double[] barrel = weapon.Dir;
            double hyp = JsMath.Hypot(barrel[0], barrel[2]);
            double flat = Truthy(hyp) ? hyp : 1;
            horse.Shove[0] -= (barrel[0] / flat) * ((impulse * flat) / mass);
            horse.Shove[1] -= (barrel[2] / flat) * ((impulse * flat) / mass);
            // Rocked on its legs: standing, it tips about its feet (the bore's height above them the lever), its body a box of its length, breadth
            // and depth carried at its hips' height (the parallel axes: its own inertia, and its mass that high).
            double W = horse.Withers;
            DogShape shape = horse.Shape ?? world.Tables.HorseShape;
            double length = 2 * shape.Parts[0].B[0] * W;
            double breadth = 2 * Math.Abs(shape.Legs[0].Root[2]) * W;
            double depth = 2 * shape.Parts[0].Radius * W;
            double middle = shape.Parts[0].A[1] * W;
            double lever = Js.Max(0, (turret.Pivot != null ? turret.Pivot[1] : middle) + spec.Bore - (HorseLift(horse) ?? 0));
            Kick kick = horse.Kick ?? (horse.Kick = new Kick { Pitch = 0, PitchV = 0, Roll = 0, RollV = 0 });
            kick.PitchV += (lever * impulse * flat * JsMath.Cos(turret.Pan)) / (mass * ((length * length + depth * depth) / 12 + middle * middle));
            kick.RollV += (lever * impulse * flat * JsMath.Sin(turret.Pan)) / (mass * ((breadth * breadth + depth * depth) / 12 + middle * middle));
        }
    }
}
