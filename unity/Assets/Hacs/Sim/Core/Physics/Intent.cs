// Slice C7.3b (intent): src/physics.js:3306-3687, each man's intent every step (updateIntent, the Prelude's intent stage): the guard's stance
// and life, the run's pose and its turn, the horse's gait, the wobble and the daze, the stroke under way (its kinetic chain, its lunge, the
// arts' coil and measure, the couched point, the burst, the second blade), then the defence, the arms, the weapon and every pose a state asks
// for, and the muscles' targets (desiredPose). And easeRunPose (physics.js:1477-1503, with walksFree and brakesFromGait), which every path
// through updateIntent reaches first. The intent is a fresh object each step: its JS key order is logged as the source adds keys (E4b).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class IntentFns
    {
        // ---- the run pose's share (physics.js:1477-1503) --------------------------------------------------------------------------------------

        /// <summary>
        /// physics.js:1477 easeRunPose(fighter, dt): `fighter.runPose`, the share of the run's pose, eased toward 1 while he runs free (or walks
        /// free, or a gait's speed still carries him) and toward 0 otherwise; 0 (and nothing written) while he neither runs nor has any.
        /// (Unity's own: a man running with a weapon in his hand has the pose only as far as he really goes at a run, <see cref="RunPace"/>.)
        /// </summary>
        public static double EaseRunPose(World world, Fighter fighter, double dt)
        {
            CfgWorld w = Cw(world);
            bool running = fighter.RunMode == true || (fighter.Running == true && fighter.Rush == null && fighter.Move > 0.3 && (fighter.NearestFoe ?? double.PositiveInfinity) > w.RunCarry.GuardFrom) || WalksFree(world, fighter) || BrakesFromGait(world, fighter);
            double share = running ? RunPace(world, fighter) : 0;
            if (!running && !JsValueRead.Truthy(fighter.RunPose)) return 0;
            bool free = running && fighter.Punch == null && fighter.Defence == null && fighter.Clinch == null && fighter.Pin == null && fighter.Pickup == null && fighter.Crawling != true && fighter.Mount == null && fighter.State == FighterStates.Up;
            double rate = Js.Min(1, w.RunMode.Ease * dt);
            double next = (fighter.RunPose ?? 0) + ((free ? share : 0) - (fighter.RunPose ?? 0)) * rate;
            fighter.RunPose = next < 0.01 ? 0 : next;
            fighter.JsSet("runPose");
            return fighter.RunPose.Value;
        }

        /// <summary>
        /// How far a man running with a weapon in his hand is really at a run, by the speed he makes over the ground, whatever he was told to do: 0 at his own easy walk or slower (held by
        /// a press, or going aside or back, or with a foe near: his guard is up), 1 at the speed his legs go from a walk into a run (gait.js), between them between. 1 for empty hands, and for
        /// one walking forward with no enemy near, whose carry is the walk's, told to run or not.
        /// </summary>
        public static double RunPace(World world, Fighter fighter)
        {
            if (fighter.Weapon == null || !fighter.Weapon.Held || fighter.Running != true && fighter.RunMode != true && fighter.GaitCarry != true) return 1;
            // (Unity's own, the motion lane: told to run or not. A man told to run whom mud or a slope holds to a walk walks, while no foe is near: he took his guard and waded in it.)
            if ((TEMP_OldWalk ? fighter.Running != true && fighter.RunMode != true : true) && WalksFree(world, fighter)) return 1;
            double[] velocity = fighter.RootVelocity;
            double speed = velocity == null ? 0 : JsMath.Hypot(velocity[0], velocity[1]), full = GaitFns.WalkRunSpeed(world.Tables.Config, fighter);
            if (speed >= full) return 1;
            double walk = GaitFns.PreferredWalk(world, fighter);
            return speed <= walk ? 0 : (speed - walk) / (full - walk);
        }

        /// <summary>physics.js:1492 walksFree(fighter): walking forward where no enemy is near, on his feet with nothing else to do.</summary>
        private static bool WalksFree(World world, Fighter fighter)
        {
            CfgWorld w = Cw(world);
            // (Unity's own: his feet tell it, not what is asked of them. A man kept in his place in a rank is asked forward and aside at once, and goes forward: `along > 0.85 * speed`.)
            if (fighter.Rush != null || fighter.Crawling == true || fighter.Mount != null || fighter.State != FighterStates.Up) return false;
            if (TEMP_OldWalk && JsValueRead.Truthy(fighter.Strafe)) return false;
            double speed = JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]);
            double along = fighter.RootVelocity[0] * JsMath.Cos(fighter.Yaw) - fighter.RootVelocity[1] * JsMath.Sin(fighter.Yaw);
            bool moving = along > w.Gait.Walk.Slowest * w.RunCarry.WalkFrom && along > 0.85 * speed && fighter.Move > 0;
            return moving && (fighter.Walking == true || (fighter.NearestFoe ?? double.PositiveInfinity) > w.RunCarry.RelaxFrom);
        }

        /// <summary>physics.js:1500 brakesFromGait(fighter): still carried by a walk's or a run's speed, his legs braking it.</summary>
        private static bool BrakesFromGait(World world, Fighter fighter)
        {
            CfgWorld w = Cw(world);
            if (!JsValueRead.Truthy(fighter.RunPose) || fighter.GaitCarry != true || fighter.Rush != null || fighter.State != FighterStates.Up) return false;
            return JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]) > w.Gait.Walk.Slowest * w.RunCarry.WalkFrom;
        }

        // ---- standing at ease (Unity's own) ------------------------------------------------------------------------------------------------------

        /// <summary>
        /// No foe nearer than the first (m), a man begins to stand easier than his guard, and at the second he stands as one who waits; how fast (1/s) he settles, and how fast he is
        /// on his guard again; how split his feet are then, of his guard's.
        /// </summary>
        // (TEMP, for telling the lane's changes apart on the second PC; they go with its last commit.)
        internal static readonly bool TEMP_OldWalk = System.Environment.GetEnvironmentVariable("HACS_OLDWALK") == "1", TEMP_OldEase = System.Environment.GetEnvironmentVariable("HACS_OLDEASE") == "1",
            TEMP_OldStand = System.Environment.GetEnvironmentVariable("HACS_OLDSTAND") == "1";
        private const double RestFrom = 10, RestFull = 15, Settles = 1.5, Wakes = 4, RestStagger = 0.25;

        /// <summary>
        /// <see cref="Fighter.Rest"/> eased on by a step: he stands upright, his feet under him and his weapon at his side (WeaponIntentFns), while no foe is near.
        /// Told by what his guard goes by (RunCarry), so whatever keeps that up keeps this off. Standing or stepping: a man who shifts in his rank, steps aside or back or
        /// comes up at less than a walk with no foe near does it upright (the motion lane: he took his guard for every step, and a host dressing its ranks crouched).
        /// </summary>
        /// <summary>How fast a man at ease who has stopped settles on one leg (per second).</summary>
        private const double LegSettles = 0.5;

        private static double EaseRest(World world, Fighter fighter, double dt)
        {
            double clear = fighter.ClearFor, want = clear > RestFrom ? Js.Min(1, (clear - RestFrom) / (RestFull - RestFrom)) : 0;
            if (want > 0 && (fighter.RunPose > 0 || fighter.Brace != null || fighter.Rally != null && fighter.Punch == null || fighter.Climbing != null || !string.IsNullOrEmpty(fighter.ShieldPose)
                || TEMP_OldEase && (fighter.Move != 0 || JsValueRead.Truthy(fighter.Strafe) || JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]) > 0.3))) want = 0;
            double next = fighter.Rest + (want - fighter.Rest) * Js.Min(1, (want > fighter.Rest ? Settles : Wakes) * dt);
            // On one leg only the man who is going nowhere: one told on (a step asked, a run asked) and held, as the rear ranks of a stalled charge, waits on both feet.
            bool stays = want > 0 && fighter.Move == 0 && !JsValueRead.Truthy(fighter.Strafe) && fighter.Running != true && JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]) < 0.3;
            double leg = fighter.RestsLeg + ((stays ? 1 : 0) - fighter.RestsLeg) * Js.Min(1, (stays ? LegSettles : Wakes) * dt);
            fighter.RestsLeg = leg < 0.01 && !stays ? 0 : leg;
            return fighter.Rest = next < 0.01 && want == 0 ? 0 : next;
        }

        /// <summary>As <see cref="RestFrom"/> and those after it, for a long weapon at a run.</summary>
        private const double SlopeFrom = 12, SlopeFull = 18, SlopeSettles = 3, SlopeWakes = 6;

        /// <summary>
        /// <see cref="Fighter.Slopes"/> eased on by a step: running with no foe near he has a long weapon sloped in the one hand and pumps the other arm; as a foe nears he takes it in both and
        /// levels it, sooner than a man at ease wakes, for two who run at each other close at 8 m/s.
        /// </summary>
        private static void EaseSlope(World world, Fighter fighter, double dt)
        {
            bool runs = fighter.RunPose > 0 && fighter.Running == true && !fighter.MarchesAtEase && fighter.Punch == null && fighter.Defence == null && fighter.Mount == null
                && fighter.Weapon?.Held == true && WeaponIntentFns.InOneHandAtARun(world.Tables, fighter.Weapon);
            double want = 0;
            if (runs)
            {
                // (Fighter.NearestFoe tells only of one a few metres off: too late for a man at a run)
                Fighter foe = RiderReach.NearestFoe(world, fighter);
                double off = foe == null ? double.PositiveInfinity : JsMath.Hypot(foe.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], foe.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]);
                want = Js.Max(0, Js.Min(1, (off - SlopeFrom) / (SlopeFull - SlopeFrom)));
            }
            double next = fighter.Slopes + (want - fighter.Slopes) * Js.Min(1, (want > fighter.Slopes ? SlopeSettles : SlopeWakes) * dt);
            fighter.Slopes = next < 0.01 && want == 0 ? 0 : next;
        }

        // ---- stances as the intent holds them (the census' Stance) ---------------------------------------------------------------------------

        /// <summary>
        /// stancefit.js fitStance(style.stance, fighter.body, fighter.stamina): the style's own stance where he holds all of it (STYLES' object
        /// itself: gen-moves reads it into the census Stance, engine-review RULING-6), else a copy fitted to his body and breath.
        /// </summary>
        private static Stance FitStance(World world, Stance stance, Fighter fighter) =>
            StanceFitFns.FitStance(StanceFit(world), stance, fighter.Body, fighter.Stamina, fighter.Room);

        // ---- the turn of a run (physics.js:3306-3348) -----------------------------------------------------------------------------------------

        /// <summary>:3306 turnOf(fighter, dt): `fighter.turn`, the heading's rate (rad/s), smoothed; of his path once he is going, else of his facing.</summary>
        private static double TurnOf(World world, Fighter fighter, double dt)
        {
            CfgWorldRunModeTurn spec = Cw(world).RunMode.Turn;
            double speed = JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]);
            double heading = speed > spec.PathFrom ? JsMath.Atan2(-fighter.RootVelocity[1], fighter.RootVelocity[0]) : fighter.Yaw;
            if (!fighter.YawWas.HasValue || dt <= 0) fighter.Turn = 0;
            else
            {
                double rate = JsMath.Atan2(JsMath.Sin(heading - fighter.YawWas.Value), JsMath.Cos(heading - fighter.YawWas.Value)) / dt;
                fighter.Turn = (fighter.Turn ?? 0) + (rate - (fighter.Turn ?? 0)) * (1 - JsMath.Exp(-dt / spec.Smooth));
            }
            fighter.JsSet("turn");
            fighter.YawWas = heading;
            fighter.JsSet("yawWas");
            return fighter.Turn.Value;
        }

        /// <summary>:3324 leanIntoTurn(fighter, dt, cornering): the lean into a turn, `fighter.bank` (rad, + to his left), reached by his own lag.</summary>
        private static double LeanIntoTurn(World world, Fighter fighter, double dt, bool cornering)
        {
            Config config = world.Tables.Config;
            double speed = JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]);
            // (Walking, by the walk's share, the stance foot out on his track carries some of it: gait.js bankOf.)
            double walkShare = fighter.RunPose > 0 ? 1 - (fighter.GaitRunShare ?? 1) : 0;
            double wanted = cornering ? GaitFns.BankOf(world, fighter, speed, fighter.Turn ?? 0, walkShare * GaitFns.HalfTrack(config, fighter, 0)) : 0;
            double bank = fighter.Bank;
            double next = bank + (wanted - bank) * (1 - JsMath.Exp(-dt / Cw(world).RunMode.Turn.Lag));
            fighter.Bank = System.Math.Abs(next) < 1e-4 && !JsValueRead.Truthy(wanted) ? 0 : next;
            return fighter.Bank;
        }

        /// <summary>:3339 runTurnPose(fighter, intent), Object.assign'd: the shoulders led into the turn and the hips lagging it, by the run pose's share.</summary>
        private static void RunTurnPose(World world, Fighter fighter, Intent intent)
        {
            CfgWorldRunModeTurn spec = Cw(world).RunMode.Turn;
            double share = N(fighter.RunPose);
            double turn = N(fighter.Turn);
            double twist = N(intent.Twist) + Cap(turn * spec.Lead, spec.LeadMax) * share;
            double hipYaw = (intent.HipYaw ?? 0) - Cap(turn * spec.HipLag, spec.HipLagMax) * share;
            intent.Twist = twist;
            Key(intent, "twist");
            intent.HipYaw = hipYaw;
            Key(intent, "hipYaw");
        }

        private static double Cap(double value, double most) => Js.Max(-most, Js.Min(most, value));

        // ---- updateIntent (physics.js:3350) -------------------------------------------------------------------------------------------------

        /// <summary>physics.js:3350 updateIntent(world, fighter, dt): his intent this step and the muscles' targets from it (fighter.desired).</summary>
        public static void UpdateIntent(World world, Fighter fighter, double dt)
        {
            Tables t = world.Tables;
            CfgWorld w = Cw(world);
            double H = N(fighter.Body.HeightM);
            StyleSpec style = Arms.StyleOf(t, fighter.Style);
            PoseRoom room = fighter.NextRoom(world.Engine.Physics.Vec.Poison);
            LifeFns.Idle idle = LifeFns.IdleMotion(world, fighter, world.Time);
            bool walking = fighter.Walking == true && fighter.Punch == null && fighter.Defence == null && fighter.Clinch == null;
            double runPose = EaseRunPose(world, fighter, dt);
            Intent intent = room.Intent;
            // (The style's stance as his body holds it, tired or fresh: stancefit.js.)
            intent.Stance = runPose > 0 ? BlendStance(world, walking ? w.Walk.Stance : style.Stance, RunStance(room, w, null), runPose, room) : walking ? w.Walk.Stance : FitStance(world, style.Stance, fighter);
            double rest = EaseRest(world, fighter, dt);
            EaseSlope(world, fighter, dt);
            if (rest > 0) intent.Stance = BlendStance(world, intent.Stance, RestStance(room, w, fighter), rest, room);
            intent.Twist = walking ? 0 : idle.Twist;
            intent.Lean = walking ? 0 : idle.Lean;
            intent.Dip = walking ? 0 : idle.Dip;
            intent.Shift = walking ? 0 : idle.Shift;
            intent.HeadOffset = fighter.Vec.Scale(idle.HeadOffset, H);
            room.GuardOffset.L = idle.GuardL;
            room.GuardOffset.R = idle.GuardR;
            intent.GuardOffset = room.GuardOffset;
            intent.GuardTight = fighter.GuardHigh > 0;
            // (The literal's keys, in its order: the log of the intent this one replaces, emptied and set again, not a new log each step.)
            IJsKeyLogged replaced = fighter.Intent;
            JsKeyLog keys = JsKeyLog.Cleared(replaced?.KeyLog, 40);
            if (replaced != null) replaced.KeyLog = null;
            keys.Set("stance"); keys.Set("twist"); keys.Set("lean"); keys.Set("dip"); keys.Set("shift"); keys.Set("headOffset"); keys.Set("guardOffset"); keys.Set("guardTight");
            ((IJsKeyLogged)intent).KeyLog = keys;
            // (At ease he rests on a leg, each man his own: Intent.AtEase.cs.)
            if (rest > 0 && !TEMP_OldStand) RestOnALeg(world, fighter, intent, rest * fighter.RestsLeg);
            if (runPose > 0)
            {
                // Running: the guard's sway gives way to the run's lean into the stride; walking, the same pose by the walk's share (gait.js gaitPose).
                CfgWorldRunMode spec = w.RunMode;
                GaitPose gait = GaitFns.GaitPoseOf(t.Config, fighter, dt);
                intent.Stance = BlendStance(world, walking ? w.Walk.Stance : style.Stance, RunStance(room, w, gait.Width), runPose, room);
                intent.Twist = intent.Twist.Value * (1 - runPose) + gait.Twist * runPose;
                intent.Lean = intent.Lean.Value * (1 - runPose) + GaitFns.RunLean(t.Config, fighter, dt) * runPose;
                intent.Dip = intent.Dip.Value * (1 - runPose) + gait.Dip * runPose;
                intent.Shift *= 1 - runPose;
                intent.Sway = gait.Sway * runPose;
                Key(intent, "sway");
                intent.HipRoll = gait.HipRoll * runPose;
                Key(intent, "hipRoll");
                // (The twist's own share of the hips, pose.js 0.3, taken back: the pelvis turns with the legs, the shoulders against it.)
                intent.HipYaw = (gait.HipYaw - 0.3 * gait.Twist) * runPose;
                Key(intent, "hipYaw");
                intent.HeadOffset = fighter.Vec.Add(intent.HeadOffset, fighter.Vec.Scale(gait.Head, runPose));
                // Knees straight fore and aft, elbows back by his sides running (WORLD.runMode.kneeOut, POSE.runElbow), hanging walking.
                intent.KneeOut = t.Pose.Pose.KneeOut + (spec.KneeOut - t.Pose.Pose.KneeOut) * runPose;
                Key(intent, "kneeOut");
                intent.RunArms = runPose * (fighter.GaitRunShare ?? 1);
                Key(intent, "runArms");
            }
            else if (fighter.GaitAccel.HasValue || fighter.GaitHead != null)
            {
                fighter.GaitAlong = null;
                fighter.JsSetUndefined("gaitAlong");
                fighter.GaitAccel = 0;
                fighter.JsSet("gaitAccel");
                fighter.GaitRunShare = null;
                fighter.JsSetUndefined("gaitRunShare");
                fighter.GaitSway = 0;
                fighter.JsSet("gaitSway");
                fighter.GaitList = 0;
                fighter.JsSet("gaitList");
                GaitFns.StillHead(fighter);
            }
            // The turn of a run, and the lean into it (a man striding on a guard's pose leans too: the lean is the floor's, not the pose's).
            bool cornering = fighter.Mount == null && (runPose > 0 || Feet.Striding(t.Config, fighter));
            if (cornering) TurnOf(world, fighter, dt);
            else if (fighter.Turn.HasValue)
            {
                fighter.Turn = 0;
                fighter.YawWas = null;
                fighter.JsSetUndefined("yawWas");
            }
            if (cornering || JsValueRead.Truthy(fighter.Bank))
            {
                intent.Bank = LeanIntoTurn(world, fighter, dt, cornering);
                Key(intent, "bank");
                if (runPose > 0) RunTurnPose(world, fighter, intent);
            }
            // An old back stoops (aging.js).
            intent.Lean += fighter.Body.Stoop ?? 0;
            // A sword one hand can wield in one from the saddle, the other on the reins; in both again on foot (fitToSaddle).
            Hands.FitToSaddle(world, fighter);
            // On horseback his trunk rides the horse's gait (physics/mounted.js).
            if (fighter.Mount != null)
            {
                RidingLean sit = Mounted.RidingLeanOf(world, fighter, dt);
                intent.Lean += sit.Lean;
                intent.Roll = sit.Roll;
                Key(intent, "roll");
                // And through a blow, leaned out of the saddle to his man as far as the blade needs (physics/mounted.js saddleReach).
                SeatedReach reach = Mounted.SaddleReach(world, fighter, dt);
                if (reach != null)
                {
                    intent.ReachOut = new ReachOut { Tilt = reach.Tilt, Toward = reach.Toward };
                    Key(intent, "reachOut");
                }
            }
            // Just up off the floor: unsteady for a moment (physics/rising.js standWobble).
            if (fighter.Wobble != null)
            {
                Wobble wobble = fighter.Wobble;
                wobble.T += dt;
                if (wobble.T >= wobble.Seconds || fighter.State != FighterStates.Up || fighter.Crawling == true) { fighter.Wobble = null; fighter.JsSet("wobble"); }
                else
                {
                    double first = w.Rise.Wobble.Hz[0];
                    double second = w.Rise.Wobble.Hz[1];
                    double fade = JsMath.Pow(1 - wobble.T / wobble.Seconds, 2);
                    double size = wobble.Size * fade;
                    double phase = fighter.Id * 1.3;
                    intent.Lean += size * JsMath.Sin(wobble.T * System.Math.PI * 2 * first + phase);
                    intent.Roll = (intent.Roll ?? 0) + size * 0.7 * JsMath.Sin(wobble.T * System.Math.PI * 2 * second + phase * 2);
                    Key(intent, "roll");
                    intent.Shift += size * 0.4 * JsMath.Sin(wobble.T * System.Math.PI * 2 * second + phase + 1);
                    intent.Dip += size * 0.15;
                }
            }
            // Dazed: the head lolls and he sways, unsteady, his guard pulled in.
            double dazed = Knocks.DazedShare(fighter);
            if (dazed > 0)
            {
                double sway = w.Daze.Sway * dazed;
                intent.HeadOffset = fighter.Vec.Add(intent.HeadOffset, fighter.Vec.Of(0, -sway * H, JsMath.Sin(world.Time * 3.1 + fighter.Id) * sway * H));
                intent.Lean += JsMath.Sin(world.Time * 2.3 + fighter.Id) * sway * 2;
                intent.Shift += JsMath.Sin(world.Time * 1.7) * sway;
                intent.GuardTight = true;
            }
            // Told to hold his fire with a shot already drawn or levelled: he lets the bow down or the gun fall from his shoulder, unfired.
            if (fighter.Punch != null && fighter.Punch.Spec.Path == "aim" && fighter.Punch.Fired != true && fighter.HoldFire == true && fighter.Player != true) { fighter.Punch = null; fighter.JsSet("punch"); }
            if (fighter.Punch != null && fighter.Punch.Load > 0)
            {
                // Loading a heavy attack: sit down on the legs, turn away from it.
                Punch punch = fighter.Punch;
                punch.Age += dt;
                punch.Load -= dt;
                double loaded = 1 - Js.Max(0, punch.Load) / w.Heavy.LoadSeconds;
                intent.Twist -= N(punch.Spec.Twist) * w.Heavy.LoadTwist * loaded;
                intent.Dip += w.Heavy.LoadDip * loaded;
            }
            else if (fighter.Punch != null) StrokeIntent(world, fighter, intent, style, walking, runPose, dt);
            ApplyDefence(world, fighter, intent, dt);
            WeaponIntentFns.CoverArms(world, fighter, intent);
            WeaponIntentFns.WeaponIntent(world, fighter, intent);
            WeaponIntentFns.PairedGun(world, fighter, intent, dt);
            WeaveHead(world, fighter, intent, dt);
            StatesPose(world, fighter, intent, runPose, dt);
            HipsAtLegSpeed(world, fighter, intent, dt);
            HandsAtHisSide(world, fighter, intent, room);
            fighter.Intent = intent;
            fighter.Desired = Pose.DesiredPose(world.Engine.Physics.Vec, t, fighter.Body, room.Posed.Over(intent), room.Vec, room.Desired);
        }

        /// <summary>
        /// The height his hips are asked to hold moves no faster than his legs can bend or straighten under him: the speed they leave the ground
        /// by in his jump (Jump.LegsSpeed: their force over the push and their shortening speed), whatever asks for it: a stance taken or left, a
        /// stoop for a weapon on the ground, a kneel, a duck. And the lean of his trunk over his hips, which is his hips' work too, the same
        /// muscles': the top of his trunk is asked to move no faster about them than that. (Asked for in one step, 0.6 m and 0.6 rad of it in the
        /// stoop, the pose was one no body could be in by then: his legs were driven flat out at a place his trunk had not reached.)
        /// </summary>
        private static void HipsAtLegSpeed(World world, Fighter fighter, Intent intent, double dt)
        {
            double H = N(fighter.Body.HeightM);
            PoseTable pose = world.Tables.Pose.Pose;
            double crouch = intent.Stance?.Crouch ?? pose.Crouch, stanceLean = intent.Stance?.Lean ?? pose.ForwardLean;
            double drop = (crouch + (intent.Dip ?? 0)) * H, lean = stanceLean + (intent.Lean ?? 0);
            double droppedTo = fighter.HipsDrop, leanedTo = fighter.HipsLean;
            if (!double.IsNaN(droppedTo))
            {
                double most = Jump.LegsSpeed(world.Tables.Config, fighter) * dt, turn = most / fighter.Body.Lengths.Trunk;
                if (drop > droppedTo + most || drop < droppedTo - most)
                {
                    drop = drop > droppedTo ? droppedTo + most : droppedTo - most;
                    intent.Dip = drop / H - crouch;
                }
                if (lean > leanedTo + turn || lean < leanedTo - turn)
                {
                    lean = lean > leanedTo ? leanedTo + turn : leanedTo - turn;
                    intent.Lean = lean - stanceLean;
                }
            }
            fighter.HipsDrop = drop;
            fighter.HipsLean = lean;
        }

        /// <summary>
        /// A hand asked to hang at his side (PoseRoom.AtSide: a free hand at rest beside a weapon, hands swung or let down clear of a fight) is
        /// told from his hips, not from the ground: the figures for it are a standing man's heights, so it goes down by as much as his hips are
        /// asked under their straight-legged height this step (his stance's crouch and every dip), and a hand wholly at his side is never asked
        /// above them. (Told from the ground, a man ducked low had the hand "by his hip" asked for above his neck.)
        /// </summary>
        private static void HandsAtHisSide(World world, Fighter fighter, Intent intent, PoseRoom room)
        {
            if (room.SideL == null && room.SideR == null) return;
            double H = N(fighter.Body.HeightM);
            Lengths L = fighter.Body.Lengths;
            double drop = ((intent.Stance?.Crouch ?? world.Tables.Pose.Pose.Crouch) + (intent.Dip ?? 0)) * H, hips = L.Ankle + L.Shank + L.Thigh - drop;
            for (int k = 0; k < 2; k++)
            {
                double[] point = k == 0 ? room.SideL : room.SideR;
                double share = k == 0 ? room.SideShareL : room.SideShareR;
                // (Asked for anew since by something else, a grip, a wound, a blow: no longer at his side.)
                if (point == null || !ReferenceEquals(k == 0 ? intent.LHand : intent.RHand, point)) continue;
                double y = point[1] - share * drop;
                point[1] = share >= 1 && y > hips ? hips : y;
            }
        }

        /// <summary>
        /// blendStance's `to` while he runs: WORLD.runMode.stance itself (:3358; width null), or `{ ...WORLD.runMode.stance, width: gait.width }`
        /// (:3369), a new object. (gen-config reads WORLD.runMode.stance, as WORLD.walk.stance, into the census Stance: engine-review RULING-6.)
        /// </summary>
        private static Stance RunStance(PoseRoom room, CfgWorld w, double? width)
        {
            if (width == null) return w.RunMode.Stance;
            Stance run = room.Copy(w.RunMode.Stance);
            run.Width = width.Value;
            run.JsSet("width");
            return run;
        }

        /// <summary>physics.js:3443-3584 a stroke under way (not loading): its pace, its fire, its kinetic chain and lunge, its end.</summary>
        private static void StrokeIntent(World world, Fighter fighter, Intent intent, StyleSpec style, bool walking, double runPose, double dt)
        {
            Tables t = world.Tables;
            CfgWorld w = Cw(world);
            double H = N(fighter.Body.HeightM);
            Punch punch = fighter.Punch;
            // A heavy weapon is slow to raise and slow to bring back; the blow between is the muscles'.
            Weapon blade = punch.Spec.Path == "blade" ? Arms.BladeFor(fighter, punch.Spec) : null;
            double heavy = blade != null && blade.Held ? Js.Max(1, JsMath.Sqrt(N(blade.Spec.Mass) / w.Weapons.HeavyFrom)) : 1;
            // The stroke at the pace his arms give the weapon; a bow drawn as fast as he can pull it (handling.js).
            Weapon held = punch.Spec.Path == "blade" ? (blade != null && blade.Held ? blade : null) : fighter.Weapon != null && fighter.Weapon.Held ? fighter.Weapon : null;
            // (In the drive, no faster than the weapon turns: updateWeapon.)
            double pace = held != null && (punch.Spec.Path == "blade" || held.Spec.Bow == true) ? (held.Handling?.Speed ?? 1) * (punch.T >= N(punch.Spec.Windup) && punch.T <= N(punch.Spec.ExtendUntil) ? held.TurnPace : 1) : 1;
            // Heard: a bow (not a crossbow) bending as its string is drawn.
            if (punch.Drawn != true && punch.Spec.Path == "aim" && held != null && held.Spec.Bow == true && held.Spent != true)
            {
                punch.Drawn = true;
                if (world.Ear != null)
                    SoundLog.SoundEvent(world, "draw", SoundLog.ParticleAt(fighter, Fighters.ParticleIndex(world.Tables, held.Main + "Hand")), SoundLog.Data(new Sound
                    {
                        Seconds = N(punch.Quick == true ? punch.Spec.QuickFireAt : punch.Spec.FireAt) / Js.Max(0.2, pace * (fighter.Wading?.Act ?? 1)), Who = fighter.Id,
                    }, "at", "seconds", "who"));
            }
            // (Waist-deep in sludge: slower, a little. Levelmode/level.js wadeGear; nothing in a battle.)
            punch.T += (punch.T < N(punch.Spec.Windup) || punch.T > N(punch.Spec.ExtendUntil) ? dt / heavy : dt) * pace * (fighter.Wading?.Act ?? 1);
            punch.Age += dt;
            // From the saddle the lancer keeps his point on the man all the way in.
            if (punch.Spec.Couched != null && punch.Driven == true && fighter.Mount != null && punch.Target.HasValue && punch.At == null)
                punch.Aim = Fighters.ToLocal(fighter, fighter.Vec.Add(Arms.AimPoint(t, world.Memo, world.Fighters[(int)punch.Target.Value], punch.Zone, null, fighter.Vec), punch.Miss ?? fighter.Vec.Of(0, 0, 0)));
            // A stroke held on its man once it is on him (a move's `holds`): laid again each step on where he is now.
            if (punch.Spec.Holds == true && punch.Landed && punch.Target.HasValue && punch.At == null && world.Fighters[(int)punch.Target.Value].State != FighterStates.Out)
                punch.Aim = Fighters.ToLocal(fighter, fighter.Vec.Add(Arms.AimPoint(t, world.Memo, world.Fighters[(int)punch.Target.Value], punch.Zone, null, fighter.Vec), punch.Miss ?? fighter.Vec.Of(0, 0, 0)));
            if (punch.Spec.Couched != null && punch.Driven != true && punch.T >= N(punch.Spec.Windup))
            {
                // Couched, the point is carried in (the run brings it) and driven only once it is near him.
                if (RiderReach.CouchedNear(world, fighter, punch) || punch.Age >= N(punch.Spec.Windup) + punch.Spec.Couched.Carry) punch.Driven = true;
                else
                {
                    punch.T = N(punch.Spec.Windup);
                    Fighter target = punch.Target.HasValue ? world.Fighters[(int)punch.Target.Value] : null;
                    if (target != null && punch.At == null) punch.Aim = Fighters.ToLocal(fighter, fighter.Vec.Add(Arms.AimPoint(t, world.Memo, target, punch.Zone, null, fighter.Vec), punch.Miss ?? fighter.Vec.Of(0, 0, 0)));
                }
            }
            // The other blade's half of a two-bladed move keeps the same time, `withDelay` behind.
            if (punch.With != null)
            {
                punch.With.T = punch.T - (punch.Spec.WithDelay ?? 0);
                punch.With.Age = punch.Age;
                if (punch.With.At != null) punch.With.Aim = Fighters.ToLocal(fighter, punch.With.At);
            }
            // (A turret's fire control never looses unlaid: physics/mounted.js turretLaid.)
            if (punch.Spec.Path == "aim" && punch.Fired != true && punch.T >= N(punch.Quick == true ? punch.Spec.QuickFireAt : punch.Spec.FireAt)
                && (Ranged.SightsOn(world, fighter) || (punch.T >= N(punch.Spec.ExtendUntil) && !(held != null && held.Spec.Turret != null)))) Ranged.Fire(world, fighter);
            // Automatic fire: the trigger held, a round at the gun's cyclic rate until the burst is spent (or the gun).
            WeaponShotAutomatic automatic = punch.Spec.Path == "aim" && fighter.Weapon != null && fighter.Weapon.Held ? fighter.Weapon.Spec.Shot?.Automatic : null;
            if (automatic != null && punch.Fired == true)
            {
                if (punch.Burst == null) punch.Burst = new Burst { Left = automatic.Burst[0] + System.Math.Floor(world.Rng.Next() * (automatic.Burst[1] - automatic.Burst[0] + 1)) - 1, Next = 1 / automatic.Rate };
                if (punch.Burst.Left > 0 && fighter.Weapon.Loaded)
                {
                    // The stroke is held at full aim while the rounds go.
                    punch.T = Js.Min(punch.T, N(punch.Spec.ExtendUntil));
                    punch.Burst.Next -= dt;
                    if (punch.Burst.Next <= 0)
                    {
                        Ranged.Fire(world, fighter);
                        punch.Burst.Left -= 1;
                        punch.Burst.Next += 1 / automatic.Rate;
                    }
                }
            }
            if (punch.Heavy) intent.Dip += w.Heavy.LoadDip * Js.Max(0, 1 - punch.T / N(punch.Spec.ExtendUntil));
            MoveSpec spec = punch.Spec;
            double windup = N(spec.Windup);
            double extendUntil = N(spec.ExtendUntil);
            double duration = N(spec.Duration);
            // The kinetic chain: hips and shoulders turn first and have finished turning by the time the strike is halfway there.
            double phase = spec.Couched != null ? Js.Max(0, Js.Min(1, (punch.T - windup) / (extendUntil - windup))) : Js.Min(1, punch.T / (extendUntil * w.RotationLead));
            double shape = punch.T < extendUntil ? JsMath.Sin(phase * System.Math.PI * 0.5) : Js.Max(0, 1 - (punch.T - extendUntil) / (duration - extendUntil));
            // (A weapon art's coil: physics/arts.js; a stroke not begun by throwPunch has no `coil` of its own: its move's.)
            double? coil = punch.Coil ?? spec.Coil;
            intent.Twist += N(spec.Twist) * (JsValueRead.Truthy(coil) ? Arts.CoiledTwist(spec, punch.T, coil.Value) : shape);
            intent.Dip += (spec.Dip ?? 0) * shape;
            intent.Lean += (spec.Lean ?? 0.12) * shape;
            intent.Shift += (spec.Shift ?? 0) * shape;
            // A stroke that carries the body in ends in the style's lunging stance, as deep as his legs hold it.
            if (style.Stance?.Lunge != null && !walking && runPose == 0 && spec.Shift > 0)
            {
                double share = shape * Js.Min(1, spec.Shift.Value / w.LungeStance.FullShift);
                intent.Stance = LungeStance(world, style.Stance, share, fighter);
                // (And the body carried out over the front foot no further than those legs hold it.)
                double hold = Js.Min(1, StanceFitFns.StanceAbility(StanceFit(world), fighter.Body).Legs * StanceFitFns.FreshShare(StanceFit(world), fighter.Stamina));
                intent.Shift -= spec.Shift.Value * shape * (1 - hold);
                intent.Lean -= (spec.Lean ?? 0.12) * shape * (1 - hold) * w.LungeStance.LeanKept;
            }
            // A kicking style (its `kick`): the guard drawn in tight about the head while a leg is up (`tuck`), the leg chambered.
            bool kicking = spec.Reach == "leg";
            if (kicking && style.Kick?.Tuck == true) intent.GuardTight = true;
            if (punch.At != null) punch.Aim = Fighters.ToLocal(fighter, punch.At);
            // A weapon art measured to its distance (`range`, physics/arts.js): laid for where his man stands now, in the frame squared to him.
            Fighter measured = JsValueRead.Truthy(spec.Range) && punch.T < windup && punch.Target.HasValue && punch.At == null ? world.Fighters[(int)punch.Target.Value] : null;
            if (measured != null && measured.State == FighterStates.Up)
            {
                double[] mark = fighter.Vec.Add(Arms.AimPoint(t, world.Memo, measured, punch.Zone, spec, fighter.Vec), punch.Miss);
                double square = JsMath.Atan2(-(measured.X[P.Pelvis * 3 + 2] - fighter.Root[1]), measured.X[P.Pelvis * 3] - fighter.Root[0]);
                punch.Aim = Yaw.Rotate(fighter.Vec.Of(mark[0] - fighter.Root[0], mark[1] - (fighter.Lift ?? 0), mark[2] - fighter.Root[1]), -square);
                punch.RangeOff = Arts.RangeOff(world, spec, punch.Aim, fighter.Body, Arms.BladeFor(fighter, spec).Spec);
            }
            // (A kick no higher than his hips let it, chambered as his style kicks: stancefit.js kickCeiling, STYLES `kick`.)
            KickForm form = kicking ? new KickForm { Ceiling = StanceFitFns.KickCeiling(StanceFit(world), fighter.Body), KneeCeiling = StanceFitFns.KickCeiling(StanceFit(world), fighter.Body, fighter.Body.Lengths.Thigh), Chamber = style.Kick?.Chamber ?? 0 } : null;
            if (punch.T < extendUntil)
            {
                OrderedMap<string, double[]> targets = Moves.StrikeTargets(spec, punch.T, punch.Aim, fighter.Body, w.FollowThrough, form);
                foreach (KeyValuePair<string, double[]> target in targets) SetHand(intent, target.Key, target.Value); // js-for-of: Object.assign
            }
            else if (spec.Limb.EndsWith("Foot", System.StringComparison.Ordinal) || spec.Limb.EndsWith("Knee", System.StringComparison.Ordinal))
            {
                // Recovering a kick: the leg comes back down under the hip.
                string s = spec.Limb.Substring(0, 1);
                double[] local = Fighters.ToLocal(fighter.Vec, fighter, fighter.Vec.Point(fighter.X, s == "l" ? P.LFoot : P.RFoot));
                SetHand(intent, s + "Foot", fighter.Vec.Lerp(local, new[] { 0.05 * H * (s == "l" ? 1 : -1), fighter.Body.Lengths.Ankle, 0.06 * H * (s == "l" ? 1 : -1) }, Js.Min(1, (punch.T - extendUntil) / (duration - extendUntil))));
            }
            // A weapon art made of two blows (`then`): the second begun as the first is done (`thenAt`).
            if (spec.Then != null && punch.T >= (spec.ThenAt ?? duration))
            {
                fighter.Punch = null;
                fighter.JsSet("punch");
                MoveSpec next = t.Moves.All[spec.Then];
                Fighter man = punch.Target.HasValue ? world.Fighters[(int)punch.Target.Value] : null;
                if (man != null && man.State == FighterStates.Up) ThrowPunch(world, fighter, spec.Then, next.Zones[0]);
                else ThrowPunch(world, fighter, spec.Then, next.Zones[0], at: punch.At ?? Fighters.ToWorld(fighter, punch.Aim));
            }
            else if (punch.T >= duration)
            {
                if (punch.Heavy)
                {
                    fighter.Committed = w.Heavy.CommittedSeconds;
                    fighter.JsSet("committed");
                }
                Overswing(world, fighter, punch);
                fighter.Punch = null;
                fighter.JsSet("punch");
            }
        }

        /// <summary>:3522 fitStance(blendStance(style.stance, style.stance.lunge, share), body, stamina): the lunge's stance, fitted.</summary>
        private static Stance LungeStance(World world, Stance stance, double share, Fighter fighter) =>
            FitStance(world, WeaponIntentFns.BlendStance(stance, stance.Lunge, share, fighter.Room), fighter);

        /// <summary>physics.js:3586-3684: every pose a state of his asks for, in the source's order, after the arms and the weapon.</summary>
        private static void StatesPose(World world, Fighter fighter, Intent intent, double runPose, double dt)
        {
            Tables t = world.Tables;
            CfgWorld w = Cw(world);
            double H = N(fighter.Body.HeightM);
            // (A body on all fours charges on them: quadruped.js quadPose. `const charge = fighter.rush && styledCharge(fighter) &&
            // STYLES[fighter.style].charge` (:3579): no style has a `charge` and StyleSpec has no such key (content-as-data, S5), so `charge` is
            // undefined whatever styledCharge (pure) says, and a charging man takes the plain charge below.)
            if (fighter.Rush != null && !Quadruped.QuadBearing(fighter))
            {
                // Charging: head down, shoulder first, hands up.
                intent.Lean += 0.28;
                intent.Dip += 0.04;
                intent.Twist += 0.35;
                intent.GuardTight = true;
            }
            if (fighter.Clinch != null)
            {
                Fighter target = world.Fighters[(int)fighter.Clinch.Target];
                // The holding hands behind the opponent's neck, pulling it down.
                ClinchHold heldAt = Grappling.ClinchGrip(t, fighter, target);
                double[] neck = fighter.Vec.Add(fighter.Vec.Point(target.X, heldAt.Index), fighter.Vec.Of(0, -heldAt.Drop, 0));
                List<string> hands = fighter.Clinch.Hands;
                for (int k = 0; k < 2; k++) // [['l', 1], ['r', -1]]
                {
                    string side = k == 0 ? "l" : "r";
                    double sign = k == 0 ? 1 : -1;
                    if (hands == null || hands.Contains(side)) SetHand(intent, Fighters.HandKey(side), fighter.Vec.Add(Fighters.ToLocal(fighter.Vec, fighter, neck), fighter.Vec.Of(0.05, 0.04, sign * 0.07)));
                }
                intent.Lean += 0.08;
            }
            if (fighter.Pickup != null)
            {
                // Stooping for it: down on the legs, leaning over, the hand to the grip.
                Debris debris = fighter.Pickup.Debris >= 0 && fighter.Pickup.Debris < world.Debris.Count ? world.Debris[(int)fighter.Pickup.Debris] : null;
                intent.Dip += 0.3;
                intent.Lean += 0.6;
                // Just above the grip, never into the floor; a shield with the left hand, the arm it goes on.
                string hand = debris?.Kind == "shield" ? "lHand" : "rHand";
                if (debris != null) SetHand(intent, hand, Fighters.ToLocal(fighter.Vec, fighter, new[] { debris.X[0], Js.Max(debris.X[1], fighter.Radius[hand == "lHand" ? P.LHand : P.RHand]) + 0.05, debris.X[2] }));
            }
            if (fighter.Pin != null)
            {
                // Kneeling beside him, leaning over, hands on his chest and his hips.
                Fighter target = world.Fighters[(int)fighter.Pin.Target];
                intent.Dip += w.Pin.Dip;
                intent.Lean += w.Pin.Lean;
                intent.Twist = 0;
                intent.TwoHanded = false;
                Key(intent, "twoHanded");
                intent.BladeDir = null;
                intent.JsSet("bladeDir");
                KeyNull(intent, "bladeDir");
                intent.OffBladeDir = null;
                intent.JsSet("offBladeDir");
                KeyNull(intent, "offBladeDir");
                double[][] points = Grappling.PinPoints(target);
                SetHand(intent, "lHand", Fighters.ToLocal(fighter.Vec, fighter, points[0]));
                SetHand(intent, "rHand", Fighters.ToLocal(fighter.Vec, fighter, points[1]));
                // Both knees down on the floor before him, shins back, feet behind (the same as kneelLegs, written out at :3614).
                KneelLegs(fighter, intent);
            }
            // Throwing a grenade: the throwing arm's pin, wind and release (physics/throwable.js).
            if (fighter.Throwing != null) ThrowableFns.ThrowPose(t, fighter, intent);
            // A belt pistol drawn and pointed (physics/beltpistol.js).
            if (fighter.Pistolling != null) BeltPistolFns.PistolPose(t, fighter, intent);
            if (fighter.Finisher != null && JsValueRead.Truthy(fighter.Finisher.Kneeling)) FinisherPose(world, fighter, intent);
            if (LowStrikeStoop(fighter) > 0) StoopPose(world, fighter, intent);
            if (KneelOf(fighter) != null) KneelPose(world, fighter, intent);
            if (fighter.Crawling == true) CrawlPose(world, fighter, intent, dt);
            if (fighter.Pain != null) PainPose(world, fighter, intent);
            // Flinching from a near miss (physics/suppression.js): hunched, his head down.
            if (fighter.Flinch > 0) Suppression.FlinchPose(t, fighter, intent);
            if (JsValueRead.Truthy(fighter.Tending)) TendingPose(world, fighter, intent);
            if (fighter.Netted != null)
            {
                // Bound: the arms pinned in close to the chest, the weapon with them.
                SetHand(intent, "lHand", fighter.Vec.Of(0.16 * H, 0.62 * H, 1 * 0.1 * H));
                SetHand(intent, "rHand", fighter.Vec.Of(0.16 * H, 0.62 * H, -1 * 0.1 * H));
                intent.BladeDir = null;
                intent.JsSet("bladeDir");
                KeyNull(intent, "bladeDir");
                intent.OffBladeDir = null;
                intent.JsSet("offBladeDir");
                KeyNull(intent, "offBladeDir");
            }
            // His blade caught in a wolf-brush: his weapon hand dragged to where it is held (physics/brush.js).
            if (fighter.Caught != null) Brush.PinnedByBrush(world, fighter, intent);
            RunCarry(world, fighter, intent, dt);
            // On a scaling ladder: square to it, leaned along it, his hands on its rungs (physics/ladders.js).
            if (fighter.Climbing != null) Ladders.LadderPose(world, fighter, intent);
            // (Broken open by a big deflect, physics/deflect.js breakOpen: his arms fallen to his sides, his blade off the line, his face open.)
            if (JsValueRead.Truthy(fighter.HandsDown) || fighter.BrokenOpen > 0) HandsDownPose(world, fighter, intent);
            if (JsValueRead.Truthy(fighter.Ease) && fighter.State == FighterStates.Up && fighter.Punch == null && KneelOf(fighter) == null) EasePose(world, fighter, intent);
            // An order given: his weapon raised overhead a moment, rallying his men (command.js giveOrder).
            if (fighter.Rally != null) RallyPose(world, fighter, intent);
            if (fighter.Slip > 0)
            {
                // Aimed past where the head ends up: a slip must clear head and glove (~18 cm) in ~0.1 s.
                CfgWorldHeadMovementSlip slip = w.HeadMovement.Slip;
                intent.HeadOffset = fighter.Vec.Add(intent.HeadOffset, fighter.Vec.Of(-0.02 * H, -slip.Down * H, (fighter.SlipSide ?? 1) * slip.Across * H));
                intent.Lean -= 0.05;
            }
            // Set for horse: the lunge, the butt to the ground, the point at the horse's breast (physics/setpoint.js).
            if (fighter.Brace != null) SetPoint.BracePose(world, fighter, intent);
            if (fighter.Player == true && fighter.Stamina < 0) SlumpPose(world, fighter, intent, runPose);
            // A display before the fight (physics/display.js): the chest-beat reared up.
            DisplayFns.StepDisplay(fighter, dt);
            DisplayFns.DisplayPose(world, fighter, intent);
            // On all fours, a body built to go so (physics/quadruped.js).
            Quadruped.QuadPose(world, fighter, intent, dt);
            // (Last: a swimmer lets no hand hang at his side, RunCarry's.)
            if (fighter.Swims && fighter.State == FighterStates.Up) SwimPose(world, fighter, intent);
        }

        /// <summary>:3647-3662 hands at the sides (`fighter.handsDown`, or broken open by a big deflect): for portraits and design sheets.</summary>
        private static void HandsDownPose(World world, Fighter fighter, Intent intent)
        {
            double H = N(fighter.Body.HeightM);
            // (Hanging at the angle that just clears his trunk's side, thin close in, fat out: pose.js restArmAngle.)
            double hang = Pose.RestArmAngle(world.Tables, fighter.Body);
            Lengths L = fighter.Body.Lengths;
            // ('behind': clasped at the small of his back: tools/armour-durability.js's unguarded man.)
            bool behind = fighter.HandsDown.Kind == JsKind.String && fighter.HandsDown.Text == "behind";
            for (int k = 0; k < 2; k++) // [['l', 1], ['r', -1]]
            {
                string side = k == 0 ? "l" : "r";
                double sign = k == 0 ? 1 : -1;
                SetHand(intent, Fighters.HandKey(side), behind ? fighter.Vec.Of(-0.13 * H, 0.5 * H, sign * 0.05 * H) : fighter.Vec.Of(0.03 * H, 0.47 * H, sign * (L.ShoulderSpan / 2 + (L.UpperArm + L.ForearmToFist) * JsMath.Sin(hang))));
            }
            // Two blades held at his sides: both points down and forward, clear of his legs.
            if (fighter.OffWeapon != null && fighter.OffWeapon.Held)
            {
                SetHand(intent, "bladeDir", fighter.Vec.Of(0.45, -1, -0.1));
                SetHand(intent, "offBladeDir", fighter.Vec.Of(0.45, -1, 0.1));
            }
        }
    }
}
