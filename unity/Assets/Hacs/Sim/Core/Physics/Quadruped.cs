// src/physics/quadruped.js (slice C7.5a): going on all fours, as a body goes on all fours when that is the way its build moves best:
// whether a body takes to its hands, how high it carries its hips and shoulders, how fast it goes, how its hands step and how
// quickly it rears up off them all follow from its limb lengths, its muscle and its weight. Tuning: QUADRUPED below.
// Functions that take no world in the source take the Tables first (ENGINE-DESIGN 1.2). Calls into other slices' code:
// DownUpPlaceholders.
//
// QUAD_BODIES (:64), the source's memo of quadBody by body, is kept as the source keeps it (world.Memo.Quadruped, QuadrupedMemo): an
// entry stands until the body's gear.foot or gear.accel changes (:77-78), so it is NOT transparent: `body.masses` change after it is
// filled (physics.js:300-303 addParticleMass, a weapon or shield taken up or let go) and the entry keeps the first figures. Functions
// that reach it, or limbShares (C7.2 Motors.LimbShares, which reads the world's step stamp), take the world.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using static Hacs.Sim.Physics.DownUpPlaceholders;

namespace Hacs.Sim.Physics
{
    /// <summary>quadBody's result (quadruped.js:107): what a body's build makes of going on all fours.</summary>
    public sealed class QuadBody
    {
        public double? GearFoot;
        public double? AccelKey;
        public bool Fit;
        public double Arm;
        public double Leg;
        public double HipHeight;
        public double ShoulderHeight;
        public double Lean;
        public double Power;
        public double LegPush;
        public double ArmPush;
        public double[] Hand;
        public double FeetOut;
        public double Top;
        public double Accel;
        public double GallopFrom;
        public double RearSeconds;
        public double DropSeconds;
    }

    /// <summary>quadRush's result (quadruped.js:167): a charge on all fours, its speed (m/s) and how fast it is gathered (m/s^2).</summary>
    public sealed class QuadCharge
    {
        public double Speed;
        public double Accel;
    }

/// <summary>
    /// quadruped.js:64 `QUAD_BODIES` (a WeakMap): quadBody's figures by body (by reference), each kept until the body's gear.foot or
    /// gear.accel is not what it was made with (:77-78). world.Memo.Quadruped (MemoTables.Quadruped.cs).
    /// </summary>
    public sealed class QuadrupedMemo
    {
        public readonly OrderedMap<BodyModel, QuadBody> QuadBodies = new OrderedMap<BodyModel, QuadBody>(new ReferenceComparer());
    }

    public static class Quadruped
    {
        // ---- quadruped.js:35 QUADRUPED ----
        /// <summary>How bent the legs and the arms stand on all fours (shares of their straight length).</summary>
        public const double LegFlex = 0.94, ArmFlex = 0.95;
        /// <summary>The steepest the trunk may pitch on all fours (rad from upright).</summary>
        public const double Steepest = 1.68;
        /// <summary>The least an arm must push (one arm's force over the body's weight) to carry its share of the weight walking on it.</summary>
        public const double ArmBears = 0.35;
        /// <summary>The knuckles' height off the floor (shares of the hand's length).</summary>
        public const double Knuckle = 0.5;
        /// <summary>Where each hand stands, in shares of the arm's length: ahead of the shoulder, out from the middle past the shoulder's width.</summary>
        public const double HandAhead = 0.12, HandOut = 0.05;
        /// <summary>The head carried forward and low between the shoulders on all fours (shares of height).</summary>
        public const double HeadForward = 0.03, HeadDown = 0.03;
        /// <summary>The hands' steps (shares of the arm's length, and of its pendulum half-period).</summary>
        public const double Reach = 0.12, Duty = 0.62, DutyPerFroude = 0.1, LeastDuty = 0.35, Lift = 0.1, Swing = 0.36, SwingPerFroude = 0.3, FastestSwing = 0.12;
        /// <summary>At a walk a hand waits for the foot of its own side unless it has been left this many times its reach behind.</summary>
        public const double Laggard = 1.8;
        /// <summary>The walk-to-gallop Froude number.</summary>
        public const double GallopFroude = 0.5;
        /// <summary>A charge's speed, a share of the body's top on all fours.</summary>
        public const double RushShare = 0.85;
        /// <summary>The floor under the push that lifts him rearing up (shares of g).</summary>
        public const double LeastLift = 0.6;

        /// <summary>quadruped.js:67 limbPush: one limb's push over the body's weight.</summary>
        private static double LimbPush(double[] force, int root, int middle, int end, double weight) => (force[root] * 0.5 + force[middle] + force[end] * 0.5) / weight;

