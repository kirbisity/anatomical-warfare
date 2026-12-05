using System;
using System.IO;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEngine;
using Hacs.Viewer.Env;
using Hacs.Viewer.Env.Drift;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice P1, what falls and drifts in the air (Env/Drift) against Tests/Golden/envdrift.json (unity/Tools~/golden/envdrift.mjs): every kind's seeds, which are the page's envBuildParticles'
    /// own (envRandom(90210), kind after kind), bit for bit, and what envParticlesSet makes of every drift-bearing place under its weather and under rain and snow: the kinds in the air,
    /// their counts at two tiers, their colours. The generated table (gen-drift.mjs) is held to the same counts.
    /// </summary>
    public class EnvDriftTests
    {
        [Serializable] private class KindG { public string name, sha, seeds; public int count; public string[] first, last; }
        [Serializable] private class OutG { public string kind; public bool visible; public int count, colourCount; }
        [Serializable] private class ColourG { public string kind; public int[] hex; }
        [Serializable] private class ScenarioG { public string place, name, weather; public double share; public OutG[] kinds; public ColourG[] colours; }
        [Serializable] private class Golden { public int version; public double seed; public KindG[] kinds; public ScenarioG[] scenarios; }

        private static readonly Golden G = JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Tests", "Golden", "envdrift.json")));

        private static string Sha(float[] values)
        {
            var bytes = new byte[values.Length * 4];
            Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length);
            using (SHA256 sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        private static string Bits(float v) => BitConverter.DoubleToInt64Bits(v).ToString("x16");

        [Test]
        public void TheSeedsAreThePagesOwnBitForBit()
        {
            Assert.AreEqual(G.seed, DriftTables.Seed);
            Assert.AreEqual(G.kinds.Length, DriftTables.Kinds.Length);
            float[][] seeds = DriftSet.Seeds();
            for (int k = 0; k < G.kinds.Length; k++)
            {
                KindG want = G.kinds[k];
                Assert.AreEqual(want.name, DriftTables.Kinds[k].Name, "the kinds' order");
                Assert.AreEqual(want.count, DriftTables.Kinds[k].Count, want.name + " count");
                Assert.AreEqual(want.count * 4, seeds[k].Length, want.name);
                Assert.AreEqual(want.sha, Sha(seeds[k]), want.name + " seeds' hash");
                for (int i = 0; i < want.first.Length; i++) Assert.AreEqual(want.first[i].Substring(want.first[i].IndexOf(' ') + 1), Bits(seeds[k][i]), want.name + " first " + i);
                for (int i = 0; i < want.last.Length; i++) Assert.AreEqual(want.last[i].Substring(want.last[i].IndexOf(' ') + 1), Bits(seeds[k][seeds[k].Length - 4 + i]), want.name + " last " + i);
                // (and the bytes the golden carries: the whole array)
                byte[] bytes = Convert.FromBase64String(want.seeds);
                var all = new float[bytes.Length / 4];
                Buffer.BlockCopy(bytes, 0, all, 0, bytes.Length);
                CollectionAssert.AreEqual(all, seeds[k], want.name + " every seed");
            }
        }

        [Test]
        public void WhatIsInTheAirIsWhatThePageSets()
        {
            foreach (ScenarioG s in G.scenarios)
            {
                EnvWeather weather = EnvLookup.Weather(s.weather) ?? EnvLookup.Weather("clear");
                DriftPlace place = DriftSet.PlaceOf(s.place);
                Assert.NotNull(place, s.place);
                var got = DriftSet.Wanted(place.Entries, weather, s.share);
                int visible = 0;
                foreach (OutG o in s.kinds)
                {
                    DriftWanted found = got.Find(w => w.Kind == o.kind);
                    string at = s.name + " x" + s.share + " " + o.kind;
                    Assert.AreEqual(o.visible, found != null, at + " in the air");
                    if (!o.visible) continue;
                    visible++;
                    Assert.AreEqual(o.count, found.Count, at + " count");
                    Assert.AreEqual(o.colourCount, found.Colours.Length, at + " colours");
                    ColourG want = Array.Find(s.colours, c => c.kind == o.kind);
                    if (want != null) CollectionAssert.AreEqual(want.hex, found.Colours, at + " colours' hex");
                }
                Assert.AreEqual(visible, got.Count, s.name + ": no kind in the air that the page does not have");
            }
        }

        [Test]
        public void TheSengokuWoodHasItsLeavesMotesAndLitter()
        {
            ScenarioG s = Array.Find(G.scenarios, x => x.place == "sengoku" && x.share == 1);
            var kinds = new System.Collections.Generic.List<string>();
            foreach (OutG o in s.kinds) if (o.visible) kinds.Add(o.kind);
            CollectionAssert.AreEquivalent(new[] { "leaves", "motes", "litter" }, kinds, "config.js PLACE_ENV.sengoku.drift");
            Assert.AreEqual(540, Array.Find(s.kinds, o => o.kind == "motes").count, "900 motes at a share of 0.6");
        }

        [Test]
        public void TheGoldenCatchesAWrongSeedAndAWrongShare()
        {
            // a mutation of the seed (the page's 90210, here 90211) must not pass the hash: the check has teeth
            var random = Hacs.Viewer.Land.EnvNoise.Random(90211);
            var wrong = new float[DriftTables.Kinds[0].Count * 4];
            for (int i = 0; i < wrong.Length; i++) wrong[i] = (float)random.Next();
            Assert.AreNotEqual(G.kinds[0].sha, Sha(wrong), "a wrong seed gives other seeds");
            // and a wrong share (a count not floored, here 0.6 taken as 0.5) gives another count of motes
            DriftPlace sengoku = DriftSet.PlaceOf("sengoku");
            var mutated = new DriftEntry[sengoku.Entries.Length];
            for (int i = 0; i < mutated.Length; i++) mutated[i] = new DriftEntry { Kind = sengoku.Entries[i].Kind, Share = sengoku.Entries[i].Kind == "motes" ? 0.5 : sengoku.Entries[i].Share, Colours = sengoku.Entries[i].Colours };
            int motes = DriftSet.Wanted(mutated, EnvLookup.Weather("mist"), 1).Find(w => w.Kind == "motes").Count;
            Assert.AreNotEqual(540, motes);
        }

        [Test]
        public void TheDriftShaderCompiles()
        {
            Shader shader = Shader.Find("Hacs/Drift");
            Assert.NotNull(shader, "Hacs/Drift");
#if UNITY_EDITOR
            Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader), "Hacs/Drift compiles");
#endif
        }
    }
}
