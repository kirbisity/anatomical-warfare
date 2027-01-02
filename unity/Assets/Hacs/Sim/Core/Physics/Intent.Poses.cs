// Slice C7.3b (intent): the poses a state of his asks for (physics.js 3687-4129), in the source's order: easePose, rallyPose, slumpPose,
// tendingPose, painPose, finisherPose, kneelLegs, onKnees, stoopPose, stoopShift, kneelPose, crawlPose, crawlStance, startCrawl, crawlingAway,
// inFight, hostile, legBroken, armGone, legGone, limbGone, runCarry, weaveHead, applyDefence. Each state is read through one reader
// (needs/c7-3b.md). E4c's census typed four: `kneel` (KneelState) and `rally` (RallyState) are fields of their class; `lowStrike` and
// `tending` stay the JsValue E4a gave them, holding a LowStrikeState and a TendingState ([JsAny]: other slices' lines read the JsValue).
// `ease` is still untyped (only the page sets world.roam): absent reads as the source's undefined, present throws.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class IntentFns
    {
        // ---- the untyped states, read (D19 / needs/c7-3b.md) ---------------------------------------------------------------------------------

        /// <summary>`fighter.ease` (story/scenes/stage.js): `{ stance?, lean?, twist?, roll?, hipYaw?, headOffset?, hands?: { l?, r? }, bladeDir?, offBladeDir? }`.</summary>
        internal sealed class EaseState
        {
            public Stance Stance;
            public double? Lean, Twist, Roll, HipYaw;
            public double[] HeadOffset, BladeDir, OffBladeDir;
            public Sided<double[]> Hands;
        }

        private static NotPortedException Untyped(string key, string line) =>
            new NotPortedException("physics.js:" + line + " reads fighter." + key + ", an untyped JsValue in the census (needs/c7-3b.md)");

        private static EaseState EaseOf(Fighter fighter) => fighter.Ease.IsNullish ? null : throw Untyped("ease", "3688 easePose");

        /// <summary>`fighter.rally` (command.js:300 `{ since, until }`), or null.</summary>
        private static RallyState RallyOf(Fighter fighter) => fighter.Rally;

        /// <summary>`fighter.tending.t` (the seconds he has been at it: levelmode/items.js:42 `{ t: 0, seconds }`).</summary>
        private static double TendingT(Fighter fighter) => ((TendingState)fighter.Tending.Object).T;

        /// <summary>`fighter.kneel` (levelmode/awareness.js:345, :1331; ending.js:393), or null.</summary>
        private static KneelState KneelOf(Fighter fighter) => fighter.Kneel;

        /// <summary>`fighter.lowStrike` (lowstrike.js:206), or null (undefined, or null: :212).</summary>
        private static LowStrikeState LowStrikeOf(Fighter fighter) => fighter.LowStrike.IsNullish ? null : (LowStrikeState)fighter.LowStrike.Object;

        /// <summary>`fighter.lowStrike?.stoop` as `> 0` reads it: undefined (false) when he has none.</summary>
        private static double LowStrikeStoop(Fighter fighter)
        {
            LowStrikeState low = LowStrikeOf(fighter);
            return low == null ? double.NaN : low.Stoop;
        }

        /// <summary>
        /// A pose of updateIntent's run alone on the intent held at fighter.intent (the stage probes, probes-c7-3b.mjs recordStages, put the
        /// intent being built there for their records): `applyDefence` or `runCarry`.
        /// </summary>
        public static void PoseStage(World world, Fighter fighter, string stage, double dt)
        {
            if (stage == "applyDefence") ApplyDefence(world, fighter, fighter.Intent, dt);
            else if (stage == "runCarry") RunCarry(world, fighter, fighter.Intent, dt);
            else throw new System.ArgumentException("no pose stage " + stage, nameof(stage));
        }

        // ---- the poses -----------------------------------------------------------------------------------------------------------------------

        /// <summary>physics.js:3688 easePose(fighter, intent): a story scene's man standing at ease, the guard let go.</summary>
        private static void EasePose(World world, Fighter fighter, Intent intent)
        {
            EaseState ease = EaseOf(fighter);
            double H = N(fighter.Body.HeightM);
            if (ease.Stance != null) throw new NotPortedException("physics.js:3692 `{ ...intent.stance, ...ease.stance }`: a stance spread over another (the keys of the scene's stance)");
            intent.Lean += ease.Lean ?? 0;
            intent.Twist += ease.Twist ?? 0;
            if (JsValueRead.Truthy(ease.Roll))
            {
                intent.Roll = (intent.Roll ?? 0) + ease.Roll.Value;
                Key(intent, "roll");
            }
            if (JsValueRead.Truthy(ease.HipYaw))
            {
                intent.HipYaw = (intent.HipYaw ?? 0) + ease.HipYaw.Value;
                Key(intent, "hipYaw");
            }
            if (ease.HeadOffset != null) SetHand(intent, "headOffset", fighter.Vec.Add(intent.HeadOffset ?? fighter.Vec.Of(0, 0, 0), fighter.Vec.Scale(ease.HeadOffset, H)));
            for (int k = 0; k < 2; k++) // ['l', 'r']
            {
                double[] hand = ease.Hands == null ? null : k == 0 ? ease.Hands.L : ease.Hands.R;
                if (hand != null) SetHand(intent, (k == 0 ? "l" : "r") + "Hand", fighter.Vec.Scale(hand, H));
            }
            if (ease.BladeDir != null) SetHand(intent, "bladeDir", ease.BladeDir);
            if (ease.OffBladeDir != null) SetHand(intent, "offBladeDir", ease.OffBladeDir);
            if (ease.Hands != null)
            {
                intent.TwoHanded = false;
                Key(intent, "twoHanded");
                intent.WeaponArms = null;
                intent.JsSet("weaponArms");
                KeyNull(intent, "weaponArms");
                intent.OffArm = null;
                intent.JsSet("offArm");
                KeyNull(intent, "offArm");
                intent.GuardTight = false;
            }
        }

        /// <summary>physics.js:3722 rallyPose(world, fighter, intent): his weapon (or his hand) raised overhead a moment, rallying his men.</summary>
        private static void RallyPose(World world, Fighter fighter, Intent intent)
        {
            CfgWorldRally spec = Cw(world).Rally;
            RallyState rally = RallyOf(fighter);
            if (world.Time >= rally.Until)
            {
                fighter.Rally = null;
                fighter.JsSet("rally");
                return;
            }
            bool busy = fighter.Punch != null || fighter.Defence != null || fighter.Crawling == true || fighter.Clinch != null || fighter.Pickup != null || fighter.Pin != null || fighter.Throwing != null
                || fighter.Netted != null || fighter.Caught != null || fighter.Climbing != null || KneelOf(fighter) != null || fighter.Reloading == true || fighter.Finisher != null;
            if (fighter.State != FighterStates.Up || busy || fighter.Desired == null) return;
            double rising = (world.Time - rally.Since) / spec.Rise;
            double falling = (rally.Until - world.Time) / spec.Fall;
            double linear = Js.Max(0, Js.Min(1, Js.Min(rising, falling)));
            double share = linear * linear * (3 - 2 * linear);
            Weapon weapon = fighter.Weapon != null && fighter.Weapon.Held ? fighter.Weapon : null;
            string side = weapon?.Main ?? "r";
            bool both = weapon != null && intent.TwoHanded == true;
            Lengths L = fighter.Body.Lengths;
            double arm = (L.UpperArm + L.ForearmToFist) * spec.Reach;
            double[] shoulder = fighter.Desired[side == "l" ? P.LShoulder : P.RShoulder];
            double ahead = spec.Ahead * arm;
            double across = both ? -shoulder[2] : 0;
            double[] raised = { shoulder[0] + ahead, shoulder[1] + JsMath.Sqrt(Js.Max(0, arm * arm - ahead * ahead - across * across)), shoulder[2] + across };
            string key = side + "Hand";
            SetHand(intent, key, Hand(intent, key) != null ? fighter.Vec.Lerp(Hand(intent, key), raised, share) : raised);
            if (weapon == null) return;
            double[] up = fighter.Vec.Normalize(spec.Dir);
            SetHand(intent, "bladeDir", intent.BladeDir != null ? fighter.Vec.Normalize(fighter.Vec.Lerp(intent.BladeDir, up, share)) : up);
            intent.PolearmRear = null;
            intent.JsSet("polearmRear");
            KeyNull(intent, "polearmRear");
            if (both) SetHand(intent, weapon.Off + "Hand", fighter.Vec.Add(Hand(intent, key), fighter.Vec.Scale(intent.BladeDir, N(Weapons.OffHandAlong(weapon.Spec, weapon.Half == true)) * PoleGrip.OffHandSide(weapon))));
        }

        /// <summary>physics.js:3759 slumpPose(world, fighter, intent, runPose): the man played, overdrawn, hunched and staggering.</summary>
        private static void SlumpPose(World world, Fighter fighter, Intent intent, double runPose)
        {
            if (fighter.State != FighterStates.Up || fighter.Mount != null || fighter.Crawling == true || fighter.Pin != null || fighter.Finisher != null) return;
            double depth = Overdraft.OverdraftDepth(world.Tables.Config, fighter.Stamina) * (1 - runPose);
            if (depth <= 0) return;
            CfgWorldOverdraft spec = Cw(world).Overdraft;
            CfgWorldOverdraftPosture post = spec.Posture;
            double H = N(fighter.Body.HeightM);
            intent.Stance = SlumpStance(world, intent.Stance, depth);
            intent.Lean += post.Hunch * depth;
            intent.Dip += post.Dip * depth;
            intent.HeadOffset = fighter.Vec.Add(intent.HeadOffset, fighter.Vec.Of(post.HeadForward * H * depth, -post.HeadDrop * H * depth, 0));
            if (fighter.Punch == null && fighter.Clinch == null && fighter.Pickup == null && fighter.Pain == null && !JsValueRead.Truthy(fighter.Tending) && fighter.Netted == null)
            {
                for (int k = 0; k < 2; k++) // ['l', 'r']
                {
                    string key = (k == 0 ? "l" : "r") + "Hand";
                    if (Hand(intent, key) != null) SetHand(intent, key, fighter.Vec.Add(Hand(intent, key), fighter.Vec.Of(0, -post.HandDrop * H * depth, 0)));
                }
            }
            double stagger = Js.Max(0, (depth - spec.Stagger.From) / (1 - spec.Stagger.From));
            if (stagger > 0)
            {
                double time = world.Time * System.Math.PI * 2;
                double slow = JsMath.Sin(time * spec.Stagger.Hz[0] + fighter.Id * 1.3);
                double quick = JsMath.Sin(time * spec.Stagger.Hz[1] + fighter.Id * 2.6);
                intent.Shift += spec.Stagger.Shift * stagger * slow;
                intent.HeadOffset = fighter.Vec.Add(intent.HeadOffset, fighter.Vec.Of(0, 0, spec.Stagger.Head * H * stagger * quick));
                intent.Roll = (intent.Roll ?? 0) + spec.Stagger.Roll * stagger * quick;
                Key(intent, "roll");
            }
        }

        /// <summary>:3767 blendStance({ lean: POSE.forwardLean, crouch: POSE.crouch, guardHeight: 0, ...intent.stance }, post.stance, depth).</summary>
        private static Stance SlumpStance(World world, Stance stance, double depth)
        {
            PoseTable pose = world.Tables.Pose.Pose;
            CfgWorldOverdraftPostureStance to = Cw(world).Overdraft.Posture.Stance;
            // `{ lean: POSE.forwardLean, crouch: POSE.crouch, guardHeight: 0, ...intent.stance }`: the three keys first, the stance's own over
            // them and its other keys after, in its order.
            Stance from = stance.Copy();
            JsKeyLog own = ((IJsKeyLogged)stance).KeyLog;
            if (!(own != null ? own.Has("lean") : !double.IsNaN(stance.Lean))) from.Lean = pose.ForwardLean;
            if (!(own != null ? own.Has("crouch") : !double.IsNaN(stance.Crouch))) from.Crouch = pose.Crouch;
            if (!(own != null ? own.Has("guardHeight") : !double.IsNaN(stance.GuardHeight))) from.GuardHeight = 0;
            if (own != null)
            {
                JsKeyLog keys = JsKeyLog.Of("lean", "crouch", "guardHeight");
                for (int i = 0; i < own.Count; i++) keys.Set(own.KeyAt(i), own.UndefinedAt(i));
                ((IJsKeyLogged)from).KeyLog = keys;
            }
            // blendStance(from, post.stance, depth) (physics.js:1506): `{ ...from }`, then the posture's three keys (lean, crouch, guardHeight,
            // config.js:770), each `from`'s own (it holds all three) eased to the posture's.
            Stance blended = from.Copy();
            blended.Lean = from.Lean * (1 - depth) + to.Lean * depth;
            blended.JsSet("lean");
            blended.Crouch = from.Crouch * (1 - depth) + to.Crouch * depth;
            blended.JsSet("crouch");
            blended.GuardHeight = from.GuardHeight * (1 - depth) + to.GuardHeight * depth;
            blended.JsSet("guardHeight");
            return blended;
        }

        /// <summary>physics.js:3795 tendingPose(fighter, intent): bent over a wound, the hands to it.</summary>
        private static void TendingPose(World world, Fighter fighter, Intent intent)
        {
            CfgWorld w = Cw(world);
            double share = Js.Min(1, TendingT(fighter) / 0.25);
            double H = N(fighter.Body.HeightM);
            intent.Dip += w.Tend.Dip * share;
            intent.Lean += w.Tend.Lean * share;
            SetHand(intent, "lHand", fighter.Vec.Lerp(intent.LHand ?? fighter.Vec.Of(0.2 * H, 0.6 * H, 0.12 * H), fighter.Vec.Of(0.16 * H, 0.56 * H, 0.1 * H), share));
            SetHand(intent, "rHand", fighter.Vec.Lerp(intent.RHand ?? fighter.Vec.Of(0.2 * H, 0.6 * H, -0.12 * H), fighter.Vec.Of(0.12 * H, 0.6 * H, -0.04 * H), share));
            SetHand(intent, "bladeDir", fighter.Vec.Of(0.3, -1, 0));
            intent.OffBladeDir = null;
            intent.JsSet("offBladeDir");
            KeyNull(intent, "offBladeDir");
        }

        /// <summary>physics.js:3811 painPose(fighter, intent): doubled over a pain, the free hand to the hurt.</summary>
        private static void PainPose(World world, Fighter fighter, Intent intent)
        {
            double share = Whip.PainShare(world.Tables, fighter);
            if (share <= 0) return;
            double H = N(fighter.Body.HeightM);
            Lengths L = fighter.Body.Lengths;
            CfgWorldPain spec = Cw(world).Pain;
            intent.Dip += spec.Dip * share;
            intent.Lean += spec.Lean * share;
            intent.Twist = 0;
            intent.GuardTight = false;
            if (share > 0.5)
            {
                for (int k = 0; k < 2; k++) // [['l', 1], ['r', -1]]
                {
                    string side = k == 0 ? "l" : "r";
                    double sign = k == 0 ? 1 : -1;
                    SetHand(intent, Fighters.KneeKey(side), fighter.Vec.Of(0.08 * H, L.Ankle + 0.02, sign * 0.1 * H));
                    SetHand(intent, Fighters.FootKey(side), fighter.Vec.Of(0.08 * H - L.Shank * 0.95, L.Ankle, sign * 0.11 * H));
                }
            }
            string free = fighter.Weapon != null && fighter.Weapon.Held ? (fighter.Weapon.Main == "r" ? "l" : "r") : "l";
            CapsuleCacheList capsule = CapsuleKeyed(world, fighter, fighter.Pain.Key) ?? CapsuleKeyed(world, fighter, "trunk");
            double[][] ends = Capsules.CapsuleEnds(fighter, capsule);
            double[] hurt = Fighters.ToLocal(fighter.Vec, fighter, fighter.Vec.Lerp(ends[0], ends[1], 0.5));
            SetHand(intent, free + "Hand", fighter.Vec.Lerp(Hand(intent, free + "Hand") ?? hurt, hurt, share));
            if (fighter.Weapon != null && fighter.Weapon.Held) SetHand(intent, "bladeDir", fighter.Vec.Of(0.4, -1, 0));
            if (fighter.OffWeapon != null && fighter.OffWeapon.Held) SetHand(intent, "offBladeDir", fighter.Vec.Of(0.4, -1, 0));
        }

        /// <summary>`capsules(fighter).find((entry) => entry.key === key)` (a fresh call each time, as the source makes it).</summary>
        private static CapsuleCacheList CapsuleKeyed(World world, Fighter fighter, string key)
        {
            List<CapsuleCacheList> list = Capsules.Of(world.Tables, fighter);
            for (int i = 0; i < list.Count; i++) if (list[i].Key == key) return list[i];
            return null;
        }

        /// <summary>physics.js:3842 finisherPose(fighter, intent): kneeling over the man on the floor, by the finisher's share.</summary>
        private static void FinisherPose(World world, Fighter fighter, Intent intent)
        {
            CfgWorld w = Cw(world);
            double share = fighter.Finisher.Kneeling;
            intent.Dip += w.Pin.Dip * share;
            intent.Lean += w.Pin.Lean * share;
            intent.GuardTight = false;
            KneelLegs(fighter, intent);
        }

        /// <summary>physics.js:3851 kneelLegs(fighter, intent): both knees down on the floor before him, shins back, feet behind.</summary>
        internal static void KneelDown(Fighter fighter, Intent intent) => KneelLegs(fighter, intent);

        private static void KneelLegs(Fighter fighter, Intent intent)
        {
            double H = N(fighter.Body.HeightM);
            Lengths L = fighter.Body.Lengths;
            for (int k = 0; k < 2; k++) // [['l', 1], ['r', -1]]
            {
                string side = k == 0 ? "l" : "r";
                double sign = k == 0 ? 1 : -1;
                SetHand(intent, Fighters.KneeKey(side), fighter.Vec.Of(0.06 * H, L.Ankle + 0.02, sign * 0.1 * H));
                SetHand(intent, Fighters.FootKey(side), fighter.Vec.Of(0.06 * H - L.Shank * 0.95, L.Ankle, sign * 0.11 * H));
            }
        }

        /// <summary>
        /// physics.js:3861 onKnees(fighter): down on his knees (the finisher's kneel, a scene's, a blow at a man on the floor that takes him to
        /// his knees): `Boolean(fighter.finisher?.kneeling || fighter.kneel || (fighter.lowStrike?.kneels &amp;&amp; fighter.lowStrike.stoop &gt; 0))`.
        /// </summary>
        public static bool OnKnees(Fighter fighter)
        {
            if (fighter.Finisher != null && JsValueRead.Truthy(fighter.Finisher.Kneeling)) return true;
            if (KneelOf(fighter) != null) return true;
            if (fighter.Clinch?.Neck != null && fighter.Clinch.Neck.Low > NeckHold.KneelsFrom) return true;
            LowStrikeState low = LowStrikeOf(fighter);
            return low != null && low.Kneels && low.Stoop > 0;
        }

        /// <summary>physics.js:3869 stoopPose(fighter, intent): bent to strike low (lowstrike.js), on his knees if the stroke takes him there.</summary>
        private static void StoopPose(World world, Fighter fighter, Intent intent)
        {
            LowStrikeState state = LowStrikeOf(fighter);
            CfgWorldLowStrike spec = Cw(world).LowStrike;
            intent.Dip += spec.Dip * state.Stoop;
            intent.Lean += spec.Lean * state.Stoop;
            if (state.Kneels) KneelLegs(fighter, intent);
        }

        /// <summary>physics.js:3881 stoopShift(fighter, stoop): how far his head and shoulders go forward and down, stooped so (his frame).</summary>
        public static double[] StoopShift(World world, Fighter fighter, double stoop)
        {
            CfgWorldLowStrike spec = Cw(world).LowStrike;
            double trunk = fighter.Body.Lengths.Trunk;
            StyleSpec style = Arms.StyleOf(world.Tables, fighter.Style);
            double upright = style?.Stance?.Lean ?? world.Tables.Pose.Pose.ForwardLean;
            double bent = upright + spec.Lean * stoop;
            return new[] { trunk * (JsMath.Sin(bent) - JsMath.Sin(upright)), -spec.Dip * stoop * N(fighter.Body.HeightM) + trunk * (JsMath.Cos(bent) - JsMath.Cos(upright)), 0 };
        }

        /// <summary>physics.js:3894 kneelPose(fighter, intent): a scene's kneel (levelmode/ending.js), the hands where it puts them.</summary>
        private static void KneelPose(World world, Fighter fighter, Intent intent)
        {
            CfgWorld w = Cw(world);
            KneelState kneel = KneelOf(fighter);
            double share = kneel.Share; // `kneel.share ?? 1`: every source literal writes share (the census: always a number)
            intent.Dip += w.Pin.Dip * share;
            intent.Lean += (w.Pin.Lean + (kneel.Lean ?? 0)) * share;
            intent.GuardTight = false;
            KneelLegs(fighter, intent);
            if (kneel.Hands == null) return;
            SetHand(intent, "lHand", Fighters.ToLocal(fighter.Vec, fighter, kneel.Hands[0]));
            SetHand(intent, "rHand", Fighters.ToLocal(fighter.Vec, fighter, kneel.Hands[1]));
            intent.Twist = 0;
            intent.TwoHanded = false;
            Key(intent, "twoHanded");
            SetHand(intent, "bladeDir", fighter.Vec.Of(-0.5, -1, -0.6));
            intent.OffBladeDir = null;
            intent.JsSet("offBladeDir");
            KeyNull(intent, "offBladeDir");
        }

        // A slow breast stroke at the water's face, his head up (Unity's own; Fighter.Swims): the hands from the breast out before him, round and back, one stroke in SwimSeconds. In
        // shares of his height, in his stance's own frame; a swimmer's soles are held so that the water stands at his collar bones (StageWade).
        private const double SwimSeconds = 2.4;

        private static void SwimPose(World world, Fighter fighter, Intent intent)
        {
            double H = N(fighter.Body.HeightM), u = world.Time / SwimSeconds + fighter.Id * 0.37;
            u -= System.Math.Floor(u);
            // (out before him in the first third, round and wide to four fifths, in again to the breast)
            double ahead, wide, high;
            if (u < 0.35) { double t = Eased(u / 0.35); ahead = 0.15 + 0.2 * t; wide = 0.06; high = 0.78 + 0.08 * t; }
            else if (u < 0.8) { double t = Eased((u - 0.35) / 0.45); ahead = 0.35 - 0.21 * t; wide = 0.06 + 0.27 * JsMath.Sin(t * System.Math.PI * 0.62); high = 0.86 - 0.04 * t; }
            else { double t = Eased((u - 0.8) / 0.2); ahead = 0.14 + 0.01 * t; wide = 0.06 + 0.27 * JsMath.Sin(System.Math.PI * 0.62) * (1 - t); high = 0.82 - 0.04 * t; }
            SetHand(intent, "lHand", fighter.Vec.Of(ahead * H, high * H, wide * H));
            SetHand(intent, "rHand", fighter.Vec.Of(ahead * H, high * H, -wide * H));
            intent.GuardTight = false;
            intent.TwoHanded = false;
            Key(intent, "twoHanded");
        }

        private static double Eased(double t) => t * t * (3 - 2 * t);

        /// <summary>physics.js:3911 crawlPose(fighter, intent, dt): on hands and knees, the limbs stepping in turn as fast as he goes.</summary>
        private static void CrawlPose(World world, Fighter fighter, Intent intent, double dt)
        {
            CfgWorld w = Cw(world);
            CfgWorldCrawl spec = w.Crawl;
            double H = N(fighter.Body.HeightM);
            Lengths L = fighter.Body.Lengths;
            double turning = Js.Max(-1, Js.Min(1, fighter.CrawlTurn ?? 0));
            double pace = Js.Max(Js.Min(1, JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]) / (spec.Speed * w.FootSpeed)), System.Math.Abs(turning) * spec.TurnOnSpot * 2);
            fighter.CrawlPhase = ((fighter.CrawlPhase ?? 0) + System.Math.PI * 2 * spec.StrideHz * pace * dt) % (System.Math.PI * 2);
            fighter.JsSet("crawlPhase");
            double swing = JsMath.Sin(fighter.CrawlPhase.Value) * spec.Stride * H;
            double lift = Js.Max(0, JsMath.Cos(fighter.CrawlPhase.Value)) * 0.03 * H * pace;
            intent.Dip += spec.Dip;
            intent.Lean += spec.Lean;
            double low = fighter.CrawlLow;
            if (low > 0)
            {
                // Flat under something (Roots.CrawlUnder): the hips and the trunk down to its shape, the head stretched forward in line with the back.
                CrawlShape shape = CrawlShapeOf(world, fighter, low);
                double stands = L.Ankle + L.Shank + L.Thigh;
                intent.Dip = (stands - shape.Hips) / H - (intent.Stance?.Crouch ?? world.Tables.Pose.Pose.Crouch);
                intent.Lean = shape.Lean - (intent.Stance?.Lean ?? world.Tables.Pose.Pose.ForwardLean);
                SetHand(intent, "headOffset", fighter.Vec.Of(low * L.NeckToHead * 0.92, shape.HeadUp - L.NeckToHead, fighter.CrawlLooks * low * L.NeckToHead * 0.45));
            }
            intent.Twist = 0;
            intent.TwoHanded = false;
            Key(intent, "twoHanded");
            // (A blow from his knees, WORLD.crawl.strike: its arm is his; the other is on the floor.)
            string striking = fighter.Punch?.Weak != null ? world.Tables.Body.Particles[(int)N(fighter.Punch.Limb)].Substring(0, 1) : null;
            if (striking != "r")
            {
                intent.BladeDir = null;
                intent.JsSet("bladeDir");
                KeyNull(intent, "bladeDir");
            }
            if (striking != "l")
            {
                intent.OffBladeDir = null;
                intent.JsSet("offBladeDir");
                KeyNull(intent, "offBladeDir");
            }
            intent.GuardTight = false;
            CrawlSpread stance = CrawlStance(world, fighter.Body);
            for (int k = 0; k < 2; k++) // [['l', 1], ['r', -1]]
            {
                string side = k == 0 ? "l" : "r";
                double sign = k == 0 ? 1 : -1;
                double step = sign * swing * (1 + sign * turning * spec.TurnStride);
                if (low > 0)
                {
                    // On his belly the thighs lie out beside him and are drawn up in turn, the shins behind them; the hands reach out ahead of his shoulders in turn.
                    double drawn = 0.75 + 0.35 * JsMath.Sin(fighter.CrawlPhase.Value) * sign, down = L.Ankle * 0.6;
                    double kx = -JsMath.Cos(drawn) * L.Thigh * 0.95, kz = L.HipSpan / 2 + JsMath.Sin(drawn) * L.Thigh * 0.95;
                    double reach = L.Trunk + 0.09 * H - step * 1.4;
                    SetHand(intent, Fighters.KneeKey(side), fighter.Vec.Of(Mix(0.02 * H + step, kx, low), Mix(L.Ankle + 0.02 + (sign > 0 ? lift : 0), down + 0.02, low), sign * Mix(stance.Knee, kz, low)));
                    SetHand(intent, Fighters.FootKey(side), fighter.Vec.Of(Mix(0.02 * H + step - L.Shank * 0.95, kx - L.Shank * 0.9, low), Mix(L.Ankle, down, low), sign * Mix(stance.Foot, kz * 0.75, low)));
                    if (side != striking) SetHand(intent, Fighters.HandKey(side), fighter.Vec.Of(Mix(0.3 * H - step, reach, low), Mix(0.05 * H + (sign < 0 ? lift : 0), 0.03 * H, low), sign * Mix(stance.Hand, stance.Hand * 1.25, low)));
                    continue;
                }
                SetHand(intent, Fighters.KneeKey(side), fighter.Vec.Of(0.02 * H + step, L.Ankle + 0.02 + (sign > 0 ? lift : 0), sign * stance.Knee));
                SetHand(intent, Fighters.FootKey(side), fighter.Vec.Of(0.02 * H + step - L.Shank * 0.95, L.Ankle, sign * stance.Foot));
                if (side != striking) SetHand(intent, Fighters.HandKey(side), fighter.Vec.Of(0.3 * H - step, 0.05 * H + (sign < 0 ? lift : 0), sign * stance.Hand));
            }
        }

        private static double Mix(double a, double b, double share) => a + (b - a) * share;

        /// <summary>The trunk of a man creeping (Unity's own): how high his hips are over the floor, how far his trunk leans over from upright (rad), how high his head's middle is over his neck.</summary>
        public struct CrawlShape
        {
            public double Hips, Lean, HeadUp;
        }

        /// <summary>
        /// The trunk's shape as he creeps: from hands and knees (`low` 0: WORLD.crawl's dip and lean) to flat on his belly (1), where his own trunk's depth holds hips and neck off the
        /// floor (his skin's, with what he wears: the simulation's body has it), the neck a little higher than the hips and the head low before it.
        /// </summary>
        public static CrawlShape CrawlShapeOf(World world, Fighter fighter, double low)
        {
            CfgWorldCrawl spec = Cw(world).Crawl;
            PoseTable pose = world.Tables.Pose.Pose;
            double H = N(fighter.Body.HeightM);
            Lengths L = fighter.Body.Lengths;
            double hips = L.Ankle + L.Shank + L.Thigh - (pose.Crouch + spec.Dip) * H, lean = pose.ForwardLean + spec.Lean;
            if (!(low > 0)) return new CrawlShape { Hips = hips, Lean = lean, HeadUp = L.NeckToHead };
            double belly = fighter.Radius[P.Pelvis] + 0.03, chest = Js.Max(belly, fighter.Radius[P.Neck] + 0.06) + 0.03;
            double flat = JsMath.Acos(Js.Max(-1, Js.Min(1, (chest - belly) / L.Trunk)));
            return new CrawlShape { Hips = Mix(hips, belly, low), Lean = Mix(lean, flat, low), HeadUp = Mix(L.NeckToHead, L.NeckToHead * 0.3, low) };
        }

        /// <summary>crawlStance's result: the knees', the feet's and the hands' distance out from his middle (m).</summary>
        public struct CrawlSpread
        {
            public double Knee, Foot, Hand;
        }

        /// <summary>physics.js:3947 crawlStance(body): on all fours, his knees, feet and hands as far apart as his thighs and arms need.</summary>
        public static CrawlSpread CrawlStance(World world, BodyModel body)
        {
            CfgWorldCrawl spec = Cw(world).Crawl;
            double thigh = body.Segments["lThigh"].SkinRadius;
            double arm = body.Segments["lUpperArm"].SkinRadius;
            double knee = body.Lengths.HipSpan / 2 + Js.Max(0, thigh - spec.LeanThigh) * spec.ThighApart;
            return new CrawlSpread { Knee = knee, Foot = knee + spec.FootOut * N(body.HeightM), Hand = body.Lengths.ShoulderSpan / 2 + arm * spec.ArmApart };
        }

        /// <summary>physics.js:3959 startCrawl(world, fighter, reason, { keep }): down to crawl, all else let go, the weapon dropped unless kept.</summary>
        public static bool StartCrawl(World world, Fighter fighter, string reason, bool keep = false)
        {
            if (fighter.Crawling == true || fighter.State == FighterStates.Out) return false;
            fighter.Crawling = true;
            fighter.CrawlLow = 0;
            fighter.JsSet("crawling");
            fighter.Punch = null;
            fighter.JsSet("punch");
            fighter.Rush = null;
            fighter.JsSet("rush");
            fighter.Clinch = null;
            fighter.JsSet("clinch");
            fighter.Pin = null;
            fighter.JsSet("pin");
            fighter.Pickup = null;
            fighter.JsSet("pickup");
            fighter.Defence = null;
            fighter.JsSet("defence");
            fighter.Running = false;
            fighter.JsSet("running");
            if (fighter.Weapon != null && fighter.Weapon.Held && !keep && fighter.Player != true) Hands.ReleaseWeapon(world, fighter, "dropped", new double[] { 0, 0, 0 });
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "crawl", Fighter = fighter.Id, Effects = new List<string> { reason } });
            return true;
        }

        /// <summary>physics.js:3977 crawlingAway(fighter): crawling, and not by his own choice.</summary>
        public static bool CrawlingAway(Fighter fighter) => fighter.Crawling == true && fighter.CrawlChosen != true;

        /// <summary>physics.js:3982 inFight(fighter): still in the fight (not out, fled, dormant, floored, nor crawling away).</summary>
        public static bool InFight(Fighter fighter) =>
            !Js.SameText(fighter.State, FighterStates.Out) && fighter.Fled != true && fighter.Dormant != true && fighter.Floored != true && !(fighter.Crawling == true && fighter.Walking != true && fighter.CrawlChosen != true);

        /// <summary>physics.js:3991 hostile(first, second): of different corners, neither grey.</summary>
        public static bool Hostile(Fighter first, Fighter second) => !Js.SameText(first.Corner, second.Corner) && !Js.SameText(first.Corner, "grey") && !Js.SameText(second.Corner, "grey");

        /// <summary>physics.js:3996 legBroken(fighter): a knee or a hip broken, or a leg cut off.</summary>
        public static bool LegBroken(World world, Fighter fighter)
        {
            if (fighter.Broken.Contains("lKnee") || fighter.Broken.Contains("rKnee") || fighter.Broken.Contains("lHip") || fighter.Broken.Contains("rHip")) return true;
            if (fighter.Severed == null) return false;
            for (int i = 0; i < fighter.Severed.Count; i++) if (world.Tables.LeafBody.LegCuts.Contains(fighter.Severed[i].Joint)) return true;
            return false;
        }

        /// <summary>physics.js:4001 armGone(fighter, side): C7.1's port of it (Arms.ArmGone), the one copy.</summary>
        public static bool ArmGone(World world, Fighter fighter, string side) => Arms.ArmGone(world.Tables, fighter, side);

        /// <summary>physics.js:4006 legGone(fighter, side): that knee or hip broken, or that leg cut off.</summary>
        public static bool LegGone(World world, Fighter fighter, string side)
        {
            if (fighter.Broken.Contains(Fighters.KneeKey(side)) || fighter.Broken.Contains(Fighters.HipKey(side))) return true;
            if (fighter.Severed == null) return false;
            for (int i = 0; i < fighter.Severed.Count; i++) if (fighter.Severed[i].Side == side && world.Tables.LeafBody.LegCuts.Contains(fighter.Severed[i].Joint)) return true;
            return false;
        }

        /// <summary>physics.js:4011 limbGone(fighter, limb): the arm or the leg a limb's particle (`lHand`, `rFoot`...) is on, gone.</summary>
        public static bool LimbGone(World world, Fighter fighter, string limb)
        {
            if (string.IsNullOrEmpty(limb) || (limb[0] != 'l' && limb[0] != 'r')) return false;
            string side = limb.Substring(0, 1);
            if (limb.Contains("Hand") || limb.Contains("Elbow") || limb.Contains("Shoulder")) return ArmGone(world, fighter, side);
            if (limb.Contains("Foot") || limb.Contains("Knee") || limb.Contains("Hip")) return LegGone(world, fighter, side);
            return false;
        }

        /// <summary>`desiredPose(fighter.body, { stance: intent.stance })`: his guard with nothing else asked, in his room.</summary>
        private static List<double[]> GuardOf(World world, Fighter fighter, Intent intent)
        {
            PoseRoom room = fighter.Room;
            room.StanceOnly.Stance = intent.Stance;
            return Pose.DesiredPose(world.Engine.Physics.Vec, world.Tables, fighter.Body, room.Posed.Over(room.StanceOnly), room.Vec, room.Guard);
        }

        /// <summary>physics.js:4024 runCarry(world, fighter, intent, dt): the free hands swung low as he walks or runs clear of a fight, and let down as he stands clear of one.</summary>
        private static void RunCarry(World world, Fighter fighter, Intent intent, double dt)
        {
            CfgWorld w = Cw(world);
            CfgWorldRunCarry spec = w.RunCarry;
            double speed = fighter.RootVelocity == null ? JsMath.Hypot(0, 0) : JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]);
            double nearest = fighter.NearestFoe ?? double.PositiveInfinity;
            bool busy = fighter.Punch != null || fighter.Clinch != null || fighter.Pin != null || fighter.Pickup != null || fighter.Defence != null || fighter.Crawling == true || KneelOf(fighter) != null || fighter.State != FighterStates.Up;
            bool running = (fighter.Running == true || speed > spec.RunningSpeed) && !busy;
            double want = (fighter.Walking == true || fighter.RunPose > 0.5) && !busy ? 1 : running && nearest > spec.GuardFrom ? Js.Min(1, (nearest - spec.GuardFrom) / (spec.RelaxFrom - spec.GuardFrom)) * RunPace(world, fighter) : 0;
            // Standing, with no foe near: his guard comes down too, armed or not (the fight won, or not yet met). A foe is any man against him
            // who is not out, on his feet or not; near, as a runner's guard has it (guardFrom to relaxFrom), from where that man will be by
            // the time a guard is up (1 / ease seconds, at the speed he closes). Not while he holds his guard up on purpose or turns a blow,
            // nor while that man strikes. Only the hands nothing has asked for: one levelling a bow, loading, or held to a wound stays.
            bool atEase = want == 0 && !running && !busy && fighter.Mount == null && !fighter.AimAt.HasValue && fighter.Reloading != true && !(fighter.GuardHigh > 0)
                && !Deflect.Deflecting(world, fighter, world.Time);
            fighter.ClearFor = 0;
            if (atEase)
            {
                Fighter foe = RiderReach.NearestFoe(world, fighter);
                double off = double.PositiveInfinity;
                if (foe != null)
                {
                    double ex = foe.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], ez = foe.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2];
                    off = JsMath.Hypot(ex, ez);
                    double closing = off > 1e-6 ? -((foe.V[P.Pelvis * 3] - fighter.V[P.Pelvis * 3]) * ex + (foe.V[P.Pelvis * 3 + 2] - fighter.V[P.Pelvis * 3 + 2]) * ez) / off : 0;
                    off = foe.Punch != null ? 0 : off - Js.Max(0, closing) / spec.Ease;
                }
                fighter.ClearFor = off;
                want = off > spec.GuardFrom ? Js.Min(1, (off - spec.GuardFrom) / (spec.RelaxFrom - spec.GuardFrom)) : 0;
            }
            if (fighter.Began == 0)
            {
                fighter.Began = 1;
                if (atEase) fighter.Carry = want;
            }
            fighter.Carry = (fighter.Carry ?? 0) + (want - (fighter.Carry ?? 0)) * Js.Min(1, spec.Ease * dt);
            fighter.JsSet("carry");
            if (fighter.Carry < 0.02) return;
            double H = N(fighter.Body.HeightM);
            // (`held`, a set of his weapon arms and his shield's: only ever asked for a side.)
            double pace = fighter.Walking == true || atEase ? Js.Min(1, speed / w.FootSpeed) : 1;
            List<double[]> guard = null;
            double stride = pace * JsMath.Sin(world.Time * System.Math.PI * 2 * (fighter.Walking == true && !running ? w.Walk.StrideHz : w.Walk.RunStrideHz) + fighter.Id);
            for (int k = 0; k < 2; k++) // [['l', 1], ['r', -1]]
            {
                string side = k == 0 ? "l" : "r";
                double sign = k == 0 ? 1 : -1;
                if (intent.WeaponArms != null && intent.WeaponArms.Contains(side) || fighter.Shield != null && k == 0) continue;
                if (atEase && Hand(intent, Fighters.HandKey(side)) != null) continue;
                double[] swinging = fighter.RunPose > 0 ? WeaponIntentFns.RunHand(world.Tables, fighter, "free", side) : fighter.Vec.Of(0.04 * H + sign * stride * spec.Swing * H, 0.52 * H, sign * 0.19 * H);
                // (Let down and not running, the free arm HANGS, swinging with his step if he walks: Hanging. The place above is a runner's, by the belt with the elbow square;
                // standing with both fists there before him was the "crouched with fists before them" of the men who wait.)
                if (!(fighter.RunPose > 0)) swinging = Hanging(fighter, side, swinging);
                guard ??= GuardOf(world, fighter, intent);
                double[] had = Hand(intent, Fighters.HandKey(side));
                double[] low = fighter.Vec.Lerp(had ?? guard[side == "l" ? P.LHand : P.RHand], swinging, fighter.Carry.Value);
                SetHand(intent, Fighters.HandKey(side), low);
                // (Swung or let down at his side: as much of the point as is that goes with his hips, HandsAtHisSide. A runner's hands are
                // placed for his run as it is, crouch and all: WeaponIntentFns.RunHand.)
                if (!(fighter.RunPose > 0)) fighter.Room.AtSide(side, low, fighter.Room.IsAtSide(side, had) ? 1 : fighter.Carry.Value);
            }
            intent.GuardTight = intent.GuardTight == true && fighter.Carry < 0.5;
        }

        /// <summary>
        /// Where a hand let down HANGS (Unity's own): the fist under its shoulder as the pose has it, clear of his side by a finger or two, the arm all but straight (0.97 of its length, the reach a hand has
        /// elsewhere), as far ahead as <paramref name="low"/> asked; never above <paramref name="low"/>, which is returned where the pose is not yet known.
        /// </summary>
        internal static double[] Hanging(Fighter fighter, string side, double[] low)
        {
            if (fighter.Desired == null) return low;
            double[] shoulder = fighter.Desired[side == "l" ? P.LShoulder : P.RShoulder];
            double hang = shoulder[1] - 0.97 * (fighter.Body.Lengths.UpperArm + fighter.Body.Lengths.ForearmToFist);
            return hang < low[1] ? fighter.Vec.Of(low[0], hang, shoulder[2] + (side == "l" ? 0.02 : -0.02) * N(fighter.Body.HeightM)) : low;
        }

        /// <summary>physics.js:4057 weaveHead(world, fighter, intent, dt): a boxer's head slipping side to side, in range of his man.</summary>
        private static void WeaveHead(World world, Fighter fighter, Intent intent, double dt)
        {
            CfgWorld w = Cw(world);
            double amount = Arms.StyleOf(world.Tables, fighter.Style).HeadMovement ?? 0;
            // (Asked who he fights only if his style moves its head: the same answer, a search of the crowd spared for the rest.)
            if (!JsValueRead.Truthy(amount)) return;
            Fighter opponent = Arms.OpponentFor(world, fighter);
            if (opponent == null) return;
            double distance = V3.Length(fighter.Vec.Sub(fighter.Vec.Point(opponent.X, P.Pelvis), fighter.Vec.Point(fighter.X, P.Pelvis)));
            bool engaged = distance < fighter.Body.Reach + opponent.Body.Reach + w.Weave.Range && fighter.Punch == null && fighter.Clinch == null && fighter.Rush == null;
            fighter.Weave = (fighter.Weave ?? 0) + ((engaged ? 1 : 0) - (fighter.Weave ?? 0)) * Js.Min(1, w.Weave.EaseRate * dt);
            fighter.JsSet("weave");
            if (fighter.Weave < 0.01) return;
            double H = N(fighter.Body.HeightM);
            double time = world.Time * System.Math.PI * 2;
            double phase = fighter.Id * 1.7;
            double wave = JsMath.Sin(time * w.Weave.Hz + phase) + 0.45 * JsMath.Sin(time * w.Weave.Hz * 2.3 + phase * 2);
            double across = JsMath.Tanh(2.2 * wave);
            double size = amount * w.Weave.Size * H * fighter.Weave.Value * (0.4 + 0.6 * N(fighter.Body.Inputs.Exercise)) * (0.5 + 0.5 * fighter.Stamina);
            intent.HeadOffset = fighter.Vec.Add(intent.HeadOffset, fighter.Vec.Of(0, -size * 0.6 * (1 - across * across), size * across));
            intent.Dip += w.Weave.KneeDip * amount * fighter.Weave.Value * (1 - across * across);
        }

        /// <summary>physics.js:4078 applyDefence(fighter, intent, dt): the defence under way, its pose by its arc, and its end.</summary>
        private static void ApplyDefence(World world, Fighter fighter, Intent intent, double dt)
        {
            CfgWorld w = Cw(world);
            Defence defence = fighter.Defence;
            if (defence == null) return;
            defence.T += dt * (fighter.Wading?.Act ?? 1);
            double H = N(fighter.Body.HeightM);
            double u = Js.Min(1, defence.T / defence.Seconds);
            double arc = JsMath.Sin(System.Math.PI * u);
            if (defence.Name == "roll")
            {
                intent.Dip += 0.07 * arc;
                CfgWorldHeadMovementRoll roll = w.HeadMovement.Roll;
                intent.HeadOffset = fighter.Vec.Add(intent.HeadOffset, fighter.Vec.Of(0, -roll.Down * H * arc, defence.Side * roll.Across * H * JsMath.Cos(System.Math.PI * u)));
            }
            else if (defence.Name == "parry" && fighter.Punch == null)
                SetHand(intent, "lHand", fighter.Vec.Add(GuardOf(world, fighter, intent)[P.LHand], fighter.Vec.Of(0.06 * H * arc, -0.02 * H, -0.1 * H * arc)));
            else if (defence.Name == "leanBack")
            {
                intent.Lean -= 0.35 * arc;
                intent.Shift -= 0.04 * arc;
            }
            else if (defence.Name == "check" && fighter.Punch == null)
            {
                intent.Check = arc > 0.2;
                Key(intent, "check");
            }
            else if (defence.Name == "stepBack") fighter.Move = -1;
            else if (defence.Name == "sidestep")
            {
                fighter.Move = 0;
                fighter.Strafe = 0;
                fighter.JsSet("strafe");
            }
            else if (defence.Name == "evade")
            {
                CfgWorldEvade rule = w.Evade;
                fighter.Move = 0;
                fighter.Strafe = 0;
                fighter.JsSet("strafe");
                double thrown = Js.Min(1, u / rule.Snap);
                double swing = JsMath.Sin((System.Math.PI / 2) * thrown) * (u > 0.7 ? Js.Max(0, (1 - u) / 0.3) : 1);
                if (defence.Kind == "duck")
                {
                    intent.Dip += rule.Duck.Dip * swing;
                    intent.Lean += rule.Duck.Lean * swing;
                    intent.HeadOffset = fighter.Vec.Add(intent.HeadOffset, fighter.Vec.Of(0, -rule.Duck.Head * H * swing, defence.Side * rule.Duck.Across * H * swing));
                }
                else
                {
                    intent.Dip += rule.Step.Dip * swing;
                    intent.HeadOffset = fighter.Vec.Add(intent.HeadOffset, new[] { defence.Kind == "back" ? -rule.Step.Lean * H * swing : 0, -rule.Step.Lower * H * swing, defence.Kind == "aside" ? defence.Side * rule.Step.Lean * H * swing : 0 });
                }
            }
            if (defence.T >= defence.Seconds)
            {
                if (defence.Name == "stepBack" || defence.Name == "sidestep" || defence.Name == "evade") fighter.Move = 0;
                fighter.Defence = null;
                fighter.JsSet("defence");
            }
        }
    }
}