        /// <summary>
        /// quadruped.js:76 quadBody: what a body's build makes of going on all fours: whether it does (`fit`), its hips' and shoulders'
        /// heights and the trunk's pitch there, where its hands stand, its power and top speed, its start, the speed it gallops from,
        /// and how long it takes to rear up off its hands and to drop back onto them. Kept by body in world.Memo.Quadruped (QUAD_BODIES)
        /// until its gear's foot or accel changes, as the source keeps it.
        /// </summary>
        public static QuadBody QuadBody(World world, BodyModel body)
        {
            OrderedMap<BodyModel, QuadBody> quadBodies = world.Memo.Quadruped.QuadBodies;
            if (quadBodies.TryGetValue(body, out QuadBody known) && known.GearFoot == body.Gear?.Foot && known.AccelKey == body.Gear?.Accel) return known;
            Tables t = world.Tables;
            CfgWorld spec = t.Config.World;
            Lengths L = body.Lengths;
            double H = body.HeightM.Value;
            double arm = L.UpperArm + L.ForearmToFist;
            double leg = L.Thigh + L.Shank;
            double hipHeight = L.Ankle + leg * LegFlex;
            double shoulderHeight = arm * ArmFlex + L.WristToFist * Knuckle;
            // (desiredPose hangs the shoulders 0.025 H below the neck.)
            double rise = Js.Max(-1, Js.Min(1, (shoulderHeight - hipHeight + 0.025 * H) / L.Trunk));
            double lean = JsMath.Acos(rise);
            double[] force = body.MuscleForce ?? body.MotorForce;
            double[] masses = body.Masses;
            double sum = 0;
            for (int i = 0; i < masses.Length; i++) sum = sum + masses[i];
            double weight = sum * spec.Gravity;
            double legPush = LimbPush(force, P.Pelvis, P.LKnee, P.LFoot, weight);
            double armPush = LimbPush(force, P.LShoulder, P.LElbow, P.LHand, weight);
            bool fit = lean <= Steepest && armPush >= ArmBears;
            // How fast the limbs' muscle shortens, each against a fit man's for a limb of its kind.
            CfgWorldGait gait = spec.Gait;
            double feet = Js.Min(body.TopSpeed[P.LFoot], body.TopSpeed[P.RFoot]) / gait.SpeedRef;
            double hands = Js.Min(body.TopSpeed[P.LHand], body.TopSpeed[P.RHand]) / (gait.SpeedRef * t.Body.Body.TopSpeedPerMetre.Arm / t.Body.Body.TopSpeedPerMetre.Leg);
            double power = ((legPush + armPush) / 2 / gait.ForceRef) * ((feet + hands) / 2);
            double limb = (arm + leg + 2 * L.Ankle) / 2;
            double gearFoot = body.Gear != null ? body.Gear.Foot : 1;
            double gearAccel = body.Gear != null ? body.Gear.Accel : 1;
            // Rearing: the shoulders climb from their height on all fours to their height standing in a crouch.
            double standing = L.Ankle + leg * LegFlex + L.Trunk * 0.95;
            double climb = Js.Max(0.05, standing - shoulderHeight);
            double lift = Js.Max(LeastLift, 2 * legPush + armPush - 1) * spec.Gravity;
            var output = new QuadBody
            {
                GearFoot = body.Gear?.Foot, AccelKey = body.Gear?.Accel,
                Fit = fit, Arm = arm, Leg = leg, HipHeight = hipHeight, ShoulderHeight = shoulderHeight, Lean = lean, Power = power, LegPush = legPush, ArmPush = armPush,
                Hand = new[] { L.Trunk * JsMath.Sin(lean) + arm * HandAhead, L.WristToFist * Knuckle, L.ShoulderSpan / 2 + body.Segments["lUpperArm"].SkinRadius + arm * HandOut },
                FeetOut = L.HipSpan / 2 + body.Segments["lThigh"].SkinRadius * 0.6,
                Top = gait.Top * power * JsMath.Sqrt(limb / 0.87) * gearFoot,
                Accel = gait.Accel * spec.Gravity * power * gearAccel,
                GallopFrom = JsMath.Sqrt(GallopFroude * spec.Gravity * hipHeight),
                RearSeconds = JsMath.Sqrt((2 * climb) / lift),
                DropSeconds = JsMath.Sqrt((2 * climb) / spec.Gravity),
            };
            quadBodies[body] = output;
            return output;
        }

        /// <summary>quadruped.js:123 goesOnFours: whether a body's build takes it onto all fours (quadBody `fit`).</summary>
        public static bool GoesOnFours(World world, BodyModel body) => QuadBody(world, body).Fit;

