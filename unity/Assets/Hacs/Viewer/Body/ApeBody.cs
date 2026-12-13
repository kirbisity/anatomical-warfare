using System;
using System.Collections.Generic;
using Hacs.Sim;

namespace Hacs.Viewer
{
    /// <summary>
    /// A great ape's body and coat as one furred surface (apebody.js, the look's <c>bodyStyle: 'ape'</c>; reference-images anatomy/primates: the
    /// silverbacks walking and sitting), drawn from the same body numbers as every fighter's and meshed as the page meshes its anatomy field
    /// (bodymesh.js: rounded primitives blended with a smooth minimum, surface nets, each vertex weighted to its nearest bones): the trapezius' hump
    /// with the head sunk low before it, arms like a man's thighs, the barrel chest and the leaf-eater's gut, a broad flat rump, short thick thighs;
    /// the coat over all of it, roughed by strands that hang down the limbs, and its colour (<see cref="Tint"/>) the coat's, silver over the saddle,
    /// the bare chest darker. In the bind pose, the JS's axes; skinned as <see cref="LoftBody"/>'s skins are. Plain arrays: built and checked without a
    /// graphics device.
    /// </summary>
    public static class ApeBody
    {
        // apebody.js APE
        public const double Cell = 0.023, Blend = 0.035, Coat = 0.012, ArmCoat = 1.6, Strand = 0.003, Across = 0.018, Along = 0.09;
        public const double Shade = 0.16, SaddleEdge = 0.45, Grizzle = 0.3, ChestBare = 0.8;
        // bodymesh.js MESH
        private const double WeightPower = 6;

        /// <summary>The ape's mesh and its coat's colour a vertex (rgb, a multiple of the skin's colour: 1 is the coat itself).</summary>
        public sealed class Built
        {
            public LoftMesh Mesh;
            public float[] Tint;
        }

        private interface IShape
        {
            double[] Box { get; }
            double Distance(double x, double y, double z);
        }

        private sealed class Cone : IShape
        {
            private readonly D3 _a, _ab;
            private readonly double _r1, _r2, _ll;
            public double[] Box { get; }
            public Cone(D3 a, D3 b, double r1, double r2)
            {
                _a = a; _ab = D3.Sub(b, a); _r1 = r1; _r2 = r2; _ll = D3.Dot(_ab, _ab);
                double pad = Math.Max(r1, r2);
                Box = new[] { Math.Min(a.X, b.X) - pad, Math.Min(a.Y, b.Y) - pad, Math.Min(a.Z, b.Z) - pad, Math.Max(a.X, b.X) + pad, Math.Max(a.Y, b.Y) + pad, Math.Max(a.Z, b.Z) + pad };
            }
            public double Distance(double x, double y, double z)
            {
                double px = x - _a.X, py = y - _a.Y, pz = z - _a.Z;
                double t = _ll > 0 ? (px * _ab.X + py * _ab.Y + pz * _ab.Z) / _ll : 0;
                t = t < 0 ? 0 : t > 1 ? 1 : t;
                double dx = px - _ab.X * t, dy = py - _ab.Y * t, dz = pz - _ab.Z * t;
                return Math.Sqrt(dx * dx + dy * dy + dz * dz) - (_r1 + (_r2 - _r1) * t);
            }
        }

        private sealed class Ellipsoid : IShape
        {
            private readonly D3 _c;
            private readonly double _rx, _ry, _rz;
            public double[] Box { get; }
            public Ellipsoid(D3 c, double rx, double ry, double rz)
            {
                _c = c; _rx = rx; _ry = ry; _rz = rz;
                double pad = Math.Max(rx, Math.Max(ry, rz));
                Box = new[] { c.X - pad, c.Y - pad, c.Z - pad, c.X + pad, c.Y + pad, c.Z + pad };
            }
            public double Distance(double x, double y, double z)
            {
                double u = (x - _c.X) / _rx, v = (y - _c.Y) / _ry, w = (z - _c.Z) / _rz;
                double k0 = Math.Sqrt(u * u + v * v + w * w);
                double k1 = Math.Sqrt((u / _rx) * (u / _rx) + (v / _ry) * (v / _ry) + (w / _rz) * (w / _rz));
                return k1 > 0 ? k0 * (k0 - 1) / k1 : -Math.Min(_rx, Math.Min(_ry, _rz));
            }
        }

