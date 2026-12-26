// src/physics/mounted.js (slice C7.5b): on horseback. A horse is a rigid body moved as a whole (no particles): it gets away, pulls up and turns
// no harder than its legs allow, its legs cycle with its gait, and its parts are capsules a weapon can strike, that bleed, break and bring it down.
// Its rider is the fighter as on foot from the waist up, his hips, knees and feet where the saddle and stirrups put them.
//
// One static class in five files, along the source's own sections: this one (:31-498, the horse's shape, gaits, motion and stepHorse),
// Mounted.Robot.cs (:500-778, a robot's jump and turret), Mounted.Seat.cs (:780-1342, the rider in the saddle), Mounted.Blows.cs
// (:1344-1675, blows on the horse) and Mounted.Crash.cs (:1678-2302, its body against men and horses). Mounted.Seams.cs holds what the
// source imports from modules other slices port (placeholders that throw) and the keys the census does not have (E4: a robot dog's).
//
// State: the census' own kinds (Engine.Horse, its Spec, Shape, Gait, Legs, Capsule ...); HORSE_SHAPE and GAITS are Tables members
// (Tables.Mounted.cs). Undefined is null; `x ?? 0` is written out where the source has it (adding a 0 is not a no-op for -0).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>mounted.js:242 horseMotion's result `{ bob, pitch, rock }`: a fresh object.</summary>
    public struct HorseMotion
    {
        public double Bob;
        public double Pitch;
        public double Rock;
    }

    /// <summary>mounted.js:98 mountFootprint's result `{ length, width }` (m).</summary>
    public sealed class MountFootprint
    {
        public readonly double Length;
        public readonly double Width;

        public MountFootprint(double length, double width)
        {
            Length = length;
            Width = width;
        }
    }

    public static partial class Mounted
    {
        private static CfgWorld Cfg(World world) => world.Tables.Config.World;

        // ---- the step's phases (physics.js stepWorld; Stepping.cs) --------------------------------------------------------------------------

        /// <summary>
        /// physics.js:5127-5130 (phase Horses, each substep): horses move on their own (rigid bodies) and carry their riders; a coarse horse
        /// (chooseHorseDetail) steps with the coarse men, on the last substep of each `stride`, by `stride * h`.
        /// </summary>
        public static void HorsesPhase(World world, int substep, double h, int stride)
        {
            List<Horse> horses = world.Horses;
            for (int i = 0; i < horses.Count; i++)
            {
                Horse horse = horses[i];
                horse.Stepped = horse.Detail != "coarse" || substep % stride == stride - 1;
                if (horse.Stepped) StepHorse(world, horse, horse.Detail == "coarse" ? stride * h : h);
            }
        }

        /// <summary>physics.js:5160-5163 (phase HorseContacts, each substep): blows on the horses, and the horses against men and each other.</summary>
        public static void HorseContactsPhase(World world, double time, double h)
        {
            if (world.Horses.Count > 0)
            {
                StrikeHorses(world, time);
                CollideHorses(world, h);
                // (After everything that moves one this substep: its own legs, a shove, a crash's parting.)
                if (world.Arena.Works != null)
                    for (int i = 0; i < world.Horses.Count; i++) FieldWorks.HorseKeepsItsGround(world, world.Horses[i]);
            }
        }

        /// <summary>physics.js:5208-5211 (phase HorseTimers, each step): each horse bleeds; a riderless one bolts, then stands.</summary>
        public static void HorseTimersPhase(World world, double dt)
        {
            List<Horse> horses = world.Horses;
            for (int i = 0; i < horses.Count; i++)
            {
                Horse horse = horses[i];
                HorseTimers(world, horse, dt);
                if (horse.Rider == null) LoseHorse(world, horse);
            }
        }

        // ---- gaits (:65-92) ----------------------------------------------------------------------------------------------------------------

        /// <summary>:76 gaitAt: the gait at a speed (GAITS' first whose `upTo` it is within; null where none is: NaN).</summary>
        public static DogGait GaitAt(Tables t, double speed)
        {
            double pace = Math.Abs(speed);
            DogGait[] gaits = t.Gaits;
            for (int i = 0; i < gaits.Length; i++)
                if (pace <= gaits[i].UpTo) return gaits[i];
            return null;
        }

        /// <summary>:86 mountGait: a mount's own gait at its speed (`horse.gaits ?? GAITS`).</summary>
        private static DogGait MountGait(Tables t, Horse horse)
        {
            double pace = Math.Abs(horse.Speed);
            DogGait[] gaits = horse.Gaits ?? t.Gaits;
            for (int i = 0; i < gaits.Length; i++)
                if (pace <= gaits[i].UpTo) return gaits[i];
            return null;
        }

        /// <summary>:90 mountStrideRate: strides a second (a robot's legs step faster past their longest sweep).</summary>
        private static double MountStrideRate(Horse horse, DogGait gait) =>
            SpecRobot(horse) && gait.Hz > 0
                ? Js.Max(gait.Hz, Math.Abs(horse.Speed) * gait.Duty / ((ShapeStrideMost(horse.Shape) ?? double.NaN) * horse.Withers))
                : gait.Hz;

        /// <summary>A gait's `phase[key]` (undefined, NaN, for a key it lacks).</summary>
        private static double PhaseOf(DogPhase phase, string key)
        {
            switch (key)
            {
                case "lFore": return phase.LFore;
                case "rFore": return phase.RFore;
                case "lHind": return phase.LHind;
                case "rHind": return phase.RHind;
                default: return double.NaN;
            }
        }

        // ---- the horse made and placed (:94-152) --------------------------------------------------------------------------------------------

        /// <summary>
        /// :98 mountFootprint: the ground a rider's mount covers (m), from its shape at its breed's withers: `length` nose to tail, `width` across
        /// its barrel and legs (formation.js placeWings). `breed.shape ?? HORSE_SHAPE`: a robot dog's own (DogShape), else the horse's.
        /// </summary>
        public static MountFootprint MountFootprintOf(Tables t, MemoTables memo, IOutfitInputs inputs)
        {
            IBreed breed = HorsesFns.BreedOf(t, HorsesFns.MountOf(t, memo, inputs).Breed);
            double W = breed.Withers;
            double fore = double.NegativeInfinity, aft = double.PositiveInfinity, side = double.NegativeInfinity;
            DogShape shape = ShapeOf(t, breed);
            for (int i = 0; i < shape.Parts.Length; i++) fore = Js.Max(fore, Js.Max(shape.Parts[i].A[0], shape.Parts[i].B[0]) + shape.Parts[i].Radius);
            for (int i = 0; i < shape.Parts.Length; i++) aft = Js.Min(aft, Js.Min(shape.Parts[i].A[0], shape.Parts[i].B[0]) - shape.Parts[i].Radius);
            for (int i = 0; i < shape.Parts.Length; i++) side = Js.Max(side, Js.Max(Math.Abs(shape.Parts[i].A[2]), Math.Abs(shape.Parts[i].B[2])) + shape.Parts[i].Radius);
            for (int i = 0; i < shape.Legs.Length; i++) side = Js.Max(side, Math.Abs(shape.Legs[i].Root[2]) + shape.LegRadius);
            return new MountFootprint((fore - aft) * W, 2 * side * W);
        }

        /// <summary>
        /// :109 createHorse: a rider's horse, for createWorld: under him, facing his way. `random` is the world's draw (createWorld passes
        /// `world.random`). The breed is copied into the census' Spec (its eleven keys: E4, a robot dog's own keys have no place there).
        /// </summary>
        public static Horse CreateHorse(World world, Fighter fighter, double id, Rng random)
        {
            Tables t = world.Tables;
            HorseLoad horseLoad = t.Horses.HorseLoad;
            MountKit kit = HorsesFns.MountOf(t, world.Memo, fighter.Body.Inputs);
            IBreed breed = HorsesFns.BreedOf(t, kit.Breed);
            BardingKit barding = JsObj.At(t.Horses.Barding, kit.Barding);
            string coat = breed.Coats[(int)Math.Floor(random.Next() * breed.Coats.Length)];
            // His load: the man, what he wears and carries, and the horse's armour.
            double riderKg = 0;
            double[] masses = fighter.Body.Masses;
            for (int i = 0; i < masses.Length; i++) riderKg = riderKg + masses[i];
            riderKg = riderKg + (fighter.Weapon?.Spec.Mass ?? 0);
            double load = riderKg + barding.Mass;
            double over = Js.Max(0, load / breed.Mass - horseLoad.Easy);
            double pace = Js.Max(horseLoad.Least, 1 - horseLoad.Slows * over);
            var horse = new Horse
            {
                Id = id, Corner = fighter.Corner, Rider = fighter.Id, Breed = kit.Breed, Barding = kit.Barding, Finish = kit.Finish, Coat = coat,
                Spec = SpecOf(breed), Withers = breed.Withers, Mass = breed.Mass + barding.Mass, Load = load,
                Burden = load / breed.Mass, Tire = 0,
                Paces = new Paces { Gallop = breed.Gallop * pace, Canter = breed.Canter * pace, Trot = breed.Trot, Walk = breed.Walk },
                Accel = breed.Accel * breed.Mass / (breed.Mass + load) * (1 + horseLoad.Easy),
                At = new[] { fighter.Root[0], fighter.Root[1] }, Yaw = fighter.Yaw, Speed = 0, YawRate = 0, Shove = new double[] { 0, 0 }, Shock = 0,
                Goal = new Goal { Heading = fighter.Yaw, Speed = 0 }, GoalAt = double.NegativeInfinity,
                Avoid = null,
                Detail = "full", Stepped = true,
                Stride = 0, State = "up", Fall = 0, Roll = 0, Bleed = 0, BloodLost = 0, Trauma = 0, Wounds = new OrderedMap<string, double>(true),
                Capsules = new List<Capsule>(), Legs = new OrderedMap<string, HorseLeg>(true),
                Shape = ShapeOf(t, breed), Gaits = GaitsOf(t, breed),
            };
            // (mounted.js:119's literal: its keys in its order, `avoid: null` held; the keys the fight adds after log themselves, a value through
            // the setter, a null by hand: A5a-null-2b.)
            horse.JsKeysFrom("id", "corner", "rider", "breed", "barding", "finish", "coat", "spec", "withers", "mass", "load", "burden", "tire", "paces", "accel",
                "at", "yaw", "speed", "yawRate", "shove", "shock", "goal", "goalAt", "avoid", "detail", "stepped", "stride", "state", "fall", "roll", "bleed",
                "bloodLost", "trauma", "wounds", "capsules", "legs", "shape", "gaits");
            fighter.Mount = horse;
            PoseHorse(world, horse);
            SeatRider(world, fighter, 1.0 / 60, true);
            return horse;
        }

        /// <summary>:145 placeMounted: a rider and his horse set down together at (x, z) facing `yaw`, the horse standing, he in the saddle.</summary>
        public static void PlaceMounted(World world, Fighter fighter, double x, double z, double yaw)
        {
            Horse horse = fighter.Mount;
            if (horse == null) return;
            horse.At = new[] { x, z };
            horse.Yaw = yaw;
            horse.Speed = 0;
            horse.YawRate = 0;
            horse.YawWant = 0;
            horse.Bank = 0;
            horse.BankRate = 0;
            horse.Shove = new double[] { 0, 0 };
            horse.SeenYaw = yaw;
            horse.SeenSpeed = 0;
            horse.Goal = new Goal { Heading = yaw, Speed = 0 };
            fighter.Yaw = yaw;
            PoseHorse(world, horse);
            SeatRider(world, fighter, 1.0 / 60, true);
        }

        /// <summary>:155 pacesOf: the horse's paces as speeds it can hold (m/s).</summary>
        public static Paces PacesOf(Horse horse) => horse.Paces;

        // ---- turning (:159-184) -------------------------------------------------------------------------------------------------------------

        /// <summary>:160 turnRadius: the tightest turn (m radius) it can make at a speed.</summary>
        public static double TurnRadius(Horse horse, double speed)
        {
            double rate = TurnRateAt(horse, speed);
            return Math.Abs(speed) / Js.Max(rate, 1e-6);
        }

        private static double TurnRateAt(Horse horse, double speed) => Js.Min(horse.Spec.Spin, horse.Spec.Lateral / Js.Max(Math.Abs(speed), 0.1));

        /// <summary>:173 yawAccelOf: how fast its turn rate can change (rad/s²).</summary>
        public static double YawAccelOf(Tables t, Horse horse) => SpecYawAccel(horse) ?? TurnRateAt(horse, horse.Speed) / t.Config.World.Mount.Turn.Into;

        /// <summary>:178 turnAhead: its turn rate `seconds` from now (rad/s), if still asked for the turn it is now.</summary>
        public static double TurnAhead(Tables t, Horse horse, double seconds)
        {
            double most = YawAccelOf(t, horse) * seconds;
            return horse.YawRate + Js.Max(-most, Js.Min(most, (horse.YawWant ?? horse.YawRate) - horse.YawRate));
        }

        private static double[] ForwardOf(double yaw) => Yaw.Rotate(new double[] { 1, 0, 0 }, yaw);

        private static double[] LeftOf(double yaw) => Yaw.Rotate(new double[] { 0, 0, 1 }, yaw);

        // ---- the body's frame and motion (:186-273) -----------------------------------------------------------------------------------------

        /// <summary>
        /// :192 horsePoint: a point given in the horse's own frame (m), in the world, as it stands (or lies): rocked about its barrel, pitched about
        /// the middle of its barrel, leaned into a turn, and raised by the stride's bob.
        /// </summary>
        public static double[] HorsePoint(Horse horse, double[] local)
        {
            double x = local[0], y = local[1], z = local[2];
            double roll = horse.Roll + horse.Rock;
            if (Truthy(roll))
            {
                // Falling over onto its side about the barrel's line.
                double pivot = 0.76 * horse.Withers;
                double cos = JsMath.Cos(roll);
                double sin = JsMath.Sin(roll);
                double dy = y - pivot;
                // (Fallen, it comes down only as it turns over: the legs it goes over on carry the barrel till they lie flat. It sank evenly with the time before, half the way down with a quarter of the roll.)
                y = pivot + dy * cos - z * sin - (horse.Fall > 0 ? (pivot - 0.21 * horse.Withers) * (1 - JsMath.Cos(horse.Roll)) : 0);
                z = dy * sin + z * cos;
            }
            if (Truthy(horse.Pitch))
            {
                double cos = JsMath.Cos(horse.Pitch);
                double sin = JsMath.Sin(horse.Pitch);
                double dy = y - 0.76 * horse.Withers;
                double nx = x * cos - dy * sin;
                double ny = 0.76 * horse.Withers + x * sin + dy * cos;
                x = nx;
                y = ny;
            }
            if (Truthy(horse.Bank))
            {
                // Leaning into a turn: all of it, hooves on the ground, about its forward line there (positive to its left).
                double bank = horse.Bank.Value;
                double cos = JsMath.Cos(bank);
                double sin = JsMath.Sin(bank);
                double ny = y * cos - z * sin;
                double nz = y * sin + z * cos;
                y = ny;
                z = nz;
            }
            double[] f = ForwardOf(horse.Yaw);
            double[] l = LeftOf(horse.Yaw);
            // (Sunk into soft ground: its hooves on the firm layer under the mud. In a jump, `lift`: a robot's, mountJump.)
            return new[] { horse.At[0] + f[0] * x + l[0] * z, y + horse.Bob + (HorseLift(horse) ?? 0) - (horse.Sunk ?? 0), horse.At[1] + f[2] * x + l[2] * z };
        }

        /// <summary>:224 gaitWeights: how much of each gait (GAITS' order) a speed is in (they blend over `motion.blend` m/s at the changes).</summary>
        private static void GaitWeights(Tables t, double speed, Span<double> weights)
        {
            double blend = t.Config.World.Mount.Motion.Blend;
            DogGait[] gaits = t.Gaits;
            double lower = double.NegativeInfinity;
            for (int i = 0; i < gaits.Length; i++)
            {
                DogGait gait = gaits[i];
                double rise = lower == double.NegativeInfinity ? 1 : Js.Max(0, Js.Min(1, (speed - (lower - blend)) / (2 * blend)));
                double fall = gait.UpTo == double.PositiveInfinity ? 1 : Js.Max(0, Js.Min(1, (gait.UpTo + blend - speed) / (2 * blend)));
                weights[i] = Js.Min(rise, fall);
                lower = gait.UpTo;
            }
        }

        /// <summary>:242 horseMotion: how the body moves with its stride (WORLD.mount.motion): rise and fall, pitch and rock, summed over its gaits.</summary>
        public static HorseMotion HorseMotionOf(Tables t, Horse horse)
        {
            var motion = new HorseMotion { Bob = 0, Pitch = 0, Rock = 0 };
            // (A robot's controller holds its body level: robotdogs.js `level`.)
            if (horse.State != "up" || SpecLevel(horse)) return motion;
            double speed = Math.Abs(horse.Speed);
            double gate = Js.Min(1, speed / 0.8);
            if (gate <= 0) return motion;
            CfgWorldMountMotion table = t.Config.World.Mount.Motion;
            double cycle = horse.Stride;
            Span<double> weights = stackalloc double[t.Gaits.Length];
            GaitWeights(t, speed, weights);
            for (int i = 0; i < weights.Length; i++)
            {
                double weight = weights[i];
                if (weight <= 0) continue;
                ConfigObject spec = table.Obj(t.Gaits[i].Name);
                double[] bob = spec.Arr("bob");
                double[] pitch = spec.Arr("pitch");
                double[] rock = spec.Arr("rock");
                motion.Bob += weight * bob[0] * JsMath.Cos(Math.PI * 2 * bob[1] * (cycle - bob[2]));
                motion.Pitch += weight * pitch[0] * JsMath.Cos(Math.PI * 2 * (cycle - pitch[1]));
                motion.Rock += weight * rock[0] * JsMath.Cos(Math.PI * 2 * rock[1] * (cycle - rock[2]));
            }
            motion.Bob *= gate * horse.Withers;
            motion.Pitch *= gate;
            motion.Rock *= gate;
            return motion;
        }

        /// <summary>:265 horseVelocityAt: the horse's velocity at a point of it (its run, its turning, and its leaning into the turn).</summary>
        public static double[] HorseVelocityAt(Horse horse, double[] at)
        {
            double[] f = ForwardOf(horse.Yaw);
            double[] r = { at[0] - horse.At[0], 0, at[2] - horse.At[1] };
            // Leaning over about its hooves' line: a point `at[1]` m up swings across at that times the lean's rate (to its left).
            double swing = (horse.BankRate ?? 0) * at[1];
            double[] l = LeftOf(horse.Yaw);
            // ω about the vertical: v = ω × r.
            return new[] { f[0] * horse.Speed + horse.YawRate * r[2] + l[0] * swing + horse.Shove[0], 0, f[2] * horse.Speed - horse.YawRate * r[0] + l[2] * swing + horse.Shove[1] };
        }

        /// <summary>The same in a slot of <paramref name="v"/>.</summary>
        private static double[] HorseVelocityAt(V3Pool v, Horse horse, double[] at)
        {
            Ways(horse.Yaw, out double f0, out double f2, out double l0, out double l2);
            double r0 = at[0] - horse.At[0], r2 = at[2] - horse.At[1], swing = (horse.BankRate ?? 0) * at[1];
            return v.Of(f0 * horse.Speed + horse.YawRate * r2 + l0 * swing + horse.Shove[0], 0, f2 * horse.Speed - horse.YawRate * r0 + l2 * swing + horse.Shove[1]);
        }

        // ---- the legs (:275-349) ------------------------------------------------------------------------------------------------------------

        /// <summary>:279 poseHorse: where its parts are now: the capsules a blow can meet, and each leg's root, knee and hoof by its gait.</summary>
        public static void PoseHorse(World world, Horse horse)
        {
            Tables t = world.Tables;
            double W = horse.Withers;
            DogShape shape = horse.Shape ?? t.HorseShape;
            DogGait gait = MountGait(t, horse);
            // (Slower than the walk's least it is still a walk's step that its legs are taking or ending, shorter and shorter to nothing: with the stand's they were under it in one step.)
            if (!SpecRobot(horse) && ReferenceEquals(gait, t.Gaits[0])) gait = t.Gaits[1];
            double rate = MountStrideRate(horse, gait);
            // (A foot is down `duty` of the stride, sweeping back at the ground's speed: robotdogs.js. A horse's swept back the whole stride's length while it was down, 1.6 times too fast at a slow walk.)
            double sweep = Math.Abs(horse.Speed) * gait.Duty;
            double stride = rate > 0 ? Js.Min((ShapeStrideMost(shape) ?? 0.7) * W, sweep / rate) : 0;
            // The body rises and falls, pitches and rocks with the stride; and rocks on its legs from a push (a robot's recoil: `kick`).
            HorseMotion motion = HorseMotionOf(t, horse);
            // (mounted.js:290-292: the three are not in the horse's literal (:119), so its first pose adds them, before brain; a census key
            // every saved horse holds, so no setter: logged by hand. A5a-null-2b.)
            horse.Bob = motion.Bob;
            horse.JsSet("bob");
            horse.Pitch = motion.Pitch + (KickPitch(horse) ?? 0);
            horse.JsSet("pitch");
            horse.Rock = motion.Rock + (KickRoll(horse) ?? 0);
            horse.JsSet("rock");
            // (Its parts are its own, made again in one of its two sets: Engine/Horse.Room.cs. The points on the way to them are the world's pool's.)
            HorsePosed posed = horse.NextPosed();
            HorseFrame frame = HorseFrame.Of(horse);
            V3Pool v = world.Engine.Physics.Vec;
            int mark = v.Mark();
            List<Capsule> capsules = horse.Capsules;
            capsules.Clear();
            for (int i = 0; i < shape.Parts.Length; i++)
            {
                DogPart part = shape.Parts[i];
                capsules.Add(posed.Capsule(part.Key, part.Part, Posed(frame, part.A, W, posed.Point()), Posed(frame, part.B, W, posed.Point()), part.Radius * W, part.Mass));
            }
            // (Its brain where the head is now: harmHorse.)
            horse.Brain = shape.Brain != null ? posed.Brain(Posed(frame, shape.Brain.At, W, posed.Point()), (shape.Brain.Radius ?? double.NaN) * W) : null;
            horse.JsSet("brain");
            bool flying = AirPhase(horse) == "flight";
            // How far it stands: all of it still, none at a slow walk.
            double stands = horse.State != "up" || flying || SpecRobot(horse) ? 0 : Js.Max(0, Js.Min(1, (StandsFrom - Math.Abs(horse.Speed)) / (StandsFrom - t.Gaits[0].UpTo)));
            for (int i = 0; i < shape.Legs.Length; i++)
            {
                DogLeg leg = shape.Legs[i];
                double[] root = v.Scale(leg.Root, W);
                double[] hoof;
                if (Severed(horse, leg.Key))
                {
                    // Cut off at the hip: nothing below it (the piece lies where it fell: its debris).
                    double[] at = HorsePoint(horse, root);
                    horse.Legs[leg.Key] = new HorseLeg { Root = at, Knee = at, Hoof = at, Severed = true };
                    continue;
                }
                if (flying)
                {
                    // In the air: the feet tucked up under it.
                    hoof = v.Of(root[0] + (leg.Fore ? 0.04 : -0.04) * W, 0.03 * W + t.RobotDogs.DogJump.Tuck * (shape.UpperLeg + shape.LowerLeg) * W, root[2]);
                }
                else if (horse.State != "up")
                {
                    // Down: the legs stiff, out from the body.
                    hoof = v.Of(root[0] + (leg.Fore ? 0.15 : -0.15) * W, 0.05 * W, root[2]);
                }
                else
                {
                    double u = (((horse.Stride + PhaseOf(gait.Phase, leg.Key)) % 1) + 1) % 1;
                    double reach = Js.Sign(Js.Or(horse.Speed, 1)) * stride / 2;
                    double along;
                    double lift = 0;
                    if (u < gait.Duty) along = reach * (1 - 2 * (u / gait.Duty));
                    else
                    {
                        double s = (u - gait.Duty) / (1 - gait.Duty);
                        along = -reach + 2 * reach * s;
                        lift = JsMath.Sin(Math.PI * s) * SwingLift(horse) * (1 - stands);
                    }
                    hoof = v.Of(root[0] + along + stands * Stood(horse, i) * W, 0.03 * W + lift, root[2]);
                }
                // (A hoof on the ground stays there as the body rises over it, pitches, and crouches or lands from a jump: the leg is longer or shorter.)
                if (horse.State == "up" && !flying) hoof[1] -= horse.Bob + horse.Pitch * hoof[0] + (HorseLift(horse) ?? 0);
                // (Nor is it swung along and across the ground as the barrel pitches and rocks above it: HorsePoint turns it about the barrel, some 3 cm at a walk.)
                if (horse.State == "up" && !flying && !SpecRobot(horse))
                {
                    double under = hoof[1] - 0.76 * W;
                    hoof[0] += under * horse.Pitch;
                    hoof[1] += hoof[2] * horse.Rock;
                    hoof[2] -= under * horse.Rock;
                }
                // The knee bends forward on a foreleg, the hock back on a hind leg.
                // (Standing, it bears on straight legs: the shoulder blade and the hip carry the leg's head up over its hoof, where a stride wants it low to reach out from. Drawn from the low joint a
                // leg of these lengths stood with its knee half bent, as in mid-stride.)
                double[] head = root;
                if (stands > 0)
                {
                    double up = 0.995 * (shape.UpperLeg + shape.LowerLeg) * W, over = JsMath.Sqrt(Js.Max(0, up * up - (hoof[0] - root[0]) * (hoof[0] - root[0]) - (hoof[2] - root[2]) * (hoof[2] - root[2])));
                    head = v.Of(root[0], root[1] + stands * Js.Max(0, hoof[1] + over - root[1]), root[2]);
                }
                double[] knee = Pose.TwoBoneIK(v, head, hoof, shape.UpperLeg * W, shape.LowerLeg * W, v.Of(LegBend(leg) ?? (leg.Fore ? 1 : -1), 0, 0));
                double[] atRoot = frame.Point(root[0], root[1], root[2], posed.Point());
                double[] atKnee = frame.Point(knee[0], knee[1], knee[2], posed.Point());
                double[] atHoof = frame.Point(hoof[0], hoof[1], hoof[2], posed.Point());
                horse.Legs[leg.Key] = posed.Leg(atRoot, atKnee, atHoof);
                capsules.Add(posed.Capsule(leg.Key, "legs", atRoot, atHoof, shape.LegRadius * W * 1.4, leg.Mass));
            }
            v.Release(mark);
        }

        // A point of its shape (shares of its height) where it is now.
        private static double[] Posed(in HorseFrame frame, double[] p, double W, double[] into) => frame.Point(p[0] * W, p[1] * W, p[2] * W, into);

        /// <summary>`horse.legs[key].hoof`.</summary>
        private static double[] LegHoof(OrderedMap<string, HorseLeg> legs, string key) => legs[key].Hoof;

        /// <summary>`horse.legs[key].root`.</summary>
        private static double[] LegRoot(OrderedMap<string, HorseLeg> legs, string key) => legs[key].Root;

        /// <summary>Slower than this (m/s) a horse is coming to a stand: its legs straighten under it, all of it by the `stand` gait's own pace (GAITS upTo).</summary>
        private const double StandsFrom = 1.0;

        /// <summary>How far before or behind its own joint each hoof is put down as it stands (shares of its height at the withers): no two stand alike, none quite square (the hind
        /// feet a little behind the hip, the cannon upright under the hock); by the horse, no dice.</summary>
        private static double Stood(Horse horse, int leg)
        {
            unchecked
            {
                uint h = (uint)(int)horse.Id * 374761393u + (uint)(leg + 1) * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) / 4294967295.0 * 2 - 1) * (leg < 2 ? 0.025 : 0.04) - (leg < 2 ? 0 : 0.05);
            }
        }

        /// <summary>:338 swingLift: how high (m) a hoof is lifted at the top of its swing, at the horse's pace.</summary>
        private static double SwingLift(Horse horse) => Js.Min(0.22, 0.05 + 0.02 * Math.Abs(horse.Speed)) * horse.Withers;

        /// <summary>:346 hoofSpeed: how fast (m/s) a hoof comes down as its swing ends. `gait` null: mountGait's.</summary>
        public static double HoofSpeed(Tables t, Horse horse, DogGait gait = null)
        {
            if (gait == null) gait = MountGait(t, horse);
            double rate = MountStrideRate(horse, gait);
            return gait.Duty < 1 && rate > 0 ? (Math.PI * SwingLift(horse) * rate) / (1 - gait.Duty) : 0;
        }

        // ---- its wind (:351-368) ------------------------------------------------------------------------------------------------------------

        /// <summary>:359 horseTiring: the horse's own wind (`tire`, 0 fresh to 1 blown) after `h` s at its pace (× `pace`, what soft ground leaves).</summary>
        public static double HorseTiring(Tables t, Horse horse, double pace, double h)
        {
            CfgWorldMountStamina stamina = t.Config.World.Mount.Stamina;
            double gallop = horse.Paces.Gallop * pace;
            double effort = gallop > 0 ? Js.Max(0, Js.Min(1, (Math.Abs(horse.Speed) / gallop - stamina.Easy) / (1 - stamina.Easy))) : 1;
            double laden = HorseLoadTiring(t, horse.Burden);
            return Js.Max(0, Js.Min(1, horse.Tire + h * ((effort * laden) / stamina.GallopSeconds - (1 - effort) / (stamina.RestSeconds * JsMath.Sqrt(laden)))));
        }

        /// <summary>:368 horseLoadTiring: how much sooner a load blows a horse (× its tiring at a gallop).</summary>
        public static double HorseLoadTiring(Tables t, double burden) => 1 + t.Horses.HorseLoad.Tires * Js.Max(0, burden - t.Horses.HorseLoad.Easy);

        // ---- a substep of the horse (:370-498) ----------------------------------------------------------------------------------------------

        /// <summary>
        /// :376 stepHorse: one substep of the horse: towards its goal (a heading and a speed) no faster than it can get away, pull up or turn at
        /// its speed; within the arena; its legs on through their stride. A horse falling slides to a stop and rolls onto its side.
        /// </summary>
        public static void StepHorse(World world, Horse horse, double h)
        {
            Tables t = world.Tables;
            CfgWorld cfg = t.Config.World;
            CfgWorldMount spec = cfg.Mount;
            if (horse.State == "falling" || horse.State == "down")
            {
                // (Brought down in the air: it falls the rest of the way.)
                if (AirPhase(horse) != null) StepMountJump(world, horse, h);
                horse.Speed *= JsMath.Exp(-h * 2.5);
                horse.YawRate = 0;
                horse.Bank = 0;
                horse.BankRate = 0;
                if (horse.State == "falling")
                {
                    horse.Fall = Js.Min(1, horse.Fall + h / 0.9);
                    horse.Roll = (horse.Side ?? double.NaN) * (Math.PI / 2) * horse.Fall * horse.Fall;
                    if (horse.Fall >= 1) horse.State = "down";
                }
            }
            else if (AirPhase(horse) != null && AirPhase(horse) != "land")
            {
                // Gathering for a jump, pushing off, or in the air: no steering (mountJump).
                StepMountJump(world, horse, h);
            }
            else
            {
                if (AirPhase(horse) != null) StepMountJump(world, horse, h);
                // Bolted: neither its rider's way nor his pace, but off from what hurt it, flat out (Mounted.Fright.cs).
                bool bolting = Bolting(world, horse);
                double heading = bolting ? SteerInside(world, horse, horse.FledFrom ?? horse.Yaw) : horse.Goal.Heading, asked = bolting ? horse.Paces.Gallop : horse.Goal.Speed;
                // In soft ground it sinks by its weight on its hooves, and its legs are held there (fieldworks.js horseMire).
                HorseMired? mire = world.Arena.Works != null ? FieldWorks.HorseMire(world, horse) : (HorseMired?)null;
                horse.Sunk = mire?.Sunk ?? 0;
                double top = (mire?.Pace ?? 1) * horse.Paces.Gallop * (horse.Lame == true ? 0.3 : 1) * (1 - 0.5 * Js.Min(1, horse.BloodLost / CollapseShare(t)))
                    * (1 - spec.Stamina.Slows * horse.Tire) * (1 - Flesh.LungShare * (horse.Lungs ?? 0));
                // (In its senses it goes no faster than its legs can find their place in the mud; it judges them fresh, and the ground even: HoofDrop.)
                if (!bolting && mire != null) top = Js.Min(top, mire.Value.Legs * horse.Paces.Gallop);
                // It will not run onto stakes, a fence or a ditch before it (fieldworks.js horseBalks). (What a robot could jump it does not pull up for.)
                if (mire != null && SpecHasLegs(horse)) horse.Clearance = 0.85 * (MountJumpOf(world, horse)?.Height ?? 0);
                double balk = mire != null ? FieldWorks.HorseBalks(world, horse) : double.PositiveInfinity;
                // Any horse it is about to run into, either side's: swerved from, and pulled up for where no turn clears it (Mounted.Steering.cs); not under the player.
                Fighter ridden = horse.Rider == null ? null : FighterAt(world, horse.Rider.Value);
                bool player = ridden != null && ridden.Player == true && ridden.Mount == horse;
                double avoidTurn = 0, avoidSpeed = double.PositiveInfinity; // HORSE_UNSWERVED (:2150)
                if (!player || bolting)
                {
                    Avoid avoid = SteersClear(world, horse, heading);
                    avoidTurn = avoid.Turn;
                    avoidSpeed = avoid.Speed;
                }
                // A hedge of the enemy's levelled points before it: no faster than a canter, however it is urged (WORLD.mount.hedge).
                double hedge = bolting ? double.PositiveInfinity : HedgeBalk(world, horse);
                // Gunfire going off near it: checked to a canter a moment (startleHorses, WORLD.mount.gunfire).
                double startled = !bolting && world.Time < (horse.StartledUntil ?? double.NegativeInfinity) ? horse.Paces.Canter : double.PositiveInfinity;
                double wanted = Js.Max(-1, Js.Min(Js.Min(Js.Min(Js.Min(Js.Min(top, balk), avoidSpeed), hedge), startled), asked));
                double change = wanted - horse.Speed;
                // Pulling up is harder than getting away (a horse sits back on its hocks).
                double most = horse.Accel * (change < 0 ? 1.4 : 1) * (mire != null ? FieldWorks.GripAt(FieldWorks.WorksOf(world.Memo, world.Arena), horse) : 1) * h;
                double before = horse.Speed;
                horse.Speed += Js.Max(-most, Js.Min(most, change));
                // (Its pace changing, as the rider's trunk feels it: smoothed over a tenth of a second.)
                horse.Acceleration = (horse.Acceleration ?? 0) + ((horse.Speed - before) / h - (horse.Acceleration ?? 0)) * Js.Min(1, h * 10);
                // A gallop tires it, a canter or slower rests it. (A robot runs on its battery.)
                if (!SpecRobot(horse)) horse.Tire = HorseTiring(t, horse, mire?.Pace ?? 1, h);
                double turn = heading + avoidTurn - horse.Yaw;
                turn = JsMath.Atan2(JsMath.Sin(turn), JsMath.Cos(turn));
                double rate = TurnRateAt(horse, horse.Speed);
                // Its yaw rate changes only as fast as it can be; it brakes a turn in time to stop on its heading, and near it eases on.
                double twist = YawAccelOf(t, horse);
                double ease = Truthy(SpecYawAccel(horse)) ? 2 * JsMath.Sqrt(twist) : spec.Turn.Settle;
                double want = Js.Sign(turn) * Js.Min(Js.Min(rate, JsMath.Sqrt(2 * twist * Math.Abs(turn))), ease * Math.Abs(turn));
                horse.YawWant = want;
                horse.YawRate += Js.Max(-twist * h, Js.Min(twist * h, want - horse.YawRate));
                horse.Yaw += horse.YawRate * h;
                // Turning sheds its speed: a share for each radian it turns (WORLD.mount.turn `bleed`).
                horse.Speed *= JsMath.Exp(-spec.Turn.Bleed * Math.Abs(horse.YawRate) * h);
                // It leans into the turn (a critically damped spring, WORLD.mount.turn `bank`).
                CfgWorldMountTurnBank bank = spec.Turn.Bank;
                double omega = 2 * Math.PI * bank.Hz;
                double leanWanted = -Js.Sign(horse.YawRate) * JsMath.Atan(Math.Abs(horse.Speed * horse.YawRate) / cfg.Gravity);
                horse.BankRate = (horse.BankRate ?? 0) + (omega * omega * (leanWanted - (horse.Bank ?? 0)) - 2 * bank.Damping * omega * (horse.BankRate ?? 0)) * h;
                horse.Bank = (horse.Bank ?? 0) + horse.BankRate.Value * h;
            }
            // (What it is stepped with is the world's pool's, given back at the end.)
            V3Pool v = world.Engine.Physics.Vec;
            int mark = v.Mark();
            Ways(horse.Yaw, out double f0, out double f2, out _, out _);
            double[] f = v.Of(f0, 0, f2);
            double[] beforeAt = v.Of(horse.At[0], horse.At[1], 0);
            horse.At[0] += (f[0] * horse.Speed + horse.Shove[0]) * h;
            horse.At[1] += (f[2] * horse.Speed + horse.Shove[1]) * h;
            // Fieldworks: a wall or a ditch's lip stops it, a stake's point goes into it (fieldworks.js).
            if (world.Arena.Works != null) FieldWorks.HorseOnWorks(world, horse, beforeAt, HorseHurtOne);
            // What a crash shoved it sideways by dies away as its legs find the ground (in the air, it keeps it).
            double settle = AirPhase(horse) != null && AirPhase(horse) != "land" ? 1 : JsMath.Exp(-h * spec.Crash.ShoveDecay);
            horse.Shove[0] *= settle;
            horse.Shove[1] *= settle;
            // A robot rocked on its legs (a recoil's `kick`): its controller springs it back level (robotdogs.js `stance`).
            if (horse.Kick != null)
            {
                // (`horse.spec.stance ?? { hz: 3, zeta: 0.6 }`: a horse's breed has no stance.)
                DogStance stance = Dog(horse)?.Stance;
                double hz = stance != null ? stance.Hz : 3, zeta = stance != null ? stance.Zeta : 0.6;
                double omega = Math.PI * 2 * hz;
                Kick kick = horse.Kick;
                kick.PitchV += (-omega * omega * kick.Pitch - 2 * zeta * omega * kick.PitchV) * h;
                kick.Pitch += kick.PitchV * h;
                kick.RollV += (-omega * omega * kick.Roll - 2 * zeta * omega * kick.RollV) * h;
                kick.Roll += kick.RollV * h;
            }
            horse.Shock *= JsMath.Exp(-h / spec.Crash.ShockSeconds);
            Arena arena = world.Arena;
            double margin = 0.9 * horse.Withers;
            double clampedX = Js.Max(-(arena.HalfX - margin), Js.Min(arena.HalfX - margin, horse.At[0]));
            double clampedZ = Js.Max(-(arena.HalfZ - margin), Js.Min(arena.HalfZ - margin, horse.At[1]));
            if (clampedX != horse.At[0] || clampedZ != horse.At[1])
            {
                // Into the barrier: it pulls up there.
                horse.At = new[] { clampedX, clampedZ };
                horse.Speed *= JsMath.Exp(-h * 6);
            }
            DogGait gait = MountGait(t, horse);
            double stride = horse.Stride;
            horse.Stride = (horse.Stride + MountStrideRate(horse, gait) * h) % 1;
            horse.Velocity = new[] { f[0] * horse.Speed + horse.Shove[0], 0, f[2] * horse.Speed + horse.Shove[1] };
            SeenLater(horse, h);
            // Among buildings (the arena's terrain): its chest, barrel and quarters kept out of them (physics/groundplan.js horseOnSolids).
            if (arena.Terrain != null) GroundPlanFns.HorseOnSolids(world, horse, HorseHurtOne);
            PoseHorse(world, horse);
            // The hooves that came down this substep: a leg's stance begins as its phase in the stride passes 0 (trodOn).
            List<string> landed = horse.Landed ?? (horse.Landed = new List<string>());
            landed.Clear();
            if (horse.State == "up" && AirPhase(horse) == null && gait.Hz > 0)
            {
                DogLeg[] legs = (horse.Shape ?? t.HorseShape).Legs;
                for (int i = 0; i < legs.Length; i++)
                {
                    double phase = PhaseOf(gait.Phase, legs[i].Key);
                    if (!Severed(horse, legs[i].Key) && (horse.Stride + phase) % 1 < (stride + phase) % 1) landed.Add(legs[i].Key);
                }
                // A forehoof late out of the mud (fieldworks.js horseFounders was a draw here): the forehand drops, and what it dropped is raised again out of the horse's way; past what the other
                // legs can catch, it goes down.
                if (horse.Sunk > 0 && !SpecRobot(horse))
                    for (int i = 0; i < landed.Count && horse.State == "up"; i++)
                    {
                        if (landed[i] != "lFore" && landed[i] != "rFore") continue;
                        double[] hoof = LegHoof(horse.Legs, landed[i]);
                        double drop = FieldWorks.HoofDrop(world, horse, hoof[0], hoof[2]);
                        if (drop > FieldWorks.Going.Catches * horse.Withers) BringDown(world, horse, "falls in the mud");
                        else if (drop > 0.01)
                        {
                            double pace = Math.Abs(horse.Speed), left = JsMath.Sqrt(Js.Max(0, pace * pace - 2 * cfg.Gravity * drop));
                            Jolt(world, horse, V3.Scale(f, (left - pace) * Js.Sign(horse.Speed)), "stumbles and falls in the mud");
                        }
                    }
            }
            if (Ear(world) && horse.State == "up" && gait.Hz > 0 && !SpecRobot(horse)) HoofBeats(world, horse, gait, stride);
            Fighter rider = horse.Rider == null ? null : FighterAt(world, horse.Rider.Value);
            if (rider?.Mount == horse) AbsorbMotion(world, rider, horse, h);
            v.Release(mark);
        }
    }
}
