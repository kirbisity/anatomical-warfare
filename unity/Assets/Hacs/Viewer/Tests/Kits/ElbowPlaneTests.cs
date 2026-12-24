using System;
using Hacs.Sim;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>A bent arm folds in its own elbow's plane, wherever it is held (<see cref="Rig"/>). No UnityEngine here (unity/dotnet-kits runs it too).</summary>
    public sealed class ElbowPlaneTests
    {
        [Test]
        public void TheForearmFoldsAboutItsElbowsHingeWhereverTheArmIs()
        {
            var body = new BodyRecord { HeightM = 1.7424 };
            double[] lengths = { 0.0697, 0.4286, 0.4269, 0.5227, 0.2, 0.19, 0.36, 0.3, 0.27 };
            Array.Copy(lengths, body.Lengths, lengths.Length);
            body.Lengths[BodyRecord.HeadRadius] = 0.11;
            var rig = new Rig(body);
            D3[] stand = Rig.BindPoints(body);
            var frames = new BoneFrame[Rig.BoneCount];
            var random = new Random(3);
            double R() => random.NextDouble() * 2 - 1;
            for (int n = 0; n < 2000; n++)
            {
                D3 upper = D3.Normalize(new D3(0.4 + R(), R(), R())), fore = D3.Normalize(new D3(R(), R(), R()));
                double fold = Math.Acos(Math.Max(-1, Math.Min(1, D3.Dot(upper, fore))));
                if (fold < 0.7 || fold > 2.4) continue;
                var points = (D3[])stand.Clone();
                points[P.LElbow] = D3.Add(points[P.LShoulder], D3.Scale(upper, 0.3));
                points[P.LHand] = D3.Add(points[P.LElbow], D3.Scale(fore, 0.27));
                rig.BoneFrames(points, frames);
                BoneFrame arm = frames[Rig.LUpperArm];
                Assert.That(D3.Length(D3.Sub(arm.Y, upper)), Is.LessThan(1e-9));
                Assert.That(Math.Abs(D3.Dot(D3.Cross(arm.X, arm.Y), arm.Z) - 1), Is.LessThan(1e-9), "a frame still");
                // (never folded backwards, and out of its plane only where the arm would have to turn further than a shoulder does)
                Assert.That(D3.Dot(D3.Cross(fore, arm.Y), arm.Z), Is.GreaterThan(0), "arm " + upper.X + " " + upper.Y + " " + upper.Z);
                Assert.That(Math.Abs(D3.Dot(fore, arm.Z)), Is.LessThan(0.95));
            }
        }
    }
}