        private static D3 Lerp(in D3 a, in D3 b, double t) => new D3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
        private static D3 Add(in D3 a, double x, double y, double z) => new D3(a.X + x, a.Y + y, a.Z + z);

        /// <summary>apebody.js apeNoise: a small hashed value noise in 3D (0..1), smooth between lattice points.</summary>
        public static double Noise(double x, double y, double z)
        {
            double fx = Math.Floor(x), fy = Math.Floor(y), fz = Math.Floor(z);
            double tx = x - fx, ty = y - fy, tz = z - fz;
            double sx = tx * tx * (3 - 2 * tx), sy = ty * ty * (3 - 2 * ty), sz = tz * tz * (3 - 2 * tz);
            int ix = (int)fx, iy = (int)fy, iz = (int)fz;
            double Hash(int i, int j, int k)
            {
                int h = unchecked(i * 374761393 + j * 668265263 + k * 2147483647);
                h = unchecked((int)((uint)(h ^ (int)((uint)h >> 13)) * 1274126177u));
                return (uint)(h ^ (int)((uint)h >> 16)) / 4294967295.0;
            }
            double L(double a, double b, double t) => a + (b - a) * t;
            double Plane(int k) => L(L(Hash(ix, iy, k), Hash(ix + 1, iy, k), sx), L(Hash(ix, iy + 1, k), Hash(ix + 1, iy + 1, k), sx), sy);
            return L(Plane(iz), Plane(iz + 1), sz);
        }

        /// <summary>apebody.js strands: a noise fine across the hair and long along it (the bind pose's up), two octaves.</summary>
        public static double Strands(double x, double y, double z) =>
            0.65 * Noise(x / Across, y / Along, z / Across) + 0.35 * Noise(x / (Across * 0.5), y / (Along * 0.5), z / (Across * 0.5) + 17);

