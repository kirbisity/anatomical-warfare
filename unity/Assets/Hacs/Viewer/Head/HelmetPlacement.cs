namespace Hacs.Viewer
{
    /// <summary>
    /// Where the JS puts what a man wears on his head and at his hips (src/render.js updateFighterView), in doubles and the JS's axes: the matrices that carry a baked
    /// piece (<see cref="HelmetMeshFile"/>, which is in its anchor's frame) into the world. No UnityEngine here.
    /// </summary>
    public static class HelmetPlacement
    {
        /// <summary>render.js:107, `BASE_BODY.head.size * (1 - BASE_BODY.head.smaller)`: drawn characters carry slightly large heads.</summary>
        public const double HeadSize = 1.12, HeadSmaller = 0.045, HeadSeatBase = 0.18, HeadLift = 0.13;
        public static readonly double HeadScale = HeadSize * (1 - HeadSmaller);
        /// <summary>render.js:108: head radii the head sits lower than the physics head (`BASE_BODY.head.seat - BASE_BODY.head.lift`).</summary>
        public static readonly double HeadSeat = HeadSeatBase - HeadLift;

        /// <summary>
        /// The head group's matrix (render.js:4820-4822): the head bone's frame as rig.js frameMatrix has it, its origin moved down the bone's y by
        /// headRadius * HEAD_SEAT, its x, y and z columns times HEAD_SCALE (Matrix4.scale), times <paramref name="ratio"/> for a crowd man drawn on his template's head (HeadRenderer.Ratio). Column-major, three.js's order, into <paramref name="m"/> at <paramref name="at"/>.
        /// </summary>
        public static void Head(in BoneFrame head, double headRadius, double[] m, int at = 0, double ratio = 1)
        {
            double seat = headRadius * HeadSeat;
            var frame = head;
            frame.Origin = new D3(head.Origin.X - head.Y.X * seat, head.Origin.Y - head.Y.Y * seat, head.Origin.Z - head.Y.Z * seat);
            Rig.FrameMatrix(frame, m, at);
            double scale = HeadScale * ratio;
            for (int k = 0; k < 12; k++) m[at + k] *= scale;
        }

        /// <summary>The hips group's matrix (render.js:4826): the pelvis bone's frame with its origin at the pelvis particle.</summary>
        public static void Hips(in BoneFrame pelvis, in D3 pelvisParticle, double[] m, int at = 0)
        {
            var frame = pelvis;
            frame.Origin = pelvisParticle;
            Rig.FrameMatrix(frame, m, at);
        }
    }
}
