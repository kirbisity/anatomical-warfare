using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>A chain of particles hung from a point that moves (src/horsehair.js hairChain): p now, q a step ago, 3 numbers a particle.</summary>
    public sealed class HairChain
    {
        public readonly int Count;
        public double Segment;
        public readonly double[] P, Q;
        public bool Ready;

        public HairChain(int count, double segment)
        {
            Count = count;
            Segment = segment;
            P = new double[count * 3];
            Q = new double[count * 3];
        }
    }

    /// <summary>What the view's hair is moved by (horseview.js :956-958): the stride, the clock, the sway, the stream and the pace.</summary>
    public struct HairMotion
    {
        public double Cycle, Time, Sway, Stream, Pace;
    }

    /// <summary>The three.js (r128) arithmetic the hair and the tack's update functions call, on doubles: a Matrix4 as 16 column-major numbers.</summary>
    public static class ThreeMath
    {
        private static readonly double[] Scratch = new double[16];

        /// <summary>Matrix4.invert (the cofactor inverse; a zero determinant gives zeros), <paramref name="m"/> into <paramref name="o"/> (not the same array).</summary>
        public static void Invert(double[] m, double[] o)
        {
            double n11 = m[0], n21 = m[1], n31 = m[2], n41 = m[3], n12 = m[4], n22 = m[5], n32 = m[6], n42 = m[7];
            double n13 = m[8], n23 = m[9], n33 = m[10], n43 = m[11], n14 = m[12], n24 = m[13], n34 = m[14], n44 = m[15];
            double t11 = n23 * n34 * n42 - n24 * n33 * n42 + n24 * n32 * n43 - n22 * n34 * n43 - n23 * n32 * n44 + n22 * n33 * n44;
            double t12 = n14 * n33 * n42 - n13 * n34 * n42 - n14 * n32 * n43 + n12 * n34 * n43 + n13 * n32 * n44 - n12 * n33 * n44;
            double t13 = n13 * n24 * n42 - n14 * n23 * n42 + n14 * n22 * n43 - n12 * n24 * n43 - n13 * n22 * n44 + n12 * n23 * n44;
            double t14 = n14 * n23 * n32 - n13 * n24 * n32 - n14 * n22 * n33 + n12 * n24 * n33 + n13 * n22 * n34 - n12 * n23 * n34;
            double det = n11 * t11 + n21 * t12 + n31 * t13 + n41 * t14;
            if (det == 0) { Array.Clear(o, 0, 16); return; }
            double d = 1 / det;
            o[0] = t11 * d;
            o[1] = (n24 * n33 * n41 - n23 * n34 * n41 - n24 * n31 * n43 + n21 * n34 * n43 + n23 * n31 * n44 - n21 * n33 * n44) * d;
            o[2] = (n22 * n34 * n41 - n24 * n32 * n41 + n24 * n31 * n42 - n21 * n34 * n42 - n22 * n31 * n44 + n21 * n32 * n44) * d;
            o[3] = (n23 * n32 * n41 - n22 * n33 * n41 - n23 * n31 * n42 + n21 * n33 * n42 + n22 * n31 * n43 - n21 * n32 * n43) * d;
            o[4] = t12 * d;
            o[5] = (n13 * n34 * n41 - n14 * n33 * n41 + n14 * n31 * n43 - n11 * n34 * n43 - n13 * n31 * n44 + n11 * n33 * n44) * d;
            o[6] = (n14 * n32 * n41 - n12 * n34 * n41 - n14 * n31 * n42 + n11 * n34 * n42 + n12 * n31 * n44 - n11 * n32 * n44) * d;
            o[7] = (n12 * n33 * n41 - n13 * n32 * n41 + n13 * n31 * n42 - n11 * n33 * n42 - n12 * n31 * n43 + n11 * n32 * n43) * d;
            o[8] = t13 * d;
            o[9] = (n14 * n23 * n41 - n13 * n24 * n41 - n14 * n21 * n43 + n11 * n24 * n43 + n13 * n21 * n44 - n11 * n23 * n44) * d;
            o[10] = (n12 * n24 * n41 - n14 * n22 * n41 + n14 * n21 * n42 - n11 * n24 * n42 - n12 * n21 * n44 + n11 * n22 * n44) * d;
            o[11] = (n13 * n22 * n41 - n12 * n23 * n41 - n13 * n21 * n42 + n11 * n23 * n42 + n12 * n21 * n43 - n11 * n22 * n43) * d;
            o[12] = t14 * d;
            o[13] = (n13 * n24 * n31 - n14 * n23 * n31 + n14 * n21 * n33 - n11 * n24 * n33 - n13 * n21 * n34 + n11 * n23 * n34) * d;
            o[14] = (n14 * n22 * n31 - n12 * n24 * n31 - n14 * n21 * n32 + n11 * n24 * n32 + n12 * n21 * n34 - n11 * n22 * n34) * d;
            o[15] = (n12 * n23 * n31 - n13 * n22 * n31 + n13 * n21 * n32 - n11 * n23 * n32 - n12 * n21 * n33 + n11 * n22 * n33) * d;
        }

        /// <summary>Vector3.applyMatrix4: (x, y, z) through <paramref name="e"/> (w divided out), into <paramref name="o"/> at <paramref name="at"/>.</summary>
        public static void Apply(double[] e, double x, double y, double z, double[] o, int at)
        {
            double w = 1 / (e[3] * x + e[7] * y + e[11] * z + e[15]);
            o[at] = (e[0] * x + e[4] * y + e[8] * z + e[12]) * w;
            o[at + 1] = (e[1] * x + e[5] * y + e[9] * z + e[13]) * w;
            o[at + 2] = (e[2] * x + e[6] * y + e[10] * z + e[14]) * w;
        }

        /// <summary>horseview.js horseToWorld: a point through a frame's matrix (three terms and the translation, no w).</summary>
        public static void ToWorld(double[] e, double x, double y, double z, double[] o, int at)
        {
            o[at] = e[0] * x + e[4] * y + e[8] * z + e[12];
            o[at + 1] = e[1] * x + e[5] * y + e[9] * z + e[13];
            o[at + 2] = e[2] * x + e[6] * y + e[10] * z + e[14];
        }

        /// <summary>Vector3.applyQuaternion, in place on o[at..at+2]; q is x, y, z, w.</summary>
        public static void ApplyQuaternion(double[] o, int at, double[] q)
        {
            double x = o[at], y = o[at + 1], z = o[at + 2], qx = q[0], qy = q[1], qz = q[2], qw = q[3];
            double ix = qw * x + qy * z - qz * y, iy = qw * y + qz * x - qx * z, iz = qw * z + qx * y - qy * x, iw = -qx * x - qy * y - qz * z;
            o[at] = ix * qw + iw * -qx + iy * -qz - iz * -qy;
            o[at + 1] = iy * qw + iw * -qy + iz * -qx - ix * -qz;
            o[at + 2] = iz * qw + iw * -qz + ix * -qy - iy * -qx;
        }

        /// <summary>Object3D.getWorldQuaternion of a node with world matrix <paramref name="m"/> (Matrix4.decompose's rotation: the scale taken out, a negative determinant flipping x), into q (x, y, z, w).</summary>
        public static void WorldQuaternion(double[] m, double[] q)
        {
            double sx = Math.Sqrt(m[0] * m[0] + m[1] * m[1] + m[2] * m[2]);
            double sy = Math.Sqrt(m[4] * m[4] + m[5] * m[5] + m[6] * m[6]);
            double sz = Math.Sqrt(m[8] * m[8] + m[9] * m[9] + m[10] * m[10]);
            double det = m[3] * (m[12] * m[9] * m[6] - m[8] * m[13] * m[6] - m[12] * m[5] * m[10] + m[4] * m[13] * m[10] + m[8] * m[5] * m[14] - m[4] * m[9] * m[14])
                + m[7] * (m[0] * m[9] * m[14] - m[0] * m[13] * m[10] + m[12] * m[1] * m[10] - m[8] * m[1] * m[14] + m[8] * m[13] * m[2] - m[12] * m[9] * m[2])
                + m[11] * (m[0] * m[13] * m[6] - m[0] * m[5] * m[14] - m[12] * m[1] * m[6] + m[4] * m[1] * m[14] + m[12] * m[5] * m[2] - m[4] * m[13] * m[2])
                + m[15] * (-m[8] * m[5] * m[2] - m[0] * m[9] * m[6] + m[0] * m[5] * m[10] + m[8] * m[1] * m[6] - m[4] * m[1] * m[10] + m[4] * m[9] * m[2]);
            if (det < 0) sx = -sx;
            double isx = 1 / sx, isy = 1 / sy, isz = 1 / sz;
            double[] t = Scratch;
            Array.Copy(m, t, 16);
            t[0] *= isx; t[1] *= isx; t[2] *= isx;
            t[4] *= isy; t[5] *= isy; t[6] *= isy;
            t[8] *= isz; t[9] *= isz; t[10] *= isz;
            Three.QuaternionOfMatrix(t, 0, q);
        }

        /// <summary>Quaternion.setFromUnitVectors((0, 1, 0), (x, y, z)), normalised.</summary>
        public static void UpTo(double x, double y, double z, double[] q)
        {
            double r = 0 * x + 1 * y + 0 * z + 1;
            if (r < 0.000001)
            {
                r = 0;
                // |vFrom.x| > |vFrom.z| is false for (0, 1, 0)
                q[0] = 0; q[1] = -0.0; q[2] = 1; q[3] = r;
            }
            else
            {
                q[0] = 1 * z - 0 * y;
                q[1] = 0 * x - 0 * z;
                q[2] = 0 * y - 1 * x;
                q[3] = r;
            }
            double l = Math.Sqrt(q[0] * q[0] + q[1] * q[1] + q[2] * q[2] + q[3] * q[3]);
            if (l == 0) { q[0] = 0; q[1] = 0; q[2] = 0; q[3] = 1; }
            else { l = 1 / l; q[0] *= l; q[1] *= l; q[2] *= l; q[3] *= l; }
        }
    }

    /// <summary>src/horsehair.js stepHair: a chain of particles hung from a point that moves, pulled by gravity, damped by the air, kept at its link lengths.</summary>
    public static class HorseHair
    {
        public const double Gravity = 9.8, Step = 1.0 / 90, Most = 4;
        /// <summary>The most a tail's link turns from the one before it: 32 degrees.</summary>
        private const double BendCos = 0.848, BendSin = 0.53;

        /// <summary>Advance <paramref name="chain"/> by <paramref name="dt"/>; <paramref name="rest"/> holds its count × 3 rest places; <paramref name="stiff"/> the pull of each (1 / s²).</summary>
        public static void Advance(HairChain chain, double dt, double[] rest, double[] stiff, double drag, double gravity)
        {
            int count = chain.Count;
            double[] p = chain.P, q = chain.Q;
            if (!chain.Ready)
            {
                Array.Copy(rest, p, p.Length);
                Array.Copy(rest, q, q.Length);
                chain.Ready = true;
                return;
            }
            double dx = p[0] - rest[0], dy = p[1] - rest[1], dz = p[2] - rest[2];
            double far = chain.Segment * count * 2;
            if (dx * dx + dy * dy + dz * dz > JsMath.Pow(far, 2))
            {
                Array.Copy(rest, p, p.Length);
                Array.Copy(rest, q, q.Length);
                return;
            }
            int steps = (int)Math.Min(Most, Math.Max(1, Math.Ceiling(dt / Step)));
            double h = Math.Min(dt, Step * Most) / steps;
            if (dt <= 0) return;
            double damp = JsMath.Exp(-drag * h);
            for (int step = 0; step < steps; step++)
            {
                double pin = (step + 1.0) / steps;
                for (int axis = 0; axis < 3; axis++)
                {
                    q[axis] = p[axis];
                    p[axis] = p[axis] + (rest[axis] - p[axis]) * pin;
                }
                for (int k = 1; k < count; k++)
                {
                    int at = k * 3;
                    double pull = (k < stiff.Length ? stiff[k] : 0) * h * h;
                    for (int axis = 0; axis < 3; axis++)
                    {
                        double velocity = (p[at + axis] - q[at + axis]) * damp;
                        q[at + axis] = p[at + axis];
                        p[at + axis] += velocity + (rest[at + axis] - p[at + axis]) * pull;
                    }
                    p[at + 1] -= Gravity * gravity * h * h;
                }
                for (int k = 1; k < count; k++)
                {
                    int at = k * 3, from = at - 3;
                    double ax = p[at] - p[from], ay = p[at + 1] - p[from + 1], az = p[at + 2] - p[from + 2];
                    double length = Math.Sqrt(ax * ax + ay * ay + az * az);
                    if (length == 0 || double.IsNaN(length)) length = 1e-9;
                    // (the dock and the hair on it are no thread: a link turns no more than so far from the one before it, the first from where the horse carries it. Free, a gallop's
                    // bounce or a turn folded the tail on itself, a boot or a ring)
                    double ux = k > 1 ? p[from] - p[from - 3] : rest[3] - rest[0], uy = k > 1 ? p[from + 1] - p[from - 2] : rest[4] - rest[1], uz = k > 1 ? p[from + 2] - p[from - 1] : rest[5] - rest[2];
                    double before = Math.Sqrt(ux * ux + uy * uy + uz * uz), along = before > 1e-9 ? (ax * ux + ay * uy + az * uz) / (before * length) : 1;
                    if (count > 2 && along < BendCos)
                    {
                        ux /= before; uy /= before; uz /= before;
                        double sx = ax / length - along * ux, sy = ay / length - along * uy, sz = az / length - along * uz, side = Math.Sqrt(sx * sx + sy * sy + sz * sz);
                        if (side > 1e-9)
                        {
                            side = BendSin / side;
                            ax = BendCos * ux + sx * side; ay = BendCos * uy + sy * side; az = BendCos * uz + sz * side;
                            length = 1;
                        }
                    }
                    double scale = chain.Segment / length;
                    ax *= scale; ay *= scale; az *= scale;
                    p[at] = p[from] + ax;
                    p[at + 1] = p[from + 1] + ay;
                    p[at + 2] = p[from + 2] + az;
                }
            }
        }
    }

    /// <summary>
    /// The hair and the leather that move on a horse (horseview.js horseMane and updateMane, horseTail and updateTail, horseStirrups and updateStirrups, horseReins
    /// and updateReins, layStrap), ported in the source's order of operations on doubles, written into the float32 arrays the page's geometries hold. The page's
    /// meshes live in groups (the mane in the neck's, the tail and the stirrups in the frame's, the reins in the scene's): what is written is each in its own.
    /// The frame's, the neck's and the head's world matrices are the pose's (<see cref="HorsePose.Bones"/> 0, 1, 2). Nothing is allocated per call.
    /// </summary>
    public sealed class HorseHang
    {
        public const int ManeRows = 4, TailPoints = 6, ReinPoints = 9;
        /// <summary>The tail as drawn: locks of hair laid round the chain (it has <see cref="TailPoints"/> particles), each a ribbon of so many places on a curve from where the dock leaves the rump through them.</summary>
        public const int TailStrands = 18, TailPlaces = 12;
        // particle indices (body.js P)
        private const int LHand = 6, LFoot = 13, RFoot = 14;
        private static readonly double[] TailStiff = { 0, 70, 38, 22, 14, 10 };
        private static readonly double[] StirrupStiff = { 0, 5 };

        public readonly TackModel Model;
        public readonly double Withers;
        /// <summary>The mane's strips (neck frame), the tail's ribbons (horse frame), the reins' segments (world, 2 sides × 8 segments × 2 ends).</summary>
        public readonly float[] ManePositions, TailPositions, ReinPositions;
        public readonly int[] ManeIndices, TailIndices;
        public readonly float[] ManeColours, TailColours;
        /// <summary>The way out of the tail at each of its points (horse frame), for its light.</summary>
        public readonly float[] TailNormals;
        /// <summary>Per side (+1 then -1): the holder's position (3), the leather's position (3), scale (3) and quaternion (4), in the frame's own axes.</summary>
        public readonly double[] StirrupOut = new double[26];
        /// <summary>The tail chain's particles now, in the world (6 × 3): for tests.</summary>
        public double[] TailChain => _tail.P;

        private readonly HairChain _tail;
        private readonly double[] _tailRest = new double[TailPoints * 3], _tailLocal = new double[(TailPoints + 1) * 3];
        private readonly HairChain[] _stirrup = { new HairChain(2, 0), new HairChain(2, 0) };
        private readonly double[][] _stirrupRest = { new double[6], new double[6] };
        private readonly double[] _inverse = new double[16], _v = new double[3], _q = new double[4], _bar = new double[3];

        /// <summary>
        /// How far (m) from the neck's middle each row of each tuft hangs: just clear of the drawn neck, from its crest out to its widest above there. The page's
        /// round for it (a power of its half width) lay inside the drawn neck, and the mane showed in ragged patches through it.
        /// </summary>
        public readonly double[] ManeOut;

        private static double[] ManeOff(TackModel model)
        {
            var off = new double[model.Tufts * ManeRows];
            HorseSurface neck = HorseBase.Fit().Neck;
            double w = model.Withers;
            var p = new double[3];
            for (int tuft = 0; tuft < model.Tufts; tuft++)
                for (int row = 0; row < ManeRows; row++)
                {
                    double t = model.Tuft(tuft, 2), drop = model.Tuft(tuft, 5) * 0.95 * row / (ManeRows - 1), widest = 0;
                    neck.At(t, Math.PI / 2, 0, p);
                    double crest = p[1];
                    for (double a = Math.PI / 2; a > -0.6; a -= 0.05)
                    {
                        neck.At(t, a, 0.007, p);
                        if ((crest - p[1]) * w > drop) break;
                        widest = Math.Max(widest, p[2]);
                    }
                    off[tuft * ManeRows + row] = widest * w;
                }
            return off;
        }

        public HorseHang(TackModel model)
        {
            Model = model;
            Withers = model.Withers;
            int tufts = model.Tufts;
            ManePositions = new float[tufts * ManeRows * 2 * 3];
            ManeIndices = new int[tufts * (ManeRows - 1) * 6];
            int at = 0;
            for (int tuft = 0; tuft < tufts; tuft++)
                for (int row = 0; row < ManeRows - 1; row++)
                {
                    int a = (tuft * ManeRows + row) * 2;
                    ManeIndices[at++] = a; ManeIndices[at++] = a + 1; ManeIndices[at++] = a + 2; ManeIndices[at++] = a + 1; ManeIndices[at++] = a + 3; ManeIndices[at++] = a + 2;
                }
            ManeOut = ManeOff(model);
            ManeColours = new float[tufts * ManeRows * 2 * 3];
            for (int index = 0; index < tufts; index++)
                for (int row = 0; row < ManeRows; row++)
                {
                    double shade = 1 - 0.25 * ((double)row / (ManeRows - 1)) - 0.05 * (index % 2);
                    for (int side = 0; side < 2; side++)
                    {
                        int c = ((index * ManeRows + row) * 2 + side) * 3;
                        ManeColours[c] = (float)(model.ManeColour(0) * shade); ManeColours[c + 1] = (float)(model.ManeColour(1) * shade); ManeColours[c + 2] = (float)(model.ManeColour(2) * shade);
                    }
                }
            int vertices = TailStrands * TailPlaces * 2;
            TailPositions = new float[vertices * 3];
            TailColours = new float[vertices * 3];
            TailNormals = new float[vertices * 3];
            TailIndices = new int[TailStrands * (TailPlaces - 1) * 6];
            at = 0;
            for (int strand = 0; strand < TailStrands; strand++)
            {
                Lock(strand, out double turn, out double off, out double _, out double _);
                for (int k = 0; k < TailPlaces; k++)
                {
                    // (the locks within darker, and every lock toward its tip)
                    double shade = (0.66 + 0.34 * off) * (0.93 + 0.07 * ((strand * 5) % 3)) * (1 - 0.18 * k / (TailPlaces - 1.0));
                    for (int side = 0; side < 2; side++)
                    {
                        int v = (strand * TailPlaces + k) * 2 + side, o = v * 3;
                        TailColours[o] = (float)(model.TailColour(0) * shade); TailColours[o + 1] = (float)(model.TailColour(1) * shade); TailColours[o + 2] = (float)(model.TailColour(2) * shade);
                        // (lit as the round tail it lies on: the way out from its middle, the tail hanging behind him, its near face back and up)
                        double nx = -0.75 * Math.Cos(turn), ny = 0.35, nz = Math.Sin(turn), l = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                        TailNormals[o] = (float)(nx / l); TailNormals[o + 1] = (float)(ny / l); TailNormals[o + 2] = (float)(nz / l);
                    }
                    if (k < TailPlaces - 1)
                    {
                        int f = (strand * TailPlaces + k) * 2;
                        TailIndices[at++] = f; TailIndices[at++] = f + 1; TailIndices[at++] = f + 2; TailIndices[at++] = f + 1; TailIndices[at++] = f + 3; TailIndices[at++] = f + 2;
                    }
                }
            }
            ReinPositions = new float[2 * (ReinPoints - 1) * 2 * 3];
            _tail = new HairChain(TailPoints, model.TailLength / (TailPoints - 1));
            _stirrup[0].Segment = _stirrup[1].Segment = model.StirrupDrop;
        }

        /// <summary>The motion the hair is moved by, from the horse's state (horseview.js :877-958).</summary>
        public static HairMotion MotionOf(in HorseState s)
        {
            double speed = Math.Abs(s.Speed);
            double pace = Math.Min(1, speed / s.Gallop);
            double moving = s.Up ? Math.Min(1, speed / 1.5) : 0;
            return new HairMotion { Cycle = s.Stride, Time = s.Time, Sway = 0.09 * moving + 0.03, Stream = 0.5 * pace + 0.05 * (1 - moving), Pace = pace };
        }

        /// <summary>Let the hair and the stirrups start again where the horse now is (a seek, a horse that jumped).</summary>
        public void Reset()
        {
            _tail.Ready = false;
            _stirrup[0].Ready = false;
            _stirrup[1].Ready = false;
        }

        /// <summary>horseview.js updateMane: the strips in the neck's frame.</summary>
        public void UpdateMane(in HairMotion motion)
        {
            TackModel rig = Model;
            float[] positions = ManePositions;
            double side = rig.ManeSide, upright = rig.ManeUpright;
            for (int index = 0; index < rig.Tufts; index++)
            {
                double baseX = rig.Tuft(index, 0), baseY = rig.Tuft(index, 1), hw = rig.Tuft(index, 3), depth = rig.Tuft(index, 4), length = rig.Tuft(index, 5), width = rig.Tuft(index, 6), phase = rig.Tuft(index, 7);
                double swing = JsMath.Sin(motion.Cycle * 2 * Math.PI + phase) * motion.Sway + JsMath.Sin(motion.Time * 1.6 + phase * 2) * 0.03;
                for (int row = 0; row < ManeRows; row++)
                {
                    double s = (double)row / (ManeRows - 1);
                    double down = Math.Min(1.98, (length * s * 0.95) / depth);
                    double fit = JsMath.Pow(Math.Max(0, 1 - JsMath.Pow(Math.Abs(1 - down), 2.5)), 1 / 2.5);
                    double z = (index % 3 == 2 ? -side : side) * Math.Max(ManeOut[index * ManeRows + row], (hw * fit * 1.06 + 0.005) * (1 - 0.4 * upright) * Math.Min(1, s * 4 + 0.15));
                    double lift = upright * length * 0.9 * JsMath.Sin(Math.Min(1, s * 2) * Math.PI) * 0.5;
                    double x = baseX - (motion.Stream * 0.9 + swing) * length * s * s - length * 0.08 * s;
                    double y = baseY - length * s * (0.95 - 0.5 * upright) + lift;
                    double half = width * 0.5 * JsMath.Pow(1 - s, 0.8) + width * 0.04;
                    int at = (index * ManeRows + row) * 6;
                    // (slanted along its fall, but level where it grows: slanted there too, the tufts' upper corners stood along the crest as the teeth of a saw)
                    double slant = half * 0.6 * Math.Min(1, s * 3);
                    if (row == 0) y -= 0.006 * Withers;
                    positions[at] = (float)(x - half * 0.8);
                    positions[at + 1] = (float)(y - slant);
                    positions[at + 2] = (float)z;
                    positions[at + 3] = (float)(x + half * 0.8);
                    positions[at + 4] = (float)(y + slant);
                    positions[at + 5] = (float)z;
                }
            }
        }

        /// <summary>horseview.js updateTail: the hair's chain stepped by <paramref name="dt"/> from the frame's matrix, the ribbons in the frame's own axes.</summary>
        public void UpdateTail(double[] frame, in HairMotion motion, double dt)
        {
            TackModel rig = Model;
            double[] rest = _tailRest, local = _tailLocal, p = _tail.P;
            int points = TailPoints;
            double segment = rig.TailLength / (points - 1);
            double x = rig.TailRootX, y = rig.TailRootY;
            double swish = JsMath.Sin(motion.Time * 1.3) * 0.05 * (1 - motion.Pace);
            ThreeMath.ToWorld(frame, x, y, 0, rest, 0);
            for (int k = 1; k < points; k++)
            {
                double lift = motion.Pace;
                double angle = rig.Carriage(Math.Min(4, k - 1)) * (1 - 0.8 * lift * rig.TailLift) - 0.1 * lift * rig.TailLift;
                x -= JsMath.Cos(angle) * segment;
                y -= JsMath.Sin(angle) * segment;
                ThreeMath.ToWorld(frame, x, y, swish * rig.Withers * ((double)k / points), rest, k * 3);
            }
            HorseHair.Advance(_tail, dt, rest, TailStiff, 2.2, 0.7);
            ThreeMath.Invert(frame, _inverse);
            double[] e = _inverse;
            // (the horse is drawn between the fight's frames too, the chain stepped only at them: at a gallop he left his tail up to a frame's way behind him in the air, so it is carried
            // along with its root, which is always on the dock. Before it, the point where the dock leaves the rump: the hair grows from there and hides the dock)
            double cx = rest[0] - p[0], cy = rest[1] - p[1], cz = rest[2] - p[2];
            local[0] = rig.TailRootX + (HorseBaseData.DockRoot[0] - HorseBaseData.DockEnd[0]) * rig.Withers;
            local[1] = rig.TailRootY + (HorseBaseData.DockRoot[1] - HorseBaseData.DockEnd[1]) * rig.Withers;
            local[2] = 0;
            for (int n = 0; n < points; n++)
            {
                double px = p[n * 3] + cx, py = p[n * 3 + 1] + cy, pz = p[n * 3 + 2] + cz;
                int k = n + 1;
                local[k * 3] = e[0] * px + e[4] * py + e[8] * pz + e[12];
                local[k * 3 + 1] = e[1] * px + e[5] * py + e[9] * pz + e[13];
                local[k * 3 + 2] = e[2] * px + e[6] * py + e[10] * pz + e[14];
            }
            float[] positions = TailPositions;
            double W = rig.Withers;
            for (int strand = 0; strand < TailStrands; strand++)
            {
                Lock(strand, out double turn, out double off, out double share, out double broad);
                double cos = JsMath.Cos(turn), sin = JsMath.Sin(turn), drift = JsMath.Sin(motion.Time * 1.9 + strand * 1.7) * 0.006 * W;
                for (int k = 0; k < TailPlaces; k++)
                {
                    double u = (double)k / (TailPlaces - 1) * (1 + share * (points - 1)), t = Math.Max(0, u - 1) / (share * (points - 1));
                    int lo = Math.Min(points - 1, (int)Math.Floor(u));
                    double f = u - lo;
                    // (a smooth curve through the chain's particles: straight between them the tail was bent like a rule)
                    double px = Curve(local, lo, f, 0), py = Curve(local, lo, f, 1), pz = Curve(local, lo, f, 2);
                    double tx = Curve(local, lo, Math.Min(1, f + 0.05), 0) - Curve(local, lo, Math.Max(0, f - 0.05), 0), ty = Curve(local, lo, Math.Min(1, f + 0.05), 1) - Curve(local, lo, Math.Max(0, f - 0.05), 1);
                    double tl = Math.Sqrt(tx * tx + ty * ty);
                    if (!(tl > 1e-9)) { tx = 0; ty = -1; tl = 1; }
                    tx /= tl; ty /= tl;
                    // (narrow at the dock, fullest past the middle, drawn in to a tip; a lock lies on the round of it, its flat outward)
                    double round = (0.013 + 0.046 * Full(t) + 0.008 * Math.Max(0, 1 - 5 * t)) * W * off, out_ = cos * round, across = sin * round + drift * t;
                    double ox = px - ty * out_, oy = py + tx * out_, oz = pz + across;
                    double half = broad * (0.35 + 0.65 * Full(Math.Min(1, t + 0.18))) * (1 - 0.85 * t * t) * W;
                    double wx = -ty * -sin * half, wy = tx * -sin * half, wz = cos * half;
                    int at = (strand * TailPlaces + k) * 6;
                    positions[at] = (float)(ox - wx); positions[at + 1] = (float)(oy - wy); positions[at + 2] = (float)(oz - wz);
                    positions[at + 3] = (float)(ox + wx); positions[at + 4] = (float)(oy + wy); positions[at + 5] = (float)(oz + wz);
                }
            }
        }

        // Lock `strand`: its bearing round the tail, how far out it lies (0.4..1 of its round), its share of the tail's length and its half breadth (withers).
        private static void Lock(int strand, out double turn, out double off, out double share, out double broad)
        {
            bool within = strand % 3 == 2;
            turn = strand * 2.39996;
            off = within ? 0.45 : 1;
            share = 1 - 0.05 * ((strand * 7) % 5) - (within ? 0 : 0.05);
            broad = within ? 0.022 : 0.017;
        }

        // How full the tail is at `t` of its length: 0 at the dock, 1 past its middle, a third at the tip.
        private static double Full(double t) => t < 0.55 ? t / 0.55 * (2 - t / 0.55) : 1 - 0.66 * ((t - 0.55) / 0.45) * ((t - 0.55) / 0.45);

        // The chain's curve (Catmull and Rom's) between particles lo and lo + 1, one axis of it.
        private static double Curve(double[] p, int lo, double f, int axis)
        {
            int last = TailPoints;
            double b = p[lo * 3 + axis], c = p[(lo + 1) * 3 + axis], a = lo > 0 ? p[(lo - 1) * 3 + axis] : 2 * b - c, d = lo + 2 <= last ? p[(lo + 2) * 3 + axis] : 2 * c - b;
            return 0.5 * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f * f + (3 * b - a - 3 * c + d) * f * f * f);
        }

        /// <summary>
        /// horseview.js updateStirrups: where each iron hangs (under the rider's foot, <paramref name="rider"/> his particles in the JS axes; none: swinging on its
        /// leather from the bar) and how its leather is laid (layStrap), into <see cref="StirrupOut"/>.
        /// </summary>
        public void UpdateStirrups(double[] frame, double[] rider, double dt)
        {
            TackModel rig = Model;
            double W = rig.Withers;
            ThreeMath.Invert(frame, _inverse);
            for (int s = 0; s < 2; s++)
            {
                double side = s == 0 ? 1 : -1;
                double b0 = rig.Bar(0), b1 = rig.Bar(1), b2 = side * rig.Bar(2);
                double[] bar = _bar;
                bar[0] = b0; bar[1] = b1; bar[2] = b2;
                double ax, ay, az;
                HairChain chain = _stirrup[s];
                if (rider != null)
                {
                    int index = (side > 0 ? LFoot : RFoot) * 3;
                    // frame.worldToLocal
                    ThreeMath.Apply(_inverse, rider[index], rider[index + 1] - 0.015, rider[index + 2], _v, 0);
                    ax = _v[0]; ay = _v[1] + 0.012 * W; az = _v[2];
                    chain.Ready = false;
                }
                else
                {
                    double[] rest = _stirrupRest[s];
                    ThreeMath.ToWorld(frame, b0, b1, b2, rest, 0);
                    ThreeMath.ToWorld(frame, b0, b1 - rig.StirrupDrop, b2 + side * 0.02 * W, rest, 3);
                    HorseHair.Advance(chain, dt, rest, StirrupStiff, 1.2, 1);
                    // (carried with its bar, as the tail with its root)
                    ThreeMath.Apply(_inverse, chain.P[3] + rest[0] - chain.P[0], chain.P[4] + rest[1] - chain.P[1], chain.P[5] + rest[2] - chain.P[2], _v, 0);
                    ax = _v[0]; ay = _v[1]; az = _v[2];
                }
                int o = s * 13;
                StirrupOut[o] = ax; StirrupOut[o + 1] = ay; StirrupOut[o + 2] = az;
                // layStrap(leather, bar, [at0, at1 + 0.04 * W, at2])
                double dx = ax - b0, dy = ay + 0.04 * W - b1, dz = az - b2;
                double length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (length == 0 || double.IsNaN(length)) length = 1e-6;
                StirrupOut[o + 3] = b0; StirrupOut[o + 4] = b1; StirrupOut[o + 5] = b2;
                StirrupOut[o + 6] = 1; StirrupOut[o + 7] = length; StirrupOut[o + 8] = 1;
                double inv = 1 / length;
                ThreeMath.UpTo(dx * inv, dy * inv, dz * inv, _q);
                StirrupOut[o + 9] = _q[0]; StirrupOut[o + 10] = _q[1]; StirrupOut[o + 11] = _q[2]; StirrupOut[o + 12] = _q[3];
            }
        }

        private readonly double[] _hand = new double[3], _bit = new double[3], _turn = new double[4], _sideways = new double[3];

        /// <summary>
        /// horseview.js updateReins: from each side of the bit (the head's matrix) to the rider's left hand (<paramref name="rider"/> his particles), slack where he
        /// does not hold them taut; with no rider they fall to the pommel. World places, the JS axes, into <see cref="ReinPositions"/>.
        /// </summary>
        public void UpdateReins(double[] head, double[] frame, double[] rider)
        {
            TackModel rig = Model;
            double W = rig.Withers;
            float[] positions = ReinPositions;
            double[] bit = _bit, hand = _hand;
            int at = 0;
            for (int s = 0; s < 2; s++)
            {
                double side = s == 0 ? 1 : -1;
                ThreeMath.Apply(head, rig.Bit(0), rig.Bit(1), side * Math.Abs(rig.Bit(2)) + side * 0.0, bit, 0);
                double slack;
                if (rider != null)
                {
                    int index = LHand * 3;
                    hand[0] = rider[index]; hand[1] = rider[index + 1]; hand[2] = rider[index + 2];
                    double[] turned = _sideways;
                    turned[0] = 0; turned[1] = 0; turned[2] = side * 0.03;
                    ThreeMath.WorldQuaternion(frame, _turn);
                    ThreeMath.ApplyQuaternion(turned, 0, _turn);
                    hand[0] = hand[0] + turned[0]; hand[1] = hand[1] + turned[1]; hand[2] = hand[2] + turned[2];
                    double reach = JsMath.Hypot(hand[0] - bit[0], hand[1] - bit[1], hand[2] - bit[2]);
                    slack = Math.Max(0.02, (0.95 * W - reach) * 0.6);
                }
                else
                {
                    ThreeMath.Apply(frame, rig.PommelX, rig.PommelY + 0.02 * W, side * 0.05 * W, hand, 0);
                    slack = 0.3 * W;
                }
                for (int k = 0; k < ReinPoints - 1; k++)
                    for (int n = 0; n < 2; n++)
                    {
                        int j = n == 0 ? k : k + 1;
                        double t = (double)j / (ReinPoints - 1);
                        positions[at++] = (float)(bit[0] + (hand[0] - bit[0]) * t);
                        positions[at++] = (float)(bit[1] + (hand[1] - bit[1]) * t - slack * 4 * t * (1 - t));
                        positions[at++] = (float)(bit[2] + (hand[2] - bit[2]) * t);
                    }
            }
        }
    }
}
