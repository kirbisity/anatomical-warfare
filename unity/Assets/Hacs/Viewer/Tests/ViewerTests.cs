using System;
using System.IO;
using System.Linq;
using Hacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    public class ViewerTests
    {
        // ---- the layering: the viewer sits on the sim, never the other way

        [Test]
        public void SimDoesNotReferenceTheViewer()
        {
            // the compiled assembly
            string[] names = typeof(P).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToArray();
            CollectionAssert.DoesNotContain(names, "Hacs.Viewer");
            // and every assembly definition under the sim's folder, by name or GUID
            string sim = Path.Combine(Application.dataPath, "Hacs", "Sim");
            string[] asmdefs = Directory.GetFiles(sim, "*.asmdef", SearchOption.AllDirectories);
            Assert.IsNotEmpty(asmdefs);
            string viewerGuid = Guid(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Hacs.Viewer.asmdef.meta"));
            foreach (string file in asmdefs)
            {
                string text = File.ReadAllText(file);
                StringAssert.DoesNotContain("Hacs.Viewer", text, file);
                StringAssert.DoesNotContain(viewerGuid, text, file);
            }
        }

        [Test]
        public void SimSourcesDoNotMentionTheViewerNamespace()
        {
            string sim = Path.Combine(Application.dataPath, "Hacs", "Sim");
            foreach (string file in Directory.GetFiles(sim, "*.cs", SearchOption.AllDirectories))
                StringAssert.DoesNotContain("Hacs.Viewer", File.ReadAllText(file), file);
        }

        [Test]
        public void ViewerReferencesOnlyTheSim()
        {
            string file = Path.Combine(Application.dataPath, "Hacs", "Viewer", "Hacs.Viewer.asmdef");
            var references = JsonUtility.FromJson<Asmdef>(File.ReadAllText(file)).references;
            // (slice L3: the leaf atlas is the page's own picture, loaded through the A1 loader, Hacs.GameAssets, which has no references of its own)
            // (the rename: Hacs.Prefs, the player-prefs keys and the old keys' copy, which has no references of its own; the menu reads the same keys)
            CollectionAssert.AreEqual(new[] { "Hacs.Sim", "Hacs.GameAssets", "Hacs.Prefs" }, references);
        }

        [Serializable] private class Asmdef { public string[] references; }

        private static string Guid(string meta)
        {
            foreach (string line in File.ReadAllLines(meta)) if (line.StartsWith("guid:")) return line.Substring(5).Trim();
            return "no-guid-found";
        }

        // ---- the arena

        [Test]
        public void TheArenaMakesNoMaterialPerFeature()
        {
            var root = new GameObject("test viewer");
            var material = new Material(Shader.Find(BattleViewer.InstancedShader));
            try
            {
                var arena = new ArenaView(root.transform, material);
                // (The pilots are in places drawn as the page draws them since HRPL v3, PlaceTests: what is drawn from features is a place with none named, as a v2 file's.)
                var features = new[]
                {
                    new ArenaFeature { Kind = FeatureKind.Dome, P1 = new Vector3(0, 5, 0), Radius = 10, Colour = new Color32(90, 100, 70, 255) },
                    new ArenaFeature { Kind = FeatureKind.Bar, P0 = Vector3.zero, P1 = Vector3.up, Radius = 0.1f, Colour = new Color32(200, 200, 200, 255) },
                    new ArenaFeature { Kind = FeatureKind.Box, P1 = new Vector3(1, 1, 1), Colour = new Color32(20, 20, 20, 255) },
                };
                ArenaInfo ring = new ArenaInfo { HalfX = 2.85f, HalfZ = 2.85f, Ring = true, GroundY = -1.5f, Ground = new Color32(14, 16, 24, 255), Sky = new Color32(11, 13, 20, 255), Features = features };
                ArenaInfo plain = new ArenaInfo { HalfX = 34f, HalfZ = 15f, Ground = new Color32(138, 126, 82, 255), Sky = new Color32(157, 184, 216, 255), Features = new[] { features[0], features[0], features[0], features[1] } };
                arena.Build(ring);
                int before = Resources.FindObjectsOfTypeAll<Material>().Length;
                for (int k = 0; k < 3; k++)
                {
                    arena.Build(plain);
                    Assert.AreEqual(2 + plain.Features.Length, arena.Features, "the floor, the field and the hills; the last fight's gone");
                    arena.Build(ring);
                    Assert.AreEqual(1 + ring.Features.Length, arena.Features);
                }
                Assert.AreEqual(before, Resources.FindObjectsOfTypeAll<Material>().Length, "fights opened and closed leave no materials behind");
                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>()) Assert.AreSame(material, renderer.sharedMaterial);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(material);
            }
        }

        // ---- the playhead

        [Test]
        public void PlaybackAdvancesAtTheSpeedAndStopsAtTheEnd()
        {
            var p = new Playback();
            p.Open(601, 1f / 60f); // ten seconds
            Assert.AreEqual(10f, p.Duration, 1e-4f);
            p.Advance(1f);
            Assert.AreEqual(1f, p.Time, 1e-5f);
            p.SetSpeed(4f);
            p.Advance(1f);
            Assert.AreEqual(5f, p.Time, 1e-4f);
            p.SetSpeed(0.25f);
            p.Advance(2f);
            Assert.AreEqual(5.5f, p.Time, 1e-4f);
            p.SetSpeed(100f);
            Assert.AreEqual(4f, p.Speed, "the top speed is 4x");
            p.SetSpeed(0.01f);
            Assert.AreEqual(0.25f, p.Speed, "the least is 0.25x");
            p.SetSpeed(4f);
            p.Advance(5f);
            Assert.AreEqual(p.Duration, p.Time);
            Assert.IsFalse(p.Playing, "stops at the end");
            Assert.AreEqual(600, p.Frame);
        }

        [Test]
        public void PlaybackPausesStepsAndScrubs()
        {
            var p = new Playback();
            p.Open(100, 0.1f);
            p.Playing = false;
            p.Advance(5f);
            Assert.AreEqual(0f, p.Time, "paused: no advance");
            p.Step(1);
            Assert.AreEqual(1, p.Frame);
            p.Step(1);
            p.Step(1);
            Assert.AreEqual(3, p.Frame);
            p.Step(-1);
            Assert.AreEqual(2, p.Frame);
            p.Step(-50);
            Assert.AreEqual(0, p.Frame);
            p.Seek(4.55f);
            Assert.AreEqual(45, p.Frame);
            Assert.AreEqual(0.5f, p.Fraction, 1e-3f);
            p.Seek(1000f);
            Assert.AreEqual(99, p.Frame);
            Assert.AreEqual(0f, p.Fraction);
            p.Restart();
            Assert.IsTrue(p.Playing);
            Assert.AreEqual(0, p.Frame);
        }

        [Test]
        public void PlaybackLoopsWhenAsked()
        {
            var p = new Playback { Loop = true };
            p.Open(11, 1f);
            p.Advance(12f);
            Assert.AreEqual(2f, p.Time, 1e-4f);
            Assert.IsTrue(p.Playing);
        }

        // ---- the camera starts where the JS rig does

        [Test]
        public void CameraStartsWhereTheJsCameraStarts()
        {
            var rig = new OrbitRig();
            var camera = new GameObject("test camera").transform;
            try
            {
                rig.Place(camera);
                // render.js:156: orbit yaw -0.5, pitch 0.2, distance 5.2, target (0, 1.1, 0); placeCamera's position (three.js axes), z mirrored for Unity
                float x = Mathf.Cos(0.2f) * Mathf.Cos(-0.5f) * 5.2f, y = 1.1f + Mathf.Sin(0.2f) * 5.2f, z = Mathf.Cos(0.2f) * Mathf.Sin(-0.5f) * 5.2f;
                Assert.AreEqual(x, camera.position.x, 1e-4f);
                Assert.AreEqual(y, camera.position.y, 1e-4f);
                Assert.AreEqual(-z, camera.position.z, 1e-4f);
                Vector3 toTarget = (new Vector3(0, 1.1f, 0) - camera.position).normalized;
                Assert.Greater(Vector3.Dot(camera.forward, toTarget), 0.9999f, "looking at the target");
                Assert.AreEqual(40f, OrbitRig.FieldOfView);
            }
            finally { UnityEngine.Object.DestroyImmediate(camera.gameObject); }
        }

        [Test]
        public void CameraFollowsTheFightAndFramesACrowd()
        {
            var rig = new OrbitRig();
            rig.Update(1f / 60f, new Vector2(30, 10), 0f, snap: true);
            Assert.AreEqual(30f, rig.Target.x, 1e-4f);
            Assert.AreEqual(10f, rig.Target.z, 1e-4f);
            Assert.AreEqual(OrbitRig.StartDistance, rig.Distance, 1e-4f, "a duel keeps the JS 5.2 m");
            rig.Update(1f / 60f, Vector2.zero, 25f, snap: true);
            Assert.Greater(rig.Distance, 30f, "a battle is framed by its spread");
            rig.Follow = false;
            rig.Update(1f / 60f, new Vector2(500, 500), 100f, snap: true);
            Assert.AreEqual(0f, rig.Target.x, 1e-4f, "not following: the camera stays");
        }
    }
}