        /// <summary>The body: its mesh in the bind pose, skinned to <see cref="Rig"/>'s bones, and its coat's tint (saddle <paramref name="saddle"/> over coat <paramref name="coat"/>, 0xrrggbb).</summary>
        public static Built Build(BodyRecord body, int coat, int saddle)
        {
            D3[] points = Rig.BindPoints(body);
            double[] L = body.Lengths;
            double H = body.HeightM;
            double coatDepth = Coat * H;
            D3 pelvis = points[P.Pelvis], neck = points[P.Neck], head = points[P.Head];
            D3 TrunkAt(double u, double forward = 0) => Add(Lerp(pelvis, neck, u), forward, 0, 0);
            double R = body.SkinRadius(BodyRecord.TrunkSegment) + coatDepth;
            double muscle = body.Muscle(BodyRecord.TrunkSegment) / Math.Max(1e-9, body.Muscle(BodyRecord.TrunkSegment) + body.Fat(BodyRecord.TrunkSegment));
            double trunk = L[BodyRecord.Trunk], halfShoulders = L[BodyRecord.ShoulderSpan] / 2, hipSpan = L[BodyRecord.HipSpan], neckToHead = L[BodyRecord.NeckToHead], headRadius = L[BodyRecord.HeadRadius];
            var shapes = new List<IShape>
            {
                // the chest: a deep barrel as wide as the shoulders; the gut, wider at the waist, carried forward and down; the rump, broad and flat behind
                new Ellipsoid(TrunkAt(0.64, R * 0.05), R * 0.95, trunk * 0.34, halfShoulders + R * 0.25),
                new Ellipsoid(TrunkAt(0.3, R * 0.22), R * 1.0, trunk * 0.3, hipSpan * 0.5 + R * 0.55),
                new Ellipsoid(TrunkAt(0.04, -R * 0.12), R * 0.82, trunk * 0.2, hipSpan * 0.5 + body.SkinRadius(BodyRecord.LThighSegment) + coatDepth),
                // the trapezius: the hump from the back of the skull out over the shoulders; the back's breadth under it
                new Ellipsoid(Add(neck, -R * 0.3, neckToHead * 0.25, 0), R * 0.62, neckToHead * 0.95 + 0.04 * H * muscle, halfShoulders * 0.95),
                new Ellipsoid(TrunkAt(0.55, -R * 0.35), R * 0.6, trunk * 0.38, halfShoulders + R * 0.15),
                // a short neck running up into the skull
                new Cone(Add(neck, 0.01 * H, -0.02 * H, 0), Lerp(neck, head, 0.6), headRadius * 1.25 + coatDepth, headRadius * 0.95),
            };
            for (int s = 0; s < 2; s++)
            {
                bool left = s == 0;
                double sign = left ? 1 : -1;
                D3 shoulder = points[left ? P.LShoulder : P.RShoulder], elbow = points[left ? P.LElbow : P.RElbow], hand = points[left ? P.LHand : P.RHand];
                double armCoat = coatDepth * ArmCoat;
                double upper = body.SkinRadius(left ? BodyRecord.LUpperArmSegment : BodyRecord.RUpperArmSegment) + armCoat;
                double fore = body.SkinRadius(left ? BodyRecord.LForearmSegment : BodyRecord.RForearmSegment) + armCoat;
                shapes.Add(new Ellipsoid(Add(shoulder, 0, -0.01 * H, sign * 0.01 * H), upper * 1.35, upper * 1.45, upper * 1.3));
                shapes.Add(new Cone(Add(neck, -R * 0.15, neckToHead * 0.2, 0), Add(shoulder, -R * 0.05, 0.01 * H, 0), R * 0.42, upper * 1.05));
                shapes.Add(new Cone(shoulder, elbow, upper * 1.08, upper * 0.88));
                shapes.Add(new Cone(Add(Lerp(shoulder, elbow, 0.25), upper * 0.3, 0, 0), Add(Lerp(shoulder, elbow, 0.7), upper * 0.28, 0, 0), upper * 0.75, upper * 0.6));
                shapes.Add(new Cone(Add(Lerp(shoulder, elbow, 0.2), -upper * 0.32, 0, 0), Add(Lerp(shoulder, elbow, 0.75), -upper * 0.3, 0, 0), upper * 0.8, upper * 0.62));
                D3 wrist = Lerp(elbow, hand, 0.92);
                shapes.Add(new Cone(elbow, Lerp(elbow, hand, 0.4), fore * 1.15, fore * 1.08));
                shapes.Add(new Cone(Lerp(elbow, hand, 0.4), wrist, fore * 1.08, fore * 0.82));
                D3 hip = points[left ? P.LHip : P.RHip], knee = points[left ? P.LKnee : P.RKnee], foot = points[left ? P.LFoot : P.RFoot];
                double thigh = body.SkinRadius(left ? BodyRecord.LThighSegment : BodyRecord.RThighSegment) + coatDepth;
                double shank = body.SkinRadius(left ? BodyRecord.LShankSegment : BodyRecord.RShankSegment) + coatDepth;
                shapes.Add(new Cone(Add(hip, -0.01 * H, 0.03 * H, sign * 0.01 * H), knee, thigh * 1.15, thigh * 0.78));
                shapes.Add(new Ellipsoid(knee, shank * 0.95, shank, shank * 0.95));
                shapes.Add(new Cone(knee, Lerp(knee, foot, 0.92), shank * 0.92, shank * 0.62));
                shapes.Add(new Cone(Add(Lerp(knee, foot, 0.15), -shank * 0.25, 0, 0), Add(Lerp(knee, foot, 0.5), -shank * 0.18, 0, 0), shank * 0.65, shank * 0.4));
            }

            // the field, roughed by the strands, and its surface
            double blend = Blend * H / 1.8;
            Field field = Sample(shapes, Cell, blend);
            double rough = Strand * H;
            for (int k = 0; k < field.Nz; k++)
                for (int j = 0; j < field.Ny; j++)
                    for (int i = 0; i < field.Nx; i++)
                        field.Values[i + field.Nx * (j + field.Ny * k)] += (float)((Strands(field.Low.X + i * Cell, field.Low.Y + j * Cell, field.Low.Z + k * Cell) - 0.5) * 2 * rough);
            SurfaceNets(field, out List<float> positions, out List<float> normals, out List<int> indices);
            int count = positions.Count / 3;
            var rig = new Rig(body);
            var frames = new BoneFrame[Rig.BoneCount];
            rig.BoneFrames(points, frames);
            float[] pos = positions.ToArray();
            Weights(pos, frames, out int[] skinIndex, out float[] skinWeight);
            var mesh = new LoftMesh(count, pos, normals.ToArray(), indices.ToArray(), skinIndex, skinWeight, frames, new[] { 0, count });
            return new Built { Mesh = mesh, Tint = Tint(body, pos, points, R, skinIndex, coat, saddle) };
        }