        /// <summary>`fighter.kneel` (quadruped.js:130): no field (census gap), undefined in every state.</summary>
        private static bool Kneel(Fighter fighter) => false;

        /// <summary>quadruped.js:128 quadWanted: whether, now, nothing keeps him off his hands.</summary>
        public static bool QuadWanted(World world, Fighter fighter)
        {
            if (!GoesOnFours(world, fighter.Body)) return false;
            if (fighter.State != "up" || fighter.Mount != null || fighter.Climbing != null || JsTruth.Of(fighter.Crawling) || fighter.Pin != null || Kneel(fighter)
                || fighter.Jump != null || JsTruth.Of(fighter.Air)) return false;
            if (fighter.Netted != null || fighter.Pickup != null || fighter.Throwing != null || fighter.Finisher != null || fighter.Caught != null
                || JsTruth.Of(fighter.Tending) || fighter.Pain != null) return false;
            if ((fighter.Weapon != null && fighter.Weapon.Held) || (fighter.OffWeapon != null && fighter.OffWeapon.Held) || fighter.Shield != null) return false;
            if (ArmGone(world.Tables, fighter, "l") || ArmGone(world.Tables, fighter, "r")) return false;
            if (fighter.Punch != null || fighter.Clinch != null || fighter.Defence != null || (fighter.Display != null && fighter.Display.Upright) || JsTruth.Of(fighter.HandsDown)) return false;
            return true;
        }

        /// <summary>quadruped.js:139 onFours: how far onto all fours he is (1 on them, 0 reared up).</summary>
        public static double OnFours(Fighter fighter) => fighter.Quad != null ? 1 - fighter.Quad.Up : 0;

        /// <summary>quadruped.js:144 quadBearing: on all fours enough that his hands are part of his base and his pace is the four-legged one.</summary>
        public static bool QuadBearing(Fighter fighter) => OnFours(fighter) > 0.5;

        /// <summary>quadruped.js:149 quadTop: his top speed on all fours now (m/s): his body's, as sound and fresh as his weakest limb is.</summary>
        private static double QuadTop(World world, Fighter fighter)
        {
            QuadBody body = QuadBody(world, fighter.Body);
            Shares shares = Motors.LimbShares(world, fighter);
            double sound = Js.Min(Js.Min(Js.Min(shares.Leg.L, shares.Leg.R), shares.Arm.L), shares.Arm.R);
            CfgWorldGait gait = world.Tables.Config.World.Gait;
            return body.Top * (gait.LegFloor + (1 - gait.LegFloor) * sound);
        }

        /// <summary>quadruped.js:157 quadRunSpeed: a run's pace on all fours (m/s), or null when he is not on them.</summary>
        public static double? QuadRunSpeed(World world, Fighter fighter, bool sprint)
        {
            if (!QuadBearing(fighter)) return null;
            CfgWorldGaitRunShare share = world.Tables.Config.World.Gait.RunShare;
            double run = Js.Max(share.Least, Js.Min(share.Most, share.Base + share.Aerobic * fighter.Body.Aerobic.Value));
            return QuadTop(world, fighter) * (sprint ? 1 : run);
        }

        /// <summary>quadruped.js:165 quadRush: a charge on all fours, or null when he is not on them.</summary>
        public static QuadCharge QuadRush(World world, Fighter fighter)
        {
            if (!QuadBearing(fighter)) return null;
            return new QuadCharge { Speed = QuadTop(world, fighter) * RushShare, Accel = QuadBody(world, fighter.Body).Accel };
        }

        /// <summary>quadruped.js:171 quadGaitAt: the gait his speed puts him in on all fours.</summary>
        private static string QuadGaitAt(QuadBody body, double speed)
        {
            if (speed < 0.15) return "stand";
            return speed < body.GallopFrom ? "walk" : "gallop";
        }

        /// <summary>quadruped.js:177 handHome: a hand's place on the floor in his own frame, where it stands under the shoulder (m).</summary>
        private static double[] HandHome(QuadBody body, string side) => new[] { body.Hand[0], body.Hand[1], side == "l" ? body.Hand[2] : -body.Hand[2] };

        /// <summary>quadruped.js:183 swingSeconds: the swing of a hand's step at `speed` (s).</summary>
        private static double SwingSeconds(Tables t, QuadBody body, double speed)
        {
            double gravity = t.Config.World.Gravity;
            double froude = (speed * speed) / (gravity * body.HipHeight);
            return Js.Max(FastestSwing, (Swing * System.Math.PI * JsMath.Sqrt(body.Arm / gravity)) / (1 + SwingPerFroude * froude));
        }

