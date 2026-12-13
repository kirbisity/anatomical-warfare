using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// A man's head as face.js buildHead builds it on the photo path (the lattice head and two ears), in the JS's axes (x forward, y up, z to the
    /// left) and in the head's own local space: the skull's vertices, then the ears'; the near and far triangles of the skull, and the ears'.
    /// The skin is the face's own material for a full man (colours the body's marks and the face's shadow) and per-vertex paint for a crowd man's
    /// coarse head (<see cref="Painted"/>: face.js :654-662, photoface.js paintFromFace).
    /// </summary>
    public sealed class HeadGeometry
    {
        public LatticeHead Skull;
        public int SkullVertices, Vertices;
        /// <summary>xyz, xyz, xyzw, xy, rgb a vertex (float32, as the JS's attributes): the skull's, then both ears'.</summary>
        public float[] Positions, Normals, Tangents, Uvs, Colours;
        /// <summary>The skull's triangles (near, far: null for a coarse head) and the ears' (vertex numbers into the whole).</summary>
        public int[] Near, Far, Ears;
        public bool Painted;
        public Scalp Scalp;
        public double Radius;
    }

    /// <summary>face.js buildHead's head on the photo path: <see cref="Build"/>. The ears (face.js :481-514) are three.js's SphereGeometry(1, 12, 10), scaled, turned and set at the skull's side, their texture coordinates the skull's nearest point's.</summary>
    public static class HeadGeometries
    {
        private const int EarWidth = 12, EarHeight = 10;
        public const int EarVertices = (EarWidth + 1) * (EarHeight + 1);

        /// <summary>The sphere's triangles (r128 SphereGeometry(1, 12, 10)), and its vertices (x, y, z, then the normals) as float32.</summary>
        internal static void Sphere(out float[] vertices, out float[] normals, out int[] indices)
        {
            vertices = new float[EarVertices * 3];
            normals = new float[EarVertices * 3];
            var grid = new int[EarHeight + 1, EarWidth + 1];
            int index = 0;
            for (int iy = 0; iy <= EarHeight; iy++)
            {
                double v = (double)iy / EarHeight;
                for (int ix = 0; ix <= EarWidth; ix++)
                {
                    double u = (double)ix / EarWidth;
                    double x = -1 * JsMath.Cos(u * (Math.PI * 2)) * JsMath.Sin(v * Math.PI);
                    double y = 1 * JsMath.Cos(v * Math.PI);
                    double z = 1 * JsMath.Sin(u * (Math.PI * 2)) * JsMath.Sin(v * Math.PI);
                    vertices[index * 3] = (float)x; vertices[index * 3 + 1] = (float)y; vertices[index * 3 + 2] = (float)z;
                    double length = Math.Sqrt(x * x + y * y + z * z);
                    if (length == 0) length = 1;
                    normals[index * 3] = (float)(x / length); normals[index * 3 + 1] = (float)(y / length); normals[index * 3 + 2] = (float)(z / length);
                    grid[iy, ix] = index;
                    index++;
                }
            }
            var list = new System.Collections.Generic.List<int>();
            for (int iy = 0; iy < EarHeight; iy++)
            {
                for (int ix = 0; ix < EarWidth; ix++)
                {
                    int a = grid[iy, ix + 1], b = grid[iy, ix], c = grid[iy + 1, ix], d = grid[iy + 1, ix + 1];
                    if (iy != 0) { list.Add(a); list.Add(b); list.Add(d); }
                    if (iy != EarHeight - 1) { list.Add(b); list.Add(c); list.Add(d); }
                }
            }
            indices = list.ToArray();
        }

        /// <summary>One ear's vertices (head local, float32): positions, normals, and the triangles, for the side (+1, -1) of a skull whose ear line is <paramref name="earZ"/> and radius <paramref name="r"/>.</summary>
        internal static void Ear(int side, double earZ, double r, double[] skull, out float[] positions, out float[] normals, out int[] indices)
        {
            Sphere(out float[] sv, out float[] sn, out indices);
            double sx = 0.12 * r, sy = 0.22 * r, sz = 0.05 * r;
            double tx = -0.06 * r, ty = -0.08 * r;
            double tz = Math.Sign(side * skull[2] * r * 0.98) * (earZ * skull[2] + 0.025) * r;
            // Object3D.updateMatrix: compose(position, quaternion of Euler (0, 0, 0.12), scale)
            double half = 0.12 / 2;
            double qz = JsMath.Sin(half), qw = JsMath.Cos(half);
            double z2 = qz + qz;
            double zz = qz * z2, wz = qw * z2;
            double m00 = (1 - zz) * sx, m10 = wz * sx, m01 = -wz * sy, m11 = (1 - zz) * sy, m22 = sz;
            // the normal matrix: the inverse transpose of the upper 3 x 3
            double det = m00 * (m11 * m22) - m01 * (m10 * m22);
            double a0 = m11 * m22 / det, a1 = -(m10 * m22) / det, b0 = -(m01 * m22) / det, b1 = m00 * m22 / det, c2 = (m00 * m11 - m01 * m10) / det;
            positions = new float[EarVertices * 3];
            normals = new float[EarVertices * 3];
            for (int k = 0; k < EarVertices; k++)
            {
                double x = sv[k * 3], y = sv[k * 3 + 1], z = sv[k * 3 + 2];
                positions[k * 3] = (float)(m00 * x + m01 * y + tx);
                positions[k * 3 + 1] = (float)(m10 * x + m11 * y + ty);
                positions[k * 3 + 2] = (float)(m22 * z + tz);
                double nx = sn[k * 3], ny = sn[k * 3 + 1], nz = sn[k * 3 + 2];
                double ox = a0 * nx + a1 * ny, oy = b0 * nx + b1 * ny, oz = c2 * nz;
                double length = Math.Sqrt(ox * ox + oy * oy + oz * oz);
                if (length == 0) length = 1;
                normals[k * 3] = (float)(ox / length); normals[k * 3 + 1] = (float)(oy / length); normals[k * 3 + 2] = (float)(oz / length);
            }
        }

        /// <summary>
        /// The head of a cast on a man: <paramref name="painted"/> a crowd's (coarse, painted from the thumbnail and the scalp, no residual), else a
        /// man drawn in full. <paramref name="radius"/> his body's headRadius. <paramref name="drawn"/> (lane 2): a battle head, morphed by
        /// <see cref="FaceMorph.HeadPointDrawn"/>; false, the page's morph (the parity tests').
        /// </summary>
        public static HeadGeometry Build(FaceData data, FaceRecord record, bool female, double radius, bool painted, bool drawn = false)
        {
            FaceCast cast = record.Cast;
            string set = data.FaceSets[cast.Face];
            if (cast.FaceId == null) cast.FaceId = data.FaceIds[cast.Face];
            HeadShape shape = FaceBases.ShapeForCast(data, set, cast.FaceId, female);
            float[] residual = !painted ? FaceBases.Residual(data, shape.Residual) : null;
            MorphWeights morph = FaceMorph.Weights(female, record.Morph);
            LatticeHead skull = HeadLattice.Build(data, radius, morph, shape.Weights, residual, cast.Jitter, painted, female, drawn: drawn && !painted);
            int sv = skull.Vertices;
            double[] skullAxes = data.Skull;
            var geometry = new HeadGeometry { Skull = skull, SkullVertices = sv, Vertices = sv + 2 * EarVertices, Painted = painted, Radius = radius, Near = skull.Indices, Far = skull.FarIndices };
            int n = geometry.Vertices;
            geometry.Positions = new float[n * 3];
            geometry.Normals = new float[n * 3];
            geometry.Tangents = new float[n * 4];
            geometry.Uvs = new float[n * 2];
            geometry.Colours = new float[n * 3];
            for (int k = 0; k < sv * 3; k++) geometry.Positions[k] = (float)skull.Positions[k];
            Array.Copy(skull.Normals, geometry.Normals, sv * 3);
            Array.Copy(skull.Tangents, geometry.Tangents, sv * 4);
            for (int k = 0; k < sv * 2; k++) geometry.Uvs[k] = (float)skull.Uvs[k];
            var skullColours = new float[sv * 3];
            for (int k = 0; k < skullColours.Length; k++) skullColours[k] = (float)skull.Colors[k];
            Array.Copy(skullColours, geometry.Colours, skullColours.Length);
            var ears = new System.Collections.Generic.List<int>();
            for (int e = 0; e < 2; e++)
            {
                int side = e == 0 ? 1 : -1;
                Ear(side, skull.EarZ, radius, skullAxes, out float[] ep, out float[] en, out int[] ei);
                int at = sv + e * EarVertices;
                Array.Copy(ep, 0, geometry.Positions, at * 3, ep.Length);
                Array.Copy(en, 0, geometry.Normals, at * 3, en.Length);
                for (int k = 0; k < EarVertices; k++)
                {
                    skull.UvAt(ep[k * 3], ep[k * 3 + 1], ep[k * 3 + 2], out double u, out double v);
                    geometry.Uvs[(at + k) * 2] = (float)u;
                    geometry.Uvs[(at + k) * 2 + 1] = (float)v;
                    // (An ear's tangent need only be square to its normal: up cross normal.)
                    double nx = en[k * 3], ny = en[k * 3 + 1], nz = en[k * 3 + 2];
                    double tx = nz, ty = 0, tz = -nx;
                    double lengthSq = tx * tx + ty * ty + tz * tz;
                    if (lengthSq < 1e-6) { tx = 1; ty = 0; tz = 0; }
                    double length = Math.Sqrt(tx * tx + ty * ty + tz * tz);
                    if (length == 0) length = 1;
                    geometry.Tangents[(at + k) * 4] = (float)(tx / length);
                    geometry.Tangents[(at + k) * 4 + 1] = (float)(ty / length);
                    geometry.Tangents[(at + k) * 4 + 2] = (float)(tz / length);
                    geometry.Tangents[(at + k) * 4 + 3] = -1f;
                    geometry.Colours[(at + k) * 3] = geometry.Colours[(at + k) * 3 + 1] = geometry.Colours[(at + k) * 3 + 2] = 1f;
                }
                foreach (int index in ei) ears.Add(index + at);
            }
            geometry.Ears = ears.ToArray();
            if (painted)
            {
                // face.js :633-662, photoface.js paintFromFace: the scalp's draws from the detail seed, the thumbnail's colours over the vertices' paint
                var draws = new HeadPaint.Draws(cast.Detail[0]);
                geometry.Scalp = HeadPaint.ScalpOf(cast.HairLength, cast.HairScalp, cast.HairStubble, female, cast.Age, draws);
                var skullUv = new double[sv * 2];
                // (The geometry's uv attribute is a Float32BufferAttribute: the colours are read at its float32 coordinates.)
                for (int k = 0; k < sv * 2; k++) skullUv[k] = geometry.Uvs[k];
                float[] colours = HeadPaint.FromFace(data, cast, skullUv, skullColours);
                HeadPaint.PaintScalp(colours, skullUv, geometry.Scalp, cast.Paint);
                Array.Copy(colours, geometry.Colours, colours.Length);
                var earUv = new double[2 * EarVertices * 2];
                for (int k = 0; k < earUv.Length; k++) earUv[k] = geometry.Uvs[sv * 2 + k];
                float[] earColours = HeadPaint.FromFace(data, cast, earUv, null);
                Array.Copy(earColours, 0, geometry.Colours, sv * 3, earColours.Length);
            }
            else
            {
                var draws = new HeadPaint.Draws(cast.Detail[0]);
                geometry.Scalp = HeadPaint.ScalpOf(cast.HairLength, cast.HairScalp, cast.HairStubble, female, cast.Age, draws);
            }
            return geometry;
        }
    }
}
