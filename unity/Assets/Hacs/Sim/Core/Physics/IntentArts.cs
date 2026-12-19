// Slice C7.3b (intent): src/physics/arts.js, the weapon arts' mechanics: a body turn carried into the blow, the coil, an art measured to its
// distance, a step back in the wind-up, a blow with the hilt or the beak, a hook's heave. ART_MECHANICS is the module's own numbers (consts here).
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class Arts
    {
        // arts.js:13 ART_MECHANICS: Lead .. HookSeconds, generated (Tools~/gen-intenttables.mjs, IntentTables.g.cs).

        private static double N(double? x) => x ?? double.NaN;

        /// <summary>arts.js turnsWithBlow(spec): whether an art's body turn carries the blow round with it (turned with the hands' sweep).</summary>
        public static bool TurnsWithBlow(MoveSpec spec)
        {
            if (!JsValueRead.Truthy(spec.Turn) || spec.Mode != "swing") return false;
            return Js.Sign(spec.Turn.Value) == Js.Sign(spec.To.Hand[2] - spec.From.Hand[2]);
        }

        /// <summary>
        /// arts.js turningMass(weaponSpec, armsKg, bodyKg, distance, armLength, back, along = 0): the effective mass (kg) a blow struck with the whole
        /// body turning through it meets its mark with at `distance` m along the weapon from the hand.
        /// </summary>
        public static double TurningMass(WeaponSpec weaponSpec, double armsKg, double bodyKg, double distance, double armLength, double back, double along = 0)
        {
            double reach = N(weaponSpec.Length) + N(weaponSpec.Handle);
            double mass = N(weaponSpec.Mass);
            double inertia = bodyKg * JsMath.Pow(TurningGyration, 2) + armsKg * JsMath.Pow(back + armLength * 0.45, 2)
                + (mass * reach * reach) / 12 + mass * JsMath.Pow(back + armLength + N(weaponSpec.Balance), 2);
            double turning = inertia / JsMath.Pow(back + armLength + System.Math.Abs(distance), 2);
            double total = mass + armsKg + bodyKg;
            return 1 / ((along * along) / total + (1 - along * along) / turning);
        }

        /// <summary>
        /// arts.js rangeOff(spec, aim, body, weaponSpec): how far (m) his man stands beyond the distance an art's head lands at (+ too far, − too
        /// near): the hands' place where the stroke meets its mark (weapons.js bladeTargets) against `range` of his reach before his hips.
        /// </summary>
        public static double RangeOff(World world, MoveSpec spec, double[] aim, BodyModel body, WeaponSpec weaponSpec)
        {
            double windup = N(spec.Windup);
            double[] middle = Weapons.BladeTargets(world.Memo.Weapons, spec, windup + (spec.Meet ?? 0.5) * (N(spec.ExtendUntil) - windup), aim, body, weaponSpec).Hand;
            return middle[0] - N(spec.Range) * N(body.Reach);
        }

        /// <summary>arts.js rangeDrive(punch): the legs' drive (× footwork speed, + in) while an art measures its distance through the wind-up, or null.</summary>
        public static double? RangeDrive(Punch punch)
        {
            if (punch == null || !JsValueRead.Truthy(punch.Spec.Range) || punch.Load > 0 || punch.T >= N(punch.Spec.Windup) - (punch.Spec.StepLead ?? 0) || !punch.RangeOff.HasValue) return null;
            return Js.Max(-RangeMost, Js.Min(RangeMost, RangeGain * punch.RangeOff.Value));
        }

        /// <summary>
        /// arts.js coiledTwist(spec, t, coil = spec.coil): the share of a stroke's `twist` the trunk takes at time `t` of a coiled art: from 0 to
        /// −coil through the wind-up, round to 1 by `lead` of the drive, eased back after the extension.
        /// </summary>
        public static double CoiledTwist(MoveSpec spec, double t, double coil)
        {
            double windup = N(spec.Windup);
            double extendUntil = N(spec.ExtendUntil);
            if (t < windup) return -coil * JsMath.Sin((t / Js.Max(1e-3, windup)) * System.Math.PI * 0.5);
            if (t < extendUntil)
            {
                double drive = Js.Min(1, (t - windup) / Js.Max(1e-3, (extendUntil - windup) * Lead));
                return -coil + (1 + coil) * JsMath.Sin(drive * System.Math.PI * 0.5);
            }
            return Js.Max(0, 1 - (t - extendUntil) / Js.Max(1e-3, N(spec.Duration) - extendUntil));
        }

        /// <summary>arts.js artTurn(punch): how far (rad, + to his right) a weapon art turns his whole body off his man at this moment of it.</summary>
        public static double ArtTurn(Punch punch)
        {
            MoveSpec spec = punch?.Spec;
            if (spec == null || !JsValueRead.Truthy(spec.Turn)) return 0;
            if (punch.Load > 0) return 0;
            double t = punch.T;
            double windup = N(spec.Windup);
            double turn = spec.Turn.Value;
            if (t < windup) return turn * JsMath.Sin((t / Js.Max(1e-3, windup)) * System.Math.PI * 0.5);
            double drive = Js.Min(1, (t - windup) / Js.Max(1e-3, (N(spec.ExtendUntil) - windup) * Lead));
            return turn * JsMath.Cos(drive * System.Math.PI * 0.5);
        }

        /// <summary>arts.js retreatDrive(punch): the legs' drive (× footwork speed, back) while an art steps back in its wind-up, or null.</summary>
        public static double? RetreatDrive(Punch punch)
        {
            if (punch == null || !JsValueRead.Truthy(punch.Spec.Retreat) || punch.Load > 0 || punch.T >= N(punch.Spec.Windup)) return null;
            return -punch.Spec.Retreat.Value;
        }

        /// <summary>
        /// arts.js strikeSpan(weapon, stroke): the stretch of the weapon (m along it from the main hand: [from, to]) that strikes in this stroke: the
        /// striking part, or for a blow with the hilt the pommel behind the hand.
        /// </summary>
        public static double[] StrikeSpan(Weapon weapon, Punch stroke)
        {
            WeaponSpec spec = weapon.Spec;
            if (stroke == null || !JsValueRead.Truthy(stroke.Spec.Hilt)) return new[] { N(spec.StrikeFrom), N(spec.Length) };
            return new[] { -(N(spec.Handle) + HiltKnobM), -(N(spec.Handle) - HiltGrip) };
        }

        /// <summary>StrikeSpan's two numbers laid in <paramref name="into"/>, not in a new array.</summary>
        public static void StrikeSpanInto(double[] into, Weapon weapon, Punch stroke)
        {
            WeaponSpec spec = weapon.Spec;
            if (stroke == null || !JsValueRead.Truthy(stroke.Spec.Hilt)) { into[0] = N(spec.StrikeFrom); into[1] = N(spec.Length); }
            else { into[0] = -(N(spec.Handle) + HiltKnobM); into[1] = -(N(spec.Handle) - HiltGrip); }
        }

        /// <summary>arts.js hiltKnob(): the pommel's radius (m).</summary>
        public static double HiltKnob() => HiltKnobM;

        /// <summary>arts.js hiltCrush(): the share of a mordhau's blow the quillon drives through armour.</summary>
        public static double HiltCrush() => CrossCrush;

        /// <summary>arts.js hiltMix(): how a blow with the pommel harms: all blunt (harmMix's shape; a fresh object each call).</summary>
        public static HarmMixResult HiltMix() => new HarmMixResult(HiltBlunt, 0, 0);

        /// <summary>arts.js beakMix(weaponSpec): how a weapon swung beak first harms: the weapon's own `beak` mix, no edge.</summary>
        public static HarmMixResult BeakMix(WeaponSpec weaponSpec) => new HarmMixResult(weaponSpec.Beak.Has("blunt") ? weaponSpec.Beak.Blunt : 0, 0, weaponSpec.Beak.Has("pierce") ? weaponSpec.Beak.Pierce : 0);

        /// <summary>arts.js hookPull(fighter): the impulse (N·s) of the arms' heave on a hook that has caught.</summary>
        public static double HookPull(Fighter fighter)
        {
            double[] hands = fighter.Body.StrikeForce;
            return HookSeconds * (hands[P.LHand] + hands[P.RHand]) * Js.Max(0.3, fighter.MotorScale);
        }
    }
}