        /// <summary>quadruped.js:190 handFree: whether a hand is his own to walk on now: not striking, not holding a man, not covering.</summary>
        private static bool HandFree(Fighter fighter, string side)
        {
            Punch punch = fighter.Punch;
            if (punch != null && punch.Spec.Limb == (side == "l" ? "lHand" : "rHand")) return false;
            return fighter.Clinch == null && fighter.Pin == null;
        }

        /// <summary>
        /// quadruped.js:200 stepHands: each hand's knuckles planted on the floor (world), stepping when the stance has carried on past
        /// them. Fills each hand's place now (world), or null where the hand is not on the floor.
        /// </summary>
        private static void StepHands(Tables t, Fighter fighter, QuadBody body, double dt, out double[] placeL, out double[] placeR)
        {
            Quad quad = fighter.Quad;
            double speed = JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]);
            string gait = QuadGaitAt(body, speed);
            quad.Gait = gait;
            double swing = SwingSeconds(t, body, speed);
            // (The stance's travel, half of it each side of where the hand should be: Froude number v^2 / g h.)
            double froude = (speed * speed) / (t.Config.World.Gravity * body.HipHeight);
            double duty = Js.Max(LeastDuty, Duty - DutyPerFroude * froude);
            double half = (speed * swing * duty) / (1 - duty) / 2;
            double reach = Js.Max(Reach * body.Arm, half);
            placeL = null;
            placeR = null;
            for (int s = 0; s < 2; s++)
            {
                string side = s == 0 ? "l" : "r";
                Hand hand = s == 0 ? quad.Hands.L : quad.Hands.R;
                double[] home = ToWorld(fighter, HandHome(body, side));
                double[] place;
                if (!HandFree(fighter, side))
                {
                    // Taken up: put down again wherever it comes down.
                    hand.Planted = null;
                    hand.Step = null;
                    place = null;
                }
                else
                {
                    int handIndex = Rising.Hand(side);
                    if (hand.Planted == null) hand.Planted = new[] { fighter.X[handIndex * 3], home[1], fighter.X[handIndex * 3 + 2] };
                    if (hand.Step == null)
                    {
                        double drift = JsMath.Hypot(home[0] - hand.Planted[0], home[2] - hand.Planted[2]);
                        Hand other = s == 0 ? quad.Hands.R : quad.Hands.L;
                        Foot foot = fighter.Feet == null ? null : s == 0 ? fighter.Feet.L : fighter.Feet.R;
                        // At a walk: one hand at a time, after the foot of its own side has gone (or left far behind); at a gallop, as it falls behind.
                        bool allowed = gait == "gallop" || (other.Step == null && (foot?.Step != null || drift > reach * Laggard));
                        if (drift > reach && allowed)
                        {
                            double ahead = swing + half / Js.Max(speed, 1e-3);
                            hand.Step = new HandStep
                            {
                                From = (double[])hand.Planted.Clone(),
                                To = new[] { home[0] + fighter.RootVelocity[0] * ahead, home[1], home[2] + fighter.RootVelocity[1] * ahead },
                                T = 0, Seconds = swing,
                            };
                        }
                    }
                    if (hand.Step != null)
                    {
                        HandStep step = hand.Step;
                        step.T = Js.Min(1, step.T + dt / step.Seconds);
                        // (Aimed again while it is in the air, at where the stance will be when it lands.)
                        double ahead = (1 - step.T) * step.Seconds + half / Js.Max(speed, 1e-3);
                        step.To = new[] { home[0] + fighter.RootVelocity[0] * ahead, home[1], home[2] + fighter.RootVelocity[1] * ahead };
                        double[] at = V3.Lerp(step.From, step.To, step.T);
                        at[1] = home[1] + JsMath.Sin(System.Math.PI * step.T) * Lift * body.Arm;
                        place = at;
                        if (step.T >= 1)
                        {
                            hand.Planted = new[] { step.To[0], home[1], step.To[2] };
                            hand.Step = null;
                        }
                    }
                    else
                    {
                        hand.Planted[1] = home[1];
                        place = hand.Planted;
                    }
                }
                if (s == 0) placeL = place;
                else placeR = place;
            }
        }

        /// <summary>quadruped.js:257 quadState: the fighter's state on all fours, made when first wanted.</summary>
        private static Quad QuadState(Fighter fighter)
        {
            fighter.Quad ??= new Quad
            {
                Up = 1, Gait = "stand",
                Hands = new Sided<Hand> { L = new Hand { Planted = null, Step = null }, R = new Hand { Planted = null, Step = null } },
            };
            return fighter.Quad;
        }

        /// <summary>
        /// quadruped.js:267 quadPose (physics.js updateIntent, last): his rearing eased up or down as his body does it, and the intent
        /// blended by how far onto his hands he is.
        /// </summary>
        public static void QuadPose(World world, Fighter fighter, Intent intent, double dt)
        {
            Tables t = world.Tables;
            if (!GoesOnFours(world, fighter.Body)) return;
            QuadBody body = QuadBody(world, fighter.Body);
            Quad quad = QuadState(fighter);
            bool wanted = QuadWanted(world, fighter);
            // Up as fast as his legs lift him; down onto his hands as fast as he falls that far.
            quad.Up = wanted ? Js.Max(0, quad.Up - dt / body.DropSeconds) : Js.Min(1, quad.Up + dt / body.RearSeconds);
            if (fighter.State != "up") quad.Up = 1;
            double share = 1 - quad.Up;
            if (share <= 0)
            {
                quad.Hands.L.Planted = quad.Hands.R.Planted = null;
                quad.Hands.L.Step = quad.Hands.R.Step = null;
                return;
            }
            double H = fighter.Body.HeightM.Value;
            Lengths L = fighter.Body.Lengths;
            double full = L.Ankle + L.Thigh + L.Shank;
            double middle = (t.Pose.Pose.LeadFoot[1] - t.Pose.Pose.RearFoot[1]) / 2;
            // (desiredPose: a foot's distance from the middle is `middle` x H x width when the feet are evened out.)
            intent.Stance = BlendStanceOn(intent.Stance, 0, (full - body.HipHeight) / H, body.FeetOut / (middle * H), share);
            intent.Lean = (intent.Lean ?? double.NaN) * (1 - share) + body.Lean * share;
            intent.Dip = (intent.Dip ?? double.NaN) * (1 - share);
            intent.Twist = (intent.Twist ?? double.NaN) * (1 - share);
            intent.Shift = (intent.Shift ?? double.NaN) * (1 - share);
            if (JsTruth.Of(intent.RunArms)) intent.RunArms *= 1 - share;
            intent.HeadOffset = V3.Add(intent.HeadOffset ?? new double[] { 0, 0, 0 }, new[] { HeadForward * H * share, -HeadDown * H * share, 0 });
            intent.GuardTight = false;
            StepHands(t, fighter, body, dt, out double[] placeL, out double[] placeR);
            if (placeL != null)
            {
                double[] local = ToLocal(fighter, placeL);
                intent.LHand = intent.LHand != null ? V3.Lerp(intent.LHand, local, share) : share > 0.5 ? local : null;
            }
            if (placeR != null)
            {
                double[] local = ToLocal(fighter, placeR);
                intent.RHand = intent.RHand != null ? V3.Lerp(intent.RHand, local, share) : share > 0.5 ? local : null;
            }
        }

        /// <summary>
        /// quadruped.js:305 blendStanceOn: a stance blended toward the stance on all fours by `share` (`{ blade: 0, crouch, width, lean: 0,
        /// guardHeight: 0, stagger: 0, even: 1 }`, :286); a key `from` lacks is desiredPose's default (stagger 1, even 0, else 0).
        /// </summary>
        private static Stance BlendStanceOn(Stance from, double blade, double crouch, double width, double share)
        {
            return new Stance
            {
                Blade = from.Blade * (1 - share) + blade * share,
                Crouch = from.Crouch * (1 - share) + crouch * share,
                Width = from.Width * (1 - share) + width * share,
                Lean = from.Lean * (1 - share) + 0 * share,
                GuardHeight = from.GuardHeight * (1 - share) + 0 * share,
                Stagger = (from.Stagger ?? 1) * (1 - share) + 0 * share,
                Even = (from.Even ?? 0) * (1 - share) + 1 * share,
                Weight = from.Weight,
            };
        }

        /// <summary>quadruped.js:313 handsBase: where his hands are on the floor as a base (world): the middle of the two.</summary>
        public static double[] HandsBase(Fighter fighter) => V3.Scale(V3.Add(Point(fighter.X, P.LHand), Point(fighter.X, P.RHand)), 0.5);

        /// <summary>
        /// quadruped.js:318 styledCharge: whether a style's fighter is one whose charge is drawn by its style's `charge`. No style has a
        /// `charge` (StyleSpec has no such field: moves.js sets none), so `Boolean(undefined) && ...` is false before quadBearing is asked.
        /// </summary>
        public static bool StyledCharge(Fighter fighter) => false;
    }
}
