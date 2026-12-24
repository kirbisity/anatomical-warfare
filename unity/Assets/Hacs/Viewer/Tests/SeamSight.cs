using System;
using System.Collections.Generic;
using Hacs.Sim;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// How much of the inside of a lofted man is seen at his shoulders and his neck: his body posed at the ends of what his joints allow (the engine's own table, <c>Anatomy</c>), looked at from
    /// round him, and the surface met first counted (cm2) where it is met from behind. Nothing of UnityEngine here.
    /// </summary>
    public static class SeamSight
    {
        public sealed class Pose { public string Name; public D3 Head, Arm; }

        /// <summary>
        /// The ends of what the joints allow (rad), as the engine has them (Core/Body/Anatomy.cs; held to it by Sim/Tests/JointEndsTests.cs): the neck's lean from the
        /// trunk's line, any way; how far an arm comes across him level with his shoulders, and at <see cref="Low"/>.
        /// </summary>
        private const double NeckEnd = 1.2, AcrossLevel = 0.9, AcrossLow = 0.6708;

        private static Pose Neck(string name, double fore, double side)
        {
            double a = NeckEnd, size = Math.Sqrt(fore * fore + side * side);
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
            Arm("ahead", Level, 0), Arm("across", Level, -AcrossLevel), Arm("low across", Low, -AcrossLow),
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

        // each a way for the left thigh and shin, then the right's (x ahead, y up, z to his left), with his arms as in a guard: as far as a stride, a lunge, a knee raised and a kneel take them
        private static readonly (string Name, D3 LThigh, D3 LShin, D3 RThigh, D3 RShin)[] Steps =
        {
            ("stride", new D3(0.62, -0.8, 0.15), new D3(-0.15, -1, 0.02), new D3(-0.35, -0.93, -0.2), new D3(-0.45, -0.9, -0.03)),
            ("lunge", new D3(0.95, -0.35, 0.15), new D3(-0.05, -1, 0.02), new D3(-0.6, -0.8, -0.15), new D3(-0.85, -0.5, 0)),
            ("wide", new D3(0.25, -0.8, 0.6), new D3(-0.2, -1, 0.1), new D3(0.2, -0.8, -0.6), new D3(-0.2, -1, -0.1)),
            ("knee up", new D3(1, 0.1, 0.2), new D3(-0.1, -1, 0), new D3(0.05, -1, -0.12), new D3(-0.05, -1, -0.03)),
            ("kneeling", new D3(1, 0.05, 0.2), new D3(-0.1, -1, 0), new D3(0.1, -1, -0.15), new D3(-1, -0.12, 0)),
        };
        public static int StepCount => Steps.Length;

        /// <summary>A man's points in the stance <paramref name="step"/>.</summary>
        public static D3[] Step(D3[] bind, int step, out string name)
        {
            var o = (D3[])bind.Clone();
            void Go(int from, int to, D3 way) => o[to] = D3.Add(o[from], D3.Scale(D3.Normalize(way), D3.Length(D3.Sub(bind[to], bind[from]))));
            (string of, D3 lThigh, D3 lShin, D3 rThigh, D3 rShin) = Steps[step];
            name = of;
            Go(P.LHip, P.LKnee, lThigh); Go(P.LKnee, P.LFoot, lShin); Go(P.RHip, P.RKnee, rThigh); Go(P.RKnee, P.RFoot, rShin);
            Go(P.LShoulder, P.LElbow, new D3(0.75, -0.62, 0.18)); Go(P.LElbow, P.LHand, new D3(0.9, 0.1, -0.35));
            Go(P.RShoulder, P.RElbow, new D3(-0.15, -0.9, -0.35)); Go(P.RElbow, P.RHand, new D3(0.95, -0.1, 0.2));
            return o;
        }

        /// <summary>
        /// How much (cm2) of his sleeves and trousers has come out through what is worn over them: the cloth that lay under an armour, a coat or a skirt as it was cut, and now has none of it over
        /// it and some of it close beneath.
        /// </summary>
        public static double Through(FitFinal f, LimbCloth cloth, BodyRecord body, D3[] bind, D3[] points)
        {
            if (cloth == null) return 0;
            double[] posed = Posed(f, body, bind, points), rest = Posed(f, body, bind, bind);
            var rig = new Rig(body);
            BoneFrame[] at = new BoneFrame[Rig.BoneCount], now = new BoneFrame[Rig.BoneCount];
            rig.BoneFrames(bind, at);
            rig.BoneFrames(points, now);
            // (for a sleeve, what the arm itself carries: that a sleeve is pressed into his side where an arm hangs close shows nowhere)
            var worn = new[] { new List<int>(), new List<int>() };
            for (int t = 0; t < f.Indices.Length; t += 3)
            {
                int a = f.Indices[t];
                bool limb = a < cloth.Limb.Length && cloth.Limb[a] != 0 && cloth.Limb[a] < LooseCloth.Skirt;
                if (!limb && f.Regions[a] != "skin" && f.Regions[a] != "trim" && f.Regions[a] != "shirt") worn[Carried(a) > 0.4 ? 0 : 1].Add(t);
            }
            double all = 0;
            for (int t = 0; t < f.Indices.Length; t += 3)
            {
                int a = f.Indices[t], b = f.Indices[t + 1], c = f.Indices[t + 2];
                if (a >= cloth.Limb.Length || b >= cloth.Limb.Length || c >= cloth.Limb.Length || cloth.Limb[a] == 0 || cloth.Limb[a] >= LooseCloth.Skirt) continue;
                int stretch = (cloth.Limb[a] - 1) / 2, side = (cloth.Limb[a] - 1) % 2;
                // (a sleeve comes out of a coat's armhole as the arm goes down, and a thigh out of its skirt's waist: that is no crossing)
                if ((stretch == 0 || stretch == 2) && cloth.Along[a] < (stretch == 0 ? 0.35 : 0.1)) continue;
                int bone = new[] { Rig.LUpperArm, Rig.LForearm, Rig.LThigh, Rig.LShin, Rig.RUpperArm, Rig.RForearm, Rig.RThigh, Rig.RShin }[stretch + 4 * side];
                if (Over(rest, at[bone], a, b, c, 0.07, true, stretch < 2 ? 0 : 1) < 0 || Over(posed, now[bone], a, b, c, 0.09, true, stretch < 2 ? 0 : 1) >= 0 || Over(posed, now[bone], a, b, c, 0.03, false, stretch < 2 ? 0 : 1) < 0) continue;
                D3 p = Corner(posed, a, D3.Zero);
                all += D3.Length(D3.Cross(D3.Sub(Corner(posed, b, D3.Zero), p), D3.Sub(Corner(posed, c, D3.Zero), p))) / 2 * 1e4;
            }
            return all;

            double Carried(int v)
            {
                double share = 0;
                for (int k = v * 4; k < v * 4 + 4; k++) if (f.SkinIndex[k] >= Rig.LUpperArm && f.SkinIndex[k] <= Rig.RForearm || f.SkinIndex[k] == Rig.LForearm || f.SkinIndex[k] == Rig.RUpperArm) share += f.SkinWeight[k];
                return share;
            }

            double Over(double[] of, BoneFrame limb, int a, int b, int c, double most, bool outward, int limbs)
            {
                D3 p = D3.Scale(D3.Add(Corner(of, a, D3.Zero), D3.Add(Corner(of, b, D3.Zero), Corner(of, c, D3.Zero))), 1.0 / 3), line = D3.Normalize(D3.Sub(limb.End, limb.Origin)), off = D3.Sub(p, limb.Origin);
                D3 way = D3.Normalize(D3.Sub(off, D3.Scale(line, D3.Dot(off, line))));
                if (!outward) way = D3.Scale(way, -1);
                foreach (int w in worn[limbs])
                {
                    D3 q = Corner(of, f.Indices[w], D3.Zero), d = D3.Sub(q, p);
                    if (D3.Dot(d, d) > 0.04) continue;
                    if (LoftSeams.Hits(p, way, q, Corner(of, f.Indices[w + 1], D3.Zero), Corner(of, f.Indices[w + 2], D3.Zero), most)) return 1;
                }
                return -1;
            }
        }

        /// <summary>The body's points posed (three a point), his skirts hung as they hang on a man standing still.</summary>
        public static double[] Posed(FitFinal f, BodyRecord body, D3[] bind, D3[] points)
        {
            var rig = new Rig(body);
            BoneFrame[] at = new BoneFrame[Rig.BoneCount], now = new BoneFrame[Rig.BoneCount];
            rig.BoneFrames(bind, at);
            rig.BoneFrames(points, now);
            var m = new float[Rig.BoneCount * Skinning.Floats];
            Skinning.BoneMatrices(now, Skinning.Inverses(at), m, 0, new double[32]);
            if (f.Skirt != null)
            {
                var maps = new Affine[Rig.BoneCount + SkirtBones.Count];
                for (int b = 0; b < Rig.BoneCount; b++) maps[b] = Affine.Of(m, b * Skinning.Floats);
                f.Skirt.Pose(now, new KitAir { GroundY = double.NegativeInfinity }, new KitSwing(SkirtBones.Count, false), 1, maps);
                Array.Resize(ref m, maps.Length * Skinning.Floats);
                for (int b = Rig.BoneCount; b < maps.Length; b++)
                    for (int c = 0; c < 4; c++)
                    {
                        D3 v = c == 0 ? maps[b].X : c == 1 ? maps[b].Y : c == 2 ? maps[b].Z : maps[b].T;
                        int to = b * Skinning.Floats + c * 4;
                        m[to] = (float)v.X; m[to + 1] = (float)v.Y; m[to + 2] = (float)v.Z;
                    }
            }
            var o = new double[f.Vertices * 3];
            for (int v = 0; v < f.Vertices; v++)
                for (int s = v * 4; s < v * 4 + 4; s++)
                {
                    double w = f.SkinWeight[s];
                    if (w == 0) continue;
                    int b = f.SkinIndex[s] * Skinning.Floats;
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