        private sealed class Field
        {
            public float[] Values;
            public int Nx, Ny, Nz;
            public D3 Low;
        }

        private static double SmoothMin(double a, double b, double k)
        {
            double h = Math.Max(k - Math.Abs(a - b), 0) / k;
            return Math.Min(a, b) - h * h * k / 4;
        }

        private static Field Sample(List<IShape> shapes, double cell, double blend)
        {
            double margin = blend + cell * 2;
            var low = new[] { double.MaxValue, double.MaxValue, double.MaxValue };
            var high = new[] { double.MinValue, double.MinValue, double.MinValue };
            foreach (IShape shape in shapes)
                for (int a = 0; a < 3; a++)
                {
                    low[a] = Math.Min(low[a], shape.Box[a] - margin);
                    high[a] = Math.Max(high[a], shape.Box[a + 3] + margin);
                }
            var size = new int[3];
            for (int a = 0; a < 3; a++) size[a] = (int)Math.Ceiling((high[a] - low[a]) / cell) + 1;
            var f = new Field { Nx = size[0], Ny = size[1], Nz = size[2], Low = new D3(low[0], low[1], low[2]), Values = new float[size[0] * size[1] * size[2]] };
            for (int n = 0; n < f.Values.Length; n++) f.Values[n] = 1;
            foreach (IShape shape in shapes)
            {
                var from = new int[3];
                var to = new int[3];
                for (int a = 0; a < 3; a++)
                {
                    from[a] = Math.Max(0, (int)Math.Floor((shape.Box[a] - margin - low[a]) / cell));
                    to[a] = Math.Min(size[a] - 1, (int)Math.Ceiling((shape.Box[a + 3] + margin - low[a]) / cell));
                }
                for (int k = from[2]; k <= to[2]; k++)
                {
                    double z = low[2] + k * cell;
                    for (int j = from[1]; j <= to[1]; j++)
                    {
                        double y = low[1] + j * cell;
                        int index = from[0] + f.Nx * (j + f.Ny * k);
                        for (int i = from[0]; i <= to[0]; i++, index++)
                            f.Values[index] = (float)SmoothMin(f.Values[index], shape.Distance(low[0] + i * cell, y, z), blend);
                    }
                }
            }
            return f;
        }

        private static readonly int[,] Corners = { { 0, 0, 0 }, { 1, 0, 0 }, { 0, 1, 0 }, { 1, 1, 0 }, { 0, 0, 1 }, { 1, 0, 1 }, { 0, 1, 1 }, { 1, 1, 1 } };
        private static readonly int[,] Edges = { { 0, 1 }, { 2, 3 }, { 4, 5 }, { 6, 7 }, { 0, 2 }, { 1, 3 }, { 4, 6 }, { 5, 7 }, { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 } };

