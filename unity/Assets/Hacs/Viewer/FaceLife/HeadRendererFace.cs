using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The heads' life (slice G5c): each man drawn in full whose replay has his EXPR block wears a <see cref="HeadFace"/>. <see cref="Drive"/> reads his recorded
    /// expression at the playhead, eases the rig, has the solver move the head's points and sets the skin's lids, mouth, gaze and bruise (face.js update and
    /// setExpression, as the page sets them). A crowd man's head, a closed helm's and a man without a record stay as they were.
    /// </summary>
    public sealed partial class HeadRenderer
    {
        private static readonly int LidId = Shader.PropertyToID("_Lid"), MouthId = Shader.PropertyToID("_Mouth"), MouthBareId = Shader.PropertyToID("_MouthBare"),
            MouthBandId = Shader.PropertyToID("_MouthBand"), GazeId = Shader.PropertyToID("_Gaze"),
            BruiseId = Shader.PropertyToID("_Bruise"), BruiseSideId = Shader.PropertyToID("_BruiseSide"), FlushId = Shader.PropertyToID("_Flush");

        /// <summary>
        /// (perception-based detail, round 10) A face is blended every frame while his head stands at least <see cref="FaceFullPixels"/> tall on screen (every
        /// duel close-up: those are drawn as ever), every 2nd to 4th frame between <see cref="FaceFrozenPixels"/> and that, and not at all under it (his last
        /// blend kept; the lids, gaze and skin still move). The rig steps every frame whatever the size, so a face that grows picks up where it is now.
        /// </summary>
        public const double FaceFullPixels = 40, FaceFrozenPixels = 12;

        /// <summary>Every how many frames a head <paramref name="pixels"/> tall blends its face: 1, 2 to 4 (the smaller the rarer), or 0 (frozen).</summary>
        public static int FaceBlendEvery(double pixels) =>
            pixels >= FaceFullPixels ? 1 : pixels < FaceFrozenPixels ? 0 : pixels >= 30 ? 2 : pixels >= 20 ? 3 : 4;

        /// <summary>Whether man <paramref name="i"/>'s face, <paramref name="pixels"/> tall, blends on <paramref name="frame"/> (the men's turns spread over the frames).</summary>
        public static bool FaceBlendsOn(double pixels, int frame, int i)
        {
            int every = FaceBlendEvery(pixels);
            return every == 1 || (every > 1 && (frame + i) % every == 0);
        }

        /// <summary>Faces blended and faces whose blend was skipped by their size, since the renderer was made.</summary>
        public long FacesBlended { get; private set; }
        public long FacesSkipped { get; private set; }

        /// <summary>A seek of more than this many frames settles the faces over the frames before it, <see cref="LeadIn"/> of them, rather than step them.</summary>
        public const int Jump = 30, LeadIn = 60;

        /// <summary>(lane 2) The situation's expressions drawn this much stronger than the page's (<see cref="HeadFace.Gain"/>).</summary>
        public const double ExpressionGain = 1.5;

        /// <summary>(lane 2, Fable review 1) Fury's and pain's lips, and fear's inner brow, drawn at their own strength (<see cref="HeadFace.LipGain"/>, <see cref="HeadFace.FearBrowGain"/>).</summary>
        public const double LipGain = 1.2, FearBrowGain = 1.3;

        /// <summary>(lane 2, owner 2026-12-13) A shout drawn as a war cry (<see cref="HeadFace.ShoutCry"/>), not the page's gasp.</summary>
        public const double ShoutCry = 1;

        /// <summary>A battle head's face with the drawn gains (<paramref name="gain"/>: one gain for every part, as a test or a page-equal view wants).</summary>
        public static HeadFace Gained(HeadFace face, double? gain = null)
        {
            face.Gain = gain ?? ExpressionGain;
            face.LipGain = gain ?? LipGain;
            face.FearBrowGain = gain ?? FearBrowGain;
            face.ShoutCry = gain.HasValue ? 0 : ShoutCry;
            return face;
        }

        private readonly FaceExprFrame _expr = new FaceExprFrame();
        private int _drivenTo = -1;

        /// <summary>
        /// This view's seed for the blinks and the gaze (D27): drawn afresh from the clock when the renderer is made, so each view blinks at other times as the page's
        /// Math.random has it. A recorder or a capture sets it to 0 for the men's own fixed sequences.
        /// </summary>
        public uint ViewSeed = FaceRig.DrawViewSeed();

        private void AttachFace(Man man, HeadMesh head, HeadGeometry geometry, int fighter, Hardship hard = null)
        {
            HeadFace face = Gained(new HeadFace(geometry, _data.Skull, fighter, true, ViewSeed));
            face.Hard = hard;
            man.Face = face;
            // (the whole head's points: the skull's are moved each frame, the ears' kept as they were made: a mesh given fewer vertices than its triangles reference is
            // an error in this Unity, logged every frame and the faces left as they were)
            head.Points = head.Mesh.vertices;
            // (the head as it is, not as it lies under his cap: with the cap knocked off it is drawn so)
            if (head.Tuck != null || head.Neck != null)
                for (int v = 0; v < head.Points.Length && v * 3 + 2 < geometry.Positions.Length; v++) head.Points[v] = new Vector3(geometry.Positions[v * 3], geometry.Positions[v * 3 + 1], SimDrawn.Z(geometry.Positions[v * 3 + 2]));
            if (head.Points.Length < geometry.SkullVertices) head.Points = new Vector3[geometry.SkullVertices];
            head.BaseSkin = head.Block.GetColor(ColourId);
            head.Mesh.MarkDynamic();
            // (A jaw dropped or a brow knit moves under a tenth of the head's radius: the bounds the rest points gave stay good with a margin.)
            Bounds bounds = head.Mesh.bounds;
            bounds.Expand((float)(geometry.Radius * 0.4));
            head.Mesh.bounds = bounds;
            var band = face.Band;
            head.Block.SetVector(MouthBandId, new Vector4((float)band[0], (float)band[1], (float)band[2], (float)band[3]));
        }

        /// <summary>Move the faces to <paramref name="frame"/> of <paramref name="source"/>: a step of the frames since the last call, or after a seek the lead-in's.</summary>
        public void Drive(IFrameSource source, BodyRenderer bodies, int frame)
        {
            if (_data == null) return;
            double each = source.FrameSeconds;
            int from = _drivenTo;
            bool seek = from < 0 || frame < from || frame - from > Jump;
            if (frame == _drivenTo) { Apply(bodies); return; }
            if (seek)
            {
                int start = System.Math.Max(0, frame - LeadIn);
                for (int i = 0; i < _men.Length; i++)
                    if (_men[i]?.Face != null && ReadExpr(source, start, i)) _men[i].Face.Rig.Snap(_expr);
                from = start;
            }
            for (int at = from + (seek ? 0 : 1); at <= frame; at++)
            {
                double dt = seek && at == from ? 0 : each;
                for (int i = 0; i < _men.Length; i++)
                    if (_men[i]?.Face != null && ReadExpr(source, at, i))
                    {
                        // (a seek's last frame blends every face, so none is left at the lead-in's)
                        bool blend = (seek && at == frame) || FaceBlendsOn(_men[i].Pixels, at, i);
                        _men[i].Face.Step(dt, _expr, blend);
                        if (blend) FacesBlended++; else FacesSkipped++;
                    }
            }
            _drivenTo = frame;
            Apply(bodies);
        }

        /// <summary>His EXPR record at a frame, with the v13 bytes (the side of the last blow, whether he is out: the hub's <see cref="IFrameSource.ReadEraExpr"/>; 0 in a v12 source).</summary>
        private bool ReadExpr(IFrameSource source, int frame, int fighter)
        {
            if (!source.ReadExpr(frame, fighter, _expr)) return false;
            _expr.SetEra(source.ReadEraExpr(frame, fighter));
            return true;
        }

        /// <summary>The faces' state onto the drawn heads: the points where they moved (for the men drawn), the uniforms.</summary>
        private void Apply(BodyRenderer bodies)
        {
            for (int i = 0; i < _men.Length; i++)
            {
                Man man = _men[i];
                HeadFace face = man?.Face;
                if (face == null) continue;
                ApplyFace(man.Head, face, !bodies.Culled(i));
            }
        }

        /// <summary>One face's state onto its drawn head: the points where they moved (when <paramref name="drawn"/>), the lids, mouth, gaze and skin's uniforms.</summary>
        private static void ApplyFace(HeadMesh head, HeadFace face, bool drawn)
        {
            if (face.Changed && drawn)
            {
                face.WriteVertices(head.Points);
                head.Mesh.SetVertices(Tucked(head), 0, head.Points.Length);
                // (lane hair: the hair moves with the scalp and the jaw it is rooted on)
                FollowFace(head.Hair, head.Points);
                FaceMouth mouth = face.Mouth;
                head.Block.SetVector(MouthId, new Vector4((float)(mouth.Parted * 1000), (float)(mouth.Rest * 1000), 0, 0));
                head.Block.SetVector(MouthBareId, new Vector4((float)(mouth.Upper * 1000), (float)(mouth.Lower * 1000), (float)(mouth.Jaw * 1000), (float)mouth.Cry));
            }
            head.Block.SetFloat(LidId, (float)face.Rig.ShaderLid);
            head.Block.SetVector(GazeId, new Vector4(HeadFace.Slide(face.Rig.GazeX), HeadFace.Slide(face.Rig.GazeY), 0, 0));
            // (lane 2: the bruise is drawn as blotches by the shader (_Bruise), where the page took the whole skin's colour toward 0x9c3b48 (HeadFace.Skin);
            // the flush of effort, which the page draws only on its drawn heads, is drawn on the photo's skin too)
            head.Block.SetColor(ColourId, head.BaseSkin);
            head.Block.SetFloat(BruiseId, (float)face.Rig.Bruise);
            head.Block.SetFloat(BruiseSideId, FaceRig.ShaderBruiseSide(face.Rig.BruiseSide));
            head.Block.SetFloat(FlushId, (float)face.Rig.Flush);
        }
    }
}
