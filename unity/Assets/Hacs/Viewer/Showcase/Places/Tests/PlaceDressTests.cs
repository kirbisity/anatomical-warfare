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
        private static bool Staged(string key) => !PlaceSpec.Drawn(key) && key != PlaceSpec.Colosseum;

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
        public void OnlyTheLastGateThinsItsHazeAndItKeepsAMist()
        {
            foreach (string key in PlaceDress.Keys)
                if (key == "lastgate") Assert.That(PlaceDress.For(key).HazeGain, Is.InRange(0.2f, 0.6f), key);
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
            foreach (string key in new[] { "town", "jiangnan", "cajamarca", "edoMansion", "coastFort", "hospitallerFort", "meadow", "agincourt" })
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
                if (d.SeaWidth > 0) Assert.That(d.Carve(1.0, 0, d.SeaSide * (a.HalfZ + PlaceDress.Keep + d.SeaFrom + d.SeaWidth + 6), a.HalfX, a.HalfZ), Is.EqualTo(1.0), key + ": the far bank stands");
            }
        }

        [Test]
        public void TheStageCarveKeepsTheNearGridsFloor()
        {
            PlaceDress d = PlaceDress.For("coastFort");
            PlaceArenaEntry a = PlaceLevels.Arena("coastFort");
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
            foreach (string key in PlaceDress.Keys)
            {
                PlaceArenaEntry a = PlaceLevels.Arena(key);
                if (a == null) continue;
                var dressing = new PlaceDressing(key, a.HalfX, a.HalfZ, (x, z) => 0f);
                bool hall = PlaceDress.For(key).Indoor;
                int points = 0;
                foreach (Vector3 p in dressing.Points())
                {
                    points++;
                    bool inside = Math.Abs(p.x) < a.HalfX + EnvLie.Margin - 1e-3 && Math.Abs(p.z) < a.HalfZ + EnvLie.Margin - 1e-3;
                    // (a hall's floor lies on the ground and its ring's ropes stand at the ring's edge, as the replay's ring does; nothing else stands on the fought ground)
                    if (inside && !hall) Assert.Fail(key + ": a dressing point stands on the fought floor at " + p);
                    if (inside && hall && p.y > 1.6f && p.y < 3.5f) Assert.Fail(key + ": only the floor, the ring's ropes and the ceiling in a hall's fought area: " + p);
                }
                if (key != "plain" && key != "meadow") Assert.That(points, Is.GreaterThan(0), key + " is dressed");
                dressing.Dispose();
            }
        }

        [Test]
        public void TheDressingIsTheSameEachTime()
        {
            foreach (string key in new[] { "town", "jiangnan", "port", "mobei" })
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