        /// <summary>bodymesh.js surfaceNets: one vertex a cell the surface crosses, quads across each crossing edge, wound counter-clockwise from outside.</summary>
        private static void SurfaceNets(Field f, out List<float> positions, out List<float> normals, out List<int> indices)
        {
            int nx = f.Nx, ny = f.Ny, nz = f.Nz;
            float At(int i, int j, int k) => f.Values[i + nx * (j + ny * k)];
            var cellVertex = new int[nx * ny * nz];
            for (int n = 0; n < cellVertex.Length; n++) cellVertex[n] = -1;
            positions = new List<float>();
            normals = new List<float>();
            var values = new double[8];
            double cell = Cell;
            for (int k = 0; k < nz - 1; k++)
                for (int j = 0; j < ny - 1; j++)
                    for (int i = 0; i < nx - 1; i++)
                    {
                        int inside = 0;
                        for (int c = 0; c < 8; c++)
                        {
                            values[c] = At(i + Corners[c, 0], j + Corners[c, 1], k + Corners[c, 2]);
                            if (values[c] < 0) inside++;
                        }
                        if (inside == 0 || inside == 8) continue;
                        double sx = 0, sy = 0, sz = 0;
                        int count = 0;
                        for (int e = 0; e < 12; e++)
                        {
                            int a = Edges[e, 0], b = Edges[e, 1];
                            if ((values[a] < 0) == (values[b] < 0)) continue;
                            double t = values[a] / (values[a] - values[b]);
                            sx += Corners[a, 0] + (Corners[b, 0] - Corners[a, 0]) * t;
                            sy += Corners[a, 1] + (Corners[b, 1] - Corners[a, 1]) * t;
                            sz += Corners[a, 2] + (Corners[b, 2] - Corners[a, 2]) * t;
                            count++;
                        }
                        double u = sx / count, v = sy / count, w = sz / count;
                        double gx = (1 - v) * (1 - w) * (values[1] - values[0]) + v * (1 - w) * (values[3] - values[2]) + (1 - v) * w * (values[5] - values[4]) + v * w * (values[7] - values[6]);
                        double gy = (1 - u) * (1 - w) * (values[2] - values[0]) + u * (1 - w) * (values[3] - values[1]) + (1 - u) * w * (values[6] - values[4]) + u * w * (values[7] - values[5]);
                        double gz = (1 - u) * (1 - v) * (values[4] - values[0]) + u * (1 - v) * (values[5] - values[1]) + (1 - u) * v * (values[6] - values[2]) + u * v * (values[7] - values[3]);
                        double g = Math.Sqrt(gx * gx + gy * gy + gz * gz);
                        if (g <= 0) g = 1;
                        cellVertex[i + nx * (j + ny * k)] = positions.Count / 3;
                        positions.Add((float)(f.Low.X + (i + u) * cell));
                        positions.Add((float)(f.Low.Y + (j + v) * cell));
                        positions.Add((float)(f.Low.Z + (k + w) * cell));
                        normals.Add((float)(gx / g));
                        normals.Add((float)(gy / g));
                        normals.Add((float)(gz / g));
                    }
            var tris = new List<int>();
            int V(int i, int j, int k) => cellVertex[i + nx * (j + ny * k)];
            void Quad(int a, int b, int c, int d, bool flip)
            {
                if (a < 0 || b < 0 || c < 0 || d < 0) return;
                if (flip) { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(d); }
                else { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(a); tris.Add(d); tris.Add(c); }
            }
            for (int k = 1; k < nz - 1; k++)
                for (int j = 1; j < ny - 1; j++)
                    for (int i = 1; i < nx - 1; i++)
                    {
                        bool here = At(i, j, k) < 0;
                        if (here != (At(i + 1, j, k) < 0)) Quad(V(i, j, k), V(i, j - 1, k), V(i, j - 1, k - 1), V(i, j, k - 1), here);
                        if (here != (At(i, j + 1, k) < 0)) Quad(V(i, j, k), V(i, j, k - 1), V(i - 1, j, k - 1), V(i - 1, j, k), here);
                        if (here != (At(i, j, k + 1) < 0)) Quad(V(i, j, k), V(i - 1, j, k), V(i - 1, j - 1, k), V(i, j - 1, k), here);
                    }
            indices = tris;
        }

        // rig.js BONES' sides: a limb bone moves skin on its own side only (left +z)
        private static int SideOf(int bone)
        {
            switch (bone)
            {
                case Rig.LClavicle: case Rig.LUpperArm: case Rig.LForearm: case Rig.LThigh: case Rig.LShin: case Rig.LFoot: return 1;
                case Rig.RClavicle: case Rig.RUpperArm: case Rig.RForearm: case Rig.RThigh: case Rig.RShin: case Rig.RFoot: return -1;
                default: return 0;
            }
        }

        private static double SegmentDistance(in D3 p, in D3 a, in D3 b)
        {
            D3 ab = D3.Sub(b, a);
            double t = Math.Max(0, Math.Min(1, D3.Dot(D3.Sub(p, a), ab) / Math.Max(1e-9, D3.Dot(ab, ab))));
            return D3.Length(D3.Sub(p, D3.Add(a, D3.Scale(ab, t))));
        }

