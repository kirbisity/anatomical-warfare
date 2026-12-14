using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Lane hair 3: the hair's swing (one pendulum a head, driven by the head's motion), the weights that move each lock, the studio's body and the
    /// cloth wrap's open crown. Behaviour, not numbers: still hair stays, a jolt throws the tips the other way and they settle, a tilt leans the hair
    /// toward the world's down, the roots and the cap never move.
    /// </summary>
    public class HairSwingTests
    {
        private static FaceData _data;
        private static FaceData Data => _data ??= FaceData.Load(File.ReadAllBytes(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Resources", "hacs-faces.bytes")));

        [Test]
        public void StillHair_StaysAtRest()
        {
            var swing = new HairSwing();
            for (int i = 0; i < 120; i++) swing.Advance(Vector3.zero, Vector3.down, 1 / 60f);
            Assert.Less(swing.Lean.magnitude, 1e-5f);
        }

        [Test]
        public void AJolt_ThrowsTheHairBack_ThenItSettles()
        {
            var swing = new HairSwing();
            // the head driven forward (+x) at 6 m/s^2 for a fifth of a second: the hair lags behind it
            for (int i = 0; i < 12; i++) swing.Advance(new Vector3(6, 0, 0), Vector3.down, 1 / 60f);
            Assert.Less(swing.Lean.x, -0.05f, "the locks trail the head's start");
            Assert.AreEqual(0, swing.Lean.y, 1e-6, "a lock does not stretch");
            for (int i = 0; i < 300; i++) swing.Advance(Vector3.zero, Vector3.down, 1 / 60f);
            Assert.Less(swing.Lean.magnitude, 0.01f, "and comes back to hang still");
        }

        [Test]
        public void ATiltedHead_LeansItsHairTowardTheWorldsDown()
        {
            var swing = new HairSwing();
            // the head tipped back: in its own axes the world's down points a little forward
            Vector3 down = new Vector3(0.3f, -0.95f, 0).normalized;
            for (int i = 0; i < 600; i++) swing.Advance(Vector3.zero, down, 1 / 60f);
            Assert.Greater(swing.Lean.x, 0.2f);
            Assert.LessOrEqual(swing.Lean.magnitude, (float)HairSwing.MaxLean + 1e-4f);
        }

        [Test]
        public void TheSwing_IsOffOnLowQualities()
        {
            Assert.IsFalse(HairSwing.Enabled(0));
            Assert.IsFalse(HairSwing.Enabled(1));
            Assert.IsTrue(HairSwing.Enabled(2));
        }

        [Test]
        public void TheWeights_MoveTheLocksNotTheCap()
        {
            var s = new FaceStudio.Subject { FaceId = "jurchen-m4", Build = "N", FacialHair = "none", HairStyle = "queue", Label = "q" };
            FaceRecord record = FaceStudio.Record(Data, s);
            HeadGeometry g = HeadGeometries.Build(Data, record, false, 0.0955, false, drawn: true);
            HairMesh queue = HairCards.Build(g, "queue", null, "none", HairCards.Helm.None, 7);
            Assert.AreEqual(queue.Count, queue.Swing.Count);
            var shell = Enumerable.Range(0, queue.Count).Where(v => queue.Uv2[v].y == HairMesh.ShellStraight).ToList();
            Assert.IsTrue(shell.All(v => queue.Swing[v] == 0), "the cap does not swing");
            var plait = Enumerable.Range(0, queue.Count).Where(v => queue.Uv2[v].y == HairMesh.Braid).ToList();
            Assert.Greater(plait.Max(v => queue.Swing[v]), 0.1f, "the queue's tip swings");
            Assert.AreEqual(0, plait.Min(v => queue.Swing[v]), 1e-6, "its root does not");
            HairMesh hang = HairCards.Build(g, "long", null, "none", HairCards.Helm.None, 7);
            var cards = Enumerable.Range(0, hang.Count).Where(v => hang.Uv2[v].y == HairMesh.Card).ToList();
            Assert.Greater(cards.Max(v => hang.Swing[v]), 0.05f, "long hair's tips swing");
            HairMesh crop = HairCards.Build(g, "buzz", null, "none", HairCards.Helm.None, 7);
            Assert.IsTrue(crop.Swing.All(w => w == 0), "a crop does not swing");
        }

        [Test]
        public void TheStudioBody_IsUnderTheHead_ShoulderWide()
        {
            double r = 0.0955;
            Mesh body = HeadRenderer.StudioBody(r);
            try
            {
                Assert.AreEqual(2, body.subMeshCount, "a neck and a torso");
                Vector3[] p = body.vertices;
                Assert.Less(p.Max(v => v.y), -0.4f * (float)r, "nothing over the jaw");
                float wide = p.Max(v => Mathf.Abs(v.z));
                Assert.Greater(wide, 1.7f * (float)r, "shoulders wider than the head");
                Assert.Less(wide, 2.2f * (float)r);
            }
            finally { Object.DestroyImmediate(body); }
        }

        [Test]
        public void TheClothWrap_IsOpenOnTop()
        {
            Mesh cap = new Mesh();
            // a dome over a head of radius 1
            var points = new System.Collections.Generic.List<Vector3>();
            for (int j = 0; j <= 8; j++)
                for (int i = 0; i <= 16; i++)
                {
                    float th = Mathf.PI * 0.47f * j / 8, ph = 2 * Mathf.PI * i / 16;
                    points.Add(new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)) * 1.12f);
                }
            cap.SetVertices(points);
            HelmetRenderer.OpenCrown(cap);
            foreach (Vector3 v in cap.vertices)
                Assert.GreaterOrEqual(Mathf.Acos(v.y / v.magnitude), HelmetRenderer.CrownOpening - 1e-3f, "nothing over the crown's opening");
            Object.DestroyImmediate(cap);
        }
    }
}
