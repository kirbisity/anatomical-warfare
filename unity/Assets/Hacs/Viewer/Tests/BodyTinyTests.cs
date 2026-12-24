using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// (round 12, perception-based detail) The tiniest crowd men are drawn on a shared far body: a man at or over <see cref="BodyRenderer.TinyPx"/> on screen,
    /// and every lead, is posed and drawn exactly as before.
    /// </summary>
    public class BodyTinyTests
    {
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");

        [Test]
        public void OnlyAFarCrowdManUnderTheLineIsDrawnTiny()
        {
            Assert.IsTrue(BodyRenderer.DrawnTiny(crowd: true, far: true, px: BodyRenderer.TinyPx - 0.01));
            Assert.IsFalse(BodyRenderer.DrawnTiny(crowd: true, far: true, px: BodyRenderer.TinyPx), "at the line: his own skin");
            Assert.IsFalse(BodyRenderer.DrawnTiny(crowd: true, far: true, px: 300));
            Assert.IsFalse(BodyRenderer.DrawnTiny(crowd: true, far: false, px: 5), "a near body is never shared");
            Assert.IsFalse(BodyRenderer.DrawnTiny(crowd: false, far: true, px: 5), "a lead is never shared");
        }

        /// <summary>
        /// sarhu60 posed from a camera near and one far, with the shared bodies on and off: every man not drawn tiny has the very bone rows he has with
        /// them off (so the same pixels), and the far camera does draw men tiny, on other bones than their own skin's.
        /// </summary>
        [Test]
        public void AManNotTinyIsPosedExactlyAsBefore_ATinyOneOnTheSharedBody()
        {
            RecordedJsFrames source = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "sarhu60.bytes"));
            var material = new Material(Shader.Find("Hacs/Skinned")) { enableInstancing = true };
            var on = new BodyRenderer(material) { TinyOn = true };
            var off = new BodyRenderer(material) { TinyOn = false };
            var cameraObject = new GameObject("tiny test camera");
            var target = new RenderTexture(1600, 900, 0);
            try
            {
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.fieldOfView = OrbitRig.FieldOfView;
                camera.targetTexture = target;
                on.Build(source);
                off.Build(source);
                FrameBuffer frame = source.CreateBuffer();
                var a = new float[Rig.BoneCount * 3 * 4];
                var b = new float[Rig.BoneCount * 3 * 4];
                int same = 0, tinySeen = 0, tinyMoved = 0;
                foreach (float back in new[] { 4f, 400f })
                {
                    // (a man who crossed the line in these frames is posed at once on the crossing: only men on one side throughout are compared)
                    var everTiny = new bool[source.FighterCount];
                    for (int f = 300; f < 330; f++)
                    {
                        source.ReadFrame(f, frame);
                        Vector3 at = frame.Particle(0, Hacs.Sim.P.Pelvis);
                        camera.transform.position = at + new Vector3(0, back * 0.3f, -back);
                        camera.transform.LookAt(at);
                        on.Draw(source, frame, camera);
                        off.Draw(source, frame, camera);
                        for (int i = 0; i < everTiny.Length; i++) everTiny[i] |= on.DrawsTiny(i);
                    }
                    Assert.AreEqual(0, off.TinyMen);
                    for (int i = 0; i < source.FighterCount; i++)
                    {
                        if (!on.Lofted(i) || on.Culled(i)) continue;
                        on.BoneRows(i, a);
                        off.BoneRows(i, b);
                        if (!everTiny[i]) { CollectionAssert.AreEqual(b, a, "man " + i + " not tiny, camera " + back + " m back"); same++; }
                        else if (on.DrawsTiny(i)) { tinySeen++; if (!System.Linq.Enumerable.SequenceEqual(a, b)) tinyMoved++; }
                    }
                    if (back < 10f) Assert.AreEqual(0, on.TinyMen, "no man is tiny from close by");
                }
                Assert.Greater(same, 10, "men compared not tiny");
                Assert.Greater(tinySeen, 10, "men drawn tiny from far off");
                Assert.Greater(tinyMoved, 0, "a tiny man rides the shared body's bones");
            }
            finally
            {
                on.Dispose();
                off.Dispose();
                Object.DestroyImmediate(cameraObject);
                Object.DestroyImmediate(target);
            }
        }
    }
}
