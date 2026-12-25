// B10b: a man cut through the trunk and his two parts (physics.js:10069 trunkHalf, :10101 stepHalves). A part is `Object.create(defender)`: a body of
// its own arrays (x, v, prev, invMass, radius, constraints, limp, atLimits, strain) that reads the rest of him. In C# it is a Fighter copied from
// him (AsHalf), with the arrays replaced, and the five numbers the JS puts on it (`real`, `rebuild`, `upper`) in a HalfPart. The snapshot cannot
// write such a man (simsnapshot.js throws on one, and SnapshotCodec as it does), so no JS record holds one and nothing here is a key of the
// source's fighter.
//
// B10d: what a part does not own it reads of him live, as the prototype's reads are (ReadLive, each substep before the part is stepped): his
// `air`, which groundStance writes every step (physics.js:4559) and integrate's damping reads on the part (physics.js:6698), above all.
using Hacs.Sim.Physics;

namespace Hacs.Sim.Engine
{
    /// <summary>What trunkHalf puts on a part: `real` (the particles that are his in it), `upper`, and `rebuild` ({ stub, anchor, scale, moved }: halfPoints).</summary>
    public sealed class HalfPart
    {
        public bool Upper;
        public int[] Real;
        public int Stub;
        public int Anchor;
        public double Scale;
        public int[] Moved;

        /// <summary>The keys of him the part has since written itself (own keys of the JS's part from that write on): ReadLive leaves them.</summary>
        public HalfOwn Own;
    }

    /// <summary>
    /// The keys a part, once stepped, may come to own by a write of its own (breakJoint on a limp part: a joint strained past breaking,
    /// physics.js:7362; and what it drops, fitToHands, physics.js:618). Every other write reachable on a part (its state is `out`) is to a
    /// key it owns from trunkHalf on, or to an object it shares with him (his `broken`, `damage`, a weapon's `held`).
    /// </summary>
    [System.Flags]
    public enum HalfOwn
    {
        None = 0,
        DamageVersion = 1,
        Fractured = 2,
        Shield = 4,
        OffWeapon = 8,
    }

    public sealed partial class Fighter
    {
        /// <summary>The part of a man cut in two that this Fighter is (null for a man).</summary>
        [NotInSnapshot] public HalfPart Part;

        /// <summary>
        /// `Object.create(this)`: a Fighter that is this man as he is now, with his own key log (a write to the part is not a write to him).
        /// The caller gives it its own arrays; ReadLive keeps the rest his.
        /// </summary>
        public Fighter AsHalf()
        {
            var half = (Fighter)MemberwiseClone();
            ((IJsKeyLogged)half).KeyLog = ((IJsKeyLogged)this).KeyLog?.Copy();
            half.Part = null;
            half._room = half._roomBefore = null;
            half._knockA = half._knockB = null;
            half._limitSlots = null;
            half._carrierA = half._carrierB = half._seatedVelocityA = half._seatedVelocityB = half._seatedRootA = half._seatedRootB = null;
            return half;
        }

