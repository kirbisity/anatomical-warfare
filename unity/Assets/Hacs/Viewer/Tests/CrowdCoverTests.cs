using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Hacs.Viewer.Crowd;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice G9e, the crowd template's cover, far body and shape sharing (Viewer/Crowd/*.cs), against the page's own functions
    /// (Tests/Golden/crowdcover.json, unity/Tools~/golden/crowdcover.mjs): src/crowdview.js coverLayers, simplifyTemplate, clusterColors, keptOf,
    /// topologyOf, withoutVariant, onlyVariant and render.js splitHeads, farTemplate, run on the templates render.js bakeCrowdTemplate makes of the
    /// six census kits' men of sarhu600. The C# runs on the recorded input (every array of the template, whole) and must give the JS's outputs
    /// bit for bit: each output array is compared by the SHA-256 of its little-endian bytes (and its length), the `kept` map whole by the same.
    /// </summary>
    public class CrowdCoverTests
    {
        [Serializable] private class Golden { public int version; public string[] segments; public Constants constants; public int farFacings; public bool farSteelApart; public Units units; public Man[] men; }
        [Serializable] private class Constants { public string coverReach, coverFacing, coverCell, coverPull, coverGap, coverTogether, coverOverMin, coverFollowReach, farCell, farColorStep, farHeadCell; }
        [Serializable]
        private class Units
        {
            public string colors, kept, keptFloat, keptByte, indices, variants, clusterOf, members, farColors;
            public string[] keptArray;
            public Cut[] variantCuts;
            public long topology, topologyOneMore, topologyOtherSegment;
        }
        [Serializable] private class Cut { public string without, only; }
        [Serializable]
        private class Man
        {
            public string kit, corner; public int index, own; public long topology;
            public Input input; public Colouring colouring; public Cover cover; public Split split; public Far far, farther;
        }
        [Serializable]
        private class Input
        {
            public int vertices; public string position, normal, skinIndex, skinWeight, colors, bodyIndex, steelIndex, bodyOutlineIndex, steelOutlineIndex, vertexSegment, variant, bakedOn, frames;
            public int[] frameEnds;
        }
        [Serializable] private class Colouring { public string colors, keptColors, farColors, fartherColors; public long topology; }
        [Serializable] private class Stats { public int covered, hidden, pulled; }
        [Serializable] private class Before { public int bodyIndex, steelIndex, bodyOutlineIndex, steelOutlineIndex; }
        [Serializable] private class Cover { public Stats stats; public Before before; public Digest after; public string kept, keptDigest; }
        [Serializable] private class Split { public Digest template; public Bare bare; }
        [Serializable] private class Bare { public string bodyIndex, steelIndex, bodyOutlineIndex, steelOutlineIndex; }
        [Serializable]
        private class Digest
        {
            public int vertices;
            public string position, normal, skinIndex, skinWeight, colors, bodyIndex, steelIndex, bodyOutlineIndex, steelOutlineIndex, vertexSegment, variant, bakedOn, clusterOf, members;
        }
        [Serializable] private class Far : Digest { public Bare bare; public string cell; }

        private static Golden _golden;
        private static Golden G => _golden ??= JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Tests", "Golden", "crowdcover.json")));

        // ---- reading the golden's buffers, and the digest it compares

        private static byte[] Bytes(string base64) => Convert.FromBase64String(base64);
        private static T[] Arr<T>(string base64, int size) where T : struct
        {
            byte[] bytes = Bytes(base64);
            var a = new T[bytes.Length / size];
            Buffer.BlockCopy(bytes, 0, a, 0, bytes.Length);
            return a;
        }
        private static float[] Floats(string base64) => Arr<float>(base64, 4);
        private static int[] Ints(string base64) => Arr<int>(base64, 4);
        private static int[] Indices16(string base64)
        {
            ushort[] u = Arr<ushort>(base64, 2);
            var r = new int[u.Length];
            for (int i = 0; i < u.Length; i++) r[i] = u[i];
            return r;
        }

        private static string Sha(Array a, int size)
        {
            var bytes = new byte[a.Length * size];
            Buffer.BlockCopy(a, 0, bytes, 0, bytes.Length);
            using (SHA256 sha = SHA256.Create())
            {
                var text = new StringBuilder();
                foreach (byte b in sha.ComputeHash(bytes)) text.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return a.Length.ToString(CultureInfo.InvariantCulture) + ":" + text;
            }
        }

        private static string ShaSegments(short[] segments)
        {
            var b = new sbyte[segments.Length];
            for (int i = 0; i < segments.Length; i++) b[i] = (sbyte)segments[i];
            return Sha(b, 1);
        }

        /// <summary>The page's template as recorded (every array whole).</summary>
        private static CrowdTemplate TemplateOf(Input input)
        {
            byte[] skin8 = Bytes(input.skinIndex);
            var skinIndex = new ushort[skin8.Length];
            for (int i = 0; i < skinIndex.Length; i++) skinIndex[i] = skin8[i];
            sbyte[] seg8 = Arr<sbyte>(input.vertexSegment, 1);
            var segment = new short[seg8.Length];
            for (int i = 0; i < segment.Length; i++) segment[i] = seg8[i];
            double[] frames = Arr<double>(input.frames, 8);
            int bones = frames.Length / 6;
            var t = new CrowdTemplate
            {
                Vertices = input.vertices, Position = Floats(input.position), Normal = Floats(input.normal), SkinIndex = skinIndex, SkinWeight = Floats(input.skinWeight), Colors = Floats(input.colors),
                BodyIndex = Indices16(input.bodyIndex), SteelIndex = Indices16(input.steelIndex), BodyOutlineIndex = Indices16(input.bodyOutlineIndex), SteelOutlineIndex = Indices16(input.steelOutlineIndex),
                VertexSegment = segment, Variant = Bytes(input.variant), BakedOn = Bytes(input.bakedOn),
                FrameOrigin = new double[bones * 3], FrameEnd = new double[bones * 3], FrameHasEnd = new bool[bones],
            };
            for (int b = 0; b < bones; b++)
            {
                t.FrameHasEnd[b] = input.frameEnds[b] != 0;
                for (int a = 0; a < 3; a++)
                {
                    t.FrameOrigin[b * 3 + a] = frames[b * 6 + a];
                    t.FrameEnd[b * 3 + a] = frames[b * 6 + 3 + a];
                }
            }
            return t;
        }

        private static void AssertDigest(string where, Digest want, CrowdTemplate t)
        {
            Assert.AreEqual(want.vertices, t.Vertices, where + " vertices");
            Assert.AreEqual(want.position, Sha(t.Position, 4), where + " position");
            Assert.AreEqual(want.normal, Sha(t.Normal, 4), where + " normal");
            Assert.AreEqual(want.skinIndex, Sha(t.SkinIndex, 2), where + " skinIndex");
            Assert.AreEqual(want.skinWeight, Sha(t.SkinWeight, 4), where + " skinWeight");
            Assert.AreEqual(want.colors, Sha(t.Colors, 4), where + " colors");
            Assert.AreEqual(want.bodyIndex, Sha(t.BodyIndex, 4), where + " bodyIndex");
            Assert.AreEqual(want.steelIndex, Sha(t.SteelIndex, 4), where + " steelIndex");
            Assert.AreEqual(want.bodyOutlineIndex, Sha(t.BodyOutlineIndex, 4), where + " bodyOutlineIndex");
            Assert.AreEqual(want.steelOutlineIndex, Sha(t.SteelOutlineIndex, 4), where + " steelOutlineIndex");
            Assert.AreEqual(want.vertexSegment, ShaSegments(t.VertexSegment), where + " vertexSegment");
            Assert.AreEqual(want.variant, Sha(t.Variant, 1), where + " variant");
            Assert.AreEqual(want.bakedOn, Sha(t.BakedOn, 1), where + " bakedOn");
        }

        private static void AssertFar(string where, Far want, CrowdFarBody f)
        {
            Assert.AreEqual(want.vertices, f.Vertices, where + " vertices");
            Assert.AreEqual(want.position, Sha(f.Position, 4), where + " position");
            Assert.AreEqual(want.normal, Sha(f.Normal, 4), where + " normal");
            Assert.AreEqual(want.skinIndex, Sha(f.SkinIndex, 2), where + " skinIndex");
            Assert.AreEqual(want.skinWeight, Sha(f.SkinWeight, 4), where + " skinWeight");
            Assert.AreEqual(want.colors, Sha(f.Colors, 4), where + " colors");
            Assert.AreEqual(want.bodyIndex, Sha(f.BodyIndex, 4), where + " bodyIndex");
            Assert.AreEqual(want.steelIndex, Sha(f.SteelIndex, 4), where + " steelIndex");
            Assert.AreEqual(want.bodyOutlineIndex, Sha(f.BodyOutlineIndex, 4), where + " bodyOutlineIndex");
            Assert.AreEqual(want.steelOutlineIndex, Sha(f.SteelOutlineIndex, 4), where + " steelOutlineIndex");
            Assert.AreEqual(want.vertexSegment, ShaSegments(f.VertexSegment), where + " vertexSegment");
            Assert.AreEqual(want.variant, f.Variant == null ? "" : Sha(f.Variant, 1), where + " variant");
            Assert.AreEqual(want.clusterOf, Sha(f.ClusterOf, 4), where + " clusterOf");
            Assert.AreEqual(want.members, Sha(f.Members, 4), where + " members");
            if (want.bare == null) { Assert.IsNull(f.Bare, where + " bare"); return; }
            Assert.IsNotNull(f.Bare, where + " bare");
            Assert.AreEqual(want.bare.bodyIndex, Sha(f.Bare.BodyIndex, 4), where + " bare.bodyIndex");
            Assert.AreEqual(want.bare.steelIndex, Sha(f.Bare.SteelIndex, 4), where + " bare.steelIndex");
            Assert.AreEqual(want.bare.bodyOutlineIndex, Sha(f.Bare.BodyOutlineIndex, 4), where + " bare.bodyOutlineIndex");
            Assert.AreEqual(want.bare.steelOutlineIndex, Sha(f.Bare.SteelOutlineIndex, 4), where + " bare.steelOutlineIndex");
        }

        private static long BitsOf(string f64) => Convert.ToInt64(f64.Substring(f64.LastIndexOf(' ') + 1), 16);

        // ---- the tests

        [Test]
        public void TheConfigIsThePages()
        {
            Constants c = G.constants;
            var d = CrowdConfig.Page;
            Assert.AreEqual(BitsOf(c.coverReach), BitConverter.DoubleToInt64Bits(d.CoverReach));
            Assert.AreEqual(BitsOf(c.coverFacing), BitConverter.DoubleToInt64Bits(d.CoverFacing));
            Assert.AreEqual(BitsOf(c.coverCell), BitConverter.DoubleToInt64Bits(d.CoverCell));
            Assert.AreEqual(BitsOf(c.coverPull), BitConverter.DoubleToInt64Bits(d.CoverPull));
            Assert.AreEqual(BitsOf(c.coverGap), BitConverter.DoubleToInt64Bits(d.CoverGap));
            Assert.AreEqual(BitsOf(c.coverTogether), BitConverter.DoubleToInt64Bits(d.CoverTogether));
            Assert.AreEqual(BitsOf(c.coverOverMin), BitConverter.DoubleToInt64Bits(d.CoverOverMin));
            Assert.AreEqual(BitsOf(c.coverFollowReach), BitConverter.DoubleToInt64Bits(d.CoverFollowReach));
            Assert.AreEqual(BitsOf(c.farCell), BitConverter.DoubleToInt64Bits(d.FarCell));
            Assert.AreEqual(BitsOf(c.farColorStep), BitConverter.DoubleToInt64Bits(d.FarColorStep));
            Assert.AreEqual(BitsOf(c.farHeadCell), BitConverter.DoubleToInt64Bits(d.FarHeadCell));
            Assert.AreEqual(G.farFacings, d.FarFacings);
            Assert.AreEqual(G.farSteelApart, d.FarSteelApart);
            Assert.AreEqual(Rig.Head, CrowdConstants.BoneHead);
        }

        [Test]
        public void TheSmallFunctionsAreThePages()
        {
            Units u = G.units;
            int[] kept = Ints(u.kept);
            float[] colors = Floats(u.colors);
            Assert.AreEqual(u.keptFloat, Convert.ToBase64String(ToBytes(CrowdShape.KeptOf(colors, kept, 3))), "keptOf, three a vertex");
            Assert.AreEqual(u.keptByte, Convert.ToBase64String(CrowdShape.KeptOf(new byte[] { 5, 6, 7, 8, 9, 10 }, new[] { 4, 1 }, 1)), "keptOf, bytes");
            short[] keptShort = CrowdShape.KeptOf(new short[] { 10, -1, 12, 13, 14, 15 }, new[] { 4, 1 }, 1);
            Assert.AreEqual(14, keptShort[0]);
            Assert.AreEqual(-1, keptShort[1]);
            // (The page's keptOf on a plain Array of segment names, null for none: the golden's ['e', null] is -1 for none here.)
            CollectionAssert.AreEqual(new[] { "e", "" }, u.keptArray);
            int[] indices = Ints(u.indices);
            byte[] variants = Bytes(u.variants);
            for (byte variant = 0; variant < 3; variant++)
            {
                Assert.AreEqual(u.variantCuts[variant].without, Convert.ToBase64String(ToBytes(CrowdShape.WithoutVariant(indices, variants, variant))), "withoutVariant " + variant);
                Assert.AreEqual(u.variantCuts[variant].only, Convert.ToBase64String(ToBytes(CrowdShape.OnlyVariant(indices, variants, variant))), "onlyVariant " + variant);
            }
            var template = new CrowdTemplate
            {
                Vertices = 9, BodyIndex = indices, SteelIndex = new[] { 0, 3, 6 }, BodyOutlineIndex = indices, SteelOutlineIndex = new int[0], Variant = variants,
                VertexSegment = new short[] { 0, -1, 1, -1, -1, 2, -1, -1, -1 },
            };
            Assert.AreEqual(u.topology, (long)CrowdShape.TopologyOf(template), "topologyOf");
            template.Vertices = 10;
            Assert.AreEqual(u.topologyOneMore, (long)CrowdShape.TopologyOf(template), "topologyOf, one more vertex");
            template.Vertices = 9;
            template.VertexSegment = new short[] { 0, 0, 1, -1, -1, 2, -1, -1, -1 };
            Assert.AreEqual(u.topologyOtherSegment, (long)CrowdShape.TopologyOf(template), "topologyOf, another skin mark");
            var far = new CrowdFarBody { Vertices = 3, ClusterOf = Ints(u.clusterOf), Members = Ints(u.members) };
            Assert.AreEqual(u.farColors, Convert.ToBase64String(ToBytes(CrowdShape.ClusterColors(far, colors))), "clusterColors");
        }

        private static byte[] ToBytes(Array a)
        {
            int size = a is float[] || a is int[] ? 4 : 1;
            var bytes = new byte[a.Length * size];
            Buffer.BlockCopy(a, 0, bytes, 0, bytes.Length);
            return bytes;
        }

        [Test]
        public void EveryTemplateOfTheGoldenIsOneShapeWithItsOtherColouring()
        {
            foreach (Man man in G.men)
            {
                CrowdTemplate t = TemplateOf(man.input);
                Assert.AreEqual(man.topology, (long)CrowdShape.TopologyOf(t), man.kit + " topologyOf");
                Assert.AreEqual(man.topology, man.colouring.topology, man.kit + ": the page's two colourings are one topology");
            }
        }

        [Test]
        public void TheCoverPassIsTheJsBitForBit()
        {
            foreach (Man man in G.men)
            {
                CrowdTemplate t = TemplateOf(man.input);
                Assert.AreEqual(man.cover.before.bodyIndex, t.BodyIndex.Length, man.kit + " input");
                int[] kept = CrowdCover.Layers(t);
                string where = man.kit + " cover";
                Assert.AreEqual(man.cover.stats.covered, t.CoverStats.Covered, where + " covered");
                Assert.AreEqual(man.cover.stats.hidden, t.CoverStats.Hidden, where + " hidden");
                Assert.AreEqual(man.cover.stats.pulled, t.CoverStats.Pulled, where + " pulled");
                Assert.AreEqual(man.cover.keptDigest, Sha(kept, 4), where + " kept");
                Assert.AreEqual(man.cover.kept, Convert.ToBase64String(ToBytes(kept)), where + " kept, whole");
                AssertDigest(where, man.cover.after, t);
            }
        }

        [Test]
        public void TheFarBodyAndTheHeadSplitAreTheJsBitForBit()
        {
            foreach (Man man in G.men)
            {
                CrowdTemplate t = TemplateOf(man.input);
                CrowdCover.Layers(t);
                CrowdFarBody far = CrowdShape.FarTemplate(t);
                CrowdFarBody farther = CrowdShape.FarTemplate(t, null, BitConverter.Int64BitsToDouble(BitsOf(man.farther.cell)));
                CrowdShape.SplitHeads(t);
                CrowdShape.SplitHeads(far);
                CrowdShape.SplitHeads(farther);
                AssertDigest(man.kit + " split", man.split.template, t);
                Assert.IsNotNull(t.Bare, man.kit + " has a helmet");
                Assert.AreEqual(man.split.bare.bodyIndex, Sha(t.Bare.BodyIndex, 4), man.kit + " bare.bodyIndex");
                Assert.AreEqual(man.split.bare.steelIndex, Sha(t.Bare.SteelIndex, 4), man.kit + " bare.steelIndex");
                Assert.AreEqual(man.split.bare.bodyOutlineIndex, Sha(t.Bare.BodyOutlineIndex, 4), man.kit + " bare.bodyOutlineIndex");
                Assert.AreEqual(man.split.bare.steelOutlineIndex, Sha(t.Bare.SteelOutlineIndex, 4), man.kit + " bare.steelOutlineIndex");
                AssertFar(man.kit + " far", man.far, far);
                AssertFar(man.kit + " farther", man.farther, farther);
            }
        }

        [Test]
        public void AnotherColouringOfTheShapeIsCutAndMergedAsTheJsDoes()
        {
            foreach (Man man in G.men)
            {
                CrowdTemplate t = TemplateOf(man.input);
                int[] kept = CrowdCover.Layers(t);
                CrowdFarBody far = CrowdShape.FarTemplate(t);
                CrowdFarBody farther = CrowdShape.FarTemplate(t, null, BitConverter.Int64BitsToDouble(BitsOf(man.farther.cell)));
                float[] colors = CrowdShape.KeptOf(Floats(man.colouring.colors), kept, 3);
                Assert.AreEqual(man.colouring.keptColors, Sha(colors, 4), man.kit + " keptOf colours");
                Assert.AreEqual(man.colouring.farColors, Sha(CrowdShape.ClusterColors(far, colors), 4), man.kit + " far colours");
                Assert.AreEqual(man.colouring.fartherColors, Sha(CrowdShape.ClusterColors(farther, colors), 4), man.kit + " farther colours");
            }
        }

        [Test]
        public void TheCoverPassDoesNotTouchWhatItDoesNotOwn()
        {
            // (The outfit as fitted is never moved but where a point is pulled in: the vertices of the body, kept in order, ascending.)
            Man man = G.men[0];
            CrowdTemplate t = TemplateOf(man.input);
            int[] kept = CrowdCover.Layers(t);
            for (int i = 1; i < kept.Length; i++) Assert.Less(kept[i - 1], kept[i], "kept ascends");
            Assert.AreEqual(kept.Length, t.Vertices);
            Assert.AreEqual(kept.Length * 3, t.Position.Length);
            Assert.AreEqual(kept.Length * 4, t.SkinIndex.Length);
        }

        [Test]
        public void TimingOfTheTemplateStage()
        {
            // The page builds 61 templates at sarhu600: what the C# costs for that many of these six, by function (the log line is the report).
            double cover = 0, far = 0, share = 0;
            int built = 0;
            foreach (Man man in G.men)
            {
                CrowdTemplate t = TemplateOf(man.input);
                var sw = Stopwatch.StartNew();
                uint topology = CrowdShape.TopologyOf(t);
                double topologyMs = sw.Elapsed.TotalMilliseconds;
                sw.Restart();
                int[] kept = CrowdCover.Layers(t);
                double coverMs = sw.Elapsed.TotalMilliseconds;
                sw.Restart();
                CrowdFarBody f = CrowdShape.FarTemplate(t);
                double farMs = sw.Elapsed.TotalMilliseconds;
                sw.Restart();
                CrowdShape.SplitHeads(t);
                CrowdShape.SplitHeads(f);
                float[] colors = CrowdShape.KeptOf(Floats(man.colouring.colors), kept, 3);
                CrowdShape.ClusterColors(f, colors);
                double shareMs = sw.Elapsed.TotalMilliseconds;
                UnityEngine.Debug.Log($"G9e timing {man.kit}: topologyOf {topologyMs:F2} ms, coverLayers {coverMs:F1} ms, farTemplate {farMs:F1} ms, splitHeads+keptOf+clusterColors {shareMs:F1} ms ({man.own} vertices, topology {topology})");
                cover += coverMs;
                far += farMs;
                share += shareMs;
                built++;
            }
            UnityEngine.Debug.Log($"G9e timing mean of {built}: coverLayers {cover / built:F1} ms, farTemplate {far / built:F1} ms, the rest {share / built:F1} ms; for 61 templates: {61 * (cover + far + share) / built / 1000:F2} s");
            Assert.Less(61 * (cover + far + share) / built / 1000, 60, "61 templates in a minute, at the most");
        }
    }
}
