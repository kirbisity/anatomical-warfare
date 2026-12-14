using Hacs.Sim;
using Hacs.Viewer.Showcase.Colosseum;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    /// <summary>Lane 4: the Colosseum's spectators made from the game's body sit on the bench and stay inside their triangle budget.</summary>
    public sealed class SeatedSpectatorTests
    {
        /// <summary>A plain grown man's record (lengths in m; each segment's skin and muscle radius, muscle and fat shares).</summary>
        private static BodyRecord Man()
        {
            var body = new BodyRecord { HeightM = 1.75, NeckIndex = 0.5 };
            double[] lengths = { 0.07, 0.42, 0.45, 0.55, 0.2, 0.18, 0.36, 0.3, 0.36, 0.1 };
            for (int i = 0; i < lengths.Length; i++) body.Lengths[i] = lengths[i];
            double[][] segments =
            {
                new[] { 0.15, 0.13, 0.6, 0.2 }, new[] { 0.045, 0.04, 0.6, 0.2 }, new[] { 0.045, 0.04, 0.6, 0.2 }, new[] { 0.035, 0.03, 0.6, 0.2 },
                new[] { 0.035, 0.03, 0.6, 0.2 }, new[] { 0.08, 0.07, 0.6, 0.2 }, new[] { 0.08, 0.07, 0.6, 0.2 }, new[] { 0.05, 0.045, 0.6, 0.2 },
                new[] { 0.05, 0.045, 0.6, 0.2 },
            };
            for (int s = 0; s < segments.Length; s++) for (int k = 0; k < 4; k++) body.Segments[s * 4 + k] = segments[s][k];
            return body;
        }

        [Test]
        public void TheSeatedPoseSitsOnTheBenchWithTheFeetOnTheTread()
        {
            BodyRecord man = Man();
            D3[] p = SeatedSpectator.Points(man, SeatedSpectator.Seated);
            double shank = man.Lengths[BodyRecord.Shank] + man.Lengths[BodyRecord.Ankle];
            // the seat a shank above the tread, the knees level with it and forward of the hips, the feet down on the tread, the head over the hips
            Assert.AreEqual(shank + 0.05, p[P.Pelvis].Y, 0.03, "the pelvis on the bench");
            Assert.AreEqual(p[P.LHip].Y, p[P.LKnee].Y, 0.03, "the thigh level");
            Assert.Greater(p[P.LKnee].X, p[P.LHip].X + 0.3, "the knee forward of the hip");
            Assert.AreEqual(0.02, p[P.LFoot].Y, 1e-6, "the ankle set down on the tread (the skin has no feet)");
            Assert.Greater(p[P.Head].Y, p[P.Pelvis].Y + man.Lengths[BodyRecord.Trunk], "sitting up");
        }

        [Test]
        public void AStandingSpectatorIsTheBindPose()
        {
            BodyRecord man = Man();
            D3[] stand = SeatedSpectator.Points(man, SeatedSpectator.Standing), bind = Rig.BindPoints(man);
            for (int i = 0; i < P.Count; i++) Assert.AreEqual(bind[i].Y, stand[i].Y, 1e-9);
        }

        [Test]
        public void ASpectatorStaysInsideItsTriangleBudgetAndOnTheFloor()
        {
            BodyRecord man = Man();
            foreach (int pose in new[] { SeatedSpectator.Seated, SeatedSpectator.Standing, SeatedSpectator.Cheering })
            {
                Mesh mesh = SeatedSpectator.Build(man, pose, true, "test");
                try
                {
                    int triangles = mesh.triangles.Length / 3;
                    // (the crowd's budget: about 560 a body at the far body's 10 cm cells; 700 the most a near spectator may cost)
                    Assert.That(triangles, Is.InRange(100, 700), "pose " + pose);
                    Assert.AreEqual(0f, mesh.bounds.min.y, 0.09f, "pose " + pose + " on the tread");
                    Assert.Less(mesh.bounds.max.y, pose == SeatedSpectator.Cheering ? 2.4f : 1.9f, "pose " + pose);
                }
                finally { Object.DestroyImmediate(mesh); }
            }
        }
    }
}
