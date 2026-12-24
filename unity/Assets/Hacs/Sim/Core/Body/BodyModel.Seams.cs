// What the other modules read of a built body (body.js buildBody's result), implemented on BodyModel (slice C6b.3): stancefit.js's IStanceBody,
// handling.js's IHandlingBody, moves.js's IMoveBody, weapons.js's IBladeBody, maiming.js's IMaimBody and physiology.js's IStatsBody (its
// segments' IStatsSegment is on Segment, Core/Engine/Segment.cs: gen-shape lets only Core/Engine declare the Engine partials it fills,
// BodyModel's aside). press.js reads the body itself (C7.4a). Each member reads the field of its JS key (explicit implementations: the fields
// of the same names are the JS keys themselves). A number field the body lacks (null) reads NaN where the seam's member is a number, as the
// source's arithmetic reads undefined; null where the member is nullable (the reader's own `?? d`).
using Hacs.Sim.Body;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Engine
{
    public sealed partial class BodyModel : IStanceBody, IHandlingBody, IMoveBody, IBladeBody, IMaimBody, IStatsBody
    {
        /// <summary>
        /// stancefit.js's STANCE_FITS (a WeakMap by body): this body's entry, null until stanceAbility first sees him. A property, not a field:
        /// not a key of the body (the snapshot codec binds public fields only).
        /// </summary>
        public StanceFitValue StanceFitMemo { get; set; }

        /// <summary>The room his flesh takes (Body/BodyVolume.cs), made when first asked for. A property, as StanceFitMemo: not a key of the body.</summary>
        public BodyVolume VolumeMemo { get; set; }

        /// <summary>The armour he wears, place by place (Gear/ArmourBuild.cs), null where his kit's kind has none written. A property, as VolumeMemo.</summary>
        public Hacs.Sim.ArmourBuild WornBuild { get; set; }

        private static double Number(double? value) => value ?? double.NaN;

        private Segment SegmentAt(string key) => Segments != null && Segments.TryGetValue(key, out Segment segment) ? segment : null;

        // ---- stancefit.js ------------------------------------------------------------------------------------------------------------------
        double[] IStanceBody.MuscleForce => MuscleForce;
        double IStanceBody.MassKg => Number(MassKg);
        double? IStanceBody.Joints => Joints;
        double? IStanceBody.Training => Inputs?.Training;
        double? IStanceBody.UpperArmMass => SegmentAt("rUpperArm")?.Mass;
        double? IStanceBody.ForearmMass => SegmentAt("rForearm")?.Mass;
        double IStanceBody.Ankle => Lengths.Ankle;
        double IStanceBody.Shank => Lengths.Shank;
        double IStanceBody.Thigh => Lengths.Thigh;

        // ---- handling.js -------------------------------------------------------------------------------------------------------------------
        double[] IHandlingBody.StrikeForce => StrikeForce;
        double IHandlingBody.Reach => Number(Reach);
        double IHandlingBody.ArmourInertia => Load?.ArmKgm2 ?? 0;

        // ---- moves.js ----------------------------------------------------------------------------------------------------------------------
        double IMoveBody.HeightM => Number(HeightM);
        double IMoveBody.Reach => Number(Reach);
        double IMoveBody.Ankle => Lengths.Ankle;
        double IMoveBody.Shank => Lengths.Shank;
        double IMoveBody.Thigh => Lengths.Thigh;
        double IMoveBody.HeadRadius => Lengths.HeadRadius;

        // ---- weapons.js --------------------------------------------------------------------------------------------------------------------
        double IBladeBody.HeightM => Number(HeightM);
        double IBladeBody.Ankle => Lengths.Ankle;
        double IBladeBody.Shank => Lengths.Shank;
        double IBladeBody.Thigh => Lengths.Thigh;
        double IBladeBody.Trunk => Lengths.Trunk;

        // ---- maiming.js --------------------------------------------------------------------------------------------------------------------
        double? IMaimBody.BodyMassKg => BodyMassKg;
        double? IMaimBody.MassKg => MassKg;
        double? IMaimBody.Skill => Skill;
        double? IMaimBody.Courage => Gear?.Courage;

        // ---- physiology.js (deriveStats) ---------------------------------------------------------------------------------------------------
        BodyInputs IStatsBody.Inputs => Inputs;
        IStatsSegment IStatsBody.LThigh => SegmentAt("lThigh");
        IStatsSegment IStatsBody.RThigh => SegmentAt("rThigh");
        IStatsSegment IStatsBody.LShank => SegmentAt("lShank");
        IStatsSegment IStatsBody.RShank => SegmentAt("rShank");
        IStatsSegment IStatsBody.LUpperArm => SegmentAt("lUpperArm");
        IStatsSegment IStatsBody.RUpperArm => SegmentAt("rUpperArm");
        IStatsSegment IStatsBody.LForearm => SegmentAt("lForearm");
        IStatsSegment IStatsBody.RForearm => SegmentAt("rForearm");
        IStatsSegment IStatsBody.Trunk => SegmentAt("trunk");
        double IStatsBody.FatKg => Number(FatKg);
        double IStatsBody.TScore => Number(TScore);

        /// <summary>
        /// `body.composition` as C4a's SettledBody, the type IStatsBody names for it (one JS kind, two C# types: physiology.js's settleComposition
        /// result is the body's composition). A new SettledBody of the same figures; a fixed build's lacks `weight` and `weeks` (NaN) and `capped`.
        /// </summary>
        SettledBody IStatsBody.Composition => Composition == null ? null : new SettledBody
        {
            Lean = Composition.Lean,
            Fat = Composition.Fat,
            Weight = Number(Composition.Weight),
            BodyFat = Composition.BodyFat,
            Bmi = Composition.Bmi,
            Rmr = Composition.Rmr,
            Tdee = Composition.Tdee,
            Weeks = Number(Composition.Weeks),
            Capped = Composition.Capped.Kind == JsKind.String ? Composition.Capped.Text : null,
        };

        double? IStatsBody.BodyMassKg => BodyMassKg;
        double? IStatsBody.MassKg => MassKg;
        double IStatsBody.MuscleKg => Number(MuscleKg);
        double? IStatsBody.AgeQuality => AgeQuality;
        double IStatsBody.ThighLength => Lengths.Thigh;
        double IStatsBody.ShankLength => Lengths.Shank;
        double IStatsBody.StatureM => Number(StatureM);
    }
}
