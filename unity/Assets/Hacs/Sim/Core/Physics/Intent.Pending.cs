// Slice C7.3b (intent): what its code calls that is not its own, in one place, so integration is one file's work.
// (1) Placeholders (D20): the physics.js functions updateIntent, the poses and the punches call that others port (TA7, ta-core-7: opponentFor,
//     aimPoint, bladeFor; A2, a2-weapon-intent: the hands :480-910, the weapon's intent :1238-1893, the rider's reach), polegrip's seam on a
//     Weapon, and the audio's (audio/log.js): each throws NotPortedException naming its source line and owner, for I1b to swap.
// (2) Adapters to merged code: Fighter as overdraft.js's IOverdraftFighter (nothing on Fighter implements it yet; FieldWorks has the same),
//     and C7.2's verbatim copy of bladeFor (SolverPending), which I1b replaces with TA7's.
// (3) Census stand-ins (D19): keys the census never saw; deflect.js:96's event.big is a CensusGap throw (IntentDeflect.cs BreakOpen),
//     its tripwire IntentStandInTests.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class IntentFns
    {
        // ---- (1) placeholders (D20) ---------------------------------------------------------------------------------------------------------

        /// <summary>
        /// physics.js:1506 blendStance(from, to, share): two stances blended, `share` of `to` (A2). Left throwing by A8b-1 on the engine
        /// director's ruling 6: the stances become one class in lane A4f, which swaps this and the lunge's and the slump's (Intent.cs
        /// LungeStance, Intent.Poses.cs SlumpStance) with no StanceOf / StyleStance conversion.
        /// </summary>
        private static Stance BlendStance(World world, Stance from, Stance to, double share) => throw new NotPortedException("physics.js:1506 blendStance (A2)");

        // (fitToSaddle, coverArms, weaponIntent, pairedGun, runHand, couchedNear, inRiderArc and releaseWeapon are A2c's ports (WeaponIntentFns,
        // Hands, RiderReach), opponentFor and aimPoint TA7's (Arms), offHandSide PoleGrip's over the Weapon as IPoleWeapon: each call site calls
        // its port since A8b-1.)

        /// <summary>audio/log.js soundEvent(world, type, ...) (audio; only under world.ear).</summary>
        private static void SoundEvent(World world, string type) => throw new NotPortedException("audio/log.js:30 soundEvent '" + type + "' (audio)");

        /// <summary>audio/log.js soundVoice(world, fighter, kind, strength) (audio; only under world.ear).</summary>
        private static void SoundVoice(World world, Fighter fighter, string kind, double strength) => throw new NotPortedException("audio/log.js:214 soundVoice '" + kind + "' (audio)");

        // ---- (2) adapters ----------------------------------------------------------------------------------------------------------------

        /// <summary>overdraft.js:35 drawStamina(fighter, amount), on a Fighter.</summary>
        internal static void DrawStamina(World world, Fighter fighter, double amount) => Overdraft.DrawStamina(world.Tables.Config, fighter, amount);

        /// <summary>overdraft.js:12 overdraws(fighter), on a Fighter.</summary>
        internal static bool Overdraws(Fighter fighter) => Overdraft.Overdraws(fighter);

        /// <summary>
        /// A Fighter as IOverdraftFighter, the adapter of before A8b-1: the Fighter is one himself now (Engine/Fighter.Overdraft.cs) and every
        /// caller in this lane's files passes the man. Its last user is Contacts.Pending.cs:63 (takeWind; A8b-2's file): it goes with that line.
        /// </summary>
        internal sealed class StaminaOf : IOverdraftFighter
        {
            private readonly Fighter _fighter;

            public StaminaOf(Fighter fighter) { _fighter = fighter; }

            public bool Player => _fighter.Player == true;
            public bool Overdraw => _fighter.Overdraw == true;
            public double Stamina { get => _fighter.Stamina; set => _fighter.Stamina = value; }
            public double? FaintGrace => _fighter.FaintGrace;
            public bool FaintDue { get => JsTruth.Of(_fighter.FaintDue); set => _fighter.FaintDue = JsValue.Of(value); }
            public double? WindDebt { get => _fighter.WindDebt; set => _fighter.WindDebt = value ?? double.NaN; }
            public double? Blackout => _fighter.Blackout.Kind == JsKind.Number ? _fighter.Blackout.Number : (double?)null;
        }

        /// <summary>
        /// The census Intent as pose.js desiredPose reads it (IPoseIntent), and its Stance (IPoseStance): an adapter, as nothing on the engine's
        /// Intent or Stance implements the seams (findings/c7-3b.md, engine-gap pose). Numbers null for undefined or null; flags by their truth.
        /// </summary>
        internal sealed class PoseIntentOf : IPoseIntent
        {
            private readonly Intent _intent;

            public PoseIntentOf(Intent intent) { _intent = intent; }

            public IPoseStance Stance => _intent.Stance == null ? null : new PoseStanceOf(_intent.Stance);
            public double? Twist => _intent.Twist;
            public double? Dip => _intent.Dip;
            public double? Bank => _intent.Bank;
            public double? HipYaw => _intent.HipYaw;
            public double? HipRoll => _intent.HipRoll;
            public double? Lean => _intent.Lean;
            public double? Roll => _intent.Roll;
            public double? Shift => _intent.Shift;
            public double? Sway => _intent.Sway;
            public double? KneeOut => _intent.KneeOut;
            public double? WeaponReach => _intent.WeaponReach;
            public double? RunArms => _intent.RunArms;
            public double[] HeadOffset => _intent.HeadOffset;
            public double[] LHand => _intent.LHand;
            public double[] RHand => _intent.RHand;
            public double[] LElbow => _intent.LElbow;
            public double[] RElbow => _intent.RElbow;
            public double[] LFoot => _intent.LFoot;
            public double[] RFoot => _intent.RFoot;
            public double[] LKnee => _intent.LKnee;
            public double[] RKnee => _intent.RKnee;
            public double[] BladeDir => _intent.BladeDir;
            public double[] OffBladeDir => _intent.OffBladeDir;
            public bool Check => _intent.Check == true;
            public bool GuardTight => _intent.GuardTight == true;
            public bool WindingUp => _intent.WindingUp == true;
            public bool Swinging => _intent.Swinging == true;
            public bool OffWindingUp => _intent.OffWindingUp == true;
            public bool OffSwinging => _intent.OffSwinging == true;
            public ReachOut ReachOut => _intent.ReachOut;
            public Sided<double[]> GuardOffset => _intent.GuardOffset;
            public System.Collections.Generic.IReadOnlyList<string> WeaponArms => _intent.WeaponArms;
            public string PolearmRear => _intent.PolearmRear;
            public string OffArm => _intent.OffArm;
            public string ShieldArm => _intent.ShieldArm;
        }

        /// <summary>The census Stance as IPoseStance: its five numbers always held (the census types them so), the rest null where absent.</summary>
        internal sealed class PoseStanceOf : IPoseStance
        {
            private readonly Stance _stance;

            public PoseStanceOf(Stance stance) { _stance = stance; }

            public double? Blade => _stance.Blade;
            public double? Crouch => _stance.Crouch;
            public double? Width => _stance.Width;
            public double? Lean => _stance.Lean;
            public double? GuardHeight => _stance.GuardHeight;
            public double? Stagger => _stance.Stagger;
            public double? Even => _stance.Even;
            public double? Weight => _stance.Weight;
            public double[] GuardLead => _stance.Guard?.Lead;
            public double[] GuardRear => _stance.Guard?.Rear;
        }

        /// <summary>physics.js:452 bladeFor(fighter, spec): TA7's Arms.BladeFor (since A8b-1), under the name the punches call it by.</summary>
        internal static Weapon BladeFor(Fighter fighter, MoveSpec spec) => Arms.BladeFor(fighter, spec);
    }
}
