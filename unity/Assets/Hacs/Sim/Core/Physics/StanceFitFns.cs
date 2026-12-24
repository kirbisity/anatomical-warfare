// src/stancefit.js (slice C4b): how this body stands the stance its style asks for. STANCE_FIT is an instance (StanceFitTable), passed as the first
// argument. The source's WeakMap of fits by body is a memo kept on the body itself through the seam (IStanceBody.StanceFitMemo): the same key identity as
// the WeakMap (per body object), as D11 does for ballistics' projectiles.
// IS THE MEMO TRANSPARENT? Only if no body field the fit reads changes after the first stanceAbility on that body. One writer exists: battlegeneral.js:137
// bump() multiplies body.muscleForce (and strikeForce, motorForce) in place by BATTLE_GENERAL.strength, and body.skill. Traced: bump runs only from
// armGenerals, called once from sim.js:86 straight after createWorld and before any step; every stanceAbility/armHold/fitStance/kickCeiling caller is a step
// path (updateIntent physics.js:3350 from the step :5110, heldOut :1703/:1715 from it, life.js idleMotion :61 from :3353), and createWorld/createFighter/
// armFighter call none of them (createFighter only makes lifePhases, :172). Guards added by addGuards are not bumped. So bump precedes the first reading on
// every path in src. The memo is transparent for those paths; a caller that stepped a world and then called armGenerals would see the stale first reading,
// as the JS does. (physics.js:7830 also replaces body.inputs on a helmet knock-off; training is unchanged by it.)
// The seams are implemented by explicit interface implementation on the engine's BodyModel (its generated MassKg, Reach, Joints ... are double? and Inputs/
// Segments/Lengths are objects, so the members of IStanceBody and IHandlingBody cannot share their names): `double IStanceBody.MassKg => MassKg ?? NaN`, etc.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    // stancefit.js:10 STANCE_FIT is StanceFitTable (StanceFitLegs, StanceFitArms, StanceFitKick), generated (Tools~/gen-handlingtables.mjs,
    // Physics/StanceFitTables.g.cs).

    /// <summary>What stanceAbility returns, `{ legs, armForce, armKg, kick }`: one object per body (the memo).</summary>
    public sealed class StanceFitValue
    {
        public double Legs;
        public double ArmForce;
        public double ArmKg;
        public double Kick;
    }

    /// <summary>
    /// The body fields stancefit.js reads. A field the body lacks is null (JS undefined, where the source reads it with `?.` and `??`).
    /// </summary>
    // SEAM (C6b.3): body.js's BodyModel implements this; StanceFitMemo is a plain property on it (not bound to a JS key: the codec and the snapshot skip it).
    public interface IStanceBody
    {
        /// <summary>`body.muscleForce` (indexed by particle); null where absent.</summary>
        double[] MuscleForce { get; }
        double MassKg { get; }
        /// <summary>`body.joints`; null where absent (read as 1).</summary>
        double? Joints { get; }
        /// <summary>`body.inputs?.training`; null where absent (read as 0.5).</summary>
        double? Training { get; }
        /// <summary>`body.segments?.rUpperArm?.mass`; null where absent (read as 2).</summary>
        double? UpperArmMass { get; }
        /// <summary>`body.segments?.rForearm?.mass`; null where absent (read as 1.5).</summary>
        double? ForearmMass { get; }
        /// <summary>`body.lengths.ankle`, `.shank`, `.thigh`.</summary>
        double Ankle { get; }
        double Shank { get; }
        double Thigh { get; }
        /// <summary>The STANCE_FITS WeakMap's entry for this body: null until stanceAbility first sees him.</summary>
        StanceFitValue StanceFitMemo { get; set; }
    }

    public static class StanceFitFns
    {
        private const double G = 9.81;

        private static double HeldShare(double value) => Js.Max(0, Js.Min(1, value));

        // `body.muscleForce?.[index] ?? 0`: an absent row or an entry past its end is undefined.
        private static double MuscleAt(double[] row, int index) => row != null && index < row.Length ? row[index] : 0;

        // A JS truthy test of a number that may be undefined.
        private static bool Truthy(double? x) => x.HasValue && x.Value != 0 && !double.IsNaN(x.Value);

        /// <summary>What this body can hold, fresh: { legs (deep-stance share), armForce, armKg (see armHold), kick (a kick's lift, rad) }. Memoised per body.</summary>
        public static StanceFitValue StanceAbility(StanceFitTable t, IStanceBody body)
        {
            StanceFitValue fit = body.StanceFitMemo;
            if (fit != null) return fit;
            double legs = MuscleAt(body.MuscleForce, P.LKnee) / (body.MassKg * G) / t.Legs.Reference;
            double joints = Js.Coalesce(body.Joints, 1);
            double training = Js.Coalesce(body.Training, 0.5);
            double supple = JsMath.Pow(joints, 2) * (t.Kick.Trained[0] + t.Kick.Trained[1] * training) * HeldShare(legs / t.Kick.LegsFull);
            fit = new StanceFitValue
            {
                Legs = HeldShare(legs / t.Legs.Full) * JsMath.Pow(joints, t.JointPower),
                ArmForce = MuscleAt(body.MuscleForce, P.RHand),
                ArmKg = Js.Coalesce(body.UpperArmMass, 2) + Js.Coalesce(body.ForearmMass, 1.5),
                Kick = Js.Max(t.Kick.Least, t.Kick.Lift * Js.Min(1, supple)),
            };
            body.StanceFitMemo = fit;
            return fit;
        }

        /// <summary>Fatigue's share of what he can hold (stamina 0 to 1; the source's default is 1).</summary>
        public static double FreshShare(StanceFitTable t, double stamina = 1) => t.Spent + (1 - t.Spent) * HeldShare(stamina);

        /// <summary>How much of an arm held out he can keep up (0 to 1), holding `heldKg` in the hand (a weapon), at this stamina.</summary>
        public static double ArmHold(StanceFitTable t, IStanceBody body, double heldKg = 0, double stamina = 1)
        {
            StanceFitValue fit = StanceAbility(t, body);
            double ratio = fit.ArmForce / (G * (fit.ArmKg + heldKg));
            return HeldShare(ratio / t.Arms.Full) * FreshShare(t, stamina);
        }

        /// <summary>
        /// A style's stance as this body holds it: the crouch beyond the free knee-bend, and the weight's lean onto one foot, scaled by what his legs
        /// and joints hold at this stamina. The stance itself where he holds all of it (identity: a style's table object, engine-review RULING-6),
        /// else a copy (`{ ...stance }`, Stance.Copy) with `crouch`, `weight` and `guardHeight` changed.
        /// </summary>
        public static Stance FitStance(StanceFitTable t, Stance stance, IStanceBody body, double stamina = 1, PoseRoom room = null)
        {
            if (stance == null) return stance;
            double hold = StanceAbility(t, body).Legs * FreshShare(t, stamina);
            // (The fists held up at the face are the arms held up too: what his shoulders cannot keep there sinks, `guardDrop` of his
            // height for none at all.)
            double arms = ArmHold(t, body, 0, stamina);
            if (hold >= 1 && arms >= 1) return stance;
            double free = t.Legs.Free;
            Stance fitted = room != null ? room.Copy(stance) : stance.Copy();
            // (`stance.crouch > free`: an absent crouch, NaN, is not.)
            if (stance.Crouch > free)
            {
                fitted.Crouch = free + (stance.Crouch - free) * Js.Min(1, hold);
                fitted.JsSet("crouch");
            }
            if (Truthy(stance.Weight))
            {
                fitted.Weight = stance.Weight.Value * Js.Min(1, hold);
            }
            fitted.GuardHeight = (Holds(stance, "guardHeight", stance.GuardHeight) ? stance.GuardHeight : 0) - t.GuardDrop * (1 - arms);
            fitted.JsSet("guardHeight");
            return fitted;
        }

        /// <summary>
        /// `stance[key] ?? ...` for a core number (a census `double`, never null): whether the stance holds the key. By its key log where it has
        /// one (a key held NaN is held: `NaN ?? 0` is NaN); else by the number, an absent census double being NaN (engine-review RULING-6 R6.3).
        /// </summary>
        private static bool Holds(Stance stance, string key, double value)
        {
            JsKeyLog log = ((IJsKeyLogged)stance).KeyLog;
            return log != null ? log.Has(key) : !double.IsNaN(value);
        }

        /// <summary>
        /// The highest a kick's foot (or a chambered knee, with the thigh's length) goes, local height (m) over his floor. `length` null is the
        /// source's default, his thigh and shank.
        /// </summary>
        public static double KickCeiling(StanceFitTable t, IStanceBody body, double? length = null)
        {
            double reachLength = length ?? body.Thigh + body.Shank;
            double hip = body.Ankle + body.Shank + body.Thigh;
            return hip + reachLength * JsMath.Sin(Js.Min(System.Math.PI / 2, StanceAbility(t, body).Kick));
        }
    }
}
