using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// Skinning as the JS page does it with three.js: each bone's skinning matrix is its frame's matrix (rig.js frameMatrix, the bone's
    /// matrixWorld) times its bone inverse (Skeleton.update: in doubles, stored as float32), and a vertex is the weighted sum of its four
    /// bones' matrices applied to it (skinning_vertex: position = sum w M p; skinnormal_vertex: normal = (sum w M) n). The inverses: a
    /// man's own skin's, the inverse of its bind frames' matrices (three.js Matrix4.invert); a crowd man's on another man's template, those
    /// stretched to his bones (crowdview.js stretchedInverses). Matrices are 16 doubles, column-major (three.js order).
    /// </summary>
    public static class Skinning
    {
        public const int Floats = 16;

        /// <summary>three.js Matrix4.invert (the cofactor inverse; all zeros for a singular matrix), from <paramref name="m"/> at <paramref name="at"/> into <paramref name="into"/> at <paramref name="to"/>.</summary>
        public static void Invert(double[] m, int at, double[] into, int to)
        {
            double n11 = m[at + 0], n21 = m[at + 1], n31 = m[at + 2], n41 = m[at + 3];
            double n12 = m[at + 4], n22 = m[at + 5], n32 = m[at + 6], n42 = m[at + 7];
            double n13 = m[at + 8], n23 = m[at + 9], n33 = m[at + 10], n43 = m[at + 11];
            double n14 = m[at + 12], n24 = m[at + 13], n34 = m[at + 14], n44 = m[at + 15];
            double t11 = n23 * n34 * n42 - n24 * n33 * n42 + n24 * n32 * n43 - n22 * n34 * n43 - n23 * n32 * n44 + n22 * n33 * n44;
            double t12 = n14 * n33 * n42 - n13 * n34 * n42 - n14 * n32 * n43 + n12 * n34 * n43 + n13 * n32 * n44 - n12 * n33 * n44;
            double t13 = n13 * n24 * n42 - n14 * n23 * n42 + n14 * n22 * n43 - n12 * n24 * n43 - n13 * n22 * n44 + n12 * n23 * n44;
            double t14 = n14 * n23 * n32 - n13 * n24 * n32 - n14 * n22 * n33 + n12 * n24 * n33 + n13 * n22 * n34 - n12 * n23 * n34;
            double det = n11 * t11 + n21 * t12 + n31 * t13 + n41 * t14;
            if (det == 0)
            {
                for (int i = 0; i < 16; i++) into[to + i] = 0;
                return;
            }
            double d = 1 / det;
            into[to + 0] = t11 * d;
            into[to + 1] = (n24 * n33 * n41 - n23 * n34 * n41 - n24 * n31 * n43 + n21 * n34 * n43 + n23 * n31 * n44 - n21 * n33 * n44) * d;
            into[to + 2] = (n22 * n34 * n41 - n24 * n32 * n41 + n24 * n31 * n42 - n21 * n34 * n42 - n22 * n31 * n44 + n21 * n32 * n44) * d;
            into[to + 3] = (n23 * n32 * n41 - n22 * n33 * n41 - n23 * n31 * n42 + n21 * n33 * n42 + n22 * n31 * n43 - n21 * n32 * n43) * d;
            into[to + 4] = t12 * d;
            into[to + 5] = (n13 * n34 * n41 - n14 * n33 * n41 + n14 * n31 * n43 - n11 * n34 * n43 - n13 * n31 * n44 + n11 * n33 * n44) * d;
            into[to + 6] = (n14 * n32 * n41 - n12 * n34 * n41 - n14 * n31 * n42 + n11 * n34 * n42 + n12 * n31 * n44 - n11 * n32 * n44) * d;
            into[to + 7] = (n12 * n33 * n41 - n13 * n32 * n41 + n13 * n31 * n42 - n11 * n33 * n42 - n12 * n31 * n43 + n11 * n32 * n43) * d;
            into[to + 8] = t13 * d;
            into[to + 9] = (n14 * n23 * n41 - n13 * n24 * n41 - n14 * n21 * n43 + n11 * n24 * n43 + n13 * n21 * n44 - n11 * n23 * n44) * d;
            into[to + 10] = (n12 * n24 * n41 - n14 * n22 * n41 + n14 * n21 * n42 - n11 * n24 * n42 - n12 * n21 * n44 + n11 * n22 * n44) * d;
            into[to + 11] = (n13 * n22 * n41 - n12 * n23 * n41 - n13 * n21 * n42 + n11 * n23 * n42 + n12 * n21 * n43 - n11 * n22 * n43) * d;
            into[to + 12] = t14 * d;
            into[to + 13] = (n13 * n24 * n31 - n14 * n23 * n31 + n14 * n21 * n33 - n11 * n24 * n33 - n13 * n21 * n34 + n11 * n23 * n34) * d;
            into[to + 14] = (n14 * n22 * n31 - n12 * n24 * n31 - n14 * n21 * n32 + n11 * n24 * n32 + n12 * n21 * n34 - n11 * n22 * n34) * d;
            into[to + 15] = (n12 * n23 * n31 - n13 * n22 * n31 + n13 * n21 * n32 - n11 * n23 * n32 - n12 * n21 * n33 + n11 * n22 * n33) * d;
        }

        /// <summary>three.js multiplyMatrices: a × b (each 16 at its offset) into <paramref name="into"/> at <paramref name="to"/> (not overlapping either).</summary>
        public static void Multiply(double[] a, int atA, double[] b, int atB, double[] into, int to)
        {
            for (int row = 0; row < 4; row++)
                for (int column = 0; column < 4; column++)
                    into[to + column * 4 + row] = a[atA + row] * b[atB + column * 4] + a[atA + 4 + row] * b[atB + column * 4 + 1] + a[atA + 8 + row] * b[atB + column * 4 + 2] + a[atA + 12 + row] * b[atB + column * 4 + 3];
        }

        /// <summary>A man's own skin's bone inverses: three.js's inverse of each bind frame's matrix (17 × 16 doubles).</summary>
        public static double[] Inverses(BoneFrame[] bindFrames)
        {
            var frame = new double[16];
            var inverses = new double[Rig.BoneCount * Floats];
            for (int bone = 0; bone < Rig.BoneCount; bone++)
            {
                Rig.FrameMatrix(bindFrames[bone], frame);
                Invert(frame, 0, inverses, bone * Floats);
            }
            return inverses;
        }

        /// <summary>
        /// crowdview.js stretchedInverses: bone inverses that fit a template's body to another build, each bone of the template stretched along
        /// its length to his (makeScale(1, along, 1) × inverse), the head scaled whole by <paramref name="headScale"/>.
        /// </summary>
        public static double[] StretchedInverses(BoneFrame[] templateFrames, BoneFrame[] ownFrames, double headScale)
        {
            var frame = new double[16];
            var inverse = new double[16];
            var scale = new double[16];
            var inverses = new double[Rig.BoneCount * Floats];
            for (int bone = 0; bone < Rig.BoneCount; bone++)
            {
                Rig.FrameMatrix(templateFrames[bone], frame);
                Invert(frame, 0, inverse, 0);
                double from = BoneLength(templateFrames[bone]);
                double along = from > 1e-6 ? BoneLength(ownFrames[bone]) / from : 1;
                Array.Clear(scale, 0, 16);
                if (bone == Rig.Head) { scale[0] = headScale; scale[5] = headScale; scale[10] = headScale; }
                else { scale[0] = 1; scale[5] = along; scale[10] = 1; }
                scale[15] = 1;
                Multiply(scale, 0, inverse, 0, inverses, bone * Floats);
            }
            return inverses;
        }

        // crowdview.js stretchedInverses `length`: Math.hypot of end - origin
        private static double BoneLength(in BoneFrame frame) =>
            JsMath.Hypot(frame.End.X - frame.Origin.X, frame.End.Y - frame.Origin.Y, frame.End.Z - frame.Origin.Z);

        /// <summary>
        /// The skinning matrices of a pose (three.js Skeleton.update's boneMatrices): frame matrix × inverse in doubles, stored as float32 into
        /// <paramref name="into"/> at <paramref name="to"/> (17 × 16). <paramref name="scratch"/>: 32 doubles of the caller's.
        /// </summary>
        public static void BoneMatrices(BoneFrame[] frames, double[] inverses, float[] into, int to, double[] scratch)
        {
            for (int bone = 0; bone < Rig.BoneCount; bone++)
            {
                Rig.FrameMatrix(frames[bone], scratch, 0);
                Multiply(scratch, 0, inverses, bone * Floats, scratch, 16);
                int at = to + bone * Floats;
                for (int i = 0; i < 16; i++) into[at + i] = (float)scratch[16 + i];
            }
        }

        /// <summary>
        /// A skin posed on the CPU as three.js's shaders pose it (in doubles from the float32 inputs; the GPU does it in float32): positions and
        /// unit normals, float32, into the caller's arrays. The reference the GPU path is checked by, and what the golden holds.
        /// </summary>
        public static void Pose(float[] positions, float[] normals, int[] skinIndex, float[] skinWeight, int vertices, float[] matrices, int at, float[] outPositions, float[] outNormals)
        {
            for (int vertex = 0; vertex < vertices; vertex++)
            {
                double px = positions[vertex * 3], py = positions[vertex * 3 + 1], pz = positions[vertex * 3 + 2];
                double nx = normals[vertex * 3], ny = normals[vertex * 3 + 1], nz = normals[vertex * 3 + 2];
                double ox = 0, oy = 0, oz = 0, tx = 0, ty = 0, tz = 0;
                for (int slot = 0; slot < 4; slot++)
                {
                    double w = skinWeight[vertex * 4 + slot];
                    int m = at + skinIndex[vertex * 4 + slot] * Floats;
                    ox += (matrices[m] * px + matrices[m + 4] * py + matrices[m + 8] * pz + matrices[m + 12]) * w;
                    oy += (matrices[m + 1] * px + matrices[m + 5] * py + matrices[m + 9] * pz + matrices[m + 13]) * w;
                    oz += (matrices[m + 2] * px + matrices[m + 6] * py + matrices[m + 10] * pz + matrices[m + 14]) * w;
                    tx += (w * matrices[m]) * nx + (w * matrices[m + 4]) * ny + (w * matrices[m + 8]) * nz;
                    ty += (w * matrices[m + 1]) * nx + (w * matrices[m + 5]) * ny + (w * matrices[m + 9]) * nz;
                    tz += (w * matrices[m + 2]) * nx + (w * matrices[m + 6]) * ny + (w * matrices[m + 10]) * nz;
                }
                double length = JsMath.Hypot(tx, ty, tz);
                if (length == 0 || double.IsNaN(length)) length = 1;
                outPositions[vertex * 3] = (float)ox;
                outPositions[vertex * 3 + 1] = (float)oy;
                outPositions[vertex * 3 + 2] = (float)oz;
                outNormals[vertex * 3] = (float)(tx / length);
                outNormals[vertex * 3 + 1] = (float)(ty / length);
                outNormals[vertex * 3 + 2] = (float)(tz / length);
            }
        }
    }
}
