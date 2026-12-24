using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// How much of the inside of a lofted man is seen at his shoulders and his neck: his body posed at the ends of what his joints allow (the engine's own table, <see cref="Anatomy"/>), looked at from
    /// round him, and the surface met first counted (cm2) where it is met from behind. Nothing of UnityEngine here.
    /// </summary>
    public static class SeamSight
    {
        public sealed class Pose { public string Name; public D3 Head, Arm; }

        private static Pose Neck(string name, double fore, double side)
        {
            double a = Anatomy.NeckReach(fore, side), size = Math.Sqrt(fore * fore + side * side);
            return new Pose { Name = name, Head = new D3(Math.Sin(a) * fore / size, Math.Cos(a), Math.Sin(a) * side / size), Arm = Hanging };
        }

        // (elevation over the shoulders' level, and how far across him from straight ahead: the arm's own side positive)
        private static Pose Arm(string name, double elevation, double across) =>
            new Pose { Name = name, Head = D3.UnitY, Arm = new D3(Math.Cos(elevation) * Math.Cos(across), Math.Sin(elevation), Math.Cos(elevation) * Math.Sin(across)) };

        private static readonly D3 Hanging = new D3(0.1, -0.98, 0.15);
        private const double Level = 0, Raised = 1.35, Low = -0.9;

        public static readonly Pose[] Poses =
        {
            Arm("at rest", -1.35, 0.6), Neck("chin down", 1, 0), Neck("head back", -1, 0), Neck("ear to shoulder", 0, 1),
            Arm("ahead", Level, 0), Arm("across", Level, -Anatomy.ShoulderAcrossLimit(Level)), Arm("low across", Low, -Anatomy.ShoulderAcrossLimit(Low)),
            Arm("raised", Raised, 0.3), Arm("out", Level, Math.PI / 2), Arm("behind", Low, 2.6),
        };

        /// <summary>A man's points in a pose, his other joints as they were built.</summary>
        public static D3[] Points(D3[] bind, Pose pose)
        {
            var o = (D3[])bind.Clone();
            double Length(int a, int b) => D3.Length(D3.Sub(bind[b], bind[a]));
            o[P.Head] = D3.Add(o[P.Neck], D3.Scale(D3.Normalize(pose.Head), Length(P.Neck, P.Head)));
            for (int s = 0; s < 2; s++)
            {
                int shoulder = s == 0 ? P.LShoulder : P.RShoulder, elbow = s == 0 ? P.LElbow : P.RElbow, hand = s == 0 ? P.LHand : P.RHand;
                D3 way = D3.Normalize(new D3(pose.Arm.X, pose.Arm.Y, s == 0 ? pose.Arm.Z : -pose.Arm.Z));
                o[elbow] = D3.Add(o[shoulder], D3.Scale(way, Length(shoulder, elbow)));
                o[hand] = D3.Add(o[elbow], D3.Scale(D3.Normalize(D3.Add(way, new D3(0.3, 0, 0))), Length(elbow, hand)));
            }
            return o;
        }

        /// <summary>The body's points posed (three a point), its skirts' bones left at the hips.</summary>
        public static double[] Posed(FitFinal f, BodyRecord body, D3[] bind, D3[] points)
        {
            var rig = new Rig(body);
            BoneFrame[] at = new BoneFrame[Rig.BoneCount], now = new BoneFrame[Rig.BoneCount];
            rig.BoneFrames(bind, at);
            rig.BoneFrames(points, now);
            var m = new float[Rig.BoneCount * Skinning.Floats];
            Skinning.BoneMatrices(now, Skinning.Inverses(at), m, 0, new double[32]);
            var o = new double[f.Vertices * 3];
            for (int v = 0; v < f.Vertices; v++)
                for (int s = v * 4; s < v * 4 + 4; s++)
                {
                    double w = f.SkinWeight[s];
                    if (w == 0) continue;
                    int b = (f.SkinIndex[s] < Rig.BoneCount ? f.SkinIndex[s] : Rig.Pelvis) * Skinning.Floats;
                    double x = f.Positions[v * 3], y = f.Positions[v * 3 + 1], z = f.Positions[v * 3 + 2];
                    for (int r = 0; r < 3; r++) o[v * 3 + r] += w * (m[b + r] * x + m[b + 4 + r] * y + m[b + 8 + r] * z + m[b + 12 + r]);
                }
            return o;
        }

        private const double Pixel = 0.008;

        /// <summary>The most of his inside seen from any one side (cm2): at the shoulders, and round the neck (where his head is, nothing is counted: it is not in the loft).</summary>
        public static (double Shoulders, double Neck) Inside(FitFinal f, double[] at, D3[] points, double head)
        {
            double shoulders = 0, neck = 0;
            foreach ((double yaw, double down) in new[] { (0.0, 0.0), (Math.PI / 2, 0.0), (Math.PI, 0.0), (-Math.PI / 2, 0.0), (0.0, 0.6), (Math.PI, 0.6), (Math.PI / 2, 0.6), (-Math.PI / 2, 0.6) })
            {
                var toEye = new D3(Math.Cos(yaw) * Math.Cos(down), Math.Sin(down), Math.Sin(yaw) * Math.Cos(down));
                D3 right = D3.Normalize(D3.Cross(D3.UnitY, toEye)), up = D3.Cross(toEye, right), middle = points[P.Neck];
                const int half = 48, wide = 2 * half;
                var depth = new double[wide * wide];
                var behind = new bool[wide * wide];
                for (int i = 0; i < depth.Length; i++) depth[i] = double.NegativeInfinity;
                for (int t = 0; t < f.Indices.Length; t += 3)
                {
                    D3 a = Corner(at, f.Indices[t], middle), b = Corner(at, f.Indices[t + 1], middle), c = Corner(at, f.Indices[t + 2], middle);
                    double ax = D3.Dot(a, right) / Pixel + half, ay = D3.Dot(a, up) / Pixel + half, bx = D3.Dot(b, right) / Pixel + half, by = D3.Dot(b, up) / Pixel + half,
                        cx = D3.Dot(c, right) / Pixel + half, cy = D3.Dot(c, up) / Pixel + half, area = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay);
                    if (Math.Abs(area) < 1e-9) continue;
                    int x0 = Math.Max(0, (int)Math.Ceiling(Math.Min(ax, Math.Min(bx, cx)))), x1 = Math.Min(wide - 1, (int)Math.Floor(Math.Max(ax, Math.Max(bx, cx))));
                    int y0 = Math.Max(0, (int)Math.Ceiling(Math.Min(ay, Math.Min(by, cy)))), y1 = Math.Min(wide - 1, (int)Math.Floor(Math.Max(ay, Math.Max(by, cy))));
                    double az = D3.Dot(a, toEye), bz = D3.Dot(b, toEye), cz = D3.Dot(c, toEye);
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            double u = ((x - ax) * (cy - ay) - (cx - ax) * (y - ay)) / area, v = ((bx - ax) * (y - ay) - (x - ax) * (by - ay)) / area;
                            if (u < 0 || v < 0 || u + v > 1) continue;
                            double z = az + u * (bz - az) + v * (cz - az);
                            if (z <= depth[y * wide + x]) continue;
                            depth[y * wide + x] = z;
                            behind[y * wide + x] = area < 0;
                        }
                }
                double seenShoulders = 0, seenNeck = 0;
                D3 crown = D3.Sub(points[P.Head], middle);
                double hx = D3.Dot(crown, right) / Pixel + half, hy = D3.Dot(crown, up) / Pixel + half, hr = head * 1.25 / Pixel;
                for (int y = 0; y < wide; y++)
                    for (int x = 0; x < wide; x++)
                    {
                        if (!behind[y * wide + x] || (x - hx) * (x - hx) + (y - hy) * (y - hy) < hr * hr) continue;
                        D3 p = D3.Add(middle, D3.Add(D3.Scale(right, (x - half) * Pixel), D3.Add(D3.Scale(up, (y - half) * Pixel), D3.Scale(toEye, depth[y * wide + x]))));
                        if (D3.Length(D3.Sub(p, points[P.LShoulder])) < 0.12 || D3.Length(D3.Sub(p, points[P.RShoulder])) < 0.12) seenShoulders++;
                        else if (D3.Length(D3.Sub(p, middle)) < 0.13) seenNeck++;
                    }
                shoulders = Math.Max(shoulders, seenShoulders * Pixel * Pixel * 1e4);
                neck = Math.Max(neck, seenNeck * Pixel * Pixel * 1e4);
            }
            return (shoulders, neck);
        }

        private static D3 Corner(double[] at, int v, D3 middle) => new D3(at[v * 3] - middle.X, at[v * 3 + 1] - middle.Y, at[v * 3 + 2] - middle.Z);
    }
}