        /// <summary>
        /// The prototype's reads (`Object.create(defender)`, physics.js:10074): every key of him that stepHalves reads on the part (relaxedTone,
        /// integrate, solveConstraints, solveJointLimits, collideGround, stopAtLimits, and all they call with it, branches dead for a man out
        /// included) and the part does not own, set to his value now. Called before each step of the part: between the part's steps only the
        /// world's step writes him, and a part's step writes only its own keys and the objects they share (stepHalves writes back his `x`, `v`
        /// and `prev`, whose arrays the part does not hold), so each read is his live value.
        /// Not read live: the part's own (trunkHalf's x, v, prev, invMass, radius, limp, motorScale, stillFor, atLimits, strain, limbCache,
        /// constraints, and `real`, `upper`, `rebuild`: Part); `limitStep`, which solveJointLimits writes on the part (physics.js:6932) before
        /// anything reads it; and a key in Part.Own. The storage fields are set, not the properties: a read through the prototype adds no key
        /// to the part.
        /// </summary>
        internal void ReadLive(Fighter man)
        {
            Id = man.Id;
            Body = man.Body;
            Root = man.Root;
            RootVelocity = man.RootVelocity;
            Yaw = man.Yaw;
            Intent = man.Intent;
            Desired = man.Desired;
            Targets = man.Targets;
            Feet = man.Feet;
            HitAt = man.HitAt;
            State = man.State;
            Stun = man.Stun;
            Stagger = man.Stagger;
            Dazed = man.Dazed;
            DazedFor = man.DazedFor;
            DownTimer = man.DownTimer;
            Stamina = man.Stamina;
            Concussion = man.Concussion;
            Knockdowns = man.Knockdowns;
            Injuries = man.Injuries;
            Style = man.Style;
            Punch = man.Punch;
            GuardHigh = man.GuardHigh;
            Slip = man.Slip;
            Defence = man.Defence;
            LegDamage = man.LegDamage;
            Damage = man.Damage;
            Broken = man.Broken;
            Weapon = man.Weapon;
            Arena = man.Arena;
            ShieldPose = man.ShieldPose;
            Trauma = man.Trauma;
            TraumaDue = man.TraumaDue;
            LastHitBy = man.LastHitBy;
            LastWoundedBy = man.LastWoundedBy;
            BloodLost = man.BloodLost;
            Gunshot = man.Gunshot;
            Pin = man.Pin;
            Finisher = man.Finisher;
            LowStrike = man.LowStrike;
            Rise = man.Rise;
            SidearmDrawn = man.SidearmDrawn;
            SaddleDrawn = man.SaddleDrawn;
            Severed = man.Severed;
            SeveredCapsules = man.SeveredCapsules;
            Vessels = man.Vessels;
            MaimShock = man.MaimShock;
            MaimShockAt = man.MaimShockAt;
            CutParts = man.CutParts;
            DiedAt = man.DiedAt;
            Crawling = man.Crawling;
            Net = man.Net;
            Adrenaline = man.Adrenaline;
            Mount = man.Mount;
            Lift = man.Lift;
            Carrier = man.Carrier;
            Air = man.Air;
            LandedAt = man.LandedAt;
            Jump = man.Jump;
            JumpLandedAt = man.JumpLandedAt;
            Player = man.Player;
            RunPose = man.RunPose;
            Heat = man.Heat;
            StoredCold = man.Cold;
            StoredDiveRollShapes = man.DiveRollShapes;
            StoredSeated = man.Seated;
            StoredDiveRoll = man.DiveRoll;
            StoredAirSince = man.AirSince;
            StoredAirEnd = man.AirEnd;
            StoredKneel = man.Kneel;
            StoredColdHarm = man.ColdHarm;
            HalfOwn own = Part.Own;
            if ((own & HalfOwn.DamageVersion) == 0) DamageVersion = man.DamageVersion;
            if ((own & HalfOwn.Fractured) == 0) Fractured = man.Fractured;
            if ((own & HalfOwn.Shield) == 0) Shield = man.Shield;
            if ((own & HalfOwn.OffWeapon) == 0) OffWeapon = man.OffWeapon;
        }

        /// <summary>
        /// After a step of the part: a key of HalfOwn it wrote is its own from now on (the JS's `half.k = v` makes an own key). Each such write
        /// leaves a value other than his (damageVersion one more, a new `fractured` where he had none, the shield or off blade let go to
        /// null), and he is not written while the part steps, so a value not his is the part's write.
        /// </summary>
        internal void KeepOwnWrites(Fighter man)
        {
            if (DamageVersion != man.DamageVersion) Part.Own |= HalfOwn.DamageVersion;
            if (!ReferenceEquals(Fractured, man.Fractured)) Part.Own |= HalfOwn.Fractured;
            if (!ReferenceEquals(Shield, man.Shield)) Part.Own |= HalfOwn.Shield;
            if (!ReferenceEquals(OffWeapon, man.OffWeapon)) Part.Own |= HalfOwn.OffWeapon;
        }
    }
}
