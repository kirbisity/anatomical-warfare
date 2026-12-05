using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice G8, the places of the pilot fights (ring, field, Sarhu), against Tests/Golden/arena.json (unity/Tools~/golden/arena.mjs): the light table,
    /// the rig, the ring's pieces, the field's rail, the litter's spots, the hills, the sphere grids, all computed by the JS source's own text (or three's
    /// arithmetic written out), and the Unity side built from the recorded pilots. Counts and indices exact; positions within 1e-9.
    /// </summary>
    public class PlaceTests
    {
        [Serializable] private class Golden
        {
            public int hillSeed;
            public Pilot[] pilots;
            public RigG rig;
            public LightRow[] lights;
            public RingG ring;
            public SkyG sky;
            public Sph hemisphere, hillSphere;
            public FieldG field;
            public SarhuG sarhu;
        }

        [Serializable] private class Pilot { public string key, place; public int version, features; public double halfX, halfZ; public bool ring; }
        [Serializable] private class RigG { public int hemiSky, hemiGround; public double hemiIntensity; public KeyG key; public RimG rim; public SunG sun; }
        [Serializable] private class KeyG { public double[] position; public double distance, angle, penumbra, decay; }
        [Serializable] private class RimG { public int colour; public double intensity; public double[] position; }
        [Serializable] private class SunG { public int colour; public double[] position; }
        [Serializable] private class LightRow
        {
            public string place;
            public int background, key, rim;
            public double fogNear, fogFar, keyIntensity, sun, hemi, far, skyOpacity;
            public bool keyCasts;
        }
        [Serializable] private class RingG { public double half; public RingParts parts; }
        [Serializable] private class RingParts { public int[] kinds, colour; public string pos, size, radius, axis, metal; }
        [Serializable] private class SkyG { public double[] stopAt; public int[] stopColour; public double radius; public Sph dome; }
        [Serializable] private class Sph { public double radius, thetaLength; public int w, h; public string positions, uvs, indices; }
        [Serializable] private class Arena { public double halfX, halfZ; }
        [Serializable] private class Litter { public int seed, tufts, stones, grass, stone; public double[] half; public string tuftSpots, stoneSpots; }
        [Serializable] private class Hills { public string spots; }
        [Serializable] private class Rail { public string posts, sticks; }
        [Serializable] private class FieldG
        {
            public Arena arena;
            public double planeX, planeZ, trackX, trackZ;
            public string @base;
            public int strokes;
            public int[] repeat;
            public Litter litter;
            public Hills hills;
            public Rail rail;
        }
        [Serializable] private class Ridge { public double[] scale, p; public int colour; }
        [Serializable] private class SarhuG
        {
            public Arena arena;
            public double outX, outZ, planeX, planeZ;
            public string @base;
            public int[] speckle, repeat;
            public int strokes, hillColour, hillCount;
            public Litter litter;
            public Hills hills;
            public Ridge ridge;
        }

        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");
        private static readonly Golden G = JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Tests", "Golden", "arena.json")));
        private static readonly string[] Pilots = { "duel", "staff", "2v2", "mounted", "sarhu60" };

        private static double[] F64(string b64)
        {
            byte[] bytes = Convert.FromBase64String(b64);
            var values = new double[bytes.Length / 8];
            Buffer.BlockCopy(bytes, 0, values, 0, bytes.Length);
            return values;
        }

        private static int[] U32(string b64)
        {
            byte[] bytes = Convert.FromBase64String(b64);
            var values = new int[bytes.Length / 4];
            Buffer.BlockCopy(bytes, 0, values, 0, bytes.Length);
            return values;
        }

        private static void Near(double[] want, double[] got, double tolerance, string what)
        {
            Assert.AreEqual(want.Length, got.Length, what + " length");
            double worst = 0;
            for (int i = 0; i < want.Length; i++) worst = Math.Max(worst, Math.Abs(want[i] - got[i]));
            Assert.LessOrEqual(worst, tolerance, what + ": the worst difference");
        }

        private static int Hex(string css) => Convert.ToInt32(css.TrimStart('#'), 16);

        // ---- the pilots and their places

        [TestCaseSource(nameof(Pilots))]
        public void EachPilotIsFoughtWhereTheGoldenSays(string key)
        {
            Pilot want = Array.Find(G.pilots, p => p.key == key);
            ArenaInfo arena = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", key + ".bytes")).Arena;
            Assert.AreEqual(want.place, arena.Place);
            Assert.IsTrue(PlaceSpec.Drawn(arena.Place), key + " is drawn as the page draws it");
            Assert.AreEqual(0, arena.Features.Length, "a drawn place has no features recorded");
            Assert.AreEqual(want.halfX, arena.HalfX, 1e-6);
            Assert.AreEqual(want.halfZ, arena.HalfZ, 1e-6);
            Assert.AreEqual(want.ring, arena.Ring);
        }

        [Test]
        public void TheDuelLevelsAreInTheRing_TheMountedPairOnTheField_TheBattleAtSarhu()
        {
            string[] places = { "ring", "ring", "ring", "field", "sarhu" };
            for (int i = 0; i < Pilots.Length; i++) Assert.AreEqual(places[i], Array.Find(G.pilots, p => p.key == Pilots[i]).place, Pilots[i]);
        }

        // ---- the light

        [Test]
        public void EachPlacesLightIsTheSourcesRowAsLightPlaceAndApplyWeatherSetIt()
        {
            foreach (LightRow want in G.lights)
            {
                PlaceLight got = PlaceSpec.LightOf(want.place);
                Assert.AreEqual(want.background, got.Background, want.place);
                Assert.AreEqual(want.key, got.Key, want.place);
                Assert.AreEqual(want.rim, got.Rim, want.place);
                Assert.AreEqual(want.fogNear, got.FogNear, want.place);
                Assert.AreEqual(want.fogFar, got.FogFar, want.place);
                Assert.AreEqual(want.keyIntensity, got.KeyIntensity, want.place);
                Assert.AreEqual(want.sun, got.Sun, want.place + " sun");
                Assert.AreEqual(want.hemi, got.Hemi, want.place);
                Assert.AreEqual(want.far, got.Far, want.place);
                Assert.AreEqual(want.skyOpacity, got.SkyOpacity, want.place);
                Assert.AreEqual(want.keyCasts, got.KeyCasts, want.place);
            }
            Assert.AreEqual(3, G.lights.Length);
        }

        [Test]
        public void TheLightRigIsCreateScenes()
        {
            Assert.AreEqual(G.rig.hemiSky, PlaceRig.HemiSky);
            Assert.AreEqual(G.rig.hemiGround, PlaceRig.HemiGround);
            Assert.AreEqual(G.rig.hemiIntensity, PlaceRig.HemiIntensity);
            CollectionAssert.AreEqual(G.rig.key.position, PlaceRig.KeyPosition);
            Assert.AreEqual(G.rig.key.distance, PlaceRig.KeyDistance);
            Assert.AreEqual(G.rig.key.angle, PlaceRig.KeyAngle);
            Assert.AreEqual(G.rig.key.penumbra, PlaceRig.KeyPenumbra);
            Assert.AreEqual(G.rig.key.decay, PlaceRig.KeyDecay);
            Assert.AreEqual(G.rig.rim.colour, PlaceRig.RimColour);
            Assert.AreEqual(G.rig.rim.intensity, PlaceRig.RimIntensity);
            CollectionAssert.AreEqual(G.rig.rim.position, PlaceRig.RimPosition);
            Assert.AreEqual(G.rig.sun.colour, PlaceRig.SunColour);
            CollectionAssert.AreEqual(G.rig.sun.position, PlaceRig.SunPosition);
        }

        // ---- the ring

        [Test]
        public void TheRingsPiecesAreBuildRings()
        {
            RingPart[] got = PlaceGeometry.RingParts(PlaceSpec.RingHalf, 0xc8262c, 0x2457c5);
            RingParts want = G.ring.parts;
            Assert.AreEqual(want.kinds.Length, got.Length);
            Assert.AreEqual(24, got.Length, "the canvas, the logo, the skirt, the floor, four posts and pads, twelve ropes");
            double[] pos = F64(want.pos), size = F64(want.size), radius = F64(want.radius), axis = F64(want.axis), metal = F64(want.metal);
            for (int i = 0; i < got.Length; i++)
            {
                RingPart p = got[i];
                Assert.AreEqual(want.kinds[i], p.Kind, "kind " + i);
                Assert.AreEqual(want.colour[i], p.Colour, "colour " + i);
                Near(new[] { pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2], size[i * 3], size[i * 3 + 1], size[i * 3 + 2], radius[i], axis[i * 3], axis[i * 3 + 1], axis[i * 3 + 2], metal[i] },
                     new[] { p.Px, p.Py, p.Pz, p.Sx, p.Sy, p.Sz, p.Radius, p.Ax, p.Ay, p.Az, p.Metal }, 1e-12, "part " + i);
            }
            Assert.AreEqual(G.ring.half, PlaceSpec.RingHalf + 0.2, 1e-12);
        }

        [Test]
        public void TheRopesRunBetweenTheCornerPosts()
        {
            // each rope's axis is along its side (a line, either way round): the golden's Euler arithmetic against the corners it should join
            RingPart[] parts = PlaceGeometry.RingParts(PlaceSpec.RingHalf, 0xc8262c, 0x2457c5);
            double half = PlaceSpec.RingHalf + 0.2;
            int ropes = 0;
            foreach (RingPart p in parts)
            {
                if (p.Kind != 1 || p.Radius > 0.05) continue;
                ropes++;
                Assert.AreEqual(2 * half, p.Sy, 1e-12, "a rope is a side long");
                Assert.AreEqual(0, p.Ay, 1e-12, "and lies flat");
                bool alongX = Math.Abs(p.Ax) > 0.5;
                Assert.AreEqual(half, Math.Abs(alongX ? p.Pz : p.Px), 1e-12, "on its side's line");
                Assert.AreEqual(0, alongX ? p.Px : p.Pz, 1e-12, "at the side's middle");
            }
            Assert.AreEqual(12, ropes);
        }

        // ---- the sky and the spheres

        [Test]
        public void TheSkysGradientAndBallAreDaySkys()
        {
            CollectionAssert.AreEqual(G.sky.stopAt, PlaceTextures.SkyStopAt);
            CollectionAssert.AreEqual(G.sky.stopColour, PlaceTextures.SkyStopColour);
            Assert.AreEqual(G.sky.radius, PlaceTextures.SkyRadius);
            CheckSphere(G.sky.dome, Math.PI * 2, Math.PI);
        }

        [Test]
        public void TheHillsAndRidgeAreThreesHemispheres()
        {
            CheckSphere(G.hemisphere, Math.PI * 2, Math.PI / 2);
            CheckSphere(G.hillSphere, Math.PI * 2, Math.PI / 2);
        }

        private static void CheckSphere(Sph want, double phiLength, double thetaLength)
        {
            PlaceGeometry.Sphere(want.radius, want.w, want.h, 0, phiLength, 0, thetaLength, out double[] p, out double[] uv, out int[] idx);
            Near(F64(want.positions), p, 1e-12, "sphere positions");
            Near(F64(want.uvs), uv, 1e-12, "sphere uvs");
            CollectionAssert.AreEqual(U32(want.indices), idx, "sphere indices");
        }

        // ---- the field

        [Test]
        public void TheFieldIsBuildFieldOnTheMountedPairsFloor()
        {
            FieldG f = G.field;
            PlaceSpec s = PlaceSpec.Of("field", f.arena.halfX, f.arena.halfZ);
            Assert.AreEqual(f.planeX, s.PlaneX);
            Assert.AreEqual(f.planeZ, s.PlaneZ);
            Assert.AreEqual(f.trackX, s.TrackX);
            Assert.AreEqual(f.trackZ, s.TrackZ);
            Assert.AreEqual(Hex(f.@base), s.GroundBase);
            Assert.AreEqual(f.strokes, s.Strokes);
            Assert.AreEqual(f.repeat[0], s.Repeat);
            CheckLitter(f.litter, s);
            Near(F64(f.hills.spots), s.Hills, 1e-12, "the field's hills");
            Assert.AreEqual(12, s.Hills.Length / 5);
        }

        [Test]
        public void TheRailIsRuralFieldRailsLayoutWithItsOwnRandomsInOrder()
        {
            PlaceGeometry.Rail(G.field.arena.halfX, G.field.arena.halfZ, out RailPost[] posts, out RailStick[] sticks);
            double[] wantPosts = F64(G.field.rail.posts), wantSticks = F64(G.field.rail.sticks);
            Assert.AreEqual(wantPosts.Length / 6, posts.Length, "posts");
            Assert.AreEqual(wantSticks.Length / 8, sticks.Length, "sticks");
            Assert.AreEqual(64, posts.Length);
            Assert.AreEqual(256, sticks.Length);
            var gotPosts = new double[posts.Length * 6];
            for (int i = 0; i < posts.Length; i++) { gotPosts[i * 6] = posts[i].X; gotPosts[i * 6 + 1] = posts[i].Z; gotPosts[i * 6 + 2] = posts[i].Yaw; gotPosts[i * 6 + 3] = posts[i].TiltX; gotPosts[i * 6 + 4] = posts[i].TiltZ; gotPosts[i * 6 + 5] = posts[i].Grey; }
            Near(wantPosts, gotPosts, 1e-12, "posts");
            var gotSticks = new double[sticks.Length * 8];
            for (int i = 0; i < sticks.Length; i++)
            {
                RailStick s = sticks[i];
                double[] row = { s.Ax, s.Ay, s.Az, s.Bx, s.By, s.Bz, s.Roll, s.Grey };
                Array.Copy(row, 0, gotSticks, i * 8, 8);
            }
            Near(wantSticks, gotSticks, 1e-12, "sticks");
        }

        // ---- Sarhu

        [Test]
        public void SarhuIsBuildOpenPlainOnTheBattlesFloor()
        {
            SarhuG g = G.sarhu;
            PlaceSpec s = PlaceSpec.Of("sarhu", g.arena.halfX, g.arena.halfZ);
            Assert.AreEqual(g.planeX, s.PlaneX);
            Assert.AreEqual(g.planeZ, s.PlaneZ);
            Assert.AreEqual(Hex(g.@base), s.GroundBase);
            CollectionAssert.AreEqual(g.speckle, s.Speckle);
            Assert.AreEqual(g.strokes, s.Strokes);
            Assert.AreEqual(g.repeat[0], s.Repeat);
            Assert.AreEqual(g.hillColour, s.HillColour);
            Assert.AreEqual(g.hillCount, s.Hills.Length / 5);
            Near(F64(g.hills.spots), s.Hills, 1e-12, "Sarhu's hills");
            CheckLitter(g.litter, s);
            Assert.IsTrue(s.HasRidge);
            Near(new[] { g.ridge.scale[0], g.ridge.scale[1], g.ridge.scale[2], g.ridge.p[0], g.ridge.p[1], g.ridge.p[2] }, new[] { s.RidgeSx, s.RidgeSy, s.RidgeSz, s.RidgePx, s.RidgePy, s.RidgePz }, 1e-12, "ridge");
            Assert.AreEqual(g.ridge.colour, s.RidgeColour);
            Assert.AreEqual(4.25, g.outX, "the battle's floor is 4.25 m wider than the place's own");
        }

        private static void CheckLitter(Litter want, PlaceSpec s)
        {
            Assert.AreEqual(want.seed, (int)s.LitterSeed);
            Assert.AreEqual(want.tufts, s.Tufts);
            Assert.AreEqual(want.stones, s.Stones);
            Assert.AreEqual(want.grass, s.TuftColour);
            Assert.AreEqual(want.stone, s.StoneColour);
            Near(want.half, new[] { s.LitterHalfX, s.LitterHalfZ }, 1e-12, "litter half");
            PlaceGeometry.Litter(s, out double[] tufts, out double[] stones);
            Near(F64(want.tuftSpots), tufts, 0, "tuft spots (the generator is integer arithmetic: exact)");
            Near(F64(want.stoneSpots), stones, 0, "stone spots");
            for (int i = 0; i < tufts.Length; i += 4) Assert.IsFalse(Math.Abs(tufts[i]) < s.HalfX + 1 && Math.Abs(tufts[i + 1]) < s.HalfZ + 1, "no tuft on the fighting floor");
        }

        // ---- the Unity side, built from the recorded pilots

        [TestCaseSource(nameof(Pilots))]
        public void EachPilotsPlaceBuildsLightsAndLeavesNothingBehind(string key)
        {
            var root = new GameObject("test viewer");
            var instanced = new Material(Shader.Find(BattleViewer.InstancedShader));
            var cameraObject = new GameObject("test camera");
            var camera = cameraObject.AddComponent<Camera>();
            try
            {
                var arena = new ArenaView(root.transform, instanced);
                ArenaInfo info = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", key + ".bytes")).Arena;
                arena.Build(info);
                Assert.IsNotNull(arena.Place, key);
                Assert.Greater(arena.Features, 3);
                Assert.IsTrue(arena.ApplyLight(camera));
                PlaceLight light = arena.Place.Light;
                Assert.IsTrue(RenderSettings.fog);
                Assert.AreEqual((float)light.FogNear, RenderSettings.fogStartDistance);
                Assert.AreEqual((float)light.FogFar, RenderSettings.fogEndDistance);
                Assert.AreEqual(light.Background >> 16, Mathf.RoundToInt(camera.backgroundColor.r * 255f));
                int features = arena.Features;
                int meshes = Resources.FindObjectsOfTypeAll<Mesh>().Length, textures = Resources.FindObjectsOfTypeAll<Texture2D>().Length, materials = Resources.FindObjectsOfTypeAll<Material>().Length;
                for (int k = 0; k < 3; k++)
                {
                    arena.Build(info);
                    Assert.AreEqual(features, arena.Features, "the same place, the same pieces");
                }
                Assert.AreEqual(meshes, Resources.FindObjectsOfTypeAll<Mesh>().Length, "the place opened again leaves no meshes behind");
                Assert.AreEqual(textures, Resources.FindObjectsOfTypeAll<Texture2D>().Length, "or textures");
                Assert.AreEqual(materials, Resources.FindObjectsOfTypeAll<Material>().Length, "or materials");
                foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>()) Assert.Greater(filter.sharedMesh.vertexCount, 3, filter.name);
                arena.Follow(new Vector3(3, 4, 5));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(cameraObject);
                UnityEngine.Object.DestroyImmediate(instanced);
            }
        }

        [Test]
        public void TheRingHasNoSkyAndTheFieldAndSarhuHaveOne()
        {
            var root = new GameObject("test viewer");
            var instanced = new Material(Shader.Find(BattleViewer.InstancedShader));
            try
            {
                var arena = new ArenaView(root.transform, instanced);
                arena.Build(RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "duel.bytes")).Arena);
                Assert.IsNull(root.transform.Find("Place/Sky"));
                arena.Build(RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "mounted.bytes")).Arena);
                Assert.IsNotNull(root.transform.Find("Place/Sky"));
                arena.Build(RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "sarhu60.bytes")).Arena);
                Assert.IsNotNull(root.transform.Find("Place/Sky"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(instanced);
            }
        }

        [Test]
        public void AnOlderReplayStillDrawsFromItsFeatures()
        {
            var root = new GameObject("test viewer");
            var instanced = new Material(Shader.Find(BattleViewer.InstancedShader));
            var cameraObject = new GameObject("test camera");
            var camera = cameraObject.AddComponent<Camera>();
            try
            {
                var arena = new ArenaView(root.transform, instanced);
                var old = new ArenaInfo { HalfX = 10, HalfZ = 10, Ground = new Color32(100, 100, 100, 255), Sky = new Color32(0, 0, 0, 255), Features = Array.Empty<ArenaFeature>(), Place = "" };
                arena.Build(old);
                Assert.IsNull(arena.Place);
                Assert.IsFalse(arena.ApplyLight(camera), "no place: the light is G1's");
                Assert.IsFalse(RenderSettings.fog);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(cameraObject);
                UnityEngine.Object.DestroyImmediate(instanced);
            }
        }
    }
}
