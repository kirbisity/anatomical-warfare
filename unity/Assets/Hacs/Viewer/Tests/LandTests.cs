using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Hacs.Viewer.Land;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice L2, the official look's land, against Tests/Golden/land.json (unity/Tools~/golden/land.mjs): the noise, the lie of the fought ground, the height field, the sun past the
    /// hills, the near map (512x512 values and the cover bytes) and the disc's arrays, all run by src/env/ itself. Counts, indices and hashes exact; the doubles' differences are printed
    /// (they are the runtime's last-ulp trigonometry and pow, never a different formula) and held to 1e-9.
    /// </summary>
    public class LandTests
    {
        [Serializable] private class RandomG { public double seed; public string values; }
        [Serializable] private class NoiseG
        {
            public RandomG[] random;
            public string points, value, fbm, sampled, reads, read;
            public int[] seeds, wraps, octaves, ridge, sample, readChannels;
            public int tableSize;
            public string tableSha;
        }
        [Serializable] private class LieG
        {
            public string place, points, height, heights, at, heightsSha;
            public double halfX, halfZ, @base;
            public bool ring, soft, has;
            public string[] rolls;
            public double[] size, cells;
            public int heightCount;
            public int[] atNull;
        }
        [Serializable] private class HeightG { public string place, points, heights, woods; public double halfX, halfZ; public bool lie; public double[] keepOut; public int woodsSeedStep; }
        [Serializable] private class SunEntry { public double[] sun; public string lit; }
        [Serializable] private class SunG { public string place, points; public double halfX, halfZ; public SunEntry[] entries; }
        [Serializable] private class NearG
        {
            public string place, footprints, shadows, valuesSha, sampled, coverSha, coverSampled, sums, coverSums;
            public double halfX, halfZ;
            public double[] keepOut, sun;
            public int footprintCount, shadowCount, valueCount, fine;
            public int[] sample, coverSample;
        }
        [Serializable] private class MeshG
        {
            public string place, positionSha, normalSha, shadeSha, woodsSha, indexSha, position, normal, shade, woods, index;
            public double halfX, halfZ;
            public double[] keepOut, sun;
            public int vertexCount, indexCount;
            public int[] picked, pickedIndex;
        }
        [Serializable] private class Golden
        {
            public int mapHalf, mapSize;
            public NoiseG noise;
            public LieG[] lie;
            public HeightG[] heights;
            public SunG[] sunPast;
            public NearG[] near;
            public MeshG[] mesh;
        }

        private static readonly Golden G = JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Tests", "Golden", "land.json")));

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

        private static string Sha(Array typed)
        {
            var bytes = new byte[Buffer.ByteLength(typed)];
            Buffer.BlockCopy(typed, 0, bytes, 0, bytes.Length);
            using (SHA256 sha = SHA256.Create())
            {
                var text = new StringBuilder();
                foreach (byte b in sha.ComputeHash(bytes)) text.Append(b.ToString("x2"));
                return text.ToString();
            }
        }

        private const double Tolerance = 1e-9;

        /// <summary>Compares two double arrays: counts the bit-exact ones, holds the worst difference to the tolerance, and says both.</summary>
        private static void Same(double[] want, double[] got, string what, double tolerance = Tolerance)
        {
            Assert.AreEqual(want.Length, got.Length, what + " length");
            int exact = 0;
            double worst = 0;
            for (int i = 0; i < want.Length; i++)
            {
                if (BitConverter.DoubleToInt64Bits(want[i]) == BitConverter.DoubleToInt64Bits(got[i])) exact++;
                worst = Math.Max(worst, Math.Abs(want[i] - got[i]));
            }
            Debug.Log("[land] " + what + ": " + exact + "/" + want.Length + " bit-exact, worst " + worst.ToString("g3"));
            Assert.LessOrEqual(worst, tolerance, what + ": the worst difference");
        }

        // ---- noise.js

        [Test]
        public void TheSeededGeneratorIsMulberry32BitForBit()
        {
            foreach (RandomG r in G.noise.random)
            {
                double[] want = F64(r.values);
                EnvNoise.Generator next = EnvNoise.Random(r.seed);
                for (int i = 0; i < want.Length; i++) Assert.AreEqual(BitConverter.DoubleToInt64Bits(want[i]), BitConverter.DoubleToInt64Bits(next.Next()), "seed " + r.seed + " draw " + i);
            }
        }

        [Test]
        public void ValueNoiseAndFbmAreTheSources()
        {
            double[] points = F64(G.noise.points);
            int n = points.Length / 2;
            var value = new double[n];
            var fbm = new double[n];
            for (int i = 0; i < n; i++)
            {
                value[i] = EnvNoise.Value(points[i * 2], points[i * 2 + 1], G.noise.seeds[i], G.noise.wraps[i]);
                fbm[i] = EnvNoise.Fbm(points[i * 2], points[i * 2 + 1], G.noise.seeds[i], G.noise.octaves[i], G.noise.ridge[i] == 1, G.noise.wraps[i]);
            }
            Same(F64(G.noise.value), value, "envValueNoise", 1e-12);
            Same(F64(G.noise.fbm), fbm, "envFbm", 1e-12);
        }

        [Test]
        public void TheNoisePictureIsTheSourcesFloat32Table()
        {
            float[] table = EnvNoise.Values();
            Assert.AreEqual(G.noise.tableSize, table.Length);
            float[] want = F32(G.noise.sampled);
            for (int i = 0; i < want.Length; i++) Assert.AreEqual(want[i], table[G.noise.sample[i]], "sample " + G.noise.sample[i]);
            Assert.AreEqual(G.noise.tableSha, Sha(table), "the whole table's hash");
        }

        [Test]
        public void TheNoiseReadOnTheProcessorIsTheSources()
        {
            double[] reads = F64(G.noise.reads);
            var got = new double[reads.Length / 2];
            for (int i = 0; i < got.Length; i++) got[i] = EnvNoise.At(reads[i * 2], reads[i * 2 + 1], G.noise.readChannels[i]);
            Same(F64(G.noise.read), got, "envNoiseAt", 1e-12);
        }

        // ---- lie.js

        private static LieArena ArenaOf(LieG c) => LieArena.Of(c.halfX, c.halfZ, c.ring, c.soft);

        [Test]
        public void TheLieOfEachPlaceIsTheSources()
        {
            int fields = 0;
            foreach (LieG c in G.lie)
            {
                string at = c.place + " " + c.halfX + "x" + c.halfZ + (c.ring ? " ring" : "") + (c.soft ? " soft" : "");
                LandPlace place = LandPlaces.Find(c.place);
                Assert.NotNull(place, at);
                LieField field = EnvLie.Of(place, ArenaOf(c));
                Assert.AreEqual(c.has, field != null, at + ": has a lie");
                double[] points = F64(c.points);
                var heights = new double[points.Length / 2];
                for (int i = 0; i < heights.Length; i++) heights[i] = EnvLie.Height(place, points[i * 2], points[i * 2 + 1]);
                Same(F64(c.height), heights, at + " envLieHeight", 1e-12);
                for (int l = 0; l < place.Layers.Length; l++)
                {
                    var rolls = new double[heights.Length];
                    for (int i = 0; i < rolls.Length; i++) rolls[i] = EnvLie.Roll(place, place.Layers[l], l, points[i * 2], points[i * 2 + 1]);
                    Same(F64(c.rolls[l]), rolls, at + " envLieRoll layer " + l, 1e-12);
                }
                if (field == null) continue;
                fields++;
                Assert.AreEqual(c.size[0], field.Size[0], at + " size");
                Assert.AreEqual(c.size[1], field.Size[1], at + " size");
                Assert.AreEqual(c.cells[0], field.Cells[0], at + " cells");
                Assert.AreEqual(c.cells[1], field.Cells[1], at + " cells");
                Assert.AreEqual(c.heightCount, field.Heights.Length, at + " heights");
                Assert.AreEqual(c.@base, field.Base, 1e-12, at + " base");
                if (!string.IsNullOrEmpty(c.heights)) Same(F64(c.heights), field.Heights, at + " field heights", 1e-12);
                else Assert.AreEqual(c.heightsSha, Sha(field.Heights), at + " the field's hash");
                double[] wantAt = F64(c.at);
                for (int i = 0; i < wantAt.Length; i++)
                {
                    bool inside = EnvLie.At(field, points[i * 2], points[i * 2 + 1], out double height);
                    Assert.AreEqual(c.atNull[i] == 0, inside, at + " inside " + i);
                    if (inside) Assert.AreEqual(wantAt[i], height, 1e-12, at + " envLieFieldAt " + i);
                }
            }
            Assert.AreEqual(22, fields, "the golden's fields");
        }

        [Test]
        public void SarhuAndTheRingHaveNoLie_TheFieldHasHalfAMetreOfIt()
        {
            Assert.IsNull(EnvLie.Of(LandPlaces.Find("sarhu"), LieArena.Of(30, 20)), "sarhu's near rolls start at 1 m: the floor is flat");
            Assert.IsNull(EnvLie.Of(LandPlaces.Find("field"), LieArena.Of(30, 20, ring: true)), "a ring has no lie");
            LieField field = EnvLie.Of(LandPlaces.Find("field"), LieArena.Of(40, 24));
            double low = double.MaxValue, high = double.MinValue;
            foreach (double h in field.Heights) { low = Math.Min(low, h); high = Math.Max(high, h); }
            Debug.Log("[land] the field's lie under the mounted pilot's 40 x 24 m floor: " + low.ToString("0.000") + " to " + high.ToString("0.000") + " m");
            Assert.Greater(high - low, 0.5, "feet that stand flat on it would be off the drawn ground by this much");
        }

        // ---- terrain.js

        private static HeightField HeightOf(string place, double halfX, double halfZ, double[] keepOut, bool lie) =>
            new HeightField(LandPlaces.Find(place), keepOut[0], keepOut[1], lie ? EnvLie.Of(LandPlaces.Find(place), LieArena.Of(halfX, halfZ)) : null);

        [Test]
        public void TheHeightFieldAndTheWoodsAreTheSources()
        {
            foreach (HeightG c in G.heights)
            {
                string at = c.place + " " + c.halfX + "x" + c.halfZ + (c.lie ? " lie" : " no lie");
                HeightField height = HeightOf(c.place, c.halfX, c.halfZ, c.keepOut, c.lie);
                double[] points = F64(c.points);
                var got = new double[points.Length / 2];
                var woods = new double[got.Length];
                double seed = LandPlaces.Find(c.place).Seed;
                for (int i = 0; i < got.Length; i++)
                {
                    got[i] = height.At(points[i * 2], points[i * 2 + 1]);
                    woods[i] = EnvTerrain.WoodsAt(points[i * 2], points[i * 2 + 1], seed + i % c.woodsSeedStep);
                }
                Same(F64(c.heights), got, at + " envHeightField");
                Same(F64(c.woods), woods, at + " envWoodsAt");
            }
        }

        [Test]
        public void TheSunPastTheHillsIsTheSources()
        {
            foreach (SunG c in G.sunPast)
            {
                LandPlace place = LandPlaces.Find(c.place);
                double keepX = Math.Max(place.KeepX, c.halfX + 2), keepZ = Math.Max(place.KeepZ, c.halfZ + 2);
                var height = new HeightField(place, keepX, keepZ, EnvLie.Of(place, LieArena.Of(c.halfX, c.halfZ)));
                double[] points = F64(c.points);
                for (int e = 0; e < c.entries.Length; e++)
                {
                    var got = new double[points.Length / 2];
                    for (int i = 0; i < got.Length; i++) got[i] = EnvTerrain.SunPast(height, c.entries[e].sun, points[i * 2], height.At(points[i * 2], points[i * 2 + 1]) + 0.3, points[i * 2 + 1]);
                    Same(F64(c.entries[e].lit), got, c.place + " sun " + e + " envSunPast");
                }
            }
        }

        private static NearShadow[] ShadowsOf(NearG c)
        {
            double[] row = F64(c.shadows);
            var shadows = new NearShadow[c.shadowCount];
            for (int i = 0; i < shadows.Length; i++)
            {
                int at = i * 16;
                shadows[i] = new NearShadow
                {
                    Band = row[at] == 1, X = row[at + 1], Z = row[at + 2], Radius = row[at + 3], Depth = row[at + 4], SunX = row[at + 5], SunZ = row[at + 6], Stretch = row[at + 7],
                    HasOver = row[at + 8] == 1, OverX = row[at + 9], OverZ = row[at + 10], OverRadius = row[at + 11], ToX = row[at + 12], ToZ = row[at + 13], Half = row[at + 14], Tall = row[at + 15],
                };
            }
            return shadows;
        }

        private static NearFootprint[] PrintsOf(NearG c)
        {
            double[] row = F64(c.footprints);
            var prints = new NearFootprint[c.footprintCount];
            for (int i = 0; i < prints.Length; i++) prints[i] = new NearFootprint { X = row[i * 4], Z = row[i * 4 + 1], HalfX = row[i * 4 + 2], HalfZ = row[i * 4 + 3] };
            return prints;
        }

        [Test]
        public void TheNearMapIsTheSources()
        {
            foreach (NearG c in G.near)
            {
                LandPlace place = LandPlaces.Find(c.place);
                var height = HeightOf(c.place, c.halfX, c.halfZ, c.keepOut, true);
                NearMapData map = NearMapBuilder.Build(place, height, c.sun, ShadowsOf(c), PrintsOf(c));
                Assert.AreEqual(G.mapSize, map.Size);
                Assert.AreEqual(c.valueCount, map.Values.Length, c.place);
                Assert.AreEqual(c.fine * c.fine * 4, map.Cover.Length, c.place + " cover");
                // the decimated texels (r height, g grass, b sun, a bare)
                float[] want = F32(c.sampled);
                int exact = 0;
                double worst = 0;
                for (int s = 0; s < c.sample.Length; s++)
                {
                    for (int ch = 0; ch < 4; ch++)
                    {
                        float got = map.Values[c.sample[s] * 4 + ch];
                        if (got == want[s * 4 + ch]) exact++;
                        worst = Math.Max(worst, Math.Abs(got - want[s * 4 + ch]));
                    }
                }
                Debug.Log("[land] " + c.place + " near map samples: " + exact + "/" + want.Length + " exact, worst " + worst.ToString("g3"));
                Assert.LessOrEqual(worst, 1e-5, c.place + " near map samples");
                byte[] wantCover = Convert.FromBase64String(c.coverSampled);
                int coverOff = 0;
                for (int s = 0; s < c.coverSample.Length; s++)
                    for (int ch = 0; ch < 4; ch++)
                        coverOff += Math.Abs(map.Cover[c.coverSample[s] * 4 + ch] - wantCover[s * 4 + ch]);
                Assert.AreEqual(0, coverOff, c.place + " cover samples: bytes off");
                Assert.AreEqual(c.valuesSha, Sha(map.Values), c.place + " the map's hash");
                Assert.AreEqual(c.coverSha, Sha(map.Cover), c.place + " the cover's hash");
            }
        }

        [Test]
        public void TheDiscIsTheSources()
        {
            foreach (MeshG c in G.mesh)
            {
                LandPlace place = LandPlaces.Find(c.place);
                HeightField height = HeightOf(c.place, c.halfX, c.halfZ, c.keepOut, true);
                DiscData disc = DiscBuilder.Build(place, height, c.sun);
                Assert.AreEqual(c.vertexCount, disc.Shade.Length, c.place);
                Assert.AreEqual(c.indexCount, disc.Index.Length, c.place);
                Assert.AreEqual(c.indexSha, Sha(disc.Index), c.place + " indices");
                float[] position = F32(c.position), normal = F32(c.normal), shade = F32(c.shade), woods = F32(c.woods);
                double worst = 0;
                for (int s = 0; s < c.picked.Length; s++)
                {
                    int v = c.picked[s];
                    for (int k = 0; k < 3; k++)
                    {
                        worst = Math.Max(worst, Math.Abs(disc.Position[v * 3 + k] - position[s * 3 + k]));
                        worst = Math.Max(worst, Math.Abs(disc.Normal[v * 3 + k] - normal[s * 3 + k]));
                    }
                    worst = Math.Max(worst, Math.Abs(disc.Shade[v] - shade[s]));
                    worst = Math.Max(worst, Math.Abs(disc.Woods[v] - woods[s]));
                }
                Debug.Log("[land] " + c.place + " disc samples: worst " + worst.ToString("g3") + (c.positionSha == Sha(disc.Position) ? ", positions bit-exact" : ", positions differ in bits"));
                Assert.LessOrEqual(worst, 1e-5, c.place + " disc samples");
                Assert.AreEqual(c.positionSha, Sha(disc.Position), c.place + " positions");
                Assert.AreEqual(c.normalSha, Sha(disc.Normal), c.place + " normals");
                Assert.AreEqual(c.shadeSha, Sha(disc.Shade), c.place + " shade");
                Assert.AreEqual(c.woodsSha, Sha(disc.Woods), c.place + " woods");
            }
        }

        // ---- the Unity side

        [Test]
        public void TheUnityDiscIsMirroredAndStillFacesUp()
        {
            MeshG c = G.mesh[0];
            LandPlace place = LandPlaces.Find(c.place);
            DiscData disc = DiscBuilder.Build(place, HeightOf(c.place, c.halfX, c.halfZ, c.keepOut, true), c.sun);
            Mesh mesh = LandMeshes.Disc(disc);
            try
            {
                Assert.AreEqual(c.vertexCount, mesh.vertexCount);
                Vector3[] points = mesh.vertices;
                int[] triangles = mesh.triangles;
                Assert.AreEqual(-disc.Position[2 * 3 + 2], points[2].z, 0f, "z is negated");
                // a triangle of the ring that faces up in the JS (counter-clockwise from above, +y) must face up in Unity (clockwise from above) after the mirror
                int worse = 0;
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    Vector3 n = Vector3.Cross(points[triangles[t + 1]] - points[triangles[t]], points[triangles[t + 2]] - points[triangles[t]]);
                    if (n.y < 0) worse++;
                }
                Assert.AreEqual(0, worse, "triangles facing down");
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void TheLandShaderCompiles()
        {
            Shader shader = Shader.Find("Hacs/Land");
            Assert.NotNull(shader, "Hacs/Land");
            var errors = new StringBuilder();
            foreach (UnityEditor.ShaderMessage message in UnityEditor.ShaderUtil.GetShaderMessages(shader))
                if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) errors.Append(message.platform).Append(" line ").Append(message.line).Append(": ").Append(message.message).Append('\n');
            Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader), "Hacs/Land:\n" + errors);
        }

        [Test]
        public void EveryPlaceThatDrawsItsOwnLandIsDescribed()
        {
            Assert.AreEqual(12, LandPlaces.All.Length);
            foreach (LandPlace p in LandPlaces.All) Assert.Greater(p.Layers.Length, 0, p.Name);
            Assert.NotNull(LandPlaces.Find("field"));
            Assert.NotNull(LandPlaces.Find("sarhu"));
            Assert.IsNull(LandPlaces.Find("ring"));
        }
    }
}
