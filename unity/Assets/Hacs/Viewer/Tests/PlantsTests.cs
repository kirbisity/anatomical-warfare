using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEngine;
using Hacs.Viewer.Env.Plants;
using Hacs.Viewer.Land;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice L3, the plants of the official look (grass, trees and rocks), against Tests/Golden/plants.json (unity/Tools~/golden/plants.mjs): the JS's own
    /// envPlantTrees, envPlantRocks, envPlantWoodEdges, envTreeCrown, the shadows laid on the near map, the skyline, envBuildTrees (the cards and wood of each
    /// distance band), envBuildRocks and envBuildGrass's roots, run on the field, Sarhu (clear and in the level's mist), a field with things standing on it,
    /// a meadow (outcrops, a falling land) and Sengoku (a ride and its standards). Counts, kinds and indices exact; every double is compared and the
    /// worst difference is printed (the arithmetic is the JS's, in its order, so most are bit-exact); arrays too long to store whole are held to a SHA-256
    /// of their bytes, which is bit-exactness over all of them.
    /// </summary>
    public class PlantsTests
    {
        [Serializable] private class SinG { public string at, value, cos; }
        [Serializable] private class Golden { public int version; public SinG sins; public string[] kinds; public RandomG[] randoms; public NoiseG noises; public Case[] cases; }
        [Serializable] private class RandomG { public double seed; public string draws; }
        [Serializable] private class NoiseG { public string xz, value, fbm, ridge; }
        [Serializable] private class ListG { public int per, records; public string all, sha, head, tail; }
        [Serializable] private class ArrayG { public int n; public string sha, all, head, sample; }
        [Serializable] private class TreesG { public int count; public ListG kind, data, crown; }
        [Serializable] private class RocksG { public int count; public ListG form, data; }
        [Serializable] private class ShadowsG { public int count; public ListG data; }
        [Serializable] private class EdgesG { public int count; public ListG kind, data; }
        [Serializable] private class BandG
        {
            public int order, cards, woods;
            public string grow, tubeIndex;
            public ArrayG aTree, aCard, aShell, aTint, bTree, bFrom, bTo, bBark, tubePosition;
        }
        [Serializable] private class RockMeshG { public int vertices; public ArrayG position, aRock, aUp, normal; }
        [Serializable] private class GrassG { public int count; public double width; public ArrayG roots, blade; public string index; }
        [Serializable] private class Case
        {
            public string name, place, day, sun, footprints, probes, heights, woods, sunPast, lieBase, skyline, masses;
            public double halfX, halfZ, sunAzimuth, sunElevation;
            public double[] keepOut;
            public int[] lieCells;
            public int massesTrees;
            public TreesG trees;
            public RocksG rocks;
            public ShadowsG treeShadows, rockShadows;
            public EdgesG edges;
            public BandG[] bands;
            public RockMeshG rockMesh;
            public GrassG[] grass;
        }

        private static readonly Golden G = JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Tests", "Golden", "plants.json")));

        private static IEnumerable<string> Names() { foreach (Case c in G.cases) yield return c.name; }
        private static IEnumerable<string> Built() { foreach (Case c in G.cases) if (c.bands != null) yield return c.name; }

        private static Case Of(string name) => Array.Find(G.cases, c => c.name == name);

        // ---- reading the golden

        private static byte[] U8(string b64) => Convert.FromBase64String(b64);

        private static double[] F64(string b64)
        {
            byte[] bytes = Convert.FromBase64String(b64);
            var values = new double[bytes.Length / 8];
            Buffer.BlockCopy(bytes, 0, values, 0, bytes.Length);
            return values;
        }

        private static float[] F32(string b64)
        {
            byte[] bytes = Convert.FromBase64String(b64);
            var values = new float[bytes.Length / 4];
            Buffer.BlockCopy(bytes, 0, values, 0, bytes.Length);
            return values;
        }

        private static int[] I32(string b64)
        {
            byte[] bytes = Convert.FromBase64String(b64);
            var values = new int[bytes.Length / 4];
            Buffer.BlockCopy(bytes, 0, values, 0, bytes.Length);
            return values;
        }

        private static string Sha(Array values, int size)
        {
            var bytes = new byte[values.Length * size];
            Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length);
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes);
                var text = new System.Text.StringBuilder();
                foreach (byte b in hash) text.Append(b.ToString("x2"));
                return text.ToString();
            }
        }

        // ---- comparing

        /// <summary>Every double within <c>tolerance</c> (relative to its size, at least 1); prints how many are bit-exact and the worst difference.</summary>
        private static void Same(double[] want, double[] got, double tolerance, string what)
        {
            Assert.AreEqual(want.Length, got.Length, what + ": length");
            double worst = 0;
            int exact = 0;
            for (int i = 0; i < want.Length; i++)
            {
                if (BitConverter.DoubleToInt64Bits(want[i]) == BitConverter.DoubleToInt64Bits(got[i])) { exact++; continue; }
                double diff = Math.Abs(want[i] - got[i]) / Math.Max(1, Math.Abs(want[i]));
                if (diff > worst) worst = diff;
                if (diff > tolerance) Assert.Fail(what + ": value " + i + " is " + got[i].ToString("R") + ", the JS has " + want[i].ToString("R") + " (diff " + diff + ")");
            }
            TestContext.WriteLine(what + ": " + exact + "/" + want.Length + " bit-exact, worst difference " + worst);
        }

        private static void SameF(float[] want, float[] got, double tolerance, string what)
        {
            Assert.AreEqual(want.Length, got.Length, what + ": length");
            double worst = 0;
            int exact = 0;
            for (int i = 0; i < want.Length; i++)
            {
                if (BitConverter.SingleToInt32Bits(want[i]) == BitConverter.SingleToInt32Bits(got[i])) { exact++; continue; }
                double diff = Math.Abs((double)want[i] - got[i]) / Math.Max(1, Math.Abs(want[i]));
                if (diff > worst) worst = diff;
                if (diff > tolerance) Assert.Fail(what + ": value " + i + " is " + got[i].ToString("R") + ", the JS has " + want[i].ToString("R") + " (diff " + diff + ")");
            }
            TestContext.WriteLine(what + ": " + exact + "/" + want.Length + " bit-exact, worst difference " + worst);
        }

        /// <summary>A list of records: all of it, or its digest (every byte), head and tail.</summary>
        private static void SameList(ListG want, double[] got, double tolerance, string what)
        {
            if (want.all != null) { Same(F64(want.all), got, tolerance, what); return; }
            Assert.AreEqual(want.records * want.per, got.Length, what + ": length");
            double[] head = F64(want.head), tail = F64(want.tail);
            var gotHead = new double[head.Length];
            Array.Copy(got, gotHead, head.Length);
            var gotTail = new double[tail.Length];
            Array.Copy(got, got.Length - tail.Length, gotTail, 0, tail.Length);
            Same(head, gotHead, tolerance, what + " head");
            Same(tail, gotTail, tolerance, what + " tail");
            Assert.AreEqual(want.sha, Sha(got, 8), what + ": every byte of the list");
        }

        private static void SameKinds(ListG want, byte[] got, string what)
        {
            if (want.all != null)
            {
                byte[] w = U8(want.all);
                Assert.AreEqual(w.Length, got.Length, what + ": length");
                for (int i = 0; i < w.Length; i++) Assert.AreEqual(w[i], got[i], what + " " + i);
                return;
            }
            Assert.AreEqual(want.records, got.Length, what + ": length");
            Assert.AreEqual(want.sha, Sha(got, 1), what + ": every byte of the list");
        }

        /// <summary>An instance array of the build: its length, every byte (SHA-256), and the head and a stride of it within a tolerance, so a miss says where.</summary>
        private static void SameArray(ArrayG want, float[] got, double tolerance, string what)
        {
            Assert.AreEqual(want.n, got.Length, what + ": length");
            if (want.all != null) { SameF(F32(want.all), got, tolerance, what); return; }
            float[] head = F32(want.head);
            var gotHead = new float[head.Length];
            Array.Copy(got, gotHead, head.Length);
            SameF(head, gotHead, tolerance, what + " head");
            float[] sample = F32(want.sample);
            var gotSample = new float[sample.Length];
            for (int i = 0, at = 7; at < got.Length; at += 251, i++) gotSample[i] = got[at];
            SameF(sample, gotSample, tolerance, what + " stride");
            Assert.AreEqual(want.sha, Sha(got, 4), what + ": every byte of the array");
        }

        private const double Tight = 1e-12;

        // ---- the random and the noise

        [Test]
        public void TheKindsAreTheSourcesInTheSourcesOrder()
        {
            Assert.AreEqual(G.kinds, PlantTables.KindNames);
            Assert.AreEqual(G.kinds.Length, PlantTables.Kinds.Length);
        }

        [Test]
        public void TheSeededRandomIsTheSourcesBitForBit()
        {
            foreach (RandomG want in G.randoms)
            {
                var random = new EnvNoise.Generator(want.seed);
                double[] draws = F64(want.draws);
                var got = new double[draws.Length];
                for (int i = 0; i < got.Length; i++) got[i] = random.Next();
                Same(draws, got, 0, "envRandom(" + want.seed + ")");
            }
        }

        [Test]
        public void TheRoundedSineIsThePagesSineBitForBit()
        {
            double[] at = F64(G.sins.at);
            var got = new double[at.Length];
            for (int i = 0; i < at.Length; i++) got[i] = RoundedSin.Sin(at[i]);
            Same(F64(G.sins.value), got, 0, "Math.sin");
            for (int i = 0; i < at.Length; i++) got[i] = RoundedSin.Cos(at[i]);
            Same(F64(G.sins.cos), got, 0, "Math.cos");
        }

        [Test]
        public void TheLatticeNoiseIsTheSourcesBitForBit()
        {
            double[] xz = F64(G.noises.xz);
            int n = xz.Length / 2;
            var value = new double[n];
            var fbm = new double[n];
            var ridge = new double[n];
            for (int i = 0; i < n; i++)
            {
                value[i] = EnvNoise.Value(xz[i * 2], xz[i * 2 + 1], 923);
                fbm[i] = EnvNoise.Fbm(xz[i * 2] / 7, xz[i * 2 + 1] / 7, 913, 3, false);
                ridge[i] = EnvNoise.Fbm(xz[i * 2] / 9, xz[i * 2 + 1] / 9, 37, 5, true);
            }
            Same(F64(G.noises.value), value, 0, "envValueNoise");
            Same(F64(G.noises.fbm), fbm, 0, "envFbm");
            Same(F64(G.noises.ridge), ridge, 0, "envFbm (ridge, 5 octaves)");
        }

        // ---- the planting

        private sealed class Planted
        {
            public Case C;
            public PlantPlace Place;
            public double[] Sun;
            public HeightField Height;
            public List<Footprint> Prints = new List<Footprint>();
            public List<PlantedTree> Trees;
            public List<PlantedRock> Rocks;
        }

        private static Planted Plant(string name)
        {
            Case c = Of(name);
            var p = new Planted { C = c, Place = PlantTables.Place(c.place), Sun = F64(c.sun) };
            double[] prints = F64(c.footprints);
            for (int i = 0; i < prints.Length; i += 5) p.Prints.Add(new Footprint { X = prints[i], Z = prints[i + 1], HalfX = prints[i + 2], HalfZ = prints[i + 3], Top = prints[i + 4] });
            LandPlace landPlace = LandPlaces.Find(c.place);
            LieField field = EnvLie.Field(landPlace, c.halfX, c.halfZ);
            p.Height = new HeightField(landPlace, c.keepOut[0], c.keepOut[1], field);
            p.Trees = Planting.PlantTrees(p.Place, p.Height, p.Sun, c.keepOut[0], c.keepOut[1], p.Prints);
            p.Rocks = Planting.PlantRocks(p.Place, p.Height, p.Sun, c.keepOut[0], c.keepOut[1], p.Prints);
            return p;
        }

        [TestCaseSource(nameof(Names))]
        public void TheSunIsTheSourcesAndTheLandsPureFunctionsAreToo(string name)
        {
            Case c = Of(name);
            PlantPlace place = PlantTables.Place(c.place);
            double[] sun = Hacs.Viewer.Env.EnvAir.SunWay(c.sunAzimuth, c.sunElevation);
            Same(F64(c.sun), sun, Tight, name + " sun");
            LandPlace landPlace = LandPlaces.Find(c.place);
            LieField field = EnvLie.Field(landPlace, c.halfX, c.halfZ);
            Assert.AreEqual(c.lieCells.Length == 2 && c.lieCells[0] > 0, field != null, name + " has a fought ground");
            if (field != null)
            {
                Assert.AreEqual(c.lieCells[0], field.Cells[0]);
                Assert.AreEqual(c.lieCells[1], field.Cells[1]);
            }
            var height = new HeightField(landPlace, c.keepOut[0], c.keepOut[1], field);
            double[] xz = F64(c.probes);
            int n = xz.Length / 2;
            var heights = new double[n];
            var woods = new double[n];
            var sunPast = new double[n];
            for (int i = 0; i < n; i++)
            {
                heights[i] = height.At(xz[i * 2], xz[i * 2 + 1]);
                woods[i] = EnvTerrain.WoodsAt(xz[i * 2], xz[i * 2 + 1], place.Seed);
                sunPast[i] = EnvTerrain.SunPast(height, F64(c.sun), xz[i * 2], heights[i] + 6, xz[i * 2 + 1]);
            }
            Same(F64(c.heights), heights, Tight, name + " height field");
            Same(F64(c.woods), woods, Tight, name + " woods");
            Same(F64(c.sunPast), sunPast, Tight, name + " sun past the hills");
        }

        [TestCaseSource(nameof(Names))]
        public void TheTreesAndRocksStandWhereTheJsPlantedThem(string name)
        {
            Planted p = Plant(name);
            Case c = p.C;
            Assert.AreEqual(c.trees.count, p.Trees.Count, name + " trees");
            var kinds = new byte[p.Trees.Count];
            var data = new double[p.Trees.Count * 5];
            var crown = new double[p.Trees.Count * 4];
            for (int i = 0; i < p.Trees.Count; i++)
            {
                PlantedTree t = p.Trees[i];
                kinds[i] = (byte)t.Kind;
                data[i * 5] = t.X; data[i * 5 + 1] = t.Y; data[i * 5 + 2] = t.Z; data[i * 5 + 3] = t.Height; data[i * 5 + 4] = t.Lit;
                Crown k = Planting.TreeCrown(t);
                crown[i * 4] = k.Wide; crown[i * 4 + 1] = k.Tall; crown[i * 4 + 2] = k.At; crown[i * 4 + 3] = k.Taper;
            }
            SameKinds(c.trees.kind, kinds, name + " tree kinds");
            SameList(c.trees.data, data, Tight, name + " trees");
            SameList(c.trees.crown, crown, Tight, name + " crowns");

            Assert.AreEqual(c.rocks.count, p.Rocks.Count, name + " rocks");
            var forms = new byte[p.Rocks.Count];
            var rocks = new double[p.Rocks.Count * 6];
            for (int i = 0; i < p.Rocks.Count; i++)
            {
                PlantedRock r = p.Rocks[i];
                forms[i] = (byte)r.Form;
                rocks[i * 6] = r.X; rocks[i * 6 + 1] = r.Y; rocks[i * 6 + 2] = r.Z; rocks[i * 6 + 3] = r.Size; rocks[i * 6 + 4] = r.Turn; rocks[i * 6 + 5] = r.Lit;
            }
            SameKinds(c.rocks.form, forms, name + " rock forms");
            SameList(c.rocks.data, rocks, Tight, name + " rocks");
        }

        private static double[] Flatten(List<MapShadow> shadows)
        {
            var data = new double[shadows.Count * 16];
            for (int i = 0; i < shadows.Count; i++)
            {
                MapShadow s = shadows[i];
                double[] row = { s.Round ? 1 : 0, s.X, s.Z, s.ToX, s.ToZ, s.Half, s.Tall, s.Radius, s.Depth, s.SunX, s.SunZ, s.Stretch, s.HasOver ? 1 : 0, s.OverX, s.OverZ, s.OverRadius };
                Array.Copy(row, 0, data, i * 16, 16);
            }
            return data;
        }

        [TestCaseSource(nameof(Names))]
        public void TheShadowsOnTheNearMapAndTheSkylineAreTheJs(string name)
        {
            Planted p = Plant(name);
            Case c = p.C;
            List<MapShadow> treeShadows = Planting.TreeShadows(p.Trees, p.Sun);
            Assert.AreEqual(c.treeShadows.count, treeShadows.Count, name + " tree shadows");
            SameList(c.treeShadows.data, Flatten(treeShadows), Tight, name + " tree shadows");
            List<MapShadow> rockShadows = Planting.RockShadows(p.Rocks, p.Sun);
            Assert.AreEqual(c.rockShadows.count, rockShadows.Count, name + " rock shadows");
            SameList(c.rockShadows.data, Flatten(rockShadows), Tight, name + " rock shadows");
            byte[] skyline = Planting.BuildSkyline(p.Trees, p.Prints);
            byte[] want = U8(c.skyline);
            Assert.AreEqual(want.Length, skyline.Length);
            for (int i = 0; i < want.Length; i++) Assert.AreEqual(want[i], skyline[i], name + " skyline byte " + i);
        }

        // The battle's wood edges (the golden's walls, as fieldworks gives them).
        private static List<WoodWall> Walls() => new List<WoodWall>
        {
            new WoodWall { AX = -30, AZ = 40, BX = 30, BZ = 40, UX = 1, UZ = 0, Length = 60 },
            new WoodWall { AX = 50, AZ = -20, BX = 50, BZ = 20, UX = 0, UZ = 1, Length = 40 },
            new WoodWall { AX = -45, AZ = 30, BX = -45, BZ = -10, UX = 0, UZ = -1, Length = 40 },
        };

        [TestCaseSource(nameof(Names))]
        public void ABattlesWoodEdgesAreTheJs(string name)
        {
            Planted p = Plant(name);
            List<PlantedTree> edges = Planting.PlantWoodEdges(p.Place, Walls(), p.Height, p.Sun);
            Assert.AreEqual(p.C.edges.count, edges.Count, name + " wood-edge trees");
            var kinds = new byte[edges.Count];
            var data = new double[edges.Count * 5];
            for (int i = 0; i < edges.Count; i++)
            {
                PlantedTree t = edges[i];
                kinds[i] = (byte)t.Kind;
                data[i * 5] = t.X; data[i * 5 + 1] = t.Y; data[i * 5 + 2] = t.Z; data[i * 5 + 3] = t.Height; data[i * 5 + 4] = t.Lit;
            }
            SameKinds(p.C.edges.kind, kinds, name + " wood-edge kinds");
            SameList(p.C.edges.data, data, Tight, name + " wood edges");
        }

        // ---- what is built

        [TestCaseSource(nameof(Built))]
        public void TheCardsAndWoodOfEachBandAreTheJs(string name)
        {
            Planted p = Plant(name);
            List<TreeBand> bands = PlantBuild.BuildTrees(p.Place, p.Trees);
            Assert.AreEqual(p.C.bands.Length, bands.Count, name + " bands");
            for (int b = 0; b < bands.Count; b++)
            {
                BandG want = p.C.bands[b];
                TreeBand got = bands[b];
                string what = name + " band " + want.order;
                Assert.AreEqual(want.order, got.Order, what);
                Assert.AreEqual(want.cards, got.Cards, what + " cards");
                Same(new[] { ParseBits(want.grow) }, new[] { got.Grow }, Tight, what + " grow");
                const double tol = 1e-6;
                SameArray(want.aTree, got.ATree, tol, what + " aTree");
                SameArray(want.aCard, got.ACard, tol, what + " aCard");
                SameArray(want.aShell, got.AShell, tol, what + " aShell");
                SameArray(want.aTint, got.ATint, tol, what + " aTint");
                if (want.woods > 0)
                {
                    Assert.AreEqual(want.woods, got.Woods, what + " woods");
                    SameArray(want.bTree, got.BTree, tol, what + " wood tree");
                    SameArray(want.bFrom, got.BFrom, tol, what + " wood from");
                    SameArray(want.bTo, got.BTo, tol, what + " wood to");
                    SameArray(want.bBark, got.BBark, tol, what + " wood bark");
                    Band spec = PlantTables.Bands[want.order];
                    PlantBuild.TrunkTube(spec.Sides, spec.Rings, out float[] position, out int[] index);
                    SameArray(want.tubePosition, position, 0, what + " tube");
                    int[] wantIndex = I32(want.tubeIndex);
                    Assert.AreEqual(wantIndex.Length, index.Length, what + " tube indices");
                    for (int i = 0; i < index.Length; i++) Assert.AreEqual(wantIndex[i], index[i], what + " tube index " + i);
                }
                else Assert.IsFalse(PlantTables.Bands[want.order].Trunk, what + ": a band that has no wood has no trunk");
            }
        }

        [TestCaseSource(nameof(Built))]
        public void TheCrownMassesAreTheJs(string name)
        {
            Planted p = Plant(name);
            PlantBuild.BuildTrees(p.Place, p.Trees);
            double[] want = F64(p.C.masses);
            var got = new List<double>();
            for (int t = 0; t < p.C.massesTrees; t++)
            {
                Mass[] masses = p.Trees[t].Masses;
                if (masses == null) { got.Add(0); continue; }
                got.Add(masses.Length);
                foreach (Mass m in masses) got.AddRange(new[] { m.X, m.Y, m.Z, m.Radius, m.Flat, m.FromX, m.FromY, m.FromZ });
            }
            Same(want, got.ToArray(), Tight, name + " masses");
        }

        [TestCaseSource(nameof(Built))]
        public void TheRocksMeshIsTheJs(string name)
        {
            Planted p = Plant(name);
            RockMesh mesh = PlantBuild.BuildRocks(p.Place, p.Rocks, p.Height);
            RockMeshG want = p.C.rockMesh;
            Assert.AreEqual(want.vertices, mesh.Vertices, name + " rock vertices");
            const double tol = 1e-6;
            SameArray(want.position, mesh.Position, tol, name + " rock positions");
            SameArray(want.aRock, mesh.ARock, tol, name + " rock colours");
            SameArray(want.aUp, mesh.AUp, tol, name + " rock heights");
            SameArray(want.normal, mesh.Normal, tol, name + " rock normals");
        }

        [Test]
        public void TheGrassRootsAreTheJsAfterTheyAreLaidDownCellByCell()
        {
            Case c = Of("fieldClear");
            GrassRing[] rings = PlantBuild.BuildGrass(PlantTables.Place(c.place));
            Assert.AreEqual(c.grass.Length, rings.Length);
            for (int i = 0; i < rings.Length; i++)
            {
                GrassG want = c.grass[i];
                Assert.AreEqual(want.count, rings[i].Count, "ring " + i);
                Assert.AreEqual(PlantTables.GrassLayers[i].Count, rings[i].Count);
                SameArray(want.roots, rings[i].Roots, 0, "grass ring " + i + " roots");
                PlantBuild.BladeGeometry(PlantTables.GrassLayers[i].Segments, out float[] blade, out int[] index);
                SameArray(want.blade, blade, 0, "grass ring " + i + " blade");
                int[] wantIndex = I32(want.index);
                Assert.AreEqual(wantIndex.Length, index.Length);
                for (int k = 0; k < index.Length; k++) Assert.AreEqual(wantIndex[k], index[k], "blade index " + k);
            }
        }

        [Test]
        public void TheGrassIsTheSameInEveryPlaceOfTheSameSeedAndDifferentInAnother()
        {
            // The rings come from the place's terrain seed alone: the field and Sarhu (which is the field's land) draw the same roots.
            GrassRing[] a = PlantBuild.BuildGrass(PlantTables.Place("field"));
            GrassRing[] b = PlantBuild.BuildGrass(PlantTables.Place("sarhu"));
            Assert.AreEqual(Sha(a[3].Roots, 4), Sha(b[3].Roots, 4));
            GrassRing[] other = PlantBuild.BuildGrass(PlantTables.Place("meadow"));
            Assert.AreNotEqual(Sha(a[3].Roots, 4), Sha(other[3].Roots, 4));
        }

        // ---- the leaf atlas (the page's own, from GameAssets) and the shaders

        [Test]
        public void TheLeafAtlasIsThePagesBytesInTheRowOrderThePageUploads()
        {
            Assert.IsTrue(Hacs.Assets.GameAssets.Has(PlantField.LeafAtlasKey), "the manifest has the leaf atlas");
            Texture2D atlas = PlantField.LeafAtlas(out bool placeholder);
            Assert.IsFalse(placeholder, "the page's atlas, not the stand-in");
            // (the page's 1536, unless the active target's import caps it: the iPhone takes it at 1024, compressed, so its bytes are not the page's)
            int cap = TextureCap.Of("Assets/Hacs/GameAssets/env/leaf-atlas.png");
            Assert.AreEqual(System.Math.Min(1536, cap), atlas.width);
            Assert.AreEqual(System.Math.Min(1536, cap), atlas.height);
            Assert.Greater(atlas.mipmapCount, 1, "mipmapped as trees.js's is");
            if (cap < 1536) Assert.Pass("capped to " + cap + " on " + UnityEditor.EditorUserBuildSettings.activeBuildTarget + ": the page's bytes are checked on the PC");
            Color32[] pixels = atlas.GetPixels32();
            var bytes = new byte[pixels.Length * 4];
            for (int i = 0; i < pixels.Length; i++) { bytes[i * 4] = pixels[i].r; bytes[i * 4 + 1] = pixels[i].g; bytes[i * 4 + 2] = pixels[i].b; bytes[i * 4 + 3] = pixels[i].a; }
            // (Unity's row 0 is the page's row 0: v = 0.) 9,437,184 bytes, checked on both ends when the page gave them.
            Assert.AreEqual(9437184, bytes.Length);
            using (SHA256 sha = SHA256.Create())
            {
                var text = new System.Text.StringBuilder();
                foreach (byte b in sha.ComputeHash(bytes)) text.Append(b.ToString("x2"));
                Assert.AreEqual("68e9ad7d66222c266c886ce0c94137479aefefaf02eea618676eb5bf8a229a29", text.ToString());
            }
        }

        [Test]
        public void TheFourShadersCompile()
        {
            foreach (string name in new[] { "Hacs/Grass", "Hacs/Crowns", "Hacs/Trunks", "Hacs/Rocks" })
            {
                Shader shader = Shader.Find(name);
                Assert.IsNotNull(shader, name);
                Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader), name + " has a compile error");
            }
        }

        [Test]
        public void ThePlaceholderAtlasIsTheFallbackOnly()
        {
            Texture2D stand = PlantField.PlaceholderAtlas();
            Assert.AreEqual(128, stand.width);
            UnityEngine.Object.DestroyImmediate(stand);
        }

        // The JS number of "<text> <hex bits>" (the golden's f64 format).
        private static double ParseBits(string text)
        {
            string hex = text.Substring(text.LastIndexOf(' ') + 1);
            return BitConverter.Int64BitsToDouble(Convert.ToInt64(hex, 16));
        }
    }
}
