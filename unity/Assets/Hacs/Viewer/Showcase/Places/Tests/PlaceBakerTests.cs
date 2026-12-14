using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Viewer.Showcase.Places.Editor;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    /// <summary>
    /// P-BAKE (PARITY D57, BAKED-PLACE.md): the editor's place baker against the sim's reader.
    /// <list type="bullet">
    /// <item>The proof scenes (PlaceBakeScenes: the field's lie, Sarhu's mud, Pyongyang's 931 boxes), opened from their committed files and baked, are the committed
    /// pack files byte for byte, which the hub's BakedPlaceTests prove are the hand-built floors of the levels' world 0 (same Arena by value, same worldHash for 60
    /// steps); every floor read back is that file's floor by value (SameFloor), and the town's is also the hand-built town terrain (PyongyangTown.TownTerrain).</item>
    /// <item>Unity's three slips (BAKED-PLACE.md section 8) and the viewer's turned-over z: GetHeights [z, x], a Terrain's corner, a box's world centre and lossyScale,
    /// a yaw from an Euler y; a large Terrain in chunk files; a non-box collider refused; a moved box baked from its box.</item>
    /// </list>
    /// </summary>
    public sealed class PlaceBakerTests
    {
        private static readonly object[] Proof = { "field", "sarhu", "pyongyangtown" };

        private static readonly List<GameObject> Made = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in Made) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            Made.Clear();
        }

        private static GameObject Go(string name, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            else Made.Add(go);
            return go;
        }

        private static GameObject Root(string place, double halfX = 10, double halfZ = 6)
        {
            GameObject root = Go("Place " + place);
            root.AddComponent<BakePlace>().Place = place;
            var f = Go("Floor", root.transform).AddComponent<BakeFloor>();
            f.HalfX = halfX;
            f.HalfZ = halfZ;
            return root;
        }

        private static Arena Floor(BakedPlace place, string floor) => place.ArenaOf(floor, CSharpSim.Data.T.Config);

        [TestCaseSource(nameof(Proof))]
        public void TheProofSceneBakesToTheCommittedFile(string key)
        {
            var scene = EditorSceneManager.OpenScene(PlaceBakeScenes.ScenePath(key), OpenSceneMode.Single);
            var report = new PlaceBaker.Report();
            BakedPlace baked = PlaceBaker.Bake(PlaceBaker.FindRoot(scene), new PlaceBaker.Options(), report);
            DataFolder pack = DataFolder.Content();
            string path = BakedPlace.PathOf(key);
            Assert.That(baked.Text(), Is.EqualTo(pack.Read(path).Replace("\r\n", "\n")), path + ": the scene's bake is the committed file byte for byte");
            Assert.That(baked.ChunkTexts().Count, Is.EqualTo(0));

            var folder = DataFolder.OfTexts(new OrderedMap<string, string>());
            PlaceBaker.Write(baked, folder);
            BakedPlace read = BakedPlace.Read(folder, key);
            BakedPlace committed = BakedPlace.Read(pack, key);
            foreach (KeyValuePair<string, BakedFloor> floor in committed.Floors)
                Assert.That(BakedPlaceExport.SameFloor(Floor(committed, floor.Key), Floor(read, floor.Key)), Is.Null, key + " floor " + floor.Key + " by value");
            if (key == "pyongyangtown")
            {
                Assert.That(report.Solids, Is.EqualTo(931));
                Assert.That(report.Sourced, Is.EqualTo(931), "every box stands within float rounding of its source numbers");
                var town = new PyongyangTown(PyongyangTables.Load());
                var hand = new Arena { HalfX = 26, HalfZ = 15, Terrain = town.TownTerrain(CSharpSim.Data.T.Config) };
                Assert.That(BakedPlaceExport.SameFloor(hand, Floor(read, "main")), Is.Null, "the hand-built town floor by value");
            }
            TestContext.Progress.WriteLine("[place bake] " + report);
        }

        private static IEnumerable<string> Duels() => PlaceBakeScenes.DuelKeys;

        /// <summary>
        /// A place's duel floor (PLACE_ARENAS laid on its lie): its scene, stood from the hand-built floor and committed, bakes to the
        /// committed pack file byte for byte, and the floor read back from that file is the hand-built one by value (every number by its bits).
        /// </summary>
        [TestCaseSource(nameof(Duels))]
        public void ADuelPlaceBakesToItsHandBuiltFloor(string place)
        {
            var scene = EditorSceneManager.OpenScene(PlaceBakeScenes.ScenePath(place), OpenSceneMode.Single);
            var report = new PlaceBaker.Report();
            BakedPlace baked = PlaceBaker.Bake(PlaceBaker.FindRoot(scene), new PlaceBaker.Options(), report);
            DataFolder pack = DataFolder.Content();
            string key = BakedPlace.KeyOf(place);
            Assert.That(pack.Has(BakedPlace.PathOf(key)), Is.True, BakedPlace.PathOf(key) + " is committed (PlaceBaker.BakeFromArgs writes it)");
            Assert.That(baked.Text(), Is.EqualTo(pack.Read(BakedPlace.PathOf(key)).Replace("\r\n", "\n")), "the scene's bake is the committed file byte for byte");
            BakedPlace read = BakedPlace.Read(pack, key);
            Arena hand = PlaceBakeScenes.HandBuilt(place);
            Assert.That(BakedPlaceExport.SameFloor(hand, Floor(read, read.DefaultFloor)), Is.Null, place + ": the committed file's floor is the hand-built duel floor by value");
            Assert.That(BakedPlaceExport.SameFloor(hand, Floor(baked, baked.DefaultFloor)), Is.Null, place + ": the scene's bake, by value");
            // (each level fought here: its floor, by value, the level's own at its fought size)
            foreach (var f in PlaceBakeScenes.FloorsOf(place))
            {
                if (f.Level == null) continue;
                Assert.That(read.Floors.ContainsKey(f.Floor), Is.True, place + " offers the floor " + f.Floor + " (" + f.Level + ")");
                Assert.That(BakedPlaceExport.SameFloor(f.Arena, Floor(read, f.Floor)), Is.Null, place + " floor " + f.Floor + ": " + f.Level + "'s hand-built floor by value");
            }
            TestContext.Progress.WriteLine("[place bake] " + report);
        }

        private static readonly string[] HubWired = { "thirty", "pyongyang", "byeokjegwan" };

        private static IEnumerable<string> Wired()
        {
            foreach (string level in BakedFloors.Load().Levels()) if (Array.IndexOf(HubWired, level) < 0) yield return level;
        }

        /// <summary>Every level the bake scenes' places offer a floor for is named in tables/bakedfloors.json, at that place and floor.</summary>
        [Test]
        public void EveryLevelFoughtAtABakedDuelPlaceIsWired()
        {
            BakedFloors floors = BakedFloors.Load();
            foreach (var w in PlaceBakeScenes.Wiring())
            {
                Assert.That(floors.Has(w.Level), Is.True, w.Level + " is named in " + BakedFloors.File);
                Assert.That(floors.PlaceOf(w.Level).Place, Is.EqualTo(w.Place), w.Level);
                Assert.That(floors.FloorOf(w.Level), Is.EqualTo(w.Floor), w.Level);
            }
            // (a level held unwired: baked, not named)
            foreach (string place in PlaceBakeScenes.DuelKeys)
                foreach (var f in PlaceBakeScenes.FloorsOf(place))
                    if (f.Level != null && Array.IndexOf(PlaceBakeScenes.Unwired, f.Level) >= 0) Assert.That(floors.Has(f.Level), Is.False, f.Level + " is held unwired (PlaceBakeScenes.Unwired)");
        }

        /// <summary>One man list of a level, made afresh (seed 1): its cast's sides, or a duel's fighters.</summary>
        private static List<WorldEntry> Men(ScenarioLevel level)
        {
            var entries = new List<WorldEntry>();
            if (level.Cast != null)
            {
                CastSides sides = level.Cast(Rng.Seeded(1));
                foreach (string corner in sides.Corners)
                    foreach (var man in sides[corner]) entries.Add(new WorldEntry { Inputs = man, Corner = corner });
            }
            else
                foreach (var f in PlaceBakeScenes.Levels.ScenarioFighters(level)) entries.Add(new WorldEntry { Inputs = f.Inputs, Corner = f.Corner });
            return entries;
        }

        private const int WiredSteps = 10;

        private static List<string> Hashes(Hacs.Sim.Engine.World world)
        {
            var ai = CSharpSim.Data.Ai;
            var none = new OrderedSet<double>();
            var hashes = new List<string> { Hacs.Game.WorldHash.Of(world) };
            for (int k = 1; k <= WiredSteps; k++)
            {
                Hacs.Game.SimStep.ThinkAll(ai, world, 1.0 / 60, none);
                Stepping.Step(world, 1.0 / 60);
                hashes.Add(Hacs.Game.WorldHash.Of(world));
            }
            return hashes;
        }

        /// <summary>
        /// A level wired to a bake scene's floor (BAKED-PLACE.md section 11): the floor is the level's fought size; the game's seam (Scenarios with the pack's
        /// BakedFloors) answers the baked floor's own object; it is the hand-built floor by value; and the level's men on it have the hand-built world's worldHash at
        /// world 0 and after each of ten think-then-step steps. (The three proof levels are the hub's BakedWiringTests'.)
        /// </summary>
        [TestCaseSource(nameof(Wired))]
        public void AWiredLevelFightsAsOnItsHandBuiltFloor(string level)
        {
            BakedFloors floors = BakedFloors.Load();
            BakedPlace place = floors.PlaceOf(level);
            ScenarioLevel l = PlaceBakeScenes.Levels.BattleOf(level);
            Assert.That(place.Place, Is.EqualTo(l.Scene), level + " is fought at the place it is wired to");
            var t = CSharpSim.Data.T;
            Arena floor = place.ArenaOf(floors.FloorOf(level), t.Config);
            (double halfX, double halfZ) = PlaceBakeScenes.Levels.FoughtSize(level);
            Assert.That(new[] { floor.HalfX, floor.HalfZ }, Is.EqualTo(new[] { halfX, halfZ }), level + ": the floor is the fought size");
            var game = new Scenarios(t, new CastMakers(t, CastTables.Load()), ScenariosTables.Load(), new ArmyThemes(t, ArmyThemesTables.Load()), floors);
            Arena wired = game.ArenaOf(game.BattleOf(level));
            Arena own = PlaceBakeScenes.Levels.ArenaOf(l);
            string laid = PlaceBakeScenes.LaidOver(own.Works);
            // (a level with works of its own has them laid over the baked floor: another object, the floor's data with the level's works)
            if (laid == null) Assert.That(wired, Is.SameAs(floor), level + ": the game's floor is the baked place's, one object");
            Arena hand = PlaceBakeScenes.LevelFloor(level);
            Assert.That(BakedPlaceExport.SameFloor(hand, floor), Is.Null, level + ": the baked floor is the hand-built one by value");
            Assert.That(BakedPlaceExport.SameFloor(hand, wired), Is.Null, level + ": the game's floor is the hand-built one by value");

            var content = WorldContent.Load(t);
            var handWorld = global::Hacs.Sim.Engine.Sim.CreateWorld(t, Men(l), content.Given(new WorldOptions { Seed = 1, Arena = own, Place = l.Scene }));
            var bakedWorld = global::Hacs.Sim.Engine.Sim.CreateWorld(t, Men(l), content.Given(new WorldOptions { Seed = 1, Arena = wired, Place = l.Scene }));
            Assert.That(BakedPlaceExport.SameFloor(handWorld.Arena, bakedWorld.Arena), Is.Null, level + ": the worlds' floors by value");
            List<string> want = Hashes(handWorld), got = Hashes(bakedWorld);
            TestContext.Progress.WriteLine("[place bake] wired " + level + " (" + place.Place + " floor " + floors.FloorOf(level) + ", " + handWorld.Fighters.Count + " men" + (laid == null ? "" : ", its own " + laid) + "): world 0 " + got[0] + ", step " + WiredSteps + " " + got[WiredSteps]);
            for (int k = 0; k <= WiredSteps; k++) Assert.That(got[k], Is.EqualTo(want[k]), level + ": worldHash after step " + k + " (0: world 0)");
        }

        /// <summary>Where the viewer has the place's land (Land/LandPlaces), its own lie (golden to the source) is the sim's hand-built ground to the bit.</summary>
        [TestCaseSource(nameof(Duels))]
        public void TheViewersLieIsTheSimsGround(string place)
        {
            Hacs.Viewer.Land.LandPlace land = Hacs.Viewer.Land.LandPlaces.Find(place);
            Arena hand = PlaceBakeScenes.HandBuilt(place);
            if (land == null || hand.Works?.Ground == null) Assert.Ignore(place + ": no viewer lie to check against");
            Hacs.Viewer.Land.LieField lie = Hacs.Viewer.Land.EnvLie.Of(land, Hacs.Viewer.Land.LieArena.Of(hand.HalfX, hand.HalfZ, hand.Ring == true));
            Ground g = hand.Works.Ground[0];
            Assert.That(new[] { lie.AtX, lie.AtZ }, Is.EqualTo(g.At));
            Assert.That(lie.Size, Is.EqualTo(g.Size));
            Assert.That(lie.Cells, Is.EqualTo(g.Cells));
            Assert.That(lie.Heights, Is.EqualTo(g.Heights));
            Assert.That(lie.Base, Is.EqualTo(g.Base));
        }

        [Test]
        public void TheTownFromItsBoxesAloneIsWithinFloatRounding()
        {
            var scene = EditorSceneManager.OpenScene(PlaceBakeScenes.ScenePath("pyongyangtown"), OpenSceneMode.Single);
            BakedPlace boxes = PlaceBaker.Bake(PlaceBaker.FindRoot(scene), new PlaceBaker.Options { KeepSource = false });
            BakedPlace committed = BakedPlace.Read(DataFolder.Content(), "pyongyangtown");
            Assert.That(boxes.Solids.Count, Is.EqualTo(committed.Solids.Count));
            double worst = 0, worstYaw = 0;
            for (int i = 0; i < boxes.Solids.Count; i++)
            {
                var a = boxes.Solids[i];
                var b = committed.Solids[i];
                Assert.That(a.Kind, Is.EqualTo(b.Kind), "solid " + i);
                var pairs = new List<(double, double)> { (a.At[0], b.At[0]), (a.At[1], b.At[1]), (a.Size[0], b.Size[0]), (a.Size[1], b.Size[1]) };
                if (b.Bottom != null) pairs.Add((a.Bottom.Value, b.Bottom.Value));
                if (b.Top != null) pairs.Add((a.Top.Value, b.Top.Value));
                foreach ((double got, double want) in pairs)
                {
                    worst = Math.Max(worst, Math.Abs(got - want));
                    Assert.That(PlaceBaker.WithinRounding(got, want), Is.True, "solid " + i + ": " + got + " from its box, " + want + " its source");
                }
                worstYaw = Math.Max(worstYaw, Math.Abs(Math.IEEERemainder(a.Yaw.Value - (b.Yaw ?? 0), 2 * Math.PI)));
            }
            TestContext.Progress.WriteLine("[place bake] the town from its boxes alone: worst " + worst + " m, " + worstYaw + " rad from the source");
            Assert.That(worst, Is.LessThan(1e-3));
            Assert.That(worstYaw, Is.LessThan(PlaceBaker.YawTolerance));
        }

        [Test]
        public void TheSameSceneBakesToTheSameBytes()
        {
            var scene = EditorSceneManager.OpenScene(PlaceBakeScenes.ScenePath("field"), OpenSceneMode.Single);
            GameObject root = PlaceBaker.FindRoot(scene);
            Assert.That(PlaceBaker.Bake(root).Text(), Is.EqualTo(PlaceBaker.Bake(root).Text()));
        }

        [Test]
        public void ATerrainIsReadZThenXFromItsCornerWithZTurnedOver()
        {
            GameObject root = Root("baketerrain");
            root.transform.position = new Vector3(100, 2, 50); // (the place's frame is the root's)
            var data = new TerrainData { heightmapResolution = 33 };
            data.size = new Vector3(32, 10, 64);
            var h = new float[33, 33];
            for (int z = 0; z < 33; z++)
                for (int x = 0; x < 33; x++) h[z, x] = (x + 40 * z) / 2000f;
            data.SetHeights(0, 0, h);
            GameObject tgo = UnityEngine.Terrain.CreateTerrainGameObject(data);
            tgo.transform.SetParent(root.transform, false);
            tgo.transform.position = new Vector3(105, 3, 30); // the corner: min x, min z
            float[,] back = data.GetHeights(0, 0, 33, 33);

            BakedPlace place = PlaceBaker.Bake(root);
            BakedField f = place.Ground[0];
            Assert.That(f.Cells, Is.EqualTo(new double[] { 32, 32 }));
            Assert.That(f.Size, Is.EqualTo(new double[] { 32, 64 }));
            // the middle: x 105 - 100 + 16 = 21; the scene's z 30 - 50 + 32 = 12, the sim's -12
            Assert.That(f.At, Is.EqualTo(new double[] { 21, -12 }));
            for (int j = 0; j <= 32; j += 8)
                for (int i = 0; i <= 32; i += 4)
                {
                    // corner (i, j) lies at the sim's z = -12 - 32 + 2 j, the scene's z = 12 + 32 - 2 j above the root: heightmap row 32 - j
                    double want = back[32 - j, i] * 10.0 + (3.0 - 2.0);
                    Assert.That(f.Heights[i + j * 33], Is.EqualTo(want), "corner (" + i + ", " + j + ")");
                }
            Assert.That(f.Heights[1], Is.Not.EqualTo(f.Heights[33]), "[z, x] is not [x, z]");
            UnityEngine.Object.DestroyImmediate(data);
        }

        [Test]
        public void ALargeTerrainIsWrittenInChunksTheReaderReadsBack()
        {
            GameObject root = Root("bakechunks");
            var data = new TerrainData { heightmapResolution = 65 };
            data.size = new Vector3(64, 5, 64);
            var h = new float[65, 65];
            for (int z = 0; z < 65; z++)
                for (int x = 0; x < 65; x++) h[z, x] = (float)(0.5 + 0.4 * Math.Sin(x * 0.3) * Math.Cos(z * 0.2));
            data.SetHeights(0, 0, h);
            UnityEngine.Terrain.CreateTerrainGameObject(data).transform.SetParent(root.transform, false);
            var options = new PlaceBaker.Options { ChunkPast = 1000, ChunkCells = 16 };
            BakedPlace place = PlaceBaker.Bake(root, options);
            var folder = DataFolder.OfTexts(new OrderedMap<string, string>());
            PlaceBaker.Write(place, folder);
            Assert.That(place.ChunkTexts().Count, Is.EqualTo(16));
            Assert.That(folder.Read("places/bakechunks.json"), Does.Contain("\"chunks\": [16, 16]").And.Not.Contain("\"heights\""));
            BakedPlace back = BakedPlace.Read(folder, "bakechunks");
            Assert.That(back.Ground[0].Heights, Is.EqualTo(place.Ground[0].Heights));
            Assert.That(BakedPlaceExport.SameFloor(Floor(place, "main"), Floor(back, "main")), Is.Null);
            UnityEngine.Object.DestroyImmediate(data);
        }

        [Test]
        public void WritingToADiskFolderRemovesChunksAnEarlierBakeNoLongerHas()
        {
            GameObject root = Root("bakedisk");
            var data = new TerrainData { heightmapResolution = 65 };
            data.size = new Vector3(64, 5, 64);
            UnityEngine.Terrain.CreateTerrainGameObject(data).transform.SetParent(root.transform, false);
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "hacs-place-bake-" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(dir);
            try
            {
                DataFolder folder = DataFolder.At(dir);
                List<string> small = PlaceBaker.Write(PlaceBaker.Bake(root, new PlaceBaker.Options { ChunkPast = 1000, ChunkCells = 16 }), folder);
                Assert.That(small.Count, Is.EqualTo(17));
                List<string> large = PlaceBaker.Write(PlaceBaker.Bake(root, new PlaceBaker.Options { ChunkPast = 1000, ChunkCells = 32 }), folder);
                Assert.That(large.Count, Is.EqualTo(5));
                Assert.That(System.IO.Directory.GetFiles(System.IO.Path.Combine(dir, "places", "bakedisk"), "*.json").Length, Is.EqualTo(4), "the 16-cell chunks are gone");
                Assert.That(BakedPlace.Read(folder, "bakedisk").Ground[0].Chunks, Is.EqualTo(new[] { 32, 32 }));
            }
            finally
            {
                System.IO.Directory.Delete(dir, true);
                UnityEngine.Object.DestroyImmediate(data);
            }
        }

        [Test]
        public void ABoxIsItsWorldCentreAndLossyScaleAndItsTurnIsMinusItsEulerY()
        {
            GameObject root = Root("bakebox");
            GameObject parent = Go("Scaled", root.transform);
            parent.transform.localPosition = new Vector3(1, 0, 2);
            parent.transform.localScale = new Vector3(2, 1, 3);
            GameObject wall = Go("Wall", parent.transform);
            wall.transform.localRotation = Quaternion.Euler(0, 30, 0);
            var box = wall.AddComponent<BoxCollider>();
            box.center = new Vector3(0, 1, 0);
            box.size = new Vector3(2, 2, 1);
            // a slab beside it, its kind and style from its marker
            GameObject slab = Go("Slab", root.transform);
            slab.transform.localPosition = new Vector3(-3, 0.25f, -4);
            slab.AddComponent<BoxCollider>().size = new Vector3(4, 0.5f, 2);
            var m = slab.AddComponent<BakeSolid>();
            m.Kind = BakeSolidKind.Slab;
            m.Style = "boards";

            BakedPlace place = PlaceBaker.Bake(root);
            Assert.That(place.Solids.Count, Is.EqualTo(2));
            var w = place.Solids[0];
            Assert.That(w.Kind, Is.EqualTo("wall"));
            // (the parent's non-uniform scale under a turned child shears the box; the baker takes size x lossyScale, Unity's own approximation)
            Vector3 lossy = wall.transform.lossyScale, centre = wall.transform.TransformPoint(box.center);
            Assert.That(w.At[0], Is.EqualTo((double)centre.x).Within(1e-9));
            Assert.That(w.At[1], Is.EqualTo(-(double)centre.z).Within(1e-9));
            Assert.That(w.Size[0], Is.EqualTo(2.0 * lossy.x).Within(1e-6));
            Assert.That(w.Size[1], Is.EqualTo(1.0 * lossy.z).Within(1e-6));
            Assert.That(w.Bottom.Value, Is.EqualTo(centre.y - lossy.y).Within(1e-6));
            Assert.That(w.Top.Value, Is.EqualTo(centre.y + lossy.y).Within(1e-6));
            Assert.That(w.Yaw.Value, Is.EqualTo(-Math.PI / 6).Within(1e-6), "an Euler y of 30 degrees in the viewer's turned-over frame is a yaw of -30 degrees");
            var s = place.Solids[1];
            Assert.That(s.Kind, Is.EqualTo("slab"));
            Assert.That(s.At, Is.EqualTo(new double[] { -3, 4 }));
            Assert.That(s.Size, Is.EqualTo(new double[] { 4, 2 }));
            Assert.That(s.Top, Is.EqualTo(0.5));
            Assert.That(s.Bottom, Is.EqualTo(0));
            Assert.That(s.Style, Is.EqualTo("boards"));
        }

        [Test]
        public void AYawMeetsTheSimWhereTheViewerDrawsIt()
        {
            // A wall whose length lies along the scene's +x turned by an Euler y of 90 degrees runs along the scene's -z; the viewer draws the sim's z turned over, so in
            // the sim it runs along +z: the sim's u axis (cos yaw, -sin yaw) must be (0, 1).
            GameObject root = Root("bakeyaw");
            GameObject wall = Go("Wall", root.transform);
            wall.transform.localRotation = Quaternion.Euler(0, 90, 0);
            wall.AddComponent<BoxCollider>().size = new Vector3(6, 2, 0.5f);
            var w = PlaceBaker.Bake(root).Solids[0];
            Assert.That(Math.Cos(w.Yaw.Value), Is.EqualTo(0).Within(1e-6));
            Assert.That(-Math.Sin(w.Yaw.Value), Is.EqualTo(1).Within(1e-6));
        }

        [Test]
        public void ANonBoxColliderIsRefusedUnlessLookOnly()
        {
            GameObject root = Root("bakesphere");
            GameObject ball = Go("Ball", root.transform);
            ball.AddComponent<SphereCollider>();
            var e = Assert.Throws<InvalidOperationException>(() => PlaceBaker.Bake(root));
            Assert.That(e.Message, Does.Contain("SphereCollider").And.Contain("Ball"));
            ball.AddComponent<BakeLookOnly>();
            Assert.That(PlaceBaker.Bake(root).Solids, Is.Null);
        }

        [Test]
        public void AMovedBoxIsBakedFromTheBoxNotItsSource()
        {
            GameObject root = Root("bakemoved");
            GameObject wall = Go("Wall", root.transform);
            wall.transform.localPosition = new Vector3(2, 1, -3);
            wall.AddComponent<BoxCollider>().size = new Vector3(4, 2, 0.5f);
            var m = wall.AddComponent<BakeSolid>();
            m.HasSource = true;
            m.SourceAt = new[] { 2.00000001, 3.00000001 };
            m.SourceSize = new[] { 4.0, 0.5 };
            m.SourceHasYaw = true;
            m.SourceYaw = 0;
            m.SourceHasTop = m.SourceHasBottom = true;
            m.SourceTop = 2;
            m.SourceBottom = 0;
            var report = new PlaceBaker.Report();
            Assert.That(PlaceBaker.Bake(root, null, report).Solids[0].At[0], Is.EqualTo(2.00000001), "where it stands: the source's numbers");
            Assert.That(report.Sourced, Is.EqualTo(1));
            wall.transform.localPosition = new Vector3(3, 1, -3);
            report = new PlaceBaker.Report();
            Assert.That(PlaceBaker.Bake(root, null, report).Solids[0].At[0], Is.EqualTo(3), "moved: the box's");
            Assert.That(report.Moved, Is.EqualTo(1));
        }

        [Test]
        public void AFloorAndItsOwnGroundAreRelativeToTheFloor()
        {
            GameObject root = Root("bakefloor", 8, 5);
            Transform floor = root.transform.GetChild(0);
            floor.localPosition = new Vector3(40, 0, -10);
            var soft = Go("Mud", floor).AddComponent<BakeSoft>();
            soft.transform.localPosition = new Vector3(1, 0, -2);
            soft.HalfX = 3;
            soft.HalfZ = 1;
            soft.Depth = 0.1;
            soft.Surface = "mud";
            BakedPlace place = PlaceBaker.Bake(root);
            Assert.That(place.Floors["main"].At, Is.EqualTo(new double[] { 40, 10 }));
            Assert.That(place.Floors["main"].Soft[0].X, Is.EqualTo(new double[] { -2, 4 }));
            Assert.That(place.Floors["main"].Soft[0].Z, Is.EqualTo(new double[] { 1, 3 }));
            Assert.That(place.Soft, Is.Null);
        }

        [Test]
        public void ASoftPresetIsWrittenByItsNameAsVersion2()
        {
            GameObject root = Root("bakepreset", 8, 5);
            var soft = Go("Mud", root.transform.GetChild(0)).AddComponent<BakeSoft>();
            soft.transform.localPosition = new Vector3(1, 0, -2);
            soft.HalfX = 3;
            soft.HalfZ = 1;
            soft.Preset = "mud";
            soft.Depth = 99; // (not written: the preset's numbers are the sim's)
            string text = PlaceBaker.Bake(root).Text();
            Assert.That(text, Does.Contain("\"version\": 2").And.Contain("\"preset\": \"mud\"").And.Not.Contain("99"));
            Assert.That(text, Does.Contain("\"x\": [-2, 4]").And.Contain("\"z\": [1, 3]"));
            BakedPlace place = PlaceBaker.Bake(root);
            Soft want = SoftPresets.Load().Of("mud", new double[] { -2, 4 }, new double[] { 1, 3 });
            Soft got = place.Floors["main"].Soft[0];
            Assert.That(place.Floors["main"].SoftNames[0], Is.EqualTo("mud"));
            Assert.That(new[] { got.Depth, got.Firm, got.Viscosity, got.Footing }, Is.EqualTo(new[] { want.Depth, want.Firm, want.Viscosity, want.Footing }), "the preset's numbers are the sim's");
        }

        [Test]
        public void AnUprightCapsuleColliderIsACapsuleSolid()
        {
            GameObject root = Root("bakecapsule");
            GameObject post = Go("Post", root.transform);
            post.transform.localPosition = new Vector3(2, 1.5f, -3);
            var c = post.AddComponent<CapsuleCollider>();
            c.radius = 0.5f;
            c.height = 3;
            c.direction = 1;
            string text = PlaceBaker.Bake(root).Text();
            Assert.That(text, Does.Contain("\"version\": 2").And.Contain("\"kind\": \"capsule\"").And.Contain("\"radius\": 0.5"));
            Assert.That(text, Does.Contain("\"at\": [2, 3]").And.Contain("\"top\": 3").And.Contain("\"bottom\": 0"));
            post.transform.localRotation = Quaternion.Euler(90, 0, 0);
            Assert.Throws<InvalidOperationException>(() => PlaceBaker.Bake(root), "a capsule lying down is not a capsule solid");
        }

        [Test]
        public void APlaceWithNoFloorIsRefused()
        {
            GameObject root = Go("Place nofloor");
            root.AddComponent<BakePlace>().Place = "nofloor";
            var e = Assert.Throws<InvalidOperationException>(() => PlaceBaker.Bake(root));
            Assert.That(e.Message, Does.Contain("no floor"));
        }
    }
}
