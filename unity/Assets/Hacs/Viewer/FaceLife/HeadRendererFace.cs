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
            MouthBandId = Shader.PropertyToID("_MouthBand"), GazeId = Shader.PropertyToID("_Gaze");

        /// <summary>A seek of more than this many frames settles the faces over the frames before it, <see cref="LeadIn"/> of them, rather than step them.</summary>
        public const int Jump = 30, LeadIn = 60;

        private readonly FaceExprFrame _expr = new FaceExprFrame();
        private int _drivenTo = -1;

        /// <summary>
        /// This view's seed for the blinks and the gaze (D27): drawn afresh from the clock when the renderer is made, so each view blinks at other times as the page's
        /// Math.random has it. A recorder or a capture sets it to 0 for the men's own fixed sequences.
        /// </summary>
        public uint ViewSeed = FaceRig.DrawViewSeed();

        private void AttachFace(Man man, HeadMesh head, HeadGeometry geometry, int fighter)
        {
            var face = new HeadFace(geometry, _data.Skull, fighter, true, ViewSeed);
            man.Face = face;
            // (the whole head's points: the skull's are moved each frame, the ears' kept as they were made: a mesh given fewer vertices than its triangles reference is
            // an error in this Unity, logged every frame and the faces left as they were)
            head.Points = head.Mesh.vertices;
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
                    if (_men[i]?.Face != null && source.ReadExpr(start, i, _expr)) _men[i].Face.Rig.Snap(_expr);
                from = start;
            }
            for (int at = from + (seek ? 0 : 1); at <= frame; at++)
            {
                double dt = seek && at == from ? 0 : each;
                for (int i = 0; i < _men.Length; i++)
                    if (_men[i]?.Face != null && source.ReadExpr(at, i, _expr)) _men[i].Face.Step(dt, _expr);
            }
            _drivenTo = frame;
            Apply(bodies);
        }

        /// <summary>The faces' state onto the drawn heads: the points where they moved (for the men drawn), the uniforms.</summary>
        private void Apply(BodyRenderer bodies)
        {
            for (int i = 0; i < _men.Length; i++)
            {
                Man man = _men[i];
                HeadFace face = man?.Face;
                if (face == null) continue;
                HeadMesh head = man.Head;
                if (face.Changed && !bodies.Culled(i))
                {
                    face.WriteVertices(head.Points);
                    head.Mesh.SetVertices(head.Points, 0, head.Points.Length);
                    FaceMouth mouth = face.Mouth;
                    head.Block.SetVector(MouthId, new Vector4((float)(mouth.Parted * 1000), (float)(mouth.Rest * 1000), 0, 0));
                    head.Block.SetVector(MouthBareId, new Vector4((float)(mouth.Upper * 1000), (float)(mouth.Lower * 1000), (float)(mouth.Jaw * 1000), 0));
                }
                head.Block.SetFloat(LidId, (float)face.Rig.ShaderLid);
                head.Block.SetVector(GazeId, new Vector4(HeadFace.Slide(face.Rig.GazeX), HeadFace.Slide(face.Rig.GazeY), 0, 0));
                head.Block.SetColor(ColourId, face.Skin(head.BaseSkin));
            }
        }
    }
}
