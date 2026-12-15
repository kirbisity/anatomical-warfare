using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// (round 14) A crowd template's head is made at the first draw that shows one of its men: never before he is drawn, always in the frame he first
    /// is (so no man is drawn headless), and the same head the open made before.
    /// </summary>
    public class HeadLazyTests
    {
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");

        [Test]
        public void ACrowdHeadIsMadeInTheFrameItsManIsFirstDrawn_TheSameHeadAsAtTheOpen()
        {
            RecordedJsFrames source = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "sarhu60.bytes"));
            var material = new Material(Shader.Find("Hacs/Face")) { enableInstancing = true };
            var bodies = new BodyRenderer(null);
            var lazy = new HeadRenderer(material, material);
            var eager = new HeadRenderer(material, material) { LazyCrowd = false };
            var cameraObject = new GameObject("lazy head test camera");
            var target = new RenderTexture(1600, 900, 0);
            try
            {
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.fieldOfView = OrbitRig.FieldOfView;
                camera.targetTexture = target;
                bodies.Build(source);
                lazy.Build(source, bodies);
                eager.Build(source, bodies);
                Assert.AreEqual(0, eager.CrowdHeadsPending, "the open made every head");
                int pending = lazy.CrowdHeadsPending;
                Assert.Greater(pending, 5, "crowd heads waiting to be drawn");
                FrameBuffer frame = source.CreateBuffer();
                source.ReadFrame(300, frame);
                Vector3 at = frame.Particle(0, Hacs.Sim.P.Pelvis);

                // looking up into the sky: no man drawn, no crowd head made
                camera.transform.position = at + new Vector3(0, 50, 0);
                camera.transform.rotation = Quaternion.LookRotation(Vector3.up);
                bodies.Draw(source, frame, camera);
                lazy.Draw(source, bodies, camera);
                Assert.AreEqual(pending, lazy.CrowdHeadsPending, "no head made while nobody is drawn");

                // turned on the battle from far off: every crowd man drawn has his head this same frame, the open's own head
                camera.transform.position = at + new Vector3(0, 120, -400);
                camera.transform.LookAt(at);
                bodies.Draw(source, frame, camera);
                lazy.Draw(source, bodies, camera);
                int drawn = 0;
                for (int i = 0; i < source.FighterCount; i++)
                {
                    if (!lazy.CrowdHead(i) || !lazy.Draws(i) || lazy.Closed(i) || bodies.Culled(i)) continue;
                    Assert.IsTrue(lazy.HeadMade(i), "man " + i + " drawn: his head made in the frame");
                    Mesh mine = lazy.HeadMeshOf(i), before = eager.HeadMeshOf(i);
                    Assert.IsNotNull(before);
                    CollectionAssert.AreEqual(before.vertices, mine.vertices, "man " + i + ": the same head");
                    CollectionAssert.AreEqual(before.colors, mine.colors, "man " + i + ": the same paint");
                    CollectionAssert.AreEqual(before.triangles, mine.triangles, "man " + i + ": the same triangles");
                    drawn++;
                }
                Assert.Greater(drawn, 5, "crowd men drawn");
                Assert.Less(lazy.CrowdHeadsPending, pending, "the drawn men's heads were made");
            }
            finally
            {
                lazy.Dispose();
                eager.Dispose();
                bodies.Dispose();
                Object.DestroyImmediate(cameraObject);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(material);
            }
        }

        [Test]
        public void TheWaitingCrowdHeadsAreMadeAhead_AFewAFrame_TheSameHeadsAsAtTheOpen()
        {
            // (w4o) looking at nobody, the waiting heads are shaped on workers and made a few a frame, each the open's own head
            RecordedJsFrames source = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "sarhu60.bytes"));
            var material = new Material(Shader.Find("Hacs/Face")) { enableInstancing = true };
            var bodies = new BodyRenderer(null);
            var ahead = new HeadRenderer(material, material);
            var eager = new HeadRenderer(material, material) { LazyCrowd = false };
            var cameraObject = new GameObject("ahead head test camera");
            var target = new RenderTexture(1600, 900, 0);
            try
            {
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.fieldOfView = OrbitRig.FieldOfView;
                camera.targetTexture = target;
                bodies.Build(source);
                ahead.Build(source, bodies);
                eager.Build(source, bodies);
                int pending = ahead.CrowdHeadsPending;
                Assert.Greater(pending, 5, "crowd heads waiting");
                FrameBuffer frame = source.CreateBuffer();
                source.ReadFrame(300, frame);
                Vector3 at = frame.Particle(0, Hacs.Sim.P.Pelvis);
                camera.transform.position = at + new Vector3(0, 50, 0);
                camera.transform.rotation = Quaternion.LookRotation(Vector3.up);
                var clock = System.Diagnostics.Stopwatch.StartNew();
                int frames = 0, most = 0;
                while (ahead.CrowdHeadsPending > 0 && clock.Elapsed.TotalSeconds < 60)
                {
                    int before = ahead.CrowdHeadsPending;
                    bodies.Draw(source, frame, camera);
                    ahead.Draw(source, bodies, camera);
                    most = Mathf.Max(most, before - ahead.CrowdHeadsPending);
                    frames++;
                    System.Threading.Thread.Sleep(2);
                }
                Assert.AreEqual(0, ahead.CrowdHeadsPending, "every waiting head made ahead, with nobody drawn");
                Assert.Greater(frames, 2, "over several frames, not at once");
                for (int i = 0; i < source.FighterCount; i++)
                {
                    if (!ahead.CrowdHead(i) || !ahead.Draws(i) || ahead.Closed(i)) continue;
                    Mesh mine = ahead.HeadMeshOf(i), before = eager.HeadMeshOf(i);
                    Assert.IsNotNull(mine, "man " + i + ": his head made");
                    CollectionAssert.AreEqual(before.vertices, mine.vertices, "man " + i + ": the same head");
                    CollectionAssert.AreEqual(before.colors, mine.colors, "man " + i + ": the same paint");
                }
            }
            finally
            {
                ahead.Dispose();
                eager.Dispose();
                bodies.Dispose();
                Object.DestroyImmediate(cameraObject);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(material);
            }
        }
    }
}
