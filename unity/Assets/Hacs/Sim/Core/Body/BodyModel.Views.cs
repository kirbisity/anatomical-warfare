// RACE's implementation of the engine contract's rig view (Engine/BoutViews.cs IRigView) on the body as built: explicit members over BodyModel's
// own fields, a partial class beside BodyModel's others (BodyModel is declared only in Core/Body/BodyModel*.cs). The rest of the views are
// Engine/Views.cs.
namespace Hacs.Sim.Engine
{
    public sealed partial class BodyModel : IRigView
    {
        TableRecord IRigView.Inputs => Inputs;
        // (a body as built has each; an absent one reads as the JS's undefined does in arithmetic: NaN)
        double IRigView.HeightM => HeightM ?? double.NaN;
        double IRigView.StatureM => StatureM ?? double.NaN;
        double IRigView.MuscleKg => MuscleKg ?? double.NaN;
        double IRigView.BodyMassKg => BodyMassKg ?? double.NaN;
        double IRigView.MassKg => MassKg ?? double.NaN;
        double IRigView.FatKg => FatKg ?? double.NaN;
        double IRigView.Ffmi => Ffmi ?? double.NaN;
        double IRigView.NeckIndex => NeckIndex ?? double.NaN;
        double IRigView.Bmi => Composition?.Bmi ?? double.NaN;

        double IRigView.Length(string name)
        {
            if (Lengths == null) return double.NaN;
            switch (name)
            {
                case "ankle": return Lengths.Ankle;
                case "shank": return Lengths.Shank;
                case "thigh": return Lengths.Thigh;
                case "trunk": return Lengths.Trunk;
                case "neckToHead": return Lengths.NeckToHead;
                case "hipSpan": return Lengths.HipSpan;
                case "headRadius": return Lengths.HeadRadius;
                case "upperArm": return Lengths.UpperArm;
                case "elbowToWrist": return Lengths.ElbowToWrist;
                case "wristToFist": return Lengths.WristToFist;
                case "shoulderSpan": return Lengths.ShoulderSpan;
                case "forearmToFist": return Lengths.ForearmToFist;
                default: return double.NaN;
            }
        }

        IRigSegmentView IRigView.Segment(string name) => Segments != null && Segments.TryGetValue(name, out Segment segment) ? segment : null;
    }
}
