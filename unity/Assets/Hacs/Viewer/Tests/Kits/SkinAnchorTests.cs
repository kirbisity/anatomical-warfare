using System;
using NUnit.Framework;
using Hacs.Sim;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Tests
{
    /// <summary>What lies on a man's skin keeps to it (the owner, 12-26: "the wound actually moves out of pace and lags behind the body movement"): a run in slow motion, his skin posed as the shader poses it.</summary>
    public class SkinAnchorTests
    {
        private static readonly double[] Lengths = { 0.0679536, 0.4286304, 0.426888, 0.470448, 0.21030768, 0.1864368, 0.36804488688, 0.309276, 0.32739696, 0.095832 };
        private const double Radius = 0.05;

        private static BodyRecord Body()
        {
            var body = new BodyRecord { HeightM = 1.7424 };
            for (int i = 0; i < Lengths.Length; i++) body.Lengths[i] = Lengths[i];
            return body;
        }

        private static BoneFrame[] FramesOf(D3[] points)
        {
            var frames = new BoneFrame[Rig.BoneCount];
            new Rig(Body()).BoneFrames(points, frames);
            return frames;
        }

        /// <summary>His points at <paramref name="t"/> s of a run at 5.5 m/s.</summary>
        private static D3[] Run(double t)
        {
            D3[] p = Rig.BindPoints(Body());
            for (int i = 0; i < p.Length; i++) p[i] = D3.Add(p[i], new D3(5.5 * t, 0, 0));
            double a = 40 * Math.PI / 180 * Math.Sin(t * 9), k = 50 * Math.PI / 180 * (1 + Math.Cos(t * 9));
            foreach (bool left in new[] { true, false })
            {
                double thigh = left ? a : -a, shin = thigh - (left ? k : 100 * Math.PI / 180 - k);
                D3 hip = p[left ? P.LHip : P.RHip];
                D3 knee = p[left ? P.LKnee : P.RKnee] = D3.Add(hip, new D3(Lengths[BodyRecord.Thigh] * Math.Sin(thigh), -Lengths[BodyRecord.Thigh] * Math.Cos(thigh), 0));
                p[left ? P.LFoot : P.RFoot] = D3.Add(knee, new D3(Lengths[BodyRecord.Shank] * Math.Sin(shin), -Lengths[BodyRecord.Shank] * Math.Cos(shin), 0));
            }
            return p;
        }

        /// <summary>The points between two of the fight's frames, as FrameBuffer.Blend draws them.</summary>
        private static D3[] Drawn(double t, out D3[] whole)
        {
            double at = Math.Floor(t * 60 + 1e-9), share = t * 60 - at;
            whole = Run(at / 60);
            D3[] next = Run((at + 1) / 60), mid = new D3[whole.Length];
            for (int i = 0; i < mid.Length; i++) mid[i] = D3.Add(D3.Scale(whole[i], 1 - share), D3.Scale(next[i], share));
            return mid;
        }

        /// <summary>A leg's skin: rings down the thigh and the shin, the weight shared between the two over 10 cm about the knee.</summary>
        private static LoftMesh Leg(BoneFrame[] bind)
        {
            const int rings = 60, round = 24;
            var positions = new float[rings * round * 3];
            var normals = new float[rings * round * 3];
            var index = new int[rings * round * 4];
            var weight = new float[rings * round * 4];
            BoneFrame thigh = bind[Rig.LThigh], shin = bind[Rig.LShin];
            for (int r = 0; r < rings; r++)
            {
                double y = thigh.Origin.Y + (shin.End.Y - thigh.Origin.Y) * r / (rings - 1), low = Math.Max(0, Math.Min(1, (shin.Origin.Y - y) / 0.1 + 0.5));
                for (int a = 0; a < round; a++)
                {
                    int v = r * round + a;
                    double x = Math.Cos(a * 2 * Math.PI / round), z = Math.Sin(a * 2 * Math.PI / round);
                    positions[v * 3] = (float)(thigh.Origin.X + Radius * x); positions[v * 3 + 1] = (float)y; positions[v * 3 + 2] = (float)(thigh.Origin.Z + Radius * z);
                    normals[v * 3] = (float)x; normals[v * 3 + 2] = (float)z;
                    index[v * 4] = Rig.LThigh; index[v * 4 + 1] = Rig.LShin;
                    weight[v * 4] = (float)(1 - low); weight[v * 4 + 1] = (float)low;
                }
            }
            return new LoftMesh(rings * round, positions, normals, Array.Empty<int>(), index, weight, bind, Array.Empty<int>());
        }

        [TestCase(Rig.LThigh, 0.5)]
        [TestCase(Rig.LThigh, 0.95)]
        [TestCase(Rig.LShin, 0.1)]
        public void AWoundLiesOnItsSkinInSlowMotion(int bone, double along)
        {
            BoneFrame[] bind = FramesOf(Rig.BindPoints(Body()));
            LoftMesh leg = Leg(bind);
            double[] inverses = Skinning.Inverses(bind);
            BoneFrame b = bind[bone];
            double down = -along * D3.Length(D3.Sub(b.End, b.Origin));
            // (the blow met a plainer shape, 2 cm off the skin)
            D3 wound = D3.Add(D3.Scale(b.Y, D3.Dot(D3.Sub(b.End, b.Origin), b.Y) > 0 ? -down : down), D3.Scale(b.X, Radius + 0.02));
            D3 struck = new D3(D3.Dot(wound, new D3(1, 0, 0)), D3.Dot(wound, new D3(0, 1, 0)), D3.Dot(wound, new D3(0, 0, 1)));
            D3 local = new D3(D3.Dot(struck, b.X), D3.Dot(struck, b.Y), D3.Dot(struck, b.Z)), way = new D3(1, 0, 0);
            SkinAnchor on = SkinAnchor.Lay(new SkinPose(leg, inverses, bind), bone, local, new D3(0, 0, 1), way);
            // (the vertex it lies by, and how far off along the skin at rest)
            int near = 0;
            for (int v = 1; v < leg.Vertices; v++) if (Off(leg.Positions, v, on.At) < Off(leg.Positions, near, on.At)) near = v;
            double rest = Off(leg.Positions, near, on.At), now = 0, was = 0;
            var matrices = new float[Rig.BoneCount * Skinning.Floats];
            var scratch = new double[32];
            float[] skin = new float[leg.Positions.Length], normals = new float[leg.Positions.Length];
            // (a twentieth of the speed, sixty pictures a second)
            for (int f = 0; f < 720; f++)
            {
                BoneFrame[] frames = FramesOf(Drawn(f / 1200.0, out D3[] whole)), before = FramesOf(whole);
                Skinning.BoneMatrices(frames, inverses, matrices, 0, scratch);
                Skinning.Pose(leg.Positions, leg.Normals, leg.SkinIndex, leg.SkinWeight, leg.Vertices, matrices, 0, skin, normals);
                on.Pose(new SkinPose(leg, inverses, frames), out D3 at, out _, out D3 @out);
                now = Math.Max(now, Off(skin, near, at));
                Assert.That(D3.Dot(@out, D3.Normalize(new D3(normals[near * 3], normals[near * 3 + 1], normals[near * 3 + 2]))), Is.GreaterThan(0.999), "its way out is the skin's");
                BoneFrame o = before[bone];
                was = Math.Max(was, Off(skin, near, D3.Add(o.Origin, D3.Add(D3.Add(D3.Scale(o.X, local.X), D3.Scale(o.Y, local.Y)), D3.Scale(o.Z, local.Z)))));
            }
            TestContext.Out.WriteLine($"bone {bone} at {along}: from its skin at most {now * 1000:0.00} mm (at rest {rest * 1000:0.00}); as before {was * 1000:0.0} mm");
            Assert.That(now, Is.LessThan(rest + 1e-4), "it lies where its skin is drawn");
            Assert.That(was, Is.GreaterThan(0.05), "the old way, for the record: the bone of the fight's last whole frame");
        }

        private static double Off(float[] from, int v, D3 p) => D3.Length(D3.Sub(new D3(from[v * 3], from[v * 3 + 1], from[v * 3 + 2]), p));
    }
}
