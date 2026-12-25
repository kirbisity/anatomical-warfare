// src/physics/mounted.js:780-1342 (slice C7.5b): the horse heard, and its rider in the saddle: where the saddle holds him, how his trunk rides
// the horse's motion, his lean out to a blow and into a turn, the horse's goal from his footwork, the seat that throws him, and getting down
// and up again. See Mounted.cs for the file's plan.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>mounted.js:873 ridingLean's result `{ lean, roll }` (rad, for his pose).</summary>
    public sealed class RidingLean
    {
        public readonly double Lean;
        public readonly double Roll;

        public RidingLean(double lean, double roll)
        {
            Lean = lean;
            Roll = roll;
        }
    }

    public static partial class Mounted
    {
        // ---- heard (:780-804) ---------------------------------------------------------------------------------------------------------------

        /// <summary>:784 hoofBeats: each hoof that came down this substep, heard where it is (only under `world.ear`).</summary>
        private static void HoofBeats(World world, Horse horse, DogGait gait, double before)
        {
            Tables t = world.Tables;
            DogLeg[] legs = t.HorseShape.Legs;
            for (int i = 0; i < legs.Length; i++)
            {
                DogLeg leg = legs[i];
                double phase = PhaseOf(gait.Phase, leg.Key);
                if ((horse.Stride + phase) % 1 >= (before + phase) % 1) continue;
                double[] hoof = LegHoof(horse.Legs, leg.Key);
                // What rattles as he comes down: his bard with each forehoof (`bard`), his rider's armour with the off fore (`rider`), once a stride.
                string bard = leg.Fore ? HoofBard(JsObj.At(t.Horses.Barding, horse.Barding)?.Covering ?? horse.Barding) : null;
                Fighter rider = null;
                if (leg.Key == "rFore" && horse.Rider != null)
                {
                    for (int k = 0; k < world.Fighters.Count; k++)
                    {
                        Fighter fighter = world.Fighters[k];
                        if (fighter.Id == horse.Rider && fighter.Mount == horse)
                        {
                            rider = fighter;
                            break;
                        }
                    }
                }
                SoundEvent(world, "horse", hoof, "hoof", gait.Name, Math.Abs(horse.Speed), Surface.SurfaceAt(world, hoof[0], hoof[1], hoof[2]), LadenMass(world, horse), horse.Id,
                    leg.Key, bard, rider != null ? SoundLog.ArmourOf(world.Tables, world.Memo, rider) : null);
            }
        }

        /// <summary>:797 HOOF_BARD: a bard's covering as its sound with the hoof (null: nothing).</summary>
        private static string HoofBard(string covering)
        {
            switch (covering)
            {
                case "lamellar": return "lamellar";
                case "scale": return "lamellar";
                case "brigandine": return "lamellar";
                case "plate": return "plate";
                default: return null;
            }
        }

        /// <summary>:800 horseCry: a horse's cry (a neigh in pain, as it goes down), from its head (only under `world.ear`).</summary>
        private static void HorseCry(World world, Horse horse, string kind)
        {
            if (SpecRobot(horse)) return;
            double[] head = null;
            for (int i = 0; i < horse.Capsules.Count; i++)
            {
                if (horse.Capsules[i].Key == "head")
                {
                    head = horse.Capsules[i].B;
                    break;
                }
            }
            if (head == null) head = new[] { horse.At[0], horse.Withers, horse.At[1] };
            SoundEvent(world, "horse", head, kind, GaitAt(world.Tables, horse.Speed).Name, Math.Abs(horse.Speed), Surface.SurfaceAt(world, horse.At[0], 0, horse.At[1]),
                LadenMass(world, horse), horse.Id, null, null, null);
        }

        /// <summary>:807 collapseShare: the share of its blood lost that drops a horse (as a man's).</summary>
        private static double CollapseShare(Tables t) => t.Weapons.Blades.CollapseAt * t.Body.Body.Toughness;

        // ---- the seat (:811-864) ------------------------------------------------------------------------------------------------------------

        /// <summary>:812 SEATED: the parts of a rider held in the saddle, in the source's order (pelvis, lHip, rHip, lKnee, rKnee, lFoot, rFoot).</summary>
        private const int SeatedCount = 7;

        private static int SeatedAt(int k)
        {
            switch (k)
            {
                case 0: return P.Pelvis;
                case 1: return P.LHip;
                case 2: return P.RHip;
                case 3: return P.LKnee;
                case 4: return P.RKnee;
                case 5: return P.LFoot;
                default: return P.RFoot;
            }
        }

        /// <summary>:813 SEATED_PARTICLES.has(index).</summary>
        public static bool IsSeatedParticle(int index) =>
            index == P.Pelvis || index == P.LHip || index == P.RHip || index == P.LKnee || index == P.RKnee || index == P.LFoot || index == P.RFoot;

        /// <summary>:820 seatPoints: where the saddle and stirrups hold the rider's hips, knees and feet now (by particle index; the others are not to be read), in the world's one row and slots of <paramref name="v"/>.</summary>
        private static double[][] SeatPoints(World world, V3Pool v, Fighter fighter, Horse horse)
        {
            double W = horse.Withers;
            Lengths L = fighter.Body.Lengths;
            double[] seat = SeatOf(world, v, horse);
            Ways(horse.Yaw, out double f0, out double f2, out double l0, out double l2);
            double[] f = v.Of(f0, 0, f2);
            double[] l = v.Of(l0, 0, l2);
            double[][] points = world.Engine.Physics.SeatPoints;
            // His hips and thighs are at the saddle; his pelvis is carried at the height his lower back lets it (absorbMotion).
            // (Bolted on, a robot's load is carried exactly with its back, through a jump too.)
            points[P.Pelvis] = fighter.Seated != null && !fighter.Body.Gear.Bolted ? v.Of(seat[0], fighter.Seated.Y, seat[2]) : seat;
            RiderSeat sits = SeatFor(world, fighter);
            if (sits != null)
            {
                // His foot is in the stirrup, which hangs by the saddle whether he sits or stands: as far below the hip as its leather lets a leg bent to `Knee`, beside the barrel. His knee is
                // where thigh and shank then meet, forward and out.
                double leg = L.Thigh + L.Shank, reach = JsMath.Sqrt(L.Thigh * L.Thigh + L.Shank * L.Shank - 2 * L.Thigh * L.Shank * JsMath.Cos(sits.Knee));
                double aside = (horse.Shape ?? world.Tables.HorseShape).Parts[1].Radius * W + StirrupOff - L.HipSpan / 2, before = reach * JsMath.Sin(sits.Ahead);
                double below = JsMath.Sqrt(Js.Max(0.04 * leg * leg, reach * reach - aside * aside - before * before));
                double[] still = { seat[0], seat[1] - RisesNow(sits, horse), seat[2] };
                for (int s = 0; s < 2; s++)
                {
                    double sign = s == 0 ? 1 : -1;
                    double[] hip = v.Add(seat, v.Scale(l, sign * L.HipSpan / 2));
                    double[] foot = { still[0] + f[0] * before + l[0] * sign * (L.HipSpan / 2 + aside), still[1] - below, still[2] + f[2] * before + l[2] * sign * (L.HipSpan / 2 + aside) };
                    points[s == 0 ? P.LHip : P.RHip] = hip;
                    points[s == 0 ? P.LKnee : P.RKnee] = Pose.TwoBoneIK(v, hip, foot, L.Thigh, L.Shank, v.Of(f[0] + l[0] * sign * KneeOut, 0, f[2] + l[2] * sign * KneeOut));
                    points[s == 0 ? P.LFoot : P.RFoot] = foot;
                }
                return points;
            }
            for (int s = 0; s < 2; s++)
            {
                double sign = s == 0 ? 1 : -1;
                double[] hip = v.Add(seat, v.Scale(l, sign * L.HipSpan / 2));
                double out_ = 0.62 * Js.Min(1.2, W / 1.5);
                double[] thigh = v.Normalize(v.Of(f[0] * 0.32 + l[0] * sign * out_, -0.72, f[2] * 0.32 + l[2] * sign * out_));
                double[] knee = v.Add(hip, v.Scale(thigh, L.Thigh));
                double[] shank = v.Normalize(v.Of(-f[0] * 0.1 + l[0] * sign * 0.1, -0.98, -f[2] * 0.1 + l[2] * sign * 0.1));
                points[s == 0 ? P.LHip : P.RHip] = hip;
                points[s == 0 ? P.LKnee : P.RKnee] = knee;
                points[s == 0 ? P.LFoot : P.RFoot] = v.Add(knee, v.Scale(shank, L.Shank));
            }
            return points;
        }

        /// <summary>His ankle's middle out from the barrel's side (m), and how far a bent knee points out for its pointing forward: estimates, off the barrel's own breadth.</summary>
        private const double StirrupOff = 0.1, KneeOut = 0.7;

        /// <summary>How a rider sits by his kit and his people (tables/horses.json RIDER_SEAT); null: as every rider sat before.</summary>
        public static RiderSeat SeatFor(World world, Fighter fighter)
        {
            GearTraits gear = fighter?.Body?.Gear;
            if (gear == null || gear.Bolted) return null;
            if (!gear.SeatKnown)
            {
                OutfitWorn worn = Outfits.OutfitOf(world.Tables, world.Memo, fighter.Body.Inputs);
                gear.Seat = world.Tables.Horses.Seats.Of(fighter.Body.Inputs.Outfit?.Kind, worn.Spec?.Faction);
                gear.SeatKnown = true;
            }
            return gear.Seat;
        }

        /// <summary>How far (m) he stands up in his stirrups at this pace: nothing to a trot, all of it at a gallop.</summary>
        private static double RisesNow(RiderSeat sits, Horse horse) =>
            sits.Rise <= 0 || horse.State != "up" ? 0 : sits.Rise * Js.Max(0, Js.Min(1, (Math.Abs(horse.Speed) - horse.Paces.Trot) / Js.Max(0.1, horse.Paces.Gallop - horse.Paces.Trot)));

        /// <summary>:844 seatOf: where the saddle's seat is now (m), with the horse's body rising, pitching and rocking under it.</summary>
        private static double[] SeatOf(World world, V3Pool v, Horse horse)
        {
            double W = horse.Withers;
            double[] seat = (horse.Shape ?? world.Tables.HorseShape).Seat;
            RiderSeat sits = SpecRobot(horse) || horse.Rider == null ? null : SeatFor(world, FighterAt(world, horse.Rider.Value));
            return v.Add(HorseFrame.Of(horse).Point(seat[0] * W, seat[1] * W, 0, v.Take()), v.Of(0, (SpecRobot(horse) ? 0 : Cfg(world).Mount.SeatHeight) + (sits != null ? RisesNow(sits, horse) : 0), 0));
        }

        /// <summary>`seatOf(horse)[1]`: how high (m).</summary>
        private static double SeatUp(World world, Horse horse)
        {
            V3Pool v = world.Engine.Physics.Vec;
            int mark = v.Mark();
            double up = SeatOf(world, v, horse)[1];
            v.Release(mark);
            return up;
        }

        /// <summary>A new `fighter.seated`: `{ y, v: 0, lean: 0, leanV: 0 }` (its `turn` and `reach` come later).</summary>
        private static Seated NewSeated(double y) => new Seated { Y = y, V = 0, Lean = 0, LeanV = 0 };

        /// <summary>`fighter.seated ??= { y, v: 0, lean: 0, leanV: 0 }` where he has none (mounted.js:860, :876, :950): a new key of his, logged.</summary>
        private static Seated NewSeatedOn(Fighter fighter, double y)
        {
            fighter.Seated = NewSeated(y);
            fighter.JsSet("seated");
            return fighter.Seated;
        }

        /// <summary>:857 absorbMotion: the rider takes up the horse's motion, once a substep (a damped spring, WORLD.mount.motion `seatSpring`).</summary>
        private static void AbsorbMotion(World world, Fighter fighter, Horse horse, double h)
        {
            CfgWorldMountMotionSeatSpring spec = Cfg(world).Mount.Motion.SeatSpring;
            double seat = SeatUp(world, horse);
            Seated carry = fighter.Seated ?? NewSeatedOn(fighter, seat);
            double omega = Math.PI * 2 * spec.Hz;
            carry.V += (omega * omega * (seat - carry.Y) - 2 * spec.Damping * omega * carry.V) * h;
            carry.Y += carry.V * h;
        }

        // ---- the trunk on the moving horse (:866-1024) --------------------------------------------------------------------------------------

        /// <summary>:873 ridingLean: how the rider's trunk sits on the moving horse, once a step: `{ lean, roll }` (rad) for his pose.</summary>
        public static RidingLean RidingLeanOf(World world, Fighter fighter, double dt)
        {
            Tables t = world.Tables;
            Horse horse = fighter.Mount;
            CfgWorldMountMotionLean spec = Cfg(world).Mount.Motion.Lean;
            Seated carry = fighter.Seated ?? NewSeatedOn(fighter, SeatUp(world, horse));
            double speed = Math.Abs(horse.Speed);
            double gait = 0;
            Span<double> weights = stackalloc double[t.Gaits.Length];
            GaitWeights(t, speed, weights);
            for (int i = 0; i < weights.Length; i++) gait += weights[i] * (spec.Num(t.Gaits[i].Name) ?? 0);
            // (Making a blow, he holds his trunk to the gait's lean: the rocking does not carry his weapon off its mark.)
            double rock = fighter.Punch != null ? 0 : 1;
            double target = horse.State == "up" ? gait - rock * (spec.Follow * horse.Pitch + spec.Surge * (horse.Acceleration ?? 0)) : 0;
            double omega = Math.PI * 2 * spec.Hz;
            // (Sub-stepped: the spring is stiff for a 60 Hz step.)
            double steps = Js.Max(1, Math.Ceiling(dt / 0.004));
            for (double k = 0; k < steps; k += 1)
            {
                carry.LeanV += (omega * omega * (target - carry.Lean) - 2 * spec.Damping * omega * carry.LeanV) * (dt / steps);
                carry.Lean += carry.LeanV * (dt / steps);
            }
            // (His trunk goes in with the turn by his own balance, turnBalance; and a little across with the horse's rock.)
            double lean = carry.Lean;
            return new RidingLean(lean, -0.6 * horse.Rock + TurnBalance(world, fighter, horse, carry, dt));
        }

        /// <summary>:900 turnBalance: the rider's lean into a turn (rad, positive to his left), once a step (WORLD.mount.balance); kept on `carry.turn`.</summary>
        private static double TurnBalance(World world, Fighter fighter, Horse horse, Seated carry, double dt)
        {
            CfgWorld cfg = Cfg(world);
            CfgWorldMountBalance spec = cfg.Mount.Balance;
            double skill = Js.Max(0, Js.Min(1, fighter.Body.Skill ?? 0.5));
            Turn turn = carry.Turn ?? (carry.Turn = new Turn { Aim = 0, Lean = 0, Rate = 0 });
            double wanted = 0;
            if (horse.State == "up" && AirPhase(horse) == null)
            {
                double ahead = TurnAhead(world.Tables, horse, By(spec.Lead, skill));
                wanted = -Js.Sign(ahead) * JsMath.Atan(Math.Abs(horse.Speed * ahead) / cfg.Gravity) * By(spec.Share, skill);
            }
            double omega = 2 * Math.PI * By(spec.Hz, skill);
            // (Sub-stepped, as the gait's lean. The lean he means to take is itself eased in over `shift` s.)
            double steps = Js.Max(1, Math.Ceiling(dt / 0.004));
            double ease = 1 - JsMath.Exp(-dt / steps / spec.Shift);
            for (double k = 0; k < steps; k += 1)
            {
                turn.Aim += (wanted - turn.Aim) * ease;
                turn.Rate += (omega * omega * (turn.Aim - turn.Lean) - 2 * omega * turn.Rate) * (dt / steps);
                turn.Lean += turn.Rate * (dt / steps);
            }
            return turn.Lean;
        }

        /// <summary>:903 `by(range)`: a range [unskilled, skilled] at his skill.</summary>
        private static double By(double[] range, double skill) => range[0] + (range[1] - range[0]) * skill;

        /// <summary>:928 turnCarried: what of the turn's push across (m/s², a world vector toward the turn's centre) his lean carries to the seat; null if none.</summary>
        public static double[] TurnCarried(World world, Fighter fighter)
        {
            Horse horse = fighter.Mount;
            double lean = fighter.Seated?.Turn?.Lean ?? 0;
            if (horse == null || horse.State != "up" || !Truthy(lean)) return null;
            // The push toward the centre (a positive yaw rate turns right: the centre is on his right, −left).
            double push = -horse.Speed * horse.YawRate;
            if (Js.Sign(push) != Js.Sign(lean)) return null;
            double size = Js.Sign(push) * Js.Min(Math.Abs(push), Cfg(world).Gravity * JsMath.Tan(Math.Abs(lean)));
            return V3.Scale(LeftOf(horse.Yaw), size);
        }

        /// <summary>
        /// :948 saddleReach: leaning out of the saddle to his man (WORLD.mount.reach), once a step. Returns `carry.reach` (`{ tilt, toward, shift }`)
        /// while he leans, else null.
        /// </summary>
        public static SeatedReach SaddleReach(World world, Fighter fighter, double dt)
        {
            CfgWorldMountReach spec = Cfg(world).Mount.Reach;
            Seated carry = fighter.Seated ?? NewSeatedOn(fighter, SeatUp(world, fighter.Mount));
            SeatedReach reach = carry.Reach ?? (carry.Reach = new SeatedReach { Tilt = 0, V = 0, Toward = new double[] { 1, 0, 0 }, Shift = new double[] { 0, 0, 0 }, Side = "r" });
            double? wanted = ReachWanted(world, fighter, reach);
            double target = wanted ?? 0;
            double omega = Math.PI * 2 * (target > reach.Tilt ? spec.InHz : spec.OutHz);
            // (Sub-stepped, as the gait's lean.)
            double steps = Js.Max(1, Math.Ceiling(dt / 0.004));
            for (double k = 0; k < steps; k += 1)
            {
                reach.V += (omega * omega * (target - reach.Tilt) - 2 * spec.Damping * omega * reach.V) * (dt / steps);
                reach.Tilt += reach.V * (dt / steps);
            }
            reach.Tilt = Js.Max(0, Js.Min(spec.Most, reach.Tilt));
            if (reach.Tilt < 1e-3)
            {
                reach.Shift = new double[] { 0, 0, 0 };
                return null;
            }
            double[] pelvis = fighter.Desired[P.Pelvis];
            double[] shoulder = V3.Sub(UprightShoulder(fighter, reach), pelvis);
            reach.Shift = V3.Sub(Pose.TiltToward(shoulder, reach.Toward, reach.Tilt), shoulder);
            return reach;
        }

        /// <summary>:976 leanedShoulder: where a rider's shoulder (a world point) goes leaned out of the saddle as far as he leans, toward a mark.</summary>
        public static double[] LeanedShoulder(World world, Fighter fighter, double[] shoulder, double[] mark)
        {
            double[] pelvis = Fighters.Point(fighter.X, P.Pelvis);
            double[] flat = { mark[0] - pelvis[0], 0, mark[2] - pelvis[2] };
            double out_ = JsMath.Hypot(flat[0], flat[2]);
            if (out_ < 1e-3) return shoulder;
            return V3.Add(pelvis, Pose.TiltToward(V3.Sub(shoulder, pelvis), new[] { flat[0] / out_, 0, flat[2] / out_ }, Cfg(world).Mount.Reach.Most));
        }

        /// <summary>:985 uprightShoulder: his weapon shoulder as it would be sitting up (his frame): where his pose has it, the lean taken back out.</summary>
        private static double[] UprightShoulder(Fighter fighter, SeatedReach reach)
        {
            double[] pelvis = fighter.Desired[P.Pelvis];
            double[] leaned = V3.Sub(fighter.Desired[ShoulderOf(reach.Side)], pelvis);
            ReachOut posed = fighter.Intent?.ReachOut;
            return posed != null ? V3.Add(pelvis, Pose.TiltToward(leaned, posed.Toward, -posed.Tilt)) : V3.Add(pelvis, leaned);
        }

        /// <summary>:996 strokeDistance: the distance (m) from his shoulder at which a blow with a blade is made, as on foot.</summary>
        private static double StrokeDistance(World world, Fighter fighter, MoveSpec spec, Weapon blade)
        {
            Lengths L = fighter.Body.Lengths;
            double arm = Cfg(world).Mount.Reach.Easy * (L.UpperArm + L.ForearmToFist);
            double length = blade.Spec.Length ?? double.NaN;
            return spec.Mode == "thrust" ? arm + length - (spec.Depth ?? 0.25) : arm + length * Weapons.ContactShare(spec, blade.Spec);
        }

        /// <summary>:1003 reachWanted: how far over (rad) the blow in hand wants him: null without a blade blow going, or with a mark already within reach.</summary>
        private static double? ReachWanted(World world, Fighter fighter, SeatedReach reach)
        {
            Punch punch = fighter.Punch;
            MoveSpec spec = punch?.Spec;
            if (spec == null || spec.Path != "blade" || spec.Couched != null || punch.Load > 0 || punch.T > (spec.ExtendUntil ?? double.NaN)) return null;
            Weapon blade = Arms.BladeFor(fighter, spec);
            if (blade == null || !blade.Held) return null;
            double[] pelvis = fighter.Desired[P.Pelvis];
            double[] flat = { punch.Aim[0] - pelvis[0], 0, punch.Aim[2] - pelvis[2] };
            double out_ = JsMath.Hypot(flat[0], flat[2]);
            if (out_ < 1e-3) return null;
            reach.Side = blade.Main;
            reach.Toward = new[] { flat[0] / out_, 0, flat[2] / out_ };
            CfgWorldMountReach lean = Cfg(world).Mount.Reach;
            double easy = StrokeDistance(world, fighter, spec, blade);
            double[] shoulder = V3.Sub(UprightShoulder(fighter, reach), pelvis);
            // The least lean that brings the mark within the stroke's distance of his shoulder: tried in `steps` from upright to `most`.
            for (double k = 0; k <= lean.Steps; k += 1)
            {
                double tilt = (lean.Most * k) / lean.Steps;
                if (V3.Length(V3.Sub(punch.Aim, V3.Add(pelvis, Pose.TiltToward(shoulder, reach.Toward, tilt)))) <= easy) return tilt;
            }
            return lean.Most;
        }

        // ---- held in the saddle (:1026-1143) ------------------------------------------------------------------------------------------------

        /// <summary>
        /// :1031 seatRider: hold the rider in the saddle for this substep: his seated parts where the saddle puts them, moving at the horse's speed;
        /// his stance's root and height follow. `settle`: placed in the saddle at the start, everything else carried up with him.
        /// </summary>
        public static void SeatRider(World world, Fighter fighter, double h, bool settle = false)
        {
            Horse horse = fighter.Mount;
            V3Pool v = world.Engine.Physics.Vec;
            int mark = v.Mark();
            double[][] points = SeatPoints(world, v, fighter, horse);
            // (What carries him, his root and its speed: arrays of his own, one of two in turn.)
            double[] velocity = V3Pool.Copy(HorseVelocityAt(v, horse, points[P.Pelvis]), fighter.NextCarrier());
            for (int k = 0; k < SeatedCount; k++)
            {
                int index = SeatedAt(k);
                double[] at = points[index];
                for (int axis = 0; axis < 3; axis += 1)
                {
                    fighter.X[index * 3 + axis] = at[axis];
                    fighter.V[index * 3 + axis] = velocity[axis];
                    fighter.Prev[index * 3 + axis] = at[axis] - velocity[axis] * h;
                }
            }
            fighter.Carrier = velocity;
            fighter.RootVelocity = fighter.NextSeatedVelocity(velocity[0], velocity[2]);
            // His stance stands where his hips sit: the root under the pelvis as his pose has it, lifted to the saddle.
            double[] pelvis = fighter.Desired[P.Pelvis];
            double[] offset = v.YawRotate(pelvis, fighter.Yaw);
            fighter.Root = fighter.NextSeatedRoot(points[P.Pelvis][0] - offset[0], points[P.Pelvis][2] - offset[2]);
            fighter.Lift = points[P.Pelvis][1] - pelvis[1];
            v.Release(mark);
            if (settle)
            {
                // Placed in the saddle at the start: everything else carried up with him.
                for (int index = 0; index < fighter.X.Length / 3; index += 1)
                {
                    if (IsSeatedParticle(index)) continue;
                    double[] local = fighter.Desired[index];
                    double[] turned = Yaw.Rotate(local, fighter.Yaw);
                    double[] at = { fighter.Root[0] + turned[0], local[1] + fighter.Lift.Value, fighter.Root[1] + turned[2] };
                    for (int axis = 0; axis < 3; axis += 1)
                    {
                        fighter.X[index * 3 + axis] = at[axis];
                        fighter.Prev[index * 3 + axis] = at[axis];
                        fighter.V[index * 3 + axis] = 0;
                    }
                }
            }
        }

        /// <summary>:1070 riderFacing: the rider's facing: his man (or where he strikes, `at`; null: none), as far as his shoulders turn off his horse's line.</summary>
        public static void RiderFacing(World world, Fighter fighter, double[] at, double dt)
        {
            CfgWorld cfg = Cfg(world);
            double twist = cfg.Mount.Twist;
            Horse horse = fighter.Mount;
            // The horse carries him round as it turns (his seat turns with it): he keeps his twist off its line, and turns from there.
            RideYaw was = fighter.RideYaw;
            if (was != null && was.Horse == horse.Id) fighter.Yaw += JsMath.Atan2(JsMath.Sin(horse.Yaw - was.Yaw), JsMath.Cos(horse.Yaw - was.Yaw));
            fighter.RideYaw = new RideYaw { Horse = horse.Id, Yaw = horse.Yaw };
            double want = horse.Yaw;
            if (at != null)
            {
                double[] from = Fighters.Point(fighter.X, P.Pelvis);
                double toward = JsMath.Atan2(-(at[2] - from[2]), at[0] - from[0]);
                double off = toward - horse.Yaw;
                off = JsMath.Atan2(JsMath.Sin(off), JsMath.Cos(off));
                want = horse.Yaw + Js.Max(-twist, Js.Min(twist, off));
            }
            if (fighter.Punch != null && fighter.Punch.Spec.HoldHeading == true && fighter.Punch.T >= (fighter.Punch.Spec.Windup ?? double.NaN))
                want = horse.Yaw + Js.Max(-twist, Js.Min(twist, JsMath.Atan2(JsMath.Sin(fighter.Yaw - horse.Yaw), JsMath.Cos(fighter.Yaw - horse.Yaw))));
            // A blow from the saddle is made in his frame on the horse: his shoulders held as they were on its line.
            if (fighter.Punch != null && fighter.Punch.RideOffset != null) want = horse.Yaw + fighter.Punch.RideOffset.Value;
            double turn = want - fighter.Yaw;
            turn = JsMath.Atan2(JsMath.Sin(turn), JsMath.Cos(turn));
            fighter.Yaw += turn * Js.Min(1, dt * cfg.Footing.TurnRate);
            // Never further round than his shoulders go off the horse's line (the horse may have turned under him).
            double off2 = fighter.Yaw - horse.Yaw;
            off2 = JsMath.Atan2(JsMath.Sin(off2), JsMath.Cos(off2));
            if (Math.Abs(off2) > twist) fighter.Yaw = horse.Yaw + Js.Sign(off2) * twist;
        }

        /// <summary>:1101 goalFromFootwork: the horse's goal from the rider's footwork, when nothing has set it this step.</summary>
        public static void GoalFromFootwork(World world, Fighter fighter, double dt)
        {
            Horse horse = fighter.Mount;
            if (horse.GoalAt >= world.Time - dt * 0.5) return;
            double[] forward = ForwardOf(fighter.Yaw);
            double[] left = LeftOf(fighter.Yaw);
            double move = fighter.Move;
            double strafe = fighter.Strafe ?? 0;
            double[] want = { forward[0] * move + left[0] * strafe, forward[2] * move + left[2] * strafe };
            double size = JsMath.Hypot(want[0], want[1]);
            if (size < 0.15)
            {
                horse.Goal = new Goal { Heading = horse.Yaw, Speed = 0 };
                return;
            }
            double heading = JsMath.Atan2(-want[1], want[0]);
            double off = heading - horse.Yaw;
            off = JsMath.Atan2(JsMath.Sin(off), JsMath.Cos(off));
            // Straight back from where it faces: it steps back rather than turning about.
            if (Math.Abs(off) > 2.4 && move < 0 && fighter.Running != true)
            {
                horse.Goal = new Goal { Heading = horse.Yaw, Speed = -1 };
                return;
            }
            double goalHeading = ChargeLine(world, fighter, horse, heading, dt);
            horse.Goal = new Goal { Heading = goalHeading, Speed = Js.Min(1, size) * (fighter.Running == true ? horse.Paces.Gallop : horse.Paces.Canter) };
        }

        /// <summary>:1130 chargeLine with its defaults: `foe` the man he is focused on (null: none), `galloping` his running.</summary>
        public static double ChargeLine(World world, Fighter fighter, Horse horse, double heading, double dt) =>
            ChargeLine(world, fighter, horse, heading, dt, fighter.Focus != null ? FighterAt(world, fighter.Focus.Value) : null, fighter.Running == true);

        /// <summary>
        /// :1130 chargeLine: a charge held straight (WORLD.mount.chargeSteer): at the gallop the heading he wants is eased into the line the horse
        /// holds (`horse.chargeHeading`); with the man he rides at within `lastMoment` s, turned onto him at once. Else as he wants.
        /// </summary>
        public static double ChargeLine(World world, Fighter fighter, Horse horse, double heading, double dt, Fighter foe, bool galloping)
        {
            CfgWorldMountChargeSteer spec = Cfg(world).Mount.ChargeSteer;
            double pace = Math.Abs(horse.Speed);
            if (!galloping || pace < spec.From || foe == null || foe.State == "out")
            {
                horse.ChargeHeading = heading;
                return heading;
            }
            double apart = JsMath.Hypot(foe.X[P.Pelvis * 3] - horse.At[0], foe.X[P.Pelvis * 3 + 2] - horse.At[1]);
            double settle = apart / pace < spec.LastMoment ? spec.Snap : spec.Settle;
            double held = horse.ChargeHeading ?? horse.Yaw;
            double off = JsMath.Atan2(JsMath.Sin(heading - held), JsMath.Cos(heading - held));
            horse.ChargeHeading = held + off * Js.Min(1, dt / settle);
            return horse.ChargeHeading.Value;
        }

        // ---- the seat that throws him (:1145-1200) ------------------------------------------------------------------------------------------

        /// <summary>:1150 keepSeat: a knock on his trunk past what a war saddle holds throws him; so does anything that puts him down or out, and his horse falling.</summary>
        public static void KeepSeat(World world, Fighter fighter)
        {
            CfgWorld cfg = Cfg(world);
            Horse horse = fighter.Mount;
            // (Across the horse's line the pommel and cantle hold nothing: a knock that way counts as 1 / `across` of itself.)
            double along = V3.Dot(fighter.Knock, ForwardOf(horse.Yaw));
            double across = V3.Dot(fighter.Knock, LeftOf(horse.Yaw)) / cfg.Mount.Seat.Across;
            double knock = JsMath.Hypot(along, across);
            double decay = JsMath.Exp(-cfg.Balance.AbsorbPerSecond * world.LastDt);
            fighter.Knock = Scaled(fighter.Knock, decay);
            // (The speed his horse lost to a crash, as he still has it: he is flung with it if he goes.)
            double[] lost = fighter.JoltLost ?? new double[] { 0, 0, 0 };
            fighter.JoltLost = Scaled(lost, decay);
            fighter.JsSet("joltLost");
            CfgWorldMountSeat seat = cfg.Mount.Seat;
            // (What his knees held of the speed his horse lost goes with it, not with him.)
            double[] flung = Scaled(lost, 1 - seat.Grip);
            // Bolted to its mount (a robot dog's turret or arm: an outfit's `bolted`): never thrown; the robot down, it is out.
            if (fighter.Body.Gear.Bolted)
            {
                if (horse.State != "up" && fighter.State != "out")
                    Wounding.KnockOut(world, fighter, new SimEvent { Time = world.Time, Kind = "disabled", Attacker = horse.LastHitBy ?? fighter.Id, Effects = new List<string>() }, "the robot is down", "disabled");
                return;
            }
            if (fighter.State != "up")
            {
                Unhorse(world, fighter, fighter.State == "out" ? "slumps from the saddle" : "falls from the saddle", false, flung);
                return;
            }
            if (horse.State != "up")
            {
                // A horse going down slowly lets him step clear: carried down with it, not flung.
                if (Math.Abs(horse.Speed) < seat.KickFree)
                {
                    Unhorse(world, fighter, "comes off as his horse goes down", true, flung, seat.Carried);
                    return;
                }
                Unhorse(world, fighter, "thrown as his horse goes down", true, flung);
                return;
            }
            // (Leaning out of the saddle to strike, his weight is off the horse's line: the seat holds that much less.)
            double leaning = (fighter.Seated?.Reach?.Tilt ?? 0) / cfg.Mount.Reach.Most;
            if (knock > seat.Speed * fighter.Body.Gear.Balance * (1 - cfg.Mount.Reach.Seat * leaning))
                Unhorse(world, fighter, "knocked from the saddle (" + Js.ToFixed(knock, 1) + " m/s)", true, flung);
        }

        /// <summary>`array.map((value) => value * k)`: a new array.</summary>
        private static double[] Scaled(double[] values, double k)
        {
            var result = new double[values.Length];
            for (int i = 0; i < values.Length; i++) result[i] = values[i] * k;
            return result;
        }

        /// <summary>
        /// :1188 mountedBehind: the mass (kg) behind a blow from the saddle, on top of the arm: the rider's body and a share of the horse's, as rigidly
        /// as the weapon is coupled to them along the line the target presses back (WORLD.mount.coupling). (A move has no `coupling` of its own:
        /// MoveSpec has no such key, so `spec.coupling ?? forms[form]` is the form's.)
        /// </summary>
        public static double MountedBehind(Tables t, Fighter fighter, MoveSpec spec, double[] relative)
        {
            CfgWorldMountCoupling coupling = t.Config.World.Mount.Coupling;
            string form = spec.Couched != null ? "couched" : (spec.Grip == "two" ? "two" : "one") + (spec.Mode == "thrust" ? "Thrust" : "Swing");
            double speed = V3.Length(relative);
            double ahead = speed > 1e-6 ? Math.Abs(V3.Dot(relative, ForwardOf(fighter.Mount.Yaw))) / speed : 1;
            double share = (coupling.Forms.Num(form) ?? double.NaN) * (coupling.Across + (1 - coupling.Across) * ahead);
            return share * ((fighter.Body.MassKg ?? double.NaN) + coupling.Horse * fighter.Mount.Mass);
        }

        /// <summary>:1198 seatMass: the share of the horse's mass a blow on its rider must move with him (the seat). It reads WORLD only: the Config (the contacts ask it where they have no more; I1a).</summary>
        public static double SeatMass(Config config, Fighter fighter) => (fighter.Body.MassKg ?? double.NaN) + config.World.Mount.Seat.HorseShare * fighter.Mount.Mass;

        // ---- off and on (:1202-1342) --------------------------------------------------------------------------------------------------------

        /// <summary>
        /// :1207 unhorse: off the horse: from here he is a man on foot, falling from the saddle with the horse's speed in him (or `carried` of it), and
        /// `lost` (the speed the crash took from his horse) on top. `thrown`: down, as a fall. The horse runs off a while.
        /// </summary>
        public static void Unhorse(World world, Fighter fighter, string reason, bool thrown, double[] lost = null, double carried = 1)
        {
            CfgWorld cfg = Cfg(world);
            Horse horse = fighter.Mount;
            if (horse == null) return;
            // He leaves with `carried` of the horse's speed (a slow fall: he comes off at half of it).
            if (carried < 1)
            {
                for (int index = 0; index < fighter.X.Length / 3; index += 1)
                {
                    for (int axis = 0; axis <= 2; axis += 2)
                    {
                        fighter.V[index * 3 + axis] *= carried;
                        fighter.Prev[index * 3 + axis] = fighter.X[index * 3 + axis] - fighter.V[index * 3 + axis] * world.LastDt;
                    }
                }
            }
            // He leaves the saddle at the speed the crash took from his horse, not the horse's new one.
            if (lost != null)
            {
                for (int index = 0; index < fighter.X.Length / 3; index += 1)
                {
                    for (int axis = 0; axis <= 2; axis += 2) fighter.V[index * 3 + axis] += lost[axis];
                }
                fighter.JoltLost = new double[] { 0, 0, 0 };
            }
            fighter.Mount = null;
            fighter.JsSet("mount");
            fighter.Seated = null;
            fighter.JsSet("seated");
            fighter.Carrier = null;
            fighter.JsSet("carrier");
            fighter.Lift = 0;
            horse.Rider = null;
            horse.JsSet("rider");
            horse.BoltUntil = Js.Max(horse.BoltUntil ?? -1, world.Time + cfg.Mount.Horse.BoltSeconds);
            fighter.Root = new[] { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] };
            fighter.RootVelocity = new double[] { 0, 0 };
            fighter.Ride = null;
            fighter.JsSet("ride");
            if (thrown && fighter.State == "up")
            {
                fighter.State = "down";
                fighter.Knock = new double[] { 0, 0, 0 };
                Arms.ShakenLoose(world, fighter);
                fighter.Punch = null;
                fighter.JsSet("punch");
                fighter.Rush = null;
                fighter.JsSet("rush");
                fighter.Clinch = null;
                fighter.JsSet("clinch");
                fighter.DownTimer = cfg.Balance.FallSeconds;
            }
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "unhorsed", Fighter = fighter.Id, Horse = horse.Id, Effects = new List<string> { reason } });
            // On his feet: a lance is let go for the weapon he fights with on foot (physics.js afoot).
            Arms.Afoot(world, fighter);
        }

        /// <summary>:1250 dismountReady: whether he can get down from his horse now: in the saddle, up, and the horse at a walk or slower.</summary>
        public static bool DismountReady(Tables t, Fighter fighter)
        {
            Horse horse = fighter.Mount;
            // (Port's own, 12-20: a robot dog's load is bolted to it, "always on it, never on foot" (horses.js boltedOn), so it never gets down.
            // The source offers the horse button to it all the same, and the load got down onto its feet; the charge the player had begun then read
            // `fighter.mount.yaw` of no mount (riding.js:1124 blowInPassing): a TypeError there, a NullReferenceException here, the bout over.)
            if (fighter.Body.Gear.Bolted) return false;
            return horse != null && fighter.State == "up" && horse.State == "up" && AirPhase(horse) == null && Math.Abs(horse.Speed) <= t.Config.World.Mount.Dismount.Speed;
        }

        /// <summary>:1256 dismount: he gets down from his horse of his own will, onto his feet beside it; the horse stands. False if he cannot.</summary>
        public static bool Dismount(World world, Fighter fighter)
        {
            CfgWorldMountDismount spec = Cfg(world).Mount.Dismount;
            if (!DismountReady(world.Tables, fighter)) return false;
            Horse horse = fighter.Mount;
            double[] side = Yaw.Rotate(new double[] { 0, 0, 1 }, horse.Yaw);
            double[] at = { horse.At[0] + side[0] * spec.Beside, horse.At[1] + side[2] * spec.Beside };
            Unhorse(world, fighter, "gets down from his horse", false);
            // (Not bolting: a horse its rider got down from stands where it is.)
            horse.BoltUntil = world.Time;
            horse.Goal = new Goal { Heading = horse.Yaw, Speed = 0 };
            Fighters.PlaceFighter(fighter, at[0], at[1]);
            fighter.Yaw = horse.Yaw;
            return true;
        }

        /// <summary>:1271 horseToMount: the riderless horse standing within reach of a man on his feet, nearest first; null if none.</summary>
        public static Horse HorseToMount(World world, Fighter fighter)
        {
            CfgWorldMountDismount spec = Cfg(world).Mount.Dismount;
            if (fighter.Mount != null || fighter.State != "up" || fighter.Crawling == true || fighter.Punch != null || fighter.Clinch != null) return null;
            double[] at = Fighters.Point(fighter.X, P.Pelvis);
            Horse best = null;
            double bestDistance = spec.Reach;
            List<Horse> horses = world.Horses;
            for (int i = 0; horses != null && i < horses.Count; i++)
            {
                Horse horse = horses[i];
                if (horse.State != "up" || horse.Rider != null || Math.Abs(horse.Speed) > spec.Speed || AirPhase(horse) != null) continue;
                double distance = JsMath.Hypot(horse.At[0] - at[0], horse.At[1] - at[2]);
                if (distance < bestDistance)
                {
                    best = horse;
                    bestDistance = distance;
                }
            }
            return best;
        }

        /// <summary>:1288 mountHorse: up into the saddle of a riderless horse beside him (`horse` null: horseToMount's); it is his now. False if not.</summary>
        public static bool MountHorse(World world, Fighter fighter, Horse horse = null)
        {
            if (horse == null) horse = HorseToMount(world, fighter);
            if (horse == null || HorseToMount(world, fighter) != horse) return false;
            horse.Rider = fighter.Id;
            horse.Corner = fighter.Corner;
            horse.Goal = new Goal { Heading = horse.Yaw, Speed = 0 };
            horse.BoltUntil = -1;
            fighter.Mount = horse;
            fighter.Yaw = horse.Yaw;
            fighter.Running = false;
            fighter.RunMode = false;
            SeatRider(world, fighter, 1.0 / 60, true);
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "mounted", Fighter = fighter.Id, Horse = horse.Id, Effects = new List<string> { "swings up into the saddle" } });
            return true;
        }

        /// <summary>:1304 loseHorse: a riderless horse: off at a canter away from the nearest man for a while, then it stands.</summary>
        public static void LoseHorse(World world, Horse horse)
        {
            if (horse.State != "up") return;
            if (world.Time > (horse.BoltUntil ?? -1))
            {
                horse.Goal = new Goal { Heading = horse.Yaw, Speed = 0 };
                return;
            }
            Fighter nearest = null;
            double best = double.PositiveInfinity;
            List<Fighter> fighters = world.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                Fighter fighter = fighters[i];
                double d = JsMath.Hypot(fighter.X[P.Pelvis * 3] - horse.At[0], fighter.X[P.Pelvis * 3 + 2] - horse.At[1]);
                if (d < best)
                {
                    best = d;
                    nearest = fighter;
                }
            }
            double away = nearest != null ? JsMath.Atan2(-(horse.At[1] - nearest.X[P.Pelvis * 3 + 2]), horse.At[0] - nearest.X[P.Pelvis * 3]) : horse.Yaw;
            // (Hurt, the way the hurt drove it.)
            if (Bolting(world, horse) && horse.FledFrom.HasValue) away = horse.FledFrom.Value;
            double heading = SteerInside(world, horse, away);
            horse.Goal = new Goal { Heading = heading, Speed = horse.Paces.Canter };
        }

        /// <summary>
        /// :1330 steerInside: a heading turned back towards the middle when it would run the horse into the arena's edge (`edge` null: WORLD.mount
        /// edge), or the arena's own field for riders (`ride`: its x and z bounds and its edge). Among buildings it is first turned round them (groundplan.js steerOnGround),
        /// toward `aimAt` ([x, z]) for `aimCorner` where an aim is given (null: none).
        /// </summary>
        public static double SteerInside(World world, Horse horse, double heading, double? edge = null, double[] aimAt = null, string aimCorner = null)
        {
            double edgeAt = edge ?? Cfg(world).Mount.Edge;
            if (world.Arena.Terrain != null) heading = GroundPlanFns.SteerOnGround(world, horse, heading, aimAt, aimCorner);
            double[] ahead = ForwardOf(heading);
            double look = Js.Max(4, Math.Abs(horse.Speed) * 1.2);
            double x = horse.At[0] + ahead[0] * look;
            double z = horse.At[1] + ahead[2] * look;
            Arena arena = world.Arena;
            // (`world.arena.ride`: a mode's own field for riders, The Last Gate's before its wall: its bounds and its own edge.)
            ArenaRide ride = arena.Ride;
            if (ride != null) edgeAt = ride.Edge;
            double x0 = ride != null ? ride.X[0] : -arena.HalfX, x1 = ride != null ? ride.X[1] : arena.HalfX;
            double z0 = ride != null ? ride.Z[0] : -arena.HalfZ, z1 = ride != null ? ride.Z[1] : arena.HalfZ;
            if (x > x0 + edgeAt && x < x1 - edgeAt && z > z0 + edgeAt && z < z1 - edgeAt) return heading;
            return JsMath.Atan2((horse.At[1] - (z0 + z1) / 2) * 0.3, (x0 + x1) / 2 - horse.At[0]);
        }
    }
}
