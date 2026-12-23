using System;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>A long hakama's legs on a man who is down (<see cref="LegCloth"/>), and cloth drawn in under a kit's plates (<see cref="KitCovers.TuckIn"/>). No UnityEngine here (unity/dotnet-kits runs it too).</summary>
    public sealed class LegClothTests
    {
        private static BoneFrame[] Bind() => (BoneFrame[])KitBodies.Bind("standard", out _).Clone();

        private static BoneFrame[] Turned(double degrees)
        {
            Affine turn = Affine.Turn(D3.Zero, new D3(0, 0, 1), degrees * Math.PI / 180);
            BoneFrame[] frames = Bind();
            for (int b = 0; b < frames.Length; b++)
            {
                BoneFrame f = frames[b];
                frames[b] = new BoneFrame { X = turn.Vector(f.X), Y = turn.Vector(f.Y), Z = turn.Vector(f.Z), Origin = turn.Point(f.Origin), End = turn.Point(f.End) };
            }
            return frames;
        }

        private static Affine[] Posed(BoneFrame[] frames)
        {
            var into = new Affine[Rig.BoneCount + SkirtBones.Count];
            KitBones.RigInto(KitWearer.Fit(Bind(), Bind(), null, 1), frames, into);
            new SkirtBones().Pose(frames, new KitAir { GroundY = 0 }, new KitSwing(SkirtBones.Count, false), 0, into);
            return into;
        }

        [Test]
        public void UpItIsItsLegsOwn()
        {
            Affine[] into = Posed(Turned(-20));
            BoneFrame shin = Bind()[Rig.LShin];
            D3 p = D3.Add(shin.Origin, new D3(0.18, -0.2, 0));
            foreach (int bone in new[] { Rig.LThigh, Rig.LShin, Rig.RThigh, Rig.RShin })
                Assert.That(D3.Length(D3.Sub(into[LegCloth.SlotOf(bone)].Point(p), into[bone].Point(p))), Is.LessThan(1e-9));
        }

        [Test]
        public void DownItLiesOverTheLegAsWideAsItWas()
        {
            BoneFrame[] frames = Turned(-90);
            Affine[] into = Posed(frames);
            BoneFrame bind = Bind()[Rig.LShin];
            int slot = LegCloth.SlotOf(Rig.LShin);
            D3 middle = D3.Add(bind.Origin, D3.Scale(D3.Sub(bind.End, bind.Origin), 0.5));
            D3 At(D3 off, int bone) => D3.Sub(into[bone].Point(D3.Add(middle, off)), into[bone].Point(middle));
            // (before him as he stood is over him as he lies)
            double was = At(new D3(0.18, 0, 0), Rig.LShin).Y, now = At(new D3(0.18, 0, 0), slot).Y;
            Assert.That(Math.Abs(was), Is.GreaterThan(0.17));
            Assert.That(now / was, Is.EqualTo(LegCloth.Shin).Within(0.02));
            Assert.That(D3.Length(At(new D3(0, 0, 0.18), slot)), Is.EqualTo(0.18).Within(0.002));
        }

        [Test]
        public void OnlyTheLegsClothIsHandedOver()
        {
            var roles = new[] { "kit", "skin", "trim2", "top" };
            var index = new int[16];
            var weight = new float[16];
            for (int v = 0; v < 4; v++) { index[v * 4] = Rig.LThigh; index[v * 4 + 1] = Rig.Pelvis; weight[v * 4] = 0.75f; weight[v * 4 + 1] = 0.25f; }
            Assert.That(LegCloth.Hang(roles, index, weight), Is.True);
            Assert.That(new[] { index[0], index[4], index[8], index[12] }, Is.EqualTo(new[] { Rig.BoneCount, Rig.LThigh, Rig.BoneCount, Rig.LThigh }));
            Assert.That(index[1], Is.EqualTo(Rig.Pelvis));
        }

        [Test]
        public void ClothIsDrawnInTowardsItsOwnBone()
        {
            BoneFrame[] frames = Bind();
            BoneFrame thigh = frames[Rig.LThigh];
            D3 middle = D3.Add(thigh.Origin, D3.Scale(D3.Sub(thigh.End, thigh.Origin), 0.5));
            var points = new[] { (float)middle.X + 0.1f, (float)middle.Y, (float)middle.Z, (float)middle.X + 0.1f, (float)middle.Y, (float)middle.Z };
            KitCovers.TuckIn(points, new[] { Rig.LThigh, 0, 0, 0, Rig.RThigh, 0, 0, 0 }, new[] { 1f, 0, 0, 0, 1f, 0, 0, 0 }, frames, new[] { new KitTuck { Bone = Rig.LThigh, From = 0.2, To = 0.8, By = 0.02 } });
            Assert.That(points[0] - middle.X, Is.EqualTo(0.08).Within(0.002));
            Assert.That(points[3] - middle.X, Is.EqualTo(0.1).Within(1e-6), "the other leg's");
        }
    }
}
