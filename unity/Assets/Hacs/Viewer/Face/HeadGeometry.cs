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

    /// <summary>face.js buildHead's head on the photo path: <see cref="Build"/>. The ears are sculpted (<see cref="SculptedEar"/>, lane 2, PARITY D60); the page's (face.js :481-514, three.js's SphereGeometry(1, 12, 10), scaled, turned and set at the skull's side) is <see cref="Ear"/>, kept for reference. Their texture coordinates are the skull's nearest point's.</summary>
    public static class HeadGeometries
    {
        private const int EarWidth = 12, EarHeight = 10;
        private static readonly Unity.Profiling.ProfilerMarker MarkLattice = new Unity.Profiling.ProfilerMarker("Heads.Lattice");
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

        // ---- (lane 2; the owner's call on the Fable review 1 #9, PARITY D60) a sculpted ear in place of the page's flattened sphere: a helix rolled over
        // the scapha, the antihelix ridge, the concha's bowl down to the ear canal, the lobe soft below and the ear's back closed onto the head; 154 triangles.
        // The page's sphere (Ear) is kept for reference only.

        /// <summary>The sculpted ear's rings, outer to inner: the share of the outline each sits at and how far it stands off the ear's plane (of the radius).</summary>
        // (lane 2, owner 2026-12-13: the helix a thicker roll (rings 0 and 1 apart and both high), the rest low, so the ear is a slim shell, not a tab)
        private static readonly double[] EarRingScale = { 1.0, 0.86, 0.76, 0.62, 0.42 }, EarRingRise = { 0.045, 0.06, 0.018, 0.04, 0.008 };
        public const int EarSegments = 14;
        /// <summary>The sculpted ear's vertices: five rings, the concha's floor, the back's root ring.</summary>
        public const int SculptedEarVertices = 5 * EarSegments + 1 + EarSegments;
        /// <summary>(lane 2, owner 2026-12-13) The angle the ear's shell stands off the skull, its free edge behind (the cephalo-auricular angle: 15-25 degrees).</summary>
        public const double EarAngle = 20 * Math.PI / 180;

        private static double EarSmooth(double a, double b, double x)
        {
            double t = Math.Min(1, Math.Max(0, (x - a) / (b - a)));
            return t * t * (3 - 2 * t);
        }

        /// <summary>A sculpted ear vertex's shade (multiplied into the skin): the rings' cavities darker, as their occlusion would make them.</summary>
        public static float EarShade(int vertex)
        {
            int ring = vertex / EarSegments;
            switch (ring)
            {
                case 0: return 0.95f;
                case 1: return 1f;
                case 2: return 0.78f;
                case 3: return 0.93f;
                case 4: return 0.68f;
                default: return vertex == 5 * EarSegments ? 0.45f : 0.7f;
            }
        }

        /// <summary>(lane 2, owner 2026-12-13) How thin the ear is at a vertex, 0 to 1: the helix's rim lets the light through (the shader's red back light), the bowl less.</summary>
        public static float EarThin(int vertex)
        {
            int ring = vertex / EarSegments;
            return ring == 0 ? 1f : ring == 1 ? 0.8f : ring < 5 ? 0.45f : vertex == 5 * EarSegments ? 0.3f : 0f;
        }

        /// <summary>
        /// One sculpted ear (head local, float32): positions, smooth normals and its triangles, for the side (+1 left, -1 right) of a skull whose ear line is
        /// <paramref name="earZ"/>. Its front (the tragus and the helix's root) sits on the head; the shell opens back at <see cref="EarAngle"/>, so the concha
        /// faces forward and out and from the front only a slim edge of helix shows.
        /// </summary>
        public static void SculptedEar(int side, double earZ, double r, double[] skull, out float[] positions, out float[] normals, out int[] indices)
        {
            int n = EarSegments;
            var p = new double[SculptedEarVertices * 3];
            // the outline: t from the top round the back (sin t > 0: x negative) to the lobe and up the front (sin t < 0); the front half narrower (it joins
            // the face at the tragus and the helix's root), the lobe narrower and rounder
            double halfWide = 0.17 * r, halfTall = 0.3 * r;
            double centreX = -0.07 * r, centreY = -0.1 * r;
            double baseZ = side * (earZ * skull[2] - 0.01) * r;
            double rootX = 0.55 * halfWide, open = Math.Tan(EarAngle);
            const double tilt = -0.2; // the ear leans back
            void Put(int vertex, double a, double b, double rise)
            {
                double x = a * Math.Cos(tilt) - b * Math.Sin(tilt), y = a * Math.Sin(tilt) + b * Math.Cos(tilt);
                p[vertex * 3] = centreX + x;
                p[vertex * 3 + 1] = centreY + y;
                // the shell opens away from the head behind its root, as far as the angle takes it
                p[vertex * 3 + 2] = baseZ + side * (rise + Math.Max(0, rootX - a) * open);
            }
            for (int ring = 0; ring < 5; ring++)
                for (int k = 0; k < n; k++)
                {
                    double t = 2 * Math.PI * k / n;
                    double front = EarSmooth(-0.1, -0.9, Math.Sin(t));
                    double low = EarSmooth(-0.3, -0.9, Math.Cos(t));
                    double a = -halfWide * Math.Sin(t) * (1 - 0.45 * front) * (1 - 0.2 * low);
                    double b = halfTall * Math.Cos(t) * (1 - 0.12 * low);
                    double scale = EarRingScale[ring];
                    // the lobe has no helix or antihelix: one soft swell; the front (tragus) low on the head
                    double rise = EarRingRise[ring] * (1 - 0.6 * front);
                    if (low > 0) rise += ((ring == 4 ? 0.02 : 0.035) - rise) * low;
                    Put(ring * n + k, a * scale, b * scale - (1 - scale) * 0.05 * r, rise * r);
                }
            // the concha's floor, at the ear canal: forward and low of the middle
            Put(5 * n, 0.04 * r, -0.05 * r, 0.0);
            // the root: where the ear's back meets the head (on the head, not opened out)
            for (int k = 0; k < n; k++)
            {
                double t = 2 * Math.PI * k / n;
                double front = EarSmooth(-0.1, -0.9, Math.Sin(t));
                double a = -halfWide * Math.Sin(t) * (1 - 0.45 * front) * 0.62, b = halfTall * Math.Cos(t) * 0.78 - 0.02 * r;
                double x = a * Math.Cos(tilt) - b * Math.Sin(tilt), y = a * Math.Sin(tilt) + b * Math.Cos(tilt);
                int vertex = 5 * n + 1 + k;
                p[vertex * 3] = centreX + x;
                p[vertex * 3 + 1] = centreY + y;
                p[vertex * 3 + 2] = baseZ - side * 0.02 * r;
            }
            var tris = new System.Collections.Generic.List<int>();
            void Tri(int a, int b, int c, bool back)
            {
                // wound so that it faces out of the ear's front, or (its back) away from the ear's middle and toward the head
                double ux = p[b * 3] - p[a * 3], uy = p[b * 3 + 1] - p[a * 3 + 1], uz = p[b * 3 + 2] - p[a * 3 + 2];
                double vx = p[c * 3] - p[a * 3], vy = p[c * 3 + 1] - p[a * 3 + 1], vz = p[c * 3 + 2] - p[a * 3 + 2];
                double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
                double mx = (p[a * 3] + p[b * 3] + p[c * 3]) / 3 - centreX, my = (p[a * 3 + 1] + p[b * 3 + 1] + p[c * 3 + 1]) / 3 - centreY;
                double want = back ? nx * mx + ny * my - nz * side * 0.2 * r : nz * side;
                tris.Add(a);
                if (want < 0) { tris.Add(c); tris.Add(b); }
                else { tris.Add(b); tris.Add(c); }
            }
            for (int ring = 0; ring < 4; ring++)
                for (int k = 0; k < n; k++)
                {
                    int k1 = (k + 1) % n;
                    int a = ring * n + k, b = ring * n + k1, c = (ring + 1) * n + k, d = (ring + 1) * n + k1;
                    Tri(a, b, d, false);
                    Tri(a, d, c, false);
                }
            for (int k = 0; k < n; k++) Tri(4 * n + k, 4 * n + (k + 1) % n, 5 * n, false);
            for (int k = 0; k < n; k++)
            {
                int k1 = (k + 1) % n;
                Tri(k, k1, 5 * n + 1 + k1, true);
                Tri(k, 5 * n + 1 + k1, 5 * n + 1 + k, true);
            }
            indices = tris.ToArray();
            // smooth normals: the triangles' area-weighted normals summed at their corners
            var acc = new double[p.Length];
            for (int t = 0; t < indices.Length; t += 3)
            {
                int a = indices[t], b = indices[t + 1], c = indices[t + 2];
                double ux = p[b * 3] - p[a * 3], uy = p[b * 3 + 1] - p[a * 3 + 1], uz = p[b * 3 + 2] - p[a * 3 + 2];
                double vx = p[c * 3] - p[a * 3], vy = p[c * 3 + 1] - p[a * 3 + 1], vz = p[c * 3 + 2] - p[a * 3 + 2];
                double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
                foreach (int v in new[] { a, b, c }) { acc[v * 3] += nx; acc[v * 3 + 1] += ny; acc[v * 3 + 2] += nz; }
            }
            positions = new float[p.Length];
            normals = new float[p.Length];
            for (int v = 0; v < SculptedEarVertices; v++)
            {
                double length = Math.Sqrt(acc[v * 3] * acc[v * 3] + acc[v * 3 + 1] * acc[v * 3 + 1] + acc[v * 3 + 2] * acc[v * 3 + 2]);
                if (length == 0) length = 1;
                for (int axis = 0; axis < 3; axis++)
                {
                    positions[v * 3 + axis] = (float)p[v * 3 + axis];
                    normals[v * 3 + axis] = (float)(acc[v * 3 + axis] / length);
                }
            }
        }

        /// <summary>
        /// The head of a cast on a man: <paramref name="painted"/> a crowd's (coarse, painted from the thumbnail and the scalp, no residual), else a
        /// man drawn in full. <paramref name="radius"/> his body's headRadius. <paramref name="drawn"/> (lane 2): a battle head, morphed by
        /// <see cref="FaceMorph.HeadPointDrawn"/> (a crowd head: its black hair painted as <see cref="HeadRenderer.DrawnHair"/>); false, the page's (the parity tests'). Every head
        /// wears the sculpted ears (<see cref="SculptedEar"/>, PARITY D60).
        /// </summary>
        public static HeadGeometry Build(FaceData data, FaceRecord record, bool female, double radius, bool painted, bool drawn = false, HeadLattice.Scratch scratch = null)
        {
            // (w4r) the lattice's in-between arrays from this thread's scratch; with an outputs scratch (a crowd photo head's) the head's own too
            HeadLattice.Scratch ws = scratch ?? HeadLattice.LocalFor(female, painted);
            bool outs = scratch != null && scratch.Outputs;
            FaceCast cast = record.Cast;
            string set = data.FaceSets[cast.Face];
            if (cast.FaceId == null) cast.FaceId = data.FaceIds[cast.Face];
            // (a made face: its own shares of the bases, its photo's residual and its sculpt, MadeFaces; none, the cast's set's)
            IMadeFace made = MadeFaces.Of(cast);
            HeadShape shape = MadeFaces.ShapeFor(data, cast, female, made);
            float[] residual = !painted ? FaceBases.Residual(data, shape.Residual, ws) : null;
            MorphWeights morph = FaceMorph.Weights(female, record.Morph);
            LatticeHead skull;
            using (MarkLattice.Auto()) skull = HeadLattice.Build(data, radius, morph, shape.Weights, residual, cast.Jitter, painted, female, drawn: drawn && !painted, scratch: ws, sculpt: made);
            int sv = skull.Vertices;
            double[] skullAxes = data.Skull;
            var geometry = new HeadGeometry { Skull = skull, SkullVertices = sv, Vertices = sv + 2 * SculptedEarVertices, Painted = painted, Radius = radius, Near = skull.Indices, Far = skull.FarIndices };
            int n = geometry.Vertices;
            // (every element of these is written below: the skull's, then each ear's)
            geometry.Positions = outs ? HeadLattice.Scratch.Take(ref ws.Positions32, n * 3) : new float[n * 3];
            geometry.Normals = outs ? HeadLattice.Scratch.Take(ref ws.Normals32, n * 3) : new float[n * 3];
            geometry.Tangents = outs ? HeadLattice.Scratch.Take(ref ws.Tangents32, n * 4) : new float[n * 4];
            geometry.Uvs = outs ? HeadLattice.Scratch.Take(ref ws.Uvs32, n * 2) : new float[n * 2];
            geometry.Colours = outs ? HeadLattice.Scratch.Take(ref ws.Colours32, n * 3) : new float[n * 3];
            for (int k = 0; k < sv * 3; k++) geometry.Positions[k] = (float)skull.Positions[k];
            Array.Copy(skull.Normals, geometry.Normals, sv * 3);
            Array.Copy(skull.Tangents, geometry.Tangents, sv * 4);
            for (int k = 0; k < sv * 2; k++) geometry.Uvs[k] = (float)skull.Uvs[k];
            // (a photo head's are only copied: the scratch's; a painted head's are read by its paint, a new array)
            float[] skullColours = painted ? new float[sv * 3] : HeadLattice.Scratch.Take(ref ws.SkullColours, sv * 3);
            for (int k = 0; k < skullColours.Length; k++) skullColours[k] = (float)skull.Colors[k];
            Array.Copy(skullColours, geometry.Colours, skullColours.Length);
            var ears = new System.Collections.Generic.List<int>();
            for (int e = 0; e < 2; e++)
            {
                int side = e == 0 ? 1 : -1;
                SculptedEar(side, skull.EarZ, radius, skullAxes, out float[] ep, out float[] en, out int[] ei);
                int at = sv + e * SculptedEarVertices;
                Array.Copy(ep, 0, geometry.Positions, at * 3, ep.Length);
                Array.Copy(en, 0, geometry.Normals, at * 3, en.Length);
                for (int k = 0; k < SculptedEarVertices; k++)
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
                    // (the sculpted ear's own shade: the concha's bowl and the scapha's groove darker, the root in the head's shadow)
                    // (owner 2026-12-13: the ear a little redder than the face, the rim most: blood near the surface)
                    float shade = EarShade(k), red = 0.06f + 0.06f * EarThin(k);
                    geometry.Colours[(at + k) * 3] = shade;
                    geometry.Colours[(at + k) * 3 + 1] = shade * (0.96f - red);
                    geometry.Colours[(at + k) * 3 + 2] = shade * (0.95f - red);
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
                // (lane 2: a battle's crowd head paints a black the way the photo heads draw it, HeadRenderer.DrawnHair; the parity tests' heads, the look's own)
                HeadPaint.PaintScalp(colours, skullUv, geometry.Scalp, drawn ? (UnityEngine.Color32)HeadRenderer.DrawnHair(cast.Paint) : cast.Paint);
                // (lane hair: a battle's crowd head draws a shaved pate as stubble; the parity tests' heads keep the photo's own)
                if (drawn && (cast.HairScalp == "pate" || cast.HairScalp == "front" || cast.HairScalp == "band"))
                    HeadPaint.PaintShaved(colours, skullUv, geometry.Scalp, HeadRenderer.DrawnHair(cast.Paint));
                if (drawn && HairStyles.Mustache(cast.FacialHair)) HeadPaint.PaintBeard(colours, skullUv, cast.FacialHair, HeadRenderer.DrawnHair(cast.Paint));
                Array.Copy(colours, geometry.Colours, colours.Length);
                var earUv = new double[2 * SculptedEarVertices * 2];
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
