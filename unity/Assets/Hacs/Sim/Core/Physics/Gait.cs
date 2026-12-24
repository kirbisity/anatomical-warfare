// src/physics/gait.js (slice C7.3a), whole: running and walking as a body does (WORLD.gait). No module state; the caches the source keeps
// on the fighter are the engine's (fighter.gaitBody, gaitHead, gaitAlong, gaitAccel, gaitRun, gaitRunShare, gaitSway, gaitList).
// physics.js limbShares (C7.2: Motors.LimbShares) reads the step's stamp, module state that is world.Engine's (ENGINE-DESIGN 1.3): what
// reaches it (runLegs, limpOf and their callers) takes the world, the rest the Config. pose.js restArmAngle (C6b.3) is reached through a
// placeholder (RootsFeetPlaceholders) until the lead joins that slice.
using System;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>
    /// A step's footwork (strideOf / walkStride, gait.js:162/:207): `seconds` the swing, `overlap` the share of it at which the next foot
    /// goes, `lead` the landing in swing times of travel, `threshold`, `lift`; a walk's also `rest` (the double support) and `walk`.
    /// Rest is null where the source's object has no `rest` key (a run's).
    /// </summary>
    public sealed class Stride
    {
        public double Seconds;
        public double Overlap;
        public double? Rest;
        public double Lead;
        public double Threshold;
        public double Lift;
        public bool Walk;
    }

    /// <summary>A man's strides of one updateFeet, made again for the next man's (StrideRoom.Begin at its head): none outlives it.</summary>
    internal sealed class StrideRoom
    {
        private readonly System.Collections.Generic.List<Stride> _made = new System.Collections.Generic.List<Stride>();
        private int _used;

        public void Begin() => _used = 0;

        public Stride Of(double seconds, double overlap, double? rest, double lead, double threshold, double lift, bool walk = false)
        {
            if (_used == _made.Count) _made.Add(new Stride());
            Stride stride = _made[_used++];
            stride.Seconds = seconds; stride.Overlap = overlap; stride.Rest = rest; stride.Lead = lead; stride.Threshold = threshold; stride.Lift = lift; stride.Walk = walk;
            return stride;
        }
    }

    /// <summary>cornering's answer (gait.js:270): `tan`, the most sideways push over his weight, and `accel`, that push in m/s².</summary>
    public struct Cornering
    {
        public double Tan;
        public double Accel;
    }

    /// <summary>limpOf's answer (gait.js:316): shares of the step's seconds and of its length.</summary>
    public struct Limp
    {
        public double Seconds;
        public double Length;
    }

    /// <summary>gaitArm's answer (gait.js:368).</summary>
    public sealed class GaitArm
    {
        public double Flex;
        public double Elbow;
        public double Abduct;
        public double Forward;
    }

    /// <summary>gaitPose's answer (gait.js:438). Head is the fighter's own gaitHead.offset (headToss's answer), not a copy.</summary>
    public sealed class GaitPose
    {
        public double RunShare;
        public double Width;
        public double Dip;
        public double Sway;
        public double HipRoll;
        public double HipYaw;
        public double Twist;
        public double[] Head;
    }

    public static partial class GaitFns
    {
        // gait.js:42 REFERENCE_LEG: ReferenceLeg, generated (Tools~/gen-physicsconsts.mjs, Physics/PhysicsConsts.g.cs).

        private static double N(double? x) => x ?? double.NaN;

        /// <summary>
        /// gaitBody(body): what his body gives a run, fresh and sound: power (1 a fit young man), quickness, legLength, top speed (m/s), start
        /// and stop (m/s²), runShare. The cache's own fields (body, footKey, accelKey) are left for gaitOf.
        /// </summary>
        public static GaitBody GaitBodyOf(Config config, BodyModel body)
        {
            CfgWorldGait spec = config.World.Gait;
            double[] force = body.MuscleForce ?? body.MotorForce;
            double sum = 0;
            for (int i = 0; i < body.Masses.Length; i += 1) sum = sum + body.Masses[i];
            double weight = sum * config.World.Gravity;
            double legForce = (force[P.Pelvis] * 0.5 + force[P.LKnee] + force[P.LFoot] * 0.5) / weight;
            double shortening = Js.Min(body.TopSpeed[P.LFoot], body.TopSpeed[P.RFoot]);
            double power = (legForce / spec.ForceRef) * (shortening / spec.SpeedRef);
            double legLength = body.Lengths.Thigh + body.Lengths.Shank;
            GearTraits gear = body.Gear;
            double foot = gear != null ? gear.Foot : 1;
            double accel = gear != null ? gear.Accel : 1;
            return new GaitBody
            {
                Power = power,
                Quickness = shortening / spec.SpeedRef,
                LegLength = legLength,
                Top = spec.Top * power * JsMath.Sqrt(legLength / ReferenceLeg) * foot,
                Accel = spec.Accel * config.World.Gravity * power * accel,
                Brake = spec.Brake * config.World.Gravity * power * accel,
                RunShare = Js.Max(spec.RunShare.Least, Js.Min(spec.RunShare.Most, spec.RunShare.Base + spec.RunShare.Aerobic * N(body.Aerobic))),
            };
        }

        /// <summary>gaitOf(fighter): his body's gait, cached on the fighter, worked out again for a new body or when his kit's foot or accel changes.</summary>
        public static GaitBody GaitOf(Config config, Fighter fighter)
        {
            GaitBody cache = fighter.GaitBody;
            GearTraits gear = fighter.Body.Gear;
            double footKey = gear != null ? gear.Foot : double.NaN, accelKey = gear != null ? gear.Accel : double.NaN;
            if (cache == null || cache.Body != fighter.Body || cache.FootKey != footKey || cache.AccelKey != accelKey)
            {
                cache = GaitBodyOf(config, fighter.Body);
                cache.Body = fighter.Body;
                cache.FootKey = footKey;
                cache.AccelKey = accelKey;
                fighter.GaitBody = cache;
            }
            return cache;
        }

        /// <summary>footworkQuickness(fighter): how quick his feet are in the fight's footwork, a share of WORLD.footSpeed.</summary>
        public static double FootworkQuickness(Config config, Fighter fighter)
        {
            double share = config.World.FootQuickness;
            return 1 - share + (share * GaitOf(config, fighter).Quickness) / config.World.QuicknessTypical;
        }

        /// <summary>runLegs(fighter): how sound and fresh his legs are for a run (0..1): the weaker leg's share.</summary>
        public static double RunLegs(World world, Fighter fighter)
        {
            Shares shares = Motors.LimbShares(world, fighter);
            return Js.Min(shares.Leg.L, shares.Leg.R);
        }

        /// <summary>runSpeed(fighter, sprint): the speed (m/s) of his run at full pace, flat out or a run.</summary>
        public static double RunSpeed(World world, Fighter fighter, bool sprint)
        {
            Config config = world.Tables.Config;
            GaitBody gait = GaitOf(config, fighter);
            double legs = RunLegs(world, fighter);
            return gait.Top * (sprint ? 1 : gait.RunShare) * (config.World.Gait.LegFloor + (1 - config.World.Gait.LegFloor) * legs);
        }

        /// <summary>jogSpeed(fighter): the speed (m/s) a man goes from a walk into a run, no faster than his own run.</summary>
        public static double JogSpeed(World world, Fighter fighter)
        {
            Config config = world.Tables.Config;
            GaitBody gait = GaitOf(config, fighter);
            return Js.Min(JsMath.Sqrt(config.World.Gait.WalkRun * config.World.Gravity * gait.LegLength), RunSpeed(world, fighter, false));
        }

        /// <summary>hipHeightOf(fighter): his hip's height standing (m).</summary>
        public static double HipHeightOf(Config config, Fighter fighter) => GaitOf(config, fighter).LegLength + fighter.Body.Lengths.Ankle;

        /// <summary>walkRunSpeed(fighter): the speed (m/s) at which his legs go from a walk into a run.</summary>
        public static double WalkRunSpeed(Config config, Fighter fighter) => JsMath.Sqrt(config.World.Gait.WalkRun * config.World.Gravity * GaitOf(config, fighter).LegLength);

        /// <summary>gaitKind(fighter, pace): whether his legs are running at `pace`, kept on the fighter (`gaitRun`) with a band each way.</summary>
        public static bool GaitKind(Config config, Fighter fighter, double pace)
        {
            double speed = Js.Max(pace, fighter.GaitWanted ?? 0);
            double at = WalkRunSpeed(config, fighter);
            double band = config.World.Gait.SwitchBand;
            if (speed > at * (1 + band)) fighter.GaitRun = true;
            else if (speed < at * (1 - band)) fighter.GaitRun = false;
            else fighter.GaitRun = fighter.GaitRun == true;
            return fighter.GaitRun.Value;
        }

        /// <summary>walkAbility(fighter): his walking ability (0..1).</summary>
        private static double WalkAbility(World world, Fighter fighter)
        {
            Config config = world.Tables.Config;
            double legs = config.World.Gait.LegFloor + (1 - config.World.Gait.LegFloor) * RunLegs(world, fighter);
            return Js.Max(config.World.Gait.LeastPower, Js.Min(1, GaitOf(config, fighter).Power * legs));
        }

        /// <summary>preferredWalk(fighter): his own easy walk (m/s), never faster than his fastest walk.</summary>
        public static double PreferredWalk(World world, Fighter fighter)
        {
            Config config = world.Tables.Config;
            CfgWorldGaitWalk spec = config.World.Gait.Walk;
            GearTraits gear = fighter.Body.Gear;
            double easy = JsMath.Sqrt(spec.Preferred * config.World.Gravity * HipHeightOf(config, fighter)) * JsMath.Pow(WalkAbility(world, fighter), spec.Ability) * Js.Min(1, gear != null ? gear.Foot : 1);
            return Js.Min(easy, JogSpeed(world, fighter));
        }

        /// <summary>brakeAhead(fighter): how far (m) a braking man's foot lands further ahead of his hips.</summary>
        private static double BrakeAhead(Config config, Fighter fighter)
        {
            double braking = Js.Max(0, -(fighter.GaitAccel ?? 0));
            return config.World.Gait.BrakeReach * HipHeightOf(config, fighter) * Js.Min(1, braking / config.World.Gravity);
        }

        /// <summary>walkStride(fighter, speed): the footwork of his walk at `speed` m/s, with `rest` (the double support).</summary>
        public static Stride WalkStride(World world, Fighter fighter, double speed)
        {
            Config config = world.Tables.Config;
            CfgWorldGaitWalk spec = config.World.Gait.Walk;
            double L = GaitOf(config, fighter).LegLength;
            double h = HipHeightOf(config, fighter);
            double v = Js.Max(spec.Slowest, speed);
            double froude = (v * v) / (config.World.Gravity * h);
            double ability = WalkAbility(world, fighter);
            double step = Js.Min(spec.StepMost * L, spec.Step * h * JsMath.Pow(froude, spec.StepExp) * JsMath.Pow(ability, spec.StepPower));
            double period = step / v;
            double duty = Js.Max(0.52, Js.Min(0.8, spec.Duty - spec.DutyPerFroude * froude + spec.Careful * (1 - ability)));
            double seconds = 2 * period * (1 - duty);
            double ahead = spec.Land * step + BrakeAhead(config, fighter);
            double tired = 1 - Js.Max(0, Js.Min(1, fighter.Stamina));
            return world.Engine.Physics.Strides.Of(seconds, 1, (2 * duty - 1) * period, 1 + ahead / (seconds * v), spec.Threshold,
                (spec.Lift + spec.LiftPerFroude * froude) * L * (1 - config.World.Gait.TiredLift * tired), true);
        }

        /// <summary>walkChange(fighter, speed, wanted, dt): the most a chosen walk's speed changes this step (m/s).</summary>
        public static double WalkChange(World world, Fighter fighter, double speed, double wanted, double dt) =>
            Js.Min(RunChange(world, fighter, speed, wanted, dt), world.Tables.Config.World.Gait.Walk.Accel * world.Tables.Config.World.Gravity * dt);

        /// <summary>runChange(fighter, speed, wanted, dt): the most the stance's speed may change this step (m/s), running.</summary>
        public static double RunChange(World world, Fighter fighter, double speed, double wanted, double dt)
        {
            Config config = world.Tables.Config;
            GaitBody gait = GaitOf(config, fighter);
            double legs = config.World.Gait.LegFloor + (1 - config.World.Gait.LegFloor) * RunLegs(world, fighter);
            if (wanted <= speed) return gait.Brake * legs * dt;
            double top = Js.Max(1e-3, gait.Top * legs);
            return gait.Accel * legs * Js.Max(config.World.Gait.Least, 1 - speed / top) * dt;
        }

        /// <summary>strideOf(fighter, speed): the footwork of his run at `speed` m/s (a walk's under the walk-run switch).</summary>
        public static Stride StrideOf(World world, Fighter fighter, double speed)
        {
            Config config = world.Tables.Config;
            if (!GaitKind(config, fighter, speed)) return WalkStride(world, fighter, speed);
            CfgWorldGait spec = config.World.Gait;
            GaitBody gait = GaitOf(config, fighter);
            double L = gait.LegLength;
            double v = Js.Max(spec.Slowest, speed);
            double period = 1 / (spec.Rate + spec.RatePerSpeed * v);
            double ahead = (spec.Land + spec.LandPerSpeed * v) * L + BrakeAhead(config, fighter);
            // (Math.min of three: left to right, NaN-propagating.)
            double contact = Js.Min(Js.Min(period * spec.MostContact, (spec.Contact * L) / v / JsMath.Pow(Js.Min(1, Js.Max(spec.LeastPower, gait.Power)), spec.PowerContact)), (ahead + PushOff(config, fighter)) / v);
            double seconds = Js.Max(period * 1.02, 2 * period - contact);
            double tired = 1 - Js.Max(0, Js.Min(1, fighter.Stamina));
            return world.Engine.Physics.Strides.Of(seconds, period / seconds, null, 1 + ahead / (seconds * v), spec.Threshold,
                Js.Min(spec.LiftMost, spec.Lift + spec.LiftPerSpeed * v) * L * (1 - spec.TiredLift * tired) * Js.Min(1, JsMath.Sqrt(Js.Max(spec.LeastPower, gait.Power))));
        }

        /// <summary>pushOff(fighter): how far behind his hips (m) a runner's foot can still be on the floor.</summary>
        public static double PushOff(Config config, Fighter fighter)
        {
            CfgWorldRunMode run = config.World.RunMode;
            double L = GaitOf(config, fighter).LegLength;
            double H = N(fighter.Body.HeightM);
            double reach = run.Heel.Reach * L;
            double drop = L - (run.Dip + run.Bob / 2) * H - run.Heel.Most * H;
            return JsMath.Sqrt(Js.Max(0, reach * reach - drop * drop));
        }

        /// <summary>runLean(fighter, dt): the trunk's lean in his run (rad, forward), keeping his smoothed acceleration (`gaitAlong`, `gaitAccel`).</summary>
        public static double RunLean(Config config, Fighter fighter, double dt)
        {
            CfgWorldGait spec = config.World.Gait;
            double speed = JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]);
            double forward0 = JsMath.Cos(fighter.Yaw), forward1 = -JsMath.Sin(fighter.Yaw);
            double along = fighter.RootVelocity[0] * forward0 + fighter.RootVelocity[1] * forward1;
            double was = fighter.GaitAlong ?? along;
            double accel = dt > 0 ? (along - was) / dt : 0;
            fighter.GaitAlong = along;
            fighter.GaitAccel = (fighter.GaitAccel ?? 0) + (accel - (fighter.GaitAccel ?? 0)) * (1 - JsMath.Exp(-dt / spec.AccelSmooth));
            double tired = 1 - Js.Max(0, Js.Min(1, fighter.Stamina));
            double running = fighter.GaitRunShare ?? 1;
            double lean = spec.Lean * running + spec.LeanPerSpeed * speed + spec.AccelLean * JsMath.Atan2(fighter.GaitAccel.Value, config.World.Gravity) + spec.TiredLean * tired * running;
            return Js.Max(spec.LeanMost[0], Js.Min(spec.LeanMost[1], lean));
        }

        /// <summary>cornering(fighter): what he can give a turn at a run: `tan` and `accel`.</summary>
        public static Cornering CorneringOf(World world, Fighter fighter)
        {
            Config config = world.Tables.Config;
            CfgWorldGaitCorner spec = config.World.Gait.Corner;
            double legs = config.World.Gait.LegFloor + (1 - config.World.Gait.LegFloor) * RunLegs(world, fighter);
            GearTraits gear = fighter.Body.Gear;
            double floor = spec.Grip * Js.Min(1, gear != null ? gear.Balance : 1);
            double tan = Js.Max(0, Js.Min(floor, spec.Legs * GaitOf(config, fighter).Power * legs));
            return new Cornering { Tan = tan, Accel = tan * config.World.Gravity };
        }

        /// <summary>turnRateMost(fighter, speed): the fastest his heading may turn (rad/s) at `speed` m/s.</summary>
        public static double TurnRateMost(World world, Fighter fighter, double speed) => CorneringOf(world, fighter).Accel / Js.Max(1, speed);

        /// <summary>bankOf(fighter, speed, turn, track = 0): the lean (rad, positive to his left) that carries a turn.</summary>
        public static double BankOf(World world, Fighter fighter, double speed, double turn, double track = 0)
        {
            Config config = world.Tables.Config;
            double height = HipHeightOf(config, fighter);
            double wanted = Js.Max(0, (speed * Math.Abs(turn)) / config.World.Gravity - track / height);
            return -Js.Sign(turn) * JsMath.Atan(Js.Min(wanted, CorneringOf(world, fighter).Tan));
        }

        /// <summary>cornerPace(fighter, angle, room = WORLD.gait.corner.room): the pace (m/s) at which a runner can take `angle` rad in `room` m.</summary>
        public static double CornerPace(World world, Fighter fighter, double angle, double? room = null)
        {
            double r = room ?? world.Tables.Config.World.Gait.Corner.Room;
            if (angle < 1e-3) return double.PositiveInfinity;
            return JsMath.Sqrt((CorneringOf(world, fighter).Accel * r) / angle);
        }

        /// <summary>cornerShare(fighter, lateral): the share (0..1) of the grip a sideways acceleration has left the forward push.</summary>
        public static double CornerShare(World world, Fighter fighter, double lateral)
        {
            double used = Js.Min(1, Math.Abs(lateral) / Js.Max(1e-6, CorneringOf(world, fighter).Accel));
            return JsMath.Sqrt(1 - used * used);
        }

        /// <summary>limpOf(fighter, swinging): a hurt leg in the run: shares of the step's seconds and of its length.</summary>
        public static Limp LimpOf(World world, Fighter fighter, string swinging)
        {
            Config config = world.Tables.Config;
            Shares shares = Motors.LimbShares(world, fighter);
            double stance = swinging == "l" ? shares.Leg.R : shares.Leg.L;
            double other = swinging == "l" ? shares.Leg.L : shares.Leg.R;
            double shortBy = Js.Max(0, Js.Min(1, other - stance));
            return new Limp { Seconds = 1 - config.World.Gait.Limp.Seconds * shortBy, Length = 1 - config.World.Gait.Limp.Length * shortBy };
        }

        /// <summary>legsNow's answer for one leg (gait.js:328): the foot fore and aft of his hips (m), down, the thigh's angle (rad).</summary>
        private struct LegNow
        {
            public double Ahead;
            public bool Down;
            public double Thigh;
        }

        private static double Along(double[] x, double forward0, double forward1, int index, int from) =>
            (x[index * 3] - x[from * 3]) * forward0 + (x[index * 3 + 2] - x[from * 3 + 2]) * forward1;

        /// <summary>legsNow(fighter), one side: where the foot is fore and aft of his hips, whether it is down, the thigh's angle from hanging.</summary>
        private static LegNow LegNowOf(Fighter fighter, string side, double forward0, double forward1)
        {
            double[] x = fighter.X;
            bool left = side == "l";
            int hip = left ? P.LHip : P.RHip;
            int knee = left ? P.LKnee : P.RKnee;
            int foot = left ? P.LFoot : P.RFoot;
            Foot own = fighter.Feet == null ? null : left ? fighter.Feet.L : fighter.Feet.R;
            return new LegNow
            {
                Ahead = Along(x, forward0, forward1, foot, P.Pelvis),
                Down = own != null && own.Step == null && own.Lifted != true,
                Thigh = JsMath.Atan2(Along(x, forward0, forward1, knee, hip), Js.Max(1e-3, x[hip * 3 + 1] - x[knee * 3 + 1])),
            };
        }

        /// <summary>halfTrack(fighter, runShare): half his track (m), narrower running.</summary>
        public static double HalfTrack(Config config, Fighter fighter, double runShare)
        {
            CfgWorldGaitPoseTrack spec = config.World.Gait.Pose.Track;
            BodyModel body = fighter.Body;
            double thigh = body.Segments != null && body.Segments.TryGetValue("lThigh", out Segment segment) && segment != null ? segment.SkinRadius : 0.07;
            return Js.Max(spec.Hip * body.Lengths.HipSpan / 2, spec.Thigh * thigh) * (1 - spec.Run * runShare);
        }

        /// <summary>armInertia(body): how strongly his arms must answer his legs.</summary>
        private static double ArmInertia(Config config, BodyModel body)
        {
            CfgWorldGaitPoseArms spec = config.World.Gait.Pose.Arms;
            double leg = (body.LimbKg != null ? body.LimbKg.LLeg : 1) * JsMath.Pow(body.Lengths.Thigh + body.Lengths.Shank, 2);
            double arm = (body.LimbKg != null ? body.LimbKg.LArm : 0.35) * JsMath.Pow(body.Lengths.UpperArm + body.Lengths.ForearmToFist, 2);
            return Js.Max(spec.InertiaRange[0], Js.Min(spec.InertiaRange[1], JsMath.Sqrt(leg / arm / spec.InertiaRef)));
        }

        /// <summary>gaitArm(fighter, side, runShare): a free arm in the walk or the run.</summary>
        public static GaitArm GaitArmOf(Tables t, Fighter fighter, string side, double runShare)
        {
            Config config = t.Config;
            CfgWorldGaitPoseArms spec = config.World.Gait.Pose.Arms;
            CfgWorldRunModeArms run = config.World.RunMode.Arms;
            double forward0 = JsMath.Cos(fighter.Yaw), forward1 = -JsMath.Sin(fighter.Yaw);
            // (legsNow works out both legs; only the opposite thigh is read. Both are worked out here as in the source.)
            LegNow l = LegNowOf(fighter, "l", forward0, forward1);
            LegNow r = LegNowOf(fighter, "r", forward0, forward1);
            double opposite = side == "l" ? r.Thigh : l.Thigh;
            double speed = JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]);
            double froude = Js.Min(config.World.Gait.WalkRun, (speed * speed) / (config.World.Gravity * HipHeightOf(config, fighter)));
            double share = spec.Walk + (spec.Run - spec.Walk) * runShare;
            double swing = Js.Max(-run.Most, Js.Min(run.Most, share * ArmInertia(config, fighter.Body) * opposite));
            double forward = Js.Max(-1, Js.Min(1, swing / Js.Max(0.2, run.Most)));
            double walkElbow = spec.WalkElbow + spec.WalkElbowFroude * froude + spec.WalkElbowSwing * Js.Max(0, forward);
            double runElbow = run.Elbow + run.ElbowSwing * forward;
            return new GaitArm
            {
                Flex = run.Centre * runShare + swing,
                Elbow = walkElbow + (runElbow - walkElbow) * runShare,
                Abduct = Js.Max(run.Abduct, RootsFeetPlaceholders.RestArmAngle(t, fighter.Body)),
                Forward = forward,
            };
        }

        /// <summary>headToss(fighter, dt): the head on his neck, a mass on a damped spring shaken by his hips' acceleration. The offset (m, local).</summary>
        public static double[] HeadToss(Config config, Fighter fighter, double dt)
        {
            CfgWorldGaitPoseHead spec = config.World.Gait.Pose.Head;
            BodyModel body = fighter.Body;
            double[] x = fighter.X;
            double at0 = x[P.Pelvis * 3], at1 = x[P.Pelvis * 3 + 1], at2 = x[P.Pelvis * 3 + 2];
            GaitHead state = fighter.GaitHead ?? (fighter.GaitHead = new GaitHead { Was = new[] { at0, at1, at2 }, Velocity = new double[] { 0, 0, 0 }, Accel = new double[] { 0, 0, 0 }, Offset = new double[] { 0, 0, 0 }, Rate = new double[] { 0, 0, 0 } });
            if (dt <= 0) return state.Offset;
            // (The spring's own arrays, written over: `was` and `velocity` made anew in the source.)
            double ease = 1 - JsMath.Exp(-dt / spec.Smooth);
            for (int axis = 0; axis < 3; axis += 1)
            {
                double at = axis == 0 ? at0 : axis == 1 ? at1 : at2;
                double velocity = (at - state.Was[axis]) / dt;
                double raw = (velocity - state.Velocity[axis]) / dt;
                state.Was[axis] = at;
                state.Velocity[axis] = velocity;
                state.Accel[axis] += (raw - state.Accel[axis]) * ease;
            }
            // (Into his own frame: forward, up, to his left.)
            double cos = JsMath.Cos(fighter.Yaw);
            double sin = JsMath.Sin(fighter.Yaw);
            double local0 = state.Accel[0] * cos - state.Accel[2] * sin, local1 = state.Accel[1], local2 = state.Accel[0] * sin + state.Accel[2] * cos;
            double force = (body.MuscleForce ?? body.MotorForce)[P.Neck];
            double omega = 2 * Math.PI * spec.Hz * JsMath.Sqrt(Js.Max(0.1, force / Js.Max(1, body.HeadMass ?? 5) / spec.NeckRef));
            double most = spec.Most * N(body.HeightM);
            // (Integrated in small steps: the spring is stiff for a step of the world's.)
            double steps = Js.Max(1, Math.Ceiling((dt * omega) / 0.3));
            double h = dt / steps;
            for (int k = 0; k < steps; k += 1)
            {
                for (int axis = 0; axis < 3; axis += 1)
                {
                    double local = axis == 0 ? local0 : axis == 1 ? local1 : local2;
                    double accel = -local - omega * omega * state.Offset[axis] - 2 * spec.Damping * omega * state.Rate[axis];
                    state.Rate[axis] += accel * h;
                    state.Offset[axis] = Js.Max(-most, Js.Min(most, state.Offset[axis] + state.Rate[axis] * h));
                }
            }
            return state.Offset;
        }

        /// <summary>stillHead(fighter): the head's spring at rest again.</summary>
        public static void StillHead(Fighter fighter)
        {
            fighter.GaitHead = null;
            fighter.JsSetUndefined("gaitHead"); // gait.js:428 `fighter.gaitHead = undefined`
        }

        /// <summary>gaitPose(fighter, dt): the body over the legs in the walk and the run (WORLD.gait.pose).</summary>
        public static GaitPose GaitPoseOf(Config config, Fighter fighter, double dt)
        {
            CfgWorldGaitPose spec = config.World.Gait.Pose;
            BodyModel body = fighter.Body;
            double H = N(body.HeightM);
            double L = GaitOf(config, fighter).LegLength;
            double speed = JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]);
            double running = GaitKind(config, fighter, speed) ? 1 : 0;
            double was = fighter.GaitRunShare ?? running;
            double runShare = was + (running - was) * (1 - JsMath.Exp(-dt / config.World.Gait.Blend));
            fighter.GaitRunShare = runShare;
            double forward0 = JsMath.Cos(fighter.Yaw), forward1 = -JsMath.Sin(fighter.Yaw);
            LegNow l = LegNowOf(fighter, "l", forward0, forward1);
            LegNow r = LegNowOf(fighter, "r", forward0, forward1);
            double track = HalfTrack(config, fighter, runShare);
            // The walk's vault: the hips as high as a straight leg to the foot planted ahead of them lets them be.
            double reach = spec.Reach * L;
            double vault = 0;
            for (int s = 0; s < 2; s += 1)
            {
                LegNow leg = s == 0 ? l : r;
                if (!leg.Down || leg.Ahead <= 0) continue;
                double flat = Js.Min(reach * 0.95, JsMath.Hypot(leg.Ahead, track));
                vault = Js.Max(vault, reach - JsMath.Sqrt(reach * reach - flat * flat) - (reach - JsMath.Sqrt(reach * reach - track * track)));
            }
            // The run's bob: up as the feet part (the flight), down as they pass.
            double spread = Js.Min(1, Math.Abs(l.Ahead - r.Ahead) / (0.5 * H));
            double braking = Js.Min(1, Js.Max(0, -(fighter.GaitAccel ?? 0)) / config.World.Gravity);
            double dip = ((1 - runShare) * (spec.Vault * vault)) / H + runShare * (config.World.RunMode.Dip + config.World.RunMode.Bob * (1 - spread)) + config.World.Gait.BrakeDip * braking;
            // On one foot, out over it: the side it is on (+1 his left), settling as an inverted pendulum.
            double support = l.Down && !r.Down ? 1 : r.Down && !l.Down ? -1 : 0;
            double swayTime = JsMath.Sqrt(HipHeightOf(config, fighter) / config.World.Gravity) * spec.SwayTime;
            double swayWanted = support * track * spec.Sway * (1 - spec.RunSway * runShare);
            double hipForce = (body.MuscleForce ?? body.MotorForce)[P.LHip] / (N(body.MassKg) * config.World.Gravity);
            double listWanted = -support * Js.Min(spec.ListMost, (spec.List * spec.ListRef) / Js.Max(0.5, hipForce)) * (1 - runShare * 0.5);
            double ease = 1 - JsMath.Exp(-dt / Js.Max(1e-3, swayTime));
            fighter.GaitSway = (fighter.GaitSway ?? 0) + (swayWanted - (fighter.GaitSway ?? 0)) * ease;
            fighter.GaitList = (fighter.GaitList ?? 0) + (listWanted - (fighter.GaitList ?? 0)) * ease;
            // The pelvis turns with the legs, the forward leg's hip forward; the shoulders the other way.
            double apart = (l.Ahead - r.Ahead) / L;
            double hipYaw = Js.Max(-spec.PelvisMost, Js.Min(spec.PelvisMost, spec.Pelvis * apart));
            return new GaitPose
            {
                RunShare = runShare,
                Width = track / (0.0675 * H),
                Dip = dip,
                Sway = fighter.GaitSway.Value,
                HipRoll = fighter.GaitList.Value,
                HipYaw = hipYaw,
                Twist = -spec.Thorax * hipYaw,
                Head = HeadToss(config, fighter, dt),
            };
        }
    }
}