        /// <summary>bodymesh.js skinWeights: up to four bones a vertex, by inverse distance to each bone's segment (to the 6th power), on its own side.</summary>
        private static void Weights(float[] positions, BoneFrame[] frames, out int[] skinIndex, out float[] skinWeight)
        {
            int count = positions.Length / 3;
            skinIndex = new int[count * 4];
            skinWeight = new float[count * 4];
            var scores = new double[Rig.BoneCount];
            var order = new int[Rig.BoneCount];
            for (int v = 0; v < count; v++)
            {
                var p = new D3(positions[v * 3], positions[v * 3 + 1], positions[v * 3 + 2]);
                int side = p.Z > 0.02 ? 1 : p.Z < -0.02 ? -1 : 0;
                for (int bone = 0; bone < Rig.BoneCount; bone++)
                {
                    order[bone] = bone;
                    int bs = SideOf(bone);
                    if (bs != 0 && side != 0 && bs != side) { scores[bone] = 0; continue; }
                    double d = Math.Max(0.01, SegmentDistance(p, frames[bone].Origin, frames[bone].End));
                    scores[bone] = 1 / Math.Pow(d, WeightPower);
                }
                // (a stable sort by score, highest first: the JS's sort is stable)
                Array.Sort(order, (a, b) => scores[b] != scores[a] ? scores[b].CompareTo(scores[a]) : a.CompareTo(b));
                double total = 0;
                for (int slot = 0; slot < 4; slot++) total += scores[order[slot]];
                for (int slot = 0; slot < 4; slot++)
                {
                    skinIndex[v * 4 + slot] = order[slot];
                    skinWeight[v * 4 + slot] = (float)(total > 0 ? scores[order[slot]] / total : slot == 0 ? 1 : 0);
                }
            }
        }

        /// <summary>apebody.js coatTint: the coat's colour a vertex as a multiple of the coat's own: strand by strand, the saddle's silver, the bare chest.</summary>
        private static float[] Tint(BodyRecord body, float[] positions, D3[] points, double R, int[] bones, int coat, int saddle)
        {
            double[] Rgb(int hex) => new[] { Math.Max(8, (hex >> 16) & 255) / 255.0, Math.Max(8, (hex >> 8) & 255) / 255.0, Math.Max(8, hex & 255) / 255.0 };
            double[] skin = Rgb(coat), silverRgb = Rgb(saddle);
            D3 pelvis = points[P.Pelvis], neck = points[P.Neck];
            double trunk = neck.Y - pelvis.Y, knee = points[P.LKnee].Y;
            double shoulders = body.Lengths[BodyRecord.ShoulderSpan];
            var tint = new float[positions.Length];
            for (int v = 0; v < positions.Length / 3; v++)
            {
                double x = positions[v * 3], y = positions[v * 3 + 1], z = positions[v * 3 + 2];
                double u = (y - pelvis.Y) / trunk;
                int bone = bones[v * 4];
                bool onArm = bone == Rig.LUpperArm || bone == Rig.LForearm || bone == Rig.RUpperArm || bone == Rig.RForearm || bone == Rig.LClavicle || bone == Rig.RClavicle;
                double behind = Math.Max(0, Math.Min(1, (-x - R * 0.1) / (R * SaddleEdge) + 0.5));
                double onBack = !onArm && u > -0.15 && u < 0.78 ? behind * Math.Min(1, (0.78 - u) / 0.12) : 0;
                double thighBack = (bone == Rig.LThigh || bone == Rig.RThigh || bone == Rig.Pelvis) && y < pelvis.Y && y > knee
                    ? Math.Max(0, Math.Min(1, 0.8 - x / (R * SaddleEdge))) * Math.Min(1, (y - knee) / (0.35 * (pelvis.Y - knee))) : 0;
                double silver = Math.Max(onBack, thighBack) * (1 - Grizzle + Grizzle * 2 * Strands(x * 2.3 + 5, y * 0.8, z * 2.3));
                double bare = !onArm && x > R * 0.55 && u > 0.5 && u < 0.85 && Math.Abs(z) < shoulders * 0.42 ? ChestBare : 1;
                double shade = 1 + (Strands(x * 1.7, y * 1.3, z * 1.7) - 0.5) * 2 * Shade;
                for (int a = 0; a < 3; a++) tint[v * 3 + a] = (float)(((1 - silver) + silver * (silverRgb[a] / skin[a])) * shade * bare);
            }
            return tint;
        }
    }
}
