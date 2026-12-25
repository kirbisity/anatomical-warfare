using System;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// One man's living face (slice G5c): the head the page draws on his photo cast (<see cref="HeadGeometry"/>) with face.js buildHead's <c>update</c> rig
    /// (<see cref="FaceRig"/>) and <c>setExpression</c> (<see cref="HeadExpressions"/>) on it. <see cref="Step"/> eases the rig toward the frame's recorded
    /// targets, mixes the weights as the page does (the ten channels, with the rig's jaw and brow added) and has the solver move the head's lattice points;
    /// <see cref="WriteVertices"/> gives the skull's drawn points (the rest points and the offsets, in Unity's axes: z turned). The page does not move the ears
    /// and does not recompute the normals, and nor does this.
    /// </summary>
    public sealed class HeadFace
    {
        public readonly FaceRig Rig;
        public readonly HeadExpressions Expressions;
        /// <summary>The lips and the jaw as the last write left them (the shader's mouth uniforms are these, times 1000).</summary>
        public FaceMouth Mouth { get; private set; }
        /// <summary>Whether the offsets (and so <see cref="Mouth"/>) have been written since the points were last read with <see cref="WriteVertices"/>.</summary>
        public bool Changed { get; private set; }
        /// <summary>The mouth band's four numbers (face.js :839): the lip line's two atlas rows, the corner's reach, the lens.</summary>
        public readonly double[] Band;

        /// <summary>
        /// (lane 2) How much more the situation's channels (fury, fear, shout, pain) are drawn than the page draws them, each still at most 1. The page caps
        /// them well short of the shapes' full (faceexpr.js FACE_EXPRESSION.most: "no cartoon"), which at a fighting distance left a snarl or a grimace
        /// under a pixel; 1 is the page's. The battle's heads take <see cref="HeadRenderer.ExpressionGain"/>.
        /// </summary>
        public double Gain = 1;

        /// <summary>
        /// (lane 2) Parts drawn at their own strength in place of <see cref="Gain"/>: fury's and pain's lip raise and lower-lip push (at 1.5 the lower lip
        /// bulged into a blob), and fear's inner-brow raise (at 1.5 the painted brow stretched into an S). 1, with <see cref="Gain"/> 1, is the page's.
        /// </summary>
        public double LipGain = 1, FearBrowGain = 1;

        /// <summary>(lane 2, owner 2026-12-13) How much of the war cry (<see cref="FaceTables.ShoutCry"/>) a shout takes: 0, the page's gasp.</summary>
        public double ShoutCry;

        /// <summary>What he carries in his face whatever the moment (null: nothing): the least of his fear, pain and jaw, drawn as given, without <see cref="Gain"/>. None on a man who is out.</summary>
        public Hardship Hard;

        private readonly bool _fearParts;
        private readonly Vector3[] _rest;
        private readonly double[] _mix = new double[HeadExpressions.Slots];

        /// <summary>The head's lattice as the solver reads it (headlattice.js's `unit`, `uvs` and `grid`) and the mesh units its expressions are worked in.</summary>
        public static FaceHeadModel ModelOf(LatticeHead skull)
        {
            var unit = new float[skull.Unit.Length];
            for (int k = 0; k < unit.Length; k++) unit[k] = (float)skull.Unit[k];
            return new FaceHeadModel { Unit = unit, Uvs = skull.Uvs, RowCount = skull.Rows, Stride = skull.Stride, LidRow = skull.LidRow, Rows = skull.RowValues };
        }

        /// <summary><paramref name="axes"/>: the skull's proportions (FaceData.Skull); the head's radius is the geometry's. <paramref name="fighter"/>: his id, which seeds how his fear sets his mouth and his blinks.</summary>
        public HeadFace(HeadGeometry head, double[] axes, int fighter, bool blinks = true, uint viewSeed = 0)
        {
            double r = head.Radius;
            // (a made face's expressions are worked out on the landmarks its sculpt left: solver.js `head.sculpted?.marks`; none, read off the points)
            Expressions = new HeadExpressions(ModelOf(head.Skull), new[] { axes[0] * r, axes[1] * r, axes[2] * r }, head.Skull.SculptMarks);
            Rig = new FaceRig(fighter, blinks, viewSeed);
            _fearParts = FaceExpression.Create(fighter).FearParts;
            _rest = new Vector3[head.SkullVertices];
            for (int v = 0; v < _rest.Length; v++) _rest[v] = new Vector3(head.Positions[v * 3], head.Positions[v * 3 + 1], SimDrawn.Z(head.Positions[v * 3 + 2]));
            Band = new[] { Expressions.Lips[0], Expressions.Lips[1], FaceTables.PlaceDu[Array.IndexOf(FaceTables.PlaceNames, "mouthCorner")] * FaceTables.MouthSpan, FaceTables.MouthLens };
        }

        /// <summary>
        /// One step of <paramref name="dt"/> seconds toward <paramref name="frame"/>'s targets. True when the head's points moved (the offsets were written).
        /// <paramref name="blend"/> false: the rig (blinks, easing, gaze, bruise) steps, the shapes are not blended again and the points stay as last blended.
        /// </summary>
        public bool Step(double dt, FaceExprFrame frame, bool blend = true)
        {
            Rig.Update(dt, frame);
            if (!blend) return false;
            Rig.Mix(frame, _mix);
            double fury = _mix[0], fear = _mix[1], shout = _mix[2], pain = _mix[3];
            if (Gain != 1) for (int c = 0; c < 4; c++) _mix[c] = Math.Min(1, _mix[c] * Gain);
            if (Hard != null && frame.Out == 0)
            {
                // (fear raises the brows' inner ends, pain draws them together: both at once is dread; a shout or fury of the moment takes their place)
                double calm = 1 - Math.Min(1, 1.4 * Math.Max(_mix[0], _mix[2]));
                _mix[1] = Math.Max(_mix[1], Hard.Fear * calm);
                _mix[3] = Math.Max(_mix[3], Hard.Pain * calm);
                _mix[HeadExpressions.SlotJawOpen] = Math.Max(_mix[HeadExpressions.SlotJawOpen], Hard.Jaw * calm);
            }
            _mix[HeadExpressions.SlotFuryLips] = Part(fury, LipGain);
            _mix[HeadExpressions.SlotPainLips] = Part(pain, LipGain);
            _mix[HeadExpressions.SlotFearBrowIn] = Part(fear, FearBrowGain);
            _mix[HeadExpressions.SlotShoutCry] = ShoutCry == 0 ? 0 : Math.Min(1, ShoutCry * Math.Min(1, shout * Gain));
            if (!Expressions.Set(_mix, _fearParts || Hard != null)) return false;
            Mouth = Expressions.Mouth();
            Changed = true;
            return true;
        }

        /// <summary>What a part's own gain adds to (or takes off) its shape's gained weight: zero where the two gains are the same.</summary>
        private double Part(double weight, double gain) => gain == Gain ? 0 : Math.Min(1, weight * gain) - Math.Min(1, weight * Gain);

        /// <summary>The skull's points drawn now (<see cref="HeadGeometry.SkullVertices"/> of them, the rest points moved by the offsets), in Unity's axes.</summary>
        public void WriteVertices(Vector3[] into)
        {
            float[] offsets = Expressions.Offsets;
            for (int v = 0; v < _rest.Length; v++)
                into[v] = new Vector3(_rest[v].x + offsets[v * 3], _rest[v].y + offsets[v * 3 + 1], _rest[v].z + SimDrawn.Z(offsets[v * 3 + 2]));
            Changed = false;
        }

        /// <summary>The photo skin's colour at the damage now: the cast's (over the atlas's neutral) taken toward the bruise's 0x9c3b48 (face.js :782).</summary>
        public Color Skin(Color baseSkin)
        {
            float k = (float)Rig.Bruise;
            return new Color(baseSkin.r + (0x9c / 255f - baseSkin.r) * k, baseSkin.g + (0x3b / 255f - baseSkin.g) * k, baseSkin.b + (0x48 / 255f - baseSkin.b) * k, 1f);
        }

        /// <summary>PHOTO_MOUTH.gaze's slide: the iris moved within its opening, no further than <c>gazeMost</c>.</summary>
        public static float Slide(double gaze) => (float)Math.Max(-0.2, Math.Min(0.2, gaze * 3));
    }
}
