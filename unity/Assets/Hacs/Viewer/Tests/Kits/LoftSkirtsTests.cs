using System;
using Hacs.Sim;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>Lofted skirts on bones of their own (<see cref="LoftSkirts"/>, <see cref="SkirtBones"/>), on a plain tube of two layers round a man's legs. No UnityEngine here (unity/dotnet-kits runs it too).</summary>
    public sealed class LoftSkirtsTests
    {
        private const int Around = 36, Down = 14, Layers = 2, Skirt = 1 << Rig.Pelvis | 1 << Rig.LThigh | 1 << Rig.RThigh;
        private const double Rad = Math.PI / 180;

        private static BodyRecord Body()
        {
            var body = new BodyRecord { HeightM = 1.7424 };
            double[] lengths = { 0.0679536, 0.4286304, 0.426888, 0.470448, 0.21030768, 0.1864368, 0.36804488688, 0.309276, 0.32739696, 0.095832 };
            Array.Copy(lengths, body.Lengths, lengths.Length);
            return body;
        }

        private static BoneFrame[] Frames(double left = 0, double leftBend = 0, double right = 0, double rightBend = 0, double x = 0, double y = 0)
        {
            BodyRecord body = Body();
            D3[] p = Rig.BindPoints(body);
            for (int i = 0; i < p.Length; i++) p[i] = D3.Add(p[i], new D3(x, y, 0));
            void Leg(int hip, int knee, int foot, double thigh, double bend)
            {
                p[knee] = D3.Add(p[hip], new D3(Math.Sin(thigh * Rad) * body.Lengths[BodyRecord.Thigh], -Math.Cos(thigh * Rad) * body.Lengths[BodyRecord.Thigh], 0));
                p[foot] = D3.Add(p[knee], new D3(Math.Sin((thigh - bend) * Rad) * body.Lengths[BodyRecord.Shank], -Math.Cos((thigh - bend) * Rad) * body.Lengths[BodyRecord.Shank], 0));
            }
            Leg(P.LHip, P.LKnee, P.LFoot, left, leftBend);
            Leg(P.RHip, P.RKnee, P.RFoot, right, rightBend);
            var frames = new BoneFrame[Rig.BoneCount];
            new Rig(body).BoneFrames(p, frames);
            return frames;
        }

        private sealed class Tube
        {
            public float[] Positions, Weights;
            public int[] Bones, Masks;
            public SkirtBones Skirt;
            public BoneFrame[] Bind;

            public D3[] Posed(BoneFrame[] frames, KitSwing swing = null, double dt = 0)
            {
                var into = new Affine[Rig.BoneCount + SkirtBones.Count];
                KitBones.RigInto(KitWearer.Fit(Bind, Bind, null, 1), frames, into, new double[32]);
                Skirt.Pose(frames, new KitAir { GroundY = double.NegativeInfinity }, swing ?? new KitSwing(SkirtBones.Count, false), dt, into);
                var points = new D3[Masks.Length];
                for (int v = 0; v < points.Length; v++)
                    for (int s = 0; s < 4; s++)
                        points[v] = D3.Add(points[v], D3.Scale(into[Bones[v * 4 + s]].Point(new D3(Positions[v * 3], Positions[v * 3 + 1], Positions[v * 3 + 2])), Weights[v * 4 + s]));
                return points;
            }
        }

        private static Tube Make(double hem = 0.3)
        {
            var tube = new Tube { Bind = Frames(), Positions = new float[Layers * Down * Around * 3], Masks = new int[Layers * Down * Around] };
            for (int v = 0; v < tube.Masks.Length; v++)
            {
                double a = v % Around * 2 * Math.PI / Around, y = 1.0 - (1.0 - hem) * (v / Around % Down) / (Down - 1), wide = v / Around / Down * 0.012;
                tube.Positions[v * 3] = (float)((0.14 + wide) * Math.Cos(a));
                tube.Positions[v * 3 + 1] = (float)y;
                tube.Positions[v * 3 + 2] = (float)((0.2 + wide) * Math.Sin(a));
                tube.Masks[v] = Skirt;
            }
            tube.Bones = new int[tube.Masks.Length * 4];
            tube.Weights = new float[tube.Masks.Length * 4];
            tube.Skirt = LoftSkirts.Hang(tube.Positions, tube.Masks, tube.Bind, tube.Bones, tube.Weights);
            return tube;
        }

        [Test]
        public void EveryPointIsHungWhole()
        {
            Tube tube = Make();
            for (int v = 0; v < tube.Masks.Length; v++)
            {
                float sum = 0;
                for (int s = 0; s < 4; s++) { sum += tube.Weights[v * 4 + s]; Assert.That(tube.Bones[v * 4 + s], Is.InRange(0, Rig.BoneCount + SkirtBones.Count - 1)); }
                Assert.That(sum, Is.EqualTo(1).Within(1e-5));
            }
        }

        [Test]
        public void AStandingSkirtIsAsItWasCut()
        {
            Tube tube = Make();
            D3[] posed = tube.Posed(tube.Bind);
            for (int v = 0; v < posed.Length; v++)
                Assert.That(D3.Length(D3.Sub(posed[v], new D3(tube.Positions[v * 3], tube.Positions[v * 3 + 1], tube.Positions[v * 3 + 2]))), Is.LessThan(1e-5));
        }

        [Test]
        public void AJacketsHemIsLeftOnTheThighs()
        {
            Tube tube = Make(0.85);
            Assert.That(tube.Skirt, Is.Null);
            Assert.That(tube.Weights, Is.All.EqualTo(0f));
        }

        [Test]
        public void TheCoatStaysOverTheRobeAndTheLegsStayInside()
        {
            Tube tube = Make();
            foreach (var (left, bend) in new[] { (30, 10), (60, 40), (90, 90), (-35, 40), (0, 70) })
            {
                BoneFrame[] frames = Frames(left, bend, -left / 2, 20);
                D3[] posed = tube.Posed(frames);
                // (from under the crease at the hip, where a raised thigh folds the cloth on itself; a bent knee's crease pinches the 12 mm between the layers to a few under none)
                for (int row = 4; row < Down - 1; row++)
                    for (int c = 0; c < Around; c++)
                    {
                        // (the outer layer's face outside the inner's point, by the inner's own way out)
                        int inner = row * Around + c, outer = inner + Down * Around, next = row * Around + (c + 1) % Around, last = row * Around + (c + Around - 1) % Around;
                        D3 way = D3.Normalize(D3.Cross(D3.Sub(posed[next], posed[last]), D3.Sub(posed[inner + Around], posed[inner - Around])));
                        Assert.That(D3.Dot(D3.Sub(posed[outer], posed[inner]), way), Is.GreaterThan(-0.008), "row " + row + " column " + c + ", thigh " + left);
                    }
                // the front of the thigh is behind the cloth cut 9 cm before its bone
                foreach (int row in new[] { 4, 6, 8 })
                    for (int c = 2; c <= 5; c++)
                    {
                        D3 p = posed[row * Around + c];
                        BoneFrame thigh = frames[Rig.LThigh];
                        double along = D3.Dot(D3.Sub(p, thigh.Origin), thigh.Y);
                        if (along < 0.05 || along > 0.36) continue;
                        Assert.That(D3.Dot(D3.Sub(p, thigh.Origin), thigh.X), Is.GreaterThan(0.07), "row " + row + " column " + c + ", thigh " + left);
                    }
            }
        }

        [Test]
        public void TheBackHangsWhenTheLegGoesForward()
        {
            Tube tube = Make();
            D3[] posed = tube.Posed(Frames(70, 60));
            int back = (Down - 1) * Around + Around / 2, front = (Down - 1) * Around;
            Assert.That(posed[back].X, Is.EqualTo(-0.14).Within(0.03));
            Assert.That(posed[front].X, Is.GreaterThan(0.2));
        }

        [Test]
        public void ALeadsSkirtSwingsOnAndSettles()
        {
            Tube tube = Make();
            var swing = new KitSwing(SkirtBones.Count, true);
            double at = 0, most = 0;
            int hem = (Down - 1) * Around;
            for (int frame = 0; frame < 300; frame++)
            {
                at += 5.0 / 60 * Math.Max(0, Math.Min(1, 1 - (frame - 60) / 15.0));
                BoneFrame[] frames = Frames(x: at);
                double off = tube.Posed(frames, swing, 1.0 / 60)[hem].X - tube.Posed(frames)[hem].X;
                if (frame > 60 && frame < 100) most = Math.Max(most, off);
                if (frame > 240) Assert.That(off, Is.EqualTo(0).Within(0.012), "frame " + frame);
            }
            Assert.That(most, Is.GreaterThan(0.03), "it swings on when he stops");
        }

        [Test]
        public void NoPoseGivesNotANumber()
        {
            Tube tube = Make();
            var random = new Random(3);
            var rig = new Rig(Body());
            var swing = new KitSwing(SkirtBones.Count, true);
            for (int trial = 0; trial < 300; trial++)
            {
                double spread = trial % 3 == 0 ? 0 : 1;
                var points = new D3[P.Count];
                for (int p = 0; p < points.Length; p++) points[p] = new D3(random.NextDouble() * spread, random.NextDouble(), random.NextDouble() * spread);
                var frames = new BoneFrame[Rig.BoneCount];
                rig.BoneFrames(points, frames);
                foreach (D3 p in tube.Posed(frames, swing, trial % 4 == 0 ? 0 : 0.02)) Assert.That(double.IsNaN(p.X + p.Y + p.Z), Is.False, "trial " + trial);
            }
        }
    }
}
