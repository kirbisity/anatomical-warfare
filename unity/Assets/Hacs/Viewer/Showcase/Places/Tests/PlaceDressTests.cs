using System;
using System.Linq;
using Hacs.Viewer.Land;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    // Lane 4 (flagship places): every staged place is dressed outside the fought floor and the margin the sim reads; the sea is carved only past it; the bare ground
    // moves the splat's weight and keeps its sum; tournament grounds and halls grow no cover; the dressing is the same each time it is planned.
    public sealed class PlaceDressTests
    {
        private static bool Staged(string key) => !PlaceSpec.Drawn(key) && key != PlaceSpec.Colosseum && !Hacs.Prefs.PlaceAlias.IsOld(key);

        [Test]
        public void TheGroundKeepsItsAmbientWhereTheAmbientIsSampledPerVertex()
        {
            // (the iPhone: URP's terrain with normal-mapped layers and no per-pixel normal zeroes its vertex ambient; the per-pixel normal keeps it)
            Material m = PlaceStage.TerrainMaterial();
            Assume.That(m, Is.Not.Null, "URP's Terrain/Lit");
            try
            {
                Assert.That(m.IsKeywordEnabled(PlaceStage.PerPixelNormal), PlaceStage.PerPixelNormal);
                Assert.That(m.GetFloat("_EnableInstancedPerPixelNormal"), Is.EqualTo(1f));
            }
            finally { UnityEngine.Object.DestroyImmediate(m); }
        }

        [Test]
        public void TheTerrainMaterialIsASavedAssetWhoseVariantsTheIphoneKeeps()
        {
            Material m = Resources.Load<Material>(PlaceStage.TerrainResource);
            Assert.IsNotNull(m, "Places/Resources/" + PlaceStage.TerrainResource + ".mat (PlaceLookBuilder.BuildTerrain)");
            StringAssert.Contains("/Resources/", UnityEditor.AssetDatabase.GetAssetPath(m));
            Assert.AreEqual("Universal Render Pipeline/Terrain/Lit", m.shader.name);
            foreach (string k in PlaceStage.TerrainKeywords) Assert.That(m.IsKeywordEnabled(k), k);
            Assert.IsFalse(Hacs.Viewer.Showcase.Editor.IosShaderStrip.Strips(PlaceStage.TerrainKeywords), "the iPhone's strip keeps them");
        }

        [Test]
        public void ThinningKeepsOneLeafPieceInNAndTheOtherPartsWhole()
        {
            // (round 13: a leaf part of 1200 cards (two triangles each) and a bark part of 100 triangles; one in four of the cards kept, each grown about its middle)
            var positions = new System.Collections.Generic.List<Vector3>(); var normals = new System.Collections.Generic.List<Vector3>(); var uvs = new System.Collections.Generic.List<Vector2>();
            var leaf = new System.Collections.Generic.List<int>(); var bark = new System.Collections.Generic.List<int>();
            for (int c = 0; c < 1200; c++)
            {
                int b = positions.Count; var o = new Vector3(c % 40, c / 40, 0);
                positions.AddRange(new[] { o, o + Vector3.right * 0.2f, o + new Vector3(0.2f, 0.2f, 0), o + Vector3.up * 0.2f });
                leaf.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            for (int k = 0; k < 100; k++)
            {
                int b = positions.Count; var o = new Vector3(k, -5, 0);
                positions.AddRange(new[] { o, o + Vector3.right, o + Vector3.up });
                bark.AddRange(new[] { b, b + 1, b + 2 });
            }
            for (int i = 0; i < positions.Count; i++) { normals.Add(Vector3.back); uvs.Add(Vector2.zero); }
            var parts = new System.Collections.Generic.List<int[]> { leaf.ToArray(), bark.ToArray() };
            ShowcaseForest.ThinParts(positions, normals, uvs, parts, 4);
            Assert.That(parts[0].Length / 3, Is.EqualTo(600), "one card in four");
            Assert.That(parts[1].Length / 3, Is.EqualTo(100), "the bark whole");
            Assert.That(positions.Count, Is.EqualTo(300 * 4 + 300));
            float side = Vector3.Distance(positions[parts[0][0]], positions[parts[0][1]]);
            Assert.That(side, Is.EqualTo(0.2f * 0.8f * 2f).Within(1e-4f), "a kept card grown by 0.8 times the root of four");
            string spec = "pine_tree_01@_far~6";
            Assert.That(ShowcaseForest.ThinOf(ref spec), Is.EqualTo(6));
            Assert.That(spec, Is.EqualTo("pine_tree_01@_far"));
            string plain = "fern_02";
            Assert.That(ShowcaseForest.ThinOf(ref plain), Is.EqualTo(1));
        }

        [Test]
        public void TheSkiesHoldWithinAHalfFloatSoTheProbeNeverTakesAnInfiniteSun()
        {
            // (iOS round 8 follow-up: the Dust sky's sun at 117,248 decoded infinite from ASTC HDR on the iPhone target, and the probe's take of it went NaN)
            Assert.Less(global::Hacs.Viewer.Showcase.Editor.SkyHdrClamp.Most, 65504f);
            Assert.IsTrue(global::Hacs.Viewer.Showcase.Editor.SkyHdrClamp.Applies("Assets/ThirdParty/PolyHaven/kloofendal_43d_clear_puresky/kloofendal_43d_clear_puresky_4k.hdr"));
            Assert.IsTrue(global::Hacs.Viewer.Showcase.Editor.SkyHdrClamp.Applies("Assets/ThirdParty/PolyHaven/x/x.EXR"));
            Assert.IsFalse(global::Hacs.Viewer.Showcase.Editor.SkyHdrClamp.Applies("Assets/ThirdParty/PolyHaven/x/x_diff_2k.jpg"));
            Assert.IsFalse(global::Hacs.Viewer.Showcase.Editor.SkyHdrClamp.Applies("Assets/Elsewhere/x.hdr"));
            Color sun = global::Hacs.Viewer.Showcase.Editor.SkyHdrClamp.Held(new Color(117248f, 58624f, 29312f, 1f));
            Assert.AreEqual(global::Hacs.Viewer.Showcase.Editor.SkyHdrClamp.Most, sun.r, 1e-2f);
            Assert.AreEqual(0.5f, sun.g / sun.r, 1e-4f, "the sun's hue is kept");
            Assert.AreEqual(global::Hacs.Viewer.Showcase.Editor.SkyHdrClamp.Most, global::Hacs.Viewer.Showcase.Editor.SkyHdrClamp.Held(new Color(float.PositiveInfinity, 1f, 1f, 1f)).r);
            Assert.AreEqual(global::Hacs.Viewer.Showcase.Editor.SkyHdrClamp.Most, global::Hacs.Viewer.Showcase.Editor.SkyHdrClamp.Held(new Color(1f, float.NaN, 1f, 1f)).g);
            Assert.AreEqual(new Color(0.5f, 2f, 300f, 1f), global::Hacs.Viewer.Showcase.Editor.SkyHdrClamp.Held(new Color(0.5f, 2f, 300f, 1f)), "a sky's ordinary texel is as it was");
        }

        [Test]
        public void TheWoodsFarTreesAreImpostorsBakedFromItsOwnModels()
        {
            // (round 14: the impostor's shader, and the wood's shader's bake pass it is baked with; the PC's impostors past the whole trees' reach; the phone as round 13)
            Shader impostor = Shader.Find("Hacs/Showcase/ForestImpostor"), forest = Shader.Find("Hacs/Showcase/Forest");
            Assert.That(impostor, Is.Not.Null);
            Assert.That(forest, Is.Not.Null);
            var m = new Material(forest);
            Assert.That(m.FindPass("HacsBake"), Is.GreaterThanOrEqualTo(0), "the bake pass");
            UnityEngine.Object.DestroyImmediate(m);
            var look = new ForestLook();
            Assert.That(look.ImpostorFrom, Is.GreaterThan(look.FullTrees));
            Assert.That(look.FullTreesPhone, Is.LessThanOrEqualTo(look.FullTrees));
            Assert.That(look.GrassKeepPhone.x, Is.LessThanOrEqualTo(look.GrassKeep.x));
        }

        [Test]
        public void DunnottarsRuinStandsOnItsRockPastTheShore()
        {
            PlaceArenaEntry a = PlaceLevels.Arena("dunnottar");
            var dressing = new PlaceDressing("dunnottar", a.HalfX, a.HalfZ, (x, z) => 0f);
            int points = 0;
            CoastPlace coast = CoastPlace.For("dunnottar", null);
            double shore = 71 - 12, sea = coast.Coast.Sea;   // (12-22: the clifftop's edge, its coves cut back a tenth or so of a side)
            foreach (Vector3 p in dressing.Points())
            {
                if (p.y < sea + 25 || Math.Abs(p.x) > 60) continue;   // (the foam, the rocks and the cliffs' own buttresses are the whole coast's)
                points++;
                Assert.That(p.z, Is.GreaterThan(shore), "beyond the cliff's edge, across the sea");
            }
            Assert.That(points, Is.GreaterThan(100));
            dressing.Dispose();
        }

        [Test]
        public void TheRingsCrowdSitsOnThreeSidesAndNoneOnTheCameras()
        {
            PlaceArenaEntry a = PlaceLevels.Arena("ring");
            var dressing = new PlaceDressing("ring", a.HalfX, a.HalfZ, null);
            double edge = Math.Max(a.HalfX, a.HalfZ) + PlaceDress.Keep;
            bool far = false, left = false, right = false;
            foreach (Vector3 p in dressing.Points())
            {
                if (p.y <= -1.19f) continue;   // (the floor)
                Assert.That(p.z > -edge - 1e-3 || Math.Abs(p.x) > 10f, Is.True, "nothing stands across the cameras' side: " + p);
                far |= p.z > 12f; left |= p.x < -12f; right |= p.x > 12f;
            }
            Assert.That(far && left && right, Is.True, "stands at +z, -x and +x");
            dressing.Dispose();
        }

        [Test]
        public void OnlyTheMistyWoodsAndTheCanalThinTheirHaze()
        {
            foreach (string key in PlaceDress.Keys)
                if (key == "lastgate" || key == "sengoku") Assert.That(PlaceDress.For(key).HazeGain, Is.InRange(0.2f, 0.6f), key);
                else if (key == "canaltown") Assert.That(PlaceDress.For(key).HazeGain, Is.InRange(0.3f, 0.7f), key + ": its mist, and its two cards' own, thin enough to see the houses at 60 m (12-22: at 1.5 a fog wall)");
                else Assert.That(PlaceDress.For(key).HazeGain, Is.EqualTo(1f), key);
        }

        [Test]
        public void EveryStagedPlaceHasItsDressing()
        {
            foreach (string key in PlaceLevels.Keys)
                if (Staged(key)) Assert.That(PlaceDress.Keys.Contains(key), key + " is staged but has no PlaceDress row");
        }

        [Test]
        public void TournamentGroundsAndHallsGrowNoCover()
        {
            foreach (string key in PlaceLevels.Keys)
                if (PlaceDress.Tournament(key) && PlaceDress.Keys.Contains(key)) Assert.That(PlaceDress.For(key).Cover, Is.EqualTo(0f), key + ": no cover on a tournament ground or in a hall");
            foreach (string key in new[] { "town", "canaltown", "cajamarca", "edoMansion", "coastFort", "hospitallerFort", "meadow", "agincourt" })
                Assert.That(PlaceDress.For(key).Cover, Is.GreaterThan(0f), key + ": the owner's rule: cover runs through a fought field");
        }

        [Test]
        public void TheSeaIsCarvedOnlyPastTheFloorAndItsMargin()
        {
            foreach (string key in PlaceDress.Keys)
            {
                PlaceDress d = PlaceDress.For(key);
                if (d.SeaSide == 0) continue;
                PlaceArenaEntry a = PlaceLevels.Arena(key);
                var random = new System.Random(5);
                for (int k = 0; k < 4000; k++)
                {
                    double x = (random.NextDouble() * 2 - 1) * (a.HalfX + EnvLie.Margin), z = (random.NextDouble() * 2 - 1) * (a.HalfZ + EnvLie.Margin);
                    double h = random.NextDouble() * 4 - 1;
                    Assert.That(d.Carve(h, x, z, a.HalfX, a.HalfZ), Is.EqualTo(h), key + ": the floor's ground at " + x + ", " + z + " is the sim's");
                }
                double far = d.SeaSide * (a.HalfZ + PlaceDress.Keep + d.SeaFrom + (d.SeaWidth > 0 ? d.SeaWidth / 2 : 60));
                Assert.That(d.Carve(1.0, 0, far, a.HalfX, a.HalfZ), Is.LessThan(d.SeaLevel), key + ": the land past the shore is under the water");
                // (the far bank stands, beside a branch canal where one leads off: its water runs on out between the banks)
                double bank = d.BranchWidth > 0 ? d.BranchX + d.BranchWidth + 10 : 0, farBank = d.SeaSide * (a.HalfZ + PlaceDress.Keep + d.SeaFrom + d.SeaWidth + 6);
                if (d.SeaWidth > 0) Assert.That(d.Carve(1.0, bank, farBank, a.HalfX, a.HalfZ), Is.EqualTo(1.0), key + ": the far bank stands");
                if (d.BranchWidth > 0)
                {
                    Assert.That(d.Carve(1.0, d.BranchX, farBank + d.SeaSide * 40, a.HalfX, a.HalfZ), Is.LessThan(d.SeaLevel), key + ": the branch canal is water");
                    Assert.That(d.Carve(1.0, d.BranchX, farBank + d.SeaSide * (d.BranchReach + 10), a.HalfX, a.HalfZ), Is.EqualTo(1.0), key + ": the branch ends at its reach");
                }
            }
        }

        [Test]
        public void TheStageCarveKeepsTheNearGridsFloor()
        {
            PlaceDress d = PlaceDress.For("port");   // (12-22: the coasts' seas are their own ground now)
            PlaceArenaEntry a = PlaceLevels.Arena("port");
            PlaceRelief.Grid grid = PlaceRelief.NearFor(a.HalfX, a.HalfZ, EnvLie.Margin);
            var h = new double[grid.Samples * grid.Samples];
            PlaceStage.Carve(h, grid, d, a.HalfX, a.HalfZ, 0);
            int lowered = 0;
            for (int j = 0; j < grid.Samples; j++)
                for (int i = 0; i < grid.Samples; i++)
                {
                    double x = grid.X(i), z = grid.X(j), v = h[j * grid.Samples + i];
                    if (Math.Abs(x) <= a.HalfX + EnvLie.Margin && Math.Abs(z) <= a.HalfZ + EnvLie.Margin) Assert.That(v, Is.EqualTo(0.0), "the floor and margin are level, as the sim has them");
                    if (v < 0) lowered++;
                }
            Assert.That(lowered, Is.GreaterThan(grid.Samples * 10), "the sea is carved past the shore");
        }

        [Test]
        public void TheDressingStandsOutsideTheFloorAndItsMargin()
        {
            // (every place is looked at, and the first point of each that fails is told: one run shows them all)
            var failures = new System.Collections.Generic.List<string>();
            var failed = new System.Collections.Generic.HashSet<string>();
            foreach (string key in PlaceDress.Keys)
            {
                PlaceArenaEntry a = PlaceLevels.Arena(key);
                if (a == null) continue;
                var dressing = new PlaceDressing(key, a.HalfX, a.HalfZ, (x, z) => 0f);
                bool hall = PlaceDress.For(key).Indoor;
                KoreaTown town = KoreaTown.Has(key) ? KoreaTown.For(key) : null;
                int points = 0;
                foreach (Vector3 p in dressing.Points())
                {
                    points++;
                    bool inside = Math.Abs(p.x) < a.HalfX + EnvLie.Margin - 1e-3 && Math.Abs(p.z) < a.HalfZ + EnvLie.Margin - 1e-3;
                    // (a hall's floor lies on the ground and its ring's ropes stand at the ring's edge, as the replay's ring does; nothing else stands on the fought ground)
                    // (12-22: the canal town stands where its plan has it: its fronts at the margin's edge, its jars, lions and eaves in the margin the plan's own solids hold. Its court is
                    // clear, and so is the margin within a man's height out to them)
                    if (key == "canaltown" && p.y > 3f) continue;   // (the square's old tree reaches its boughs over the west end)
                    if (key == "canaltown" && Math.Abs(p.x) < a.HalfX + EnvLie.Margin && Math.Abs(p.z) > a.HalfZ + (p.y > 1.7f ? 0 : 0.45)) continue;
                    // (round 5: the same band at the square's two ends: the east end's market stalls pushed back to the wall, their awnings, and the west end's well stand a metre and more
                    // outside the floor, as the fronts do along the long sides. And what lies flat on the flags (a pool in a slab's hollow, under 5 cm) is ground, not a thing
                    // a man walks through: the pure court test's rule)
                    if (key == "canaltown" && Math.Abs(p.x) > a.HalfX + 0.45) continue;
                    if (key == "canaltown" && p.y >= 0 && p.y < 0.05f) continue;
                    // (final: Pyongyang's town stands where the sim's own solids have it (the 931 KoreaTown is built from): its west wall crosses the walls' floor, two shops,
                    // a yard and a gate stand inside the town fight's. Nothing is drawn where a man can walk: a point between 0.15 m and 2.3 m inside floor and margin lies
                    // within 0.45 m of a solid's footprint. Lower is ground cover (footings, paving), higher is over his head (eaves, a gate's roof): both free. A house, a
                    // post or a wall with no solid under it still fails)
                    if (inside && town != null && (p.y <= 0.15f || p.y >= 2.3f || OnASolid(town, p.x, p.z, 0.45))) continue;
                    if (inside && !hall && failed.Add(key)) failures.Add(key + ": a dressing point stands on the fought floor at " + p);
                    if (inside && hall && p.y > 1.6f && p.y < 3.5f && failed.Add(key)) failures.Add(key + ": only the floor, the ring's ropes and the ceiling in a hall's fought area: " + p);
                }
                if (key != "plain" && key != "meadow" && key != "sengoku") Assert.That(points, Is.GreaterThan(0), key + " is dressed");  // (sengoku's row only thins the wood's haze: its dressing is the forest)
                dressing.Dispose();
            }
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }

        /// <summary>Whether Unity's (x, z) lies within <paramref name="reach"/> of the footprint of one of the town's own solids (the sim's: its ground field and ceilings apart).</summary>
        private static bool OnASolid(KoreaTown town, double x, double z, double reach)
        {
            double px = x + town.Shift, pz = -z;
            foreach (TownSolid s in town.Solids)
            {
                if (s.Kind == "field" || s.Kind == "ceiling" || s.Size == null) continue;
                double yaw = s.Yaw ?? 0, dx = px - s.At[0], dz = pz - s.At[1], cos = Math.Cos(yaw), sin = Math.Sin(yaw);
                if (Math.Abs(dx * cos - dz * sin) <= s.Size[0] / 2 + reach && Math.Abs(dx * sin + dz * cos) <= s.Size[1] / 2 + reach) return true;
            }
            return false;
        }

        /// <summary>(12-22) The subway's edge and its pit are the sim's: the platform is whole to the edge and nothing is drawn over the pit at a man's feet.</summary>
        [TestCase(4.2, 1.35, 2.1, 6)]
        [TestCase(10, 3.5, 4.25, 8.15)]   // (a battle's floor: CustomBattles.SubwayBattleHalfX, HalfZ)
        public void TheSubwaysPitIsWhereTheSimDropsAMan(double halfX, double halfZ, double at, double to)
        {
            Hacs.Sim.Engine.Drop drop = PlaceWorks.DropOf("subway", halfZ);
            Assert.That(drop.At, Is.EqualTo(at).Within(1e-9));
            Assert.That(drop.To, Is.EqualTo(to).Within(1e-9));
            var dressing = new PlaceDressing("subway", halfX, halfZ, null);
            float edge = float.MaxValue, bed = float.MinValue, wall = float.MaxValue;
            foreach (Vector3 p in dressing.Points())
            {
                if (Math.Abs(p.y - 0.01f) < 1e-4f) edge = Math.Min(edge, p.z);
                if (p.z < -drop.At - 0.05 && p.z > -drop.To + 0.5 && p.y < 1f) bed = Math.Max(bed, p.y);
            }
            foreach (Vector3 p in dressing.Points()) if (p.z > halfZ && p.y > 3f && p.y < 4.6f && Math.Abs(p.x) > halfX) wall = Math.Min(wall, p.z);
            Assert.That(wall, Is.GreaterThan(halfZ + 0.5), "the fight is clear of the tiled wall");
            Assert.That(edge, Is.EqualTo(-drop.At).Within(1e-3), "the platform ends at the sim's edge, on its side");
            Assert.That(bed, Is.InRange(drop.Floor - 0.01, drop.Floor + 0.25), "the ties and rails lie on the sim's track bed");
            dressing.Dispose();
        }

        [Test]
        public void TheDressingIsTheSameEachTime()
        {
            foreach (string key in new[] { "town", "canaltown", "port", "mobei" })
            {
                PlaceArenaEntry a = PlaceLevels.Arena(key);
                var one = new PlaceDressing(key, a.HalfX, a.HalfZ, (x, z) => 0f);
                var two = new PlaceDressing(key, a.HalfX, a.HalfZ, (x, z) => 0f);
                Assert.That(two.Points().ToArray(), Is.EqualTo(one.Points().ToArray()), key);
                one.Dispose(); two.Dispose();
            }
        }

        [Test]
        public void TheBareGroundMovesTheSplatsWeightAndKeepsItsSum()
        {
            const int n = 33;
            var splat = new float[n, n, 4];
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { splat[j, i, 0] = 0.6f; splat[j, i, 1] = 0.2f; splat[j, i, 2] = 0.1f; splat[j, i, 3] = 0.1f; }
            PlaceGround.Paint(splat, 64, PlaceDress.Square(10, 10, 1));
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float sum = splat[j, i, 0] + splat[j, i, 1] + splat[j, i, 2] + splat[j, i, 3];
                    Assert.That(sum, Is.EqualTo(1f).Within(1e-5f));
                    Assert.That(splat[j, i, 3], Is.EqualTo(0.1f), "the rock is not moved");
                }
            Assert.That(splat[16, 16, 2], Is.GreaterThan(0.8f), "the square's middle is bare");
            Assert.That(splat[0, 0, 0], Is.EqualTo(0.6f), "beyond the square the grass stays");
        }

        [Test]
        public void ADressedLandIsACopy()
        {
            LandPlace field = LandPlaces.Find("field");
            int grass = field.Grass;
            LandPlace town = PlaceGround.DressedLand("town", PlaceFamilies.Field);
            Assert.That(town, Is.Not.SameAs(field));
            Assert.That(town.Grass, Is.EqualTo(PlaceDress.For("town").Grass));
            Assert.That(field.Grass, Is.EqualTo(grass), "the table's land is untouched");
        }

        [Test]
        public void TheColosseumsWideLensStaysOnTheSand()
        {
            // (the ellipse's edge along a way: across the short axis from the middle it is Rz, along the long one Rx, and from off-middle the far edge)
            Assert.AreEqual(13f, ShowcaseDirector.WideInside(Vector3.zero, Vector3.forward, 22f, 13f), 1e-3f);
            Assert.AreEqual(22f, ShowcaseDirector.WideInside(Vector3.zero, Vector3.right, 22f, 13f), 1e-3f);
            Assert.AreEqual(8f, ShowcaseDirector.WideInside(new Vector3(0, 0, 5f), Vector3.forward, 22f, 13f), 1e-3f);
        }
    }
}
