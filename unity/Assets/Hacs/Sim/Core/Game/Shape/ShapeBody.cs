// Slice B2b: the body's shape, one C# copy (the engine director's review 4, section 5): what src/sculpt.js, skinrules.js, loftbody.js's base parts
// and basebody.js read of a man, as plain numbers. No contract, no engine type: the producer fills it from the contract's rig view
// (Game/Frames/HrplBody.cs), the base rigs' reference man is generated (BaseShapeTables.g.cs), and the viewer can fill it from its own records.
using System;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Shape
{
    /// <summary>A segment of body.js's body (body.segments[key]): its radii (m) to the skin and to the muscle, and its tissue's shares.</summary>
    public sealed class ShapeSegment
    {
        public double SkinRadius;
        public double MuscleRadius;
        public double Muscle;
        public double Fat;
    }

    /// <summary>
    /// A man's body as the shape reads it (body.js buildBody's result): the inputs' few keys, his measures and masses, his lengths (body.lengths) and
    /// segments (body.segments) by their keys. An absent number is NaN, as the JS's undefined is in arithmetic.
    /// </summary>
    public sealed class ShapeBody
    {
        // (looked up by key, never walked: OrderedMap, the core's one map, ENGINE-ARCHITECTURE's no-iteration-order rule)
        private readonly OrderedMap<string, ShapeSegment> _segments = new OrderedMap<string, ShapeSegment>();
        private readonly OrderedMap<string, double> _lengths = new OrderedMap<string, double>();

        /// <summary>Gives the body its segment body.segments[key]; returns the body.</summary>
        public ShapeBody WithSegment(string key, ShapeSegment segment)
        {
            _segments[key] = segment;
            return this;
        }

        /// <summary>Gives the body its length body.lengths[name] (m); returns the body.</summary>
        public ShapeBody WithLength(string name, double value)
        {
            _lengths[name] = value;
            return this;
        }

        /// <summary>body.inputs.sex (null where absent).</summary>
        public string Sex;
        /// <summary>body.inputs.exercise as arithmetic reads it (a number as it is, null 0, undefined NaN), and whether it is null or undefined (`?? 0`).</summary>
        public double Exercise = double.NaN;
        public bool ExerciseNullish = true;
        /// <summary>body.inputs.frame (null where absent).</summary>
        public string Frame;
        /// <summary>body.inputs.bodyFat as arithmetic reads it.</summary>
        public double BodyFat = double.NaN;
        /// <summary>body.heightM, statureM, massKg, bodyMassKg, muscleKg, fatKg, ffmi, neckIndex.</summary>
        public double HeightM = double.NaN, StatureM = double.NaN, MassKg = double.NaN, BodyMassKg = double.NaN, MuscleKg = double.NaN, FatKg = double.NaN, Ffmi = double.NaN, NeckIndex = double.NaN;

        public bool Female => Sex == "female";

        /// <summary>body.lengths[name] (NaN where absent).</summary>
        public double Length(string name) => _lengths.TryGetValue(name, out double value) ? value : double.NaN;

        /// <summary>body.segments[key]; a missing one throws, as the source's `seg[key].skinRadius` does.</summary>
        public ShapeSegment Segment(string key) => _segments.TryGetValue(key, out ShapeSegment segment) ? segment : throw new InvalidOperationException("shape: the body has no segment " + key);
    }

    /// <summary>loftbody.js baseRigOf(sex, crowd) as baseRecord and the loft read it: the model's height, each part's span of t, the mesh's joints and the reference's, the reference man.</summary>
    public sealed class BaseShapeRig
    {
        /// <summary>The reference's standing height (m): the model's (rig.height).</summary>
        public double Height;
        /// <summary>Each part's span (rig.spans), two a part in <see cref="BaseShapeTables.RigNames"/>' order.</summary>
        public double[] Spans;
        /// <summary>rig.joints and rig.refJoints, three a joint in body.js P's order.</summary>
        public double[] Joints;
        public double[] RefJoints;
        /// <summary>The reference man (buildBody(mesh.reference)) as sculptTraits reads him: rig.refTraits = sculptTraits(Reference), rig.refRules' traits the same.</summary>
        public ShapeBody Reference;
    }
}
