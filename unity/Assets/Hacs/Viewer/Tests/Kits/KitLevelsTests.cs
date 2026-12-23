using System;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>The level each wearer of a kit is drawn at, and what a kit hides (<see cref="KitLevels"/>, <see cref="KitCovers"/>). No UnityEngine here (unity/dotnet-kits runs it too).</summary>
    public sealed class KitLevelsTests
    {
        private static void Frame(KitLevels levels, double[] px)
        {
            levels.Begin();
            for (int i = 0; i < px.Length; i++) levels.Count(i, px[i], levels.SlotOf(i) >= 0);
            levels.Settle();
        }

        [Test]
        public void TheTallestAreNearAndKeepTheirSlots()
        {
            var levels = new KitLevels();
            var px = new double[20];
            for (int i = 0; i < px.Length; i++) px[i] = 340 + i * 10;
            Frame(levels, px);
            for (int i = 0; i < px.Length; i++) Assert.That(levels.SlotOf(i) >= 0, Is.EqualTo(i >= 12), "man " + i);
            int slot = levels.SlotOf(15);
            // (one a little taller than a man already near does not take his place; one much taller does)
            px[0] = 470;
            Frame(levels, px);
            Assert.That(levels.SlotOf(12), Is.GreaterThanOrEqualTo(0));
            Assert.That(levels.SlotOf(0), Is.LessThan(0));
            px[0] = 900;
            Frame(levels, px);
            Assert.That(levels.SlotOf(0), Is.GreaterThanOrEqualTo(0));
            Assert.That(levels.SlotOf(15), Is.EqualTo(slot));
            // (under the line he stays until a margin under it)
            var few = new[] { 360.0 };
            var one = new KitLevels();
            Frame(one, few);
            few[0] = 310;
            Frame(one, few);
            Assert.That(one.SlotOf(0), Is.EqualTo(0));
            few[0] = 290;
            Frame(one, few);
            Assert.That(one.SlotOf(0), Is.LessThan(0));
        }

        [Test]
        public void FarAndBackWithAMargin()
        {
            Assert.That(KitLevels.LevelOf(79, KitLevels.Crowd), Is.EqualTo(KitLevels.Far));
            Assert.That(KitLevels.LevelOf(85, KitLevels.Far), Is.EqualTo(KitLevels.Far));
            Assert.That(KitLevels.LevelOf(93, KitLevels.Far), Is.EqualTo(KitLevels.Crowd));
        }

        [Test]
        public void ALeadGoesCoarseOnlyWhenSmall()
        {
            Assert.That(KitLevels.LeadLevelOf(230, KitLevels.Near), Is.EqualTo(KitLevels.Near));
            Assert.That(KitLevels.LeadLevelOf(210, KitLevels.Near), Is.EqualTo(KitLevels.Crowd));
            Assert.That(KitLevels.LeadLevelOf(230, KitLevels.Crowd), Is.EqualTo(KitLevels.Crowd));
            Assert.That(KitLevels.LeadLevelOf(260, KitLevels.Crowd), Is.EqualTo(KitLevels.Near));
            Assert.That(KitLevels.LeadLevelOf(60, KitLevels.Crowd), Is.EqualTo(KitLevels.Far));
        }

        [Test]
        public void NoMoreThanTheShareIsSolvedAFrame()
        {
            var levels = new KitLevels();
            var px = new double[500];
            for (int i = 0; i < px.Length; i++) px[i] = 82 + (i * 37 % 500) * 0.5;
            Frame(levels, px);
            for (int frame = 0; frame < 8; frame++)
            {
                int solved = 0;
                for (int i = 0; i < px.Length; i++) if (!levels.Holds(i, px[i], frame)) solved++;
                Assert.That(solved, Is.LessThanOrEqualTo(KitLevels.SolvesMost + 5), "frame " + frame);
            }
            Assert.That(levels.Holds(1, 330, 1), Is.False, "the tallest always");
            var few = new double[60];
            for (int i = 0; i < few.Length; i++) few[i] = 90;
            Frame(levels, few);
            for (int i = 0; i < few.Length; i++) Assert.That(levels.Holds(i, 90, 1), Is.False);
        }

        [Test]
        public void WithTheNearSlotsTakenAwayNobodyIsNear()
        {
            var levels = new KitLevels();
            try
            {
                KitLevels.NearSlots = 0;
                Frame(levels, new double[] { 900, 700, 400 });
                for (int i = 0; i < 3; i++) Assert.That(levels.SlotOf(i), Is.EqualTo(-1));
            }
            finally { KitLevels.NearSlots = KitLevels.NearMost; }
            Frame(levels, new double[] { 900, 700, 400 });
            for (int i = 0; i < 3; i++) Assert.That(levels.SlotOf(i), Is.GreaterThanOrEqualTo(0));
        }

        [Test]
        public void ACoverHidesWhatLiesInItAndNoArmBesideIt()
        {
            BoneFrame[] bind = KitBodies.Bind("standard", out _);
            double y = bind[Rig.Chest].Origin.Y + 0.05;
            // before the chest (skin, cloth), behind it, and an arm's point before it at the same height
            float[] positions = { 0.1f, (float)y, 0, 0.12f, (float)y, 0, -0.1f, (float)y, 0, 0.1f, (float)y, 0.1f };
            string[] regions = { "skin", "top", "skin", "skin" };
            int[] bones = { Rig.Chest, 0, 0, 0, Rig.Chest, 0, 0, 0, Rig.Chest, 0, 0, 0, Rig.LUpperArm, 0, 0, 0 };
            float[] whole = { 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0 };
            var cover = new KitCover { Bone = Rig.Chest, From = 0, To = 1, ArcFrom = -Math.PI / 2, ArcTo = Math.PI / 2, Clothes = true };
            Assert.That(KitCovers.Inside(positions, regions, bones, whole, bind, new[] { cover }), Is.EqualTo(new[] { true, true, false, false }));
            cover.Clothes = false;
            Assert.That(KitCovers.Inside(positions, regions, bones, whole, bind, new[] { cover }), Is.EqualTo(new[] { true, false, false, false }));
            int[] kept = KitCovers.Kept(new[] { 0, 1, 2, 0, 1, 0, 3, 2, 1 }, new[] { true, true, false, false }, out int[] order);
            Assert.That(kept.Length, Is.EqualTo(6));
            Assert.That(KitCovers.Pick(regions, order, 1), Is.EqualTo(new[] { "skin", "top", "skin", "skin" }));
        }

        [Test]
        public void AnArcIsRoundToTheLeft()
        {
            BoneFrame[] bind = KitBodies.Bind("standard", out _);
            foreach (int bone in new[] { Rig.Chest, Rig.LThigh, Rig.RThigh })
            {
                D3 middle = D3.Scale(D3.Add(bind[bone].Origin, bind[bone].End), 0.5);
                float[] positions = { (float)middle.X, (float)middle.Y, (float)middle.Z + 0.1f, (float)middle.X, (float)middle.Y, (float)middle.Z - 0.1f };
                var left = new KitCover { Bone = bone, From = 0, To = 1, ArcFrom = 60 * Math.PI / 180, ArcTo = 120 * Math.PI / 180, Clothes = true };
                Assert.That(KitCovers.Inside(positions, new[] { "skin", "skin" }, new[] { bone, 0, 0, 0, bone, 0, 0, 0 }, new float[] { 1, 0, 0, 0, 1, 0, 0, 0 }, bind, new[] { left }), Is.EqualTo(new[] { true, false }), Rig.Names[bone]);
            }
        }
    }
}
