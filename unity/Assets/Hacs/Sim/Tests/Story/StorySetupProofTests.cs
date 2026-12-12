// B3-S2's proof that the C# setups are the source's: each battle's Setup(life, seed) in C# (from StoryNorthLife.Life, the census corpus' hero: a soldier
// of the front rank), made into a world by createWorld, is the world the JS's recorded createWorld call makes (the corpus fight `story:<id>` at seeds 1-4,
// recorded by ORC: unity/Tools~/probes-b3-story.mjs --record). The two are compared by value, as the sha256 of the world's snapshot (SnapshotCodec.Save:
// every man's inputs, corner, kit and place, the sides, the arena and its works, the formations' orders, the guns) over the same serialised form.
//
// The recorded calls are too large to commit (9 MB): StorySetupGolden holds each one's sha256 as made from the recorded call (HACS_STORY_REC=<folder of
// fights>, which also compares the C# setup with the recorded call there and then, and writes <folder>/setup-golden.txt: the table to commit). Pyongyang
// waits on B7 (its ground table, places/pyongyang.js pyongyangPlan().outside) and suppression on B3-S (cast.js:288 starvedRebel): Inconclusive, each naming
// its need, until the lane lands.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Hacs.Game.Story;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class StorySetupProofTests
    {
        public static readonly string[] Ids = { "suppression", "wokou", "pyongyang", "byeokjegwan", "ulsan", "liaodong", "sarhu", "hunriver" };

        public static IEnumerable<TestCaseData> Cases()
        {
            foreach (string id in Ids) for (int seed = 1; seed <= 4; seed++) yield return new TestCaseData(id, seed).SetName("Setup_" + id + "_seed" + seed);
        }

        internal static string Fight(string id, int seed) => "corpus-story-" + id + (seed == 1 ? "" : "@" + seed);

        internal static string Sha(World world, SnapshotCodec codec)
        {
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(codec.Save(world).ToJson()));
            var hex = new StringBuilder();
            foreach (byte b in bytes) hex.Append(b.ToString("x2"));
            return hex.ToString();
        }

        /// <summary>The world of battle `id` at `seed` as the C# setup makes it (tools/storynorth.js's soldier of the front rank, as probe/corpus.mjs story:&lt;id&gt;).</summary>
        internal static World FromSetup(string id, int seed)
        {
            StoryBattle battle = StoryBattleFixture.Battle(id);
            JsValue life = StoryBattleFixture.Life(battle, "soldier", "front");
            return StoryBattleFixture.Made(battle.Setup(life, seed));
        }

        [TestCaseSource(nameof(Cases))]
        public void TheCSharpSetupMakesTheWorldTheRecordedCallMakes(string id, int seed)
        {
            string folder = Environment.GetEnvironmentVariable("HACS_STORY_REC");
            World world;
            try
            {
                world = FromSetup(id, seed);
            }
            catch (NotPortedException e)
            {
                Assert.Inconclusive(id + " seed " + seed + " waits: " + e.Message);
                return;
            }
            var codec = new SnapshotCodec(StoryBattleFixture.T);
            string made = Sha(world, codec);
            if (!string.IsNullOrEmpty(folder))
            {
                string dir = Path.Combine(folder, Fight(id, seed), "world0");
                World recorded = World0Args.Make(StoryBattleFixture.T, dir, 0, out SnapshotCodec recCodec);
                Assert.That(made, Is.EqualTo(Sha(recorded, recCodec)), id + " seed " + seed + ": the C# setup's world is not the recorded call's");
                return;
            }
            Assert.That(StorySetupGolden.Sha.TryGetValue(Fight(id, seed), out string want), Is.True, "no golden for " + Fight(id, seed));
            Assert.That(made, Is.EqualTo(want), id + " seed " + seed + ": the C# setup's world is not the recorded call's");
        }

        /// <summary>Writes <folder>/setup-golden.txt: each recorded fight's world made from its recorded call (C#), as the table StorySetupGolden holds.</summary>
        [Test]
        public void TheGoldenIsTheRecordedCalls()
        {
            string folder = Environment.GetEnvironmentVariable("HACS_STORY_REC");
            if (string.IsNullOrEmpty(folder)) Assert.Ignore("HACS_STORY_REC is not set: the golden table is written from the recorded calls (unity/Tools~/probes-b3-story.mjs --record)");
            var lines = new StringBuilder();
            foreach (string id in Ids)
            {
                for (int seed = 1; seed <= 4; seed++)
                {
                    string fight = Fight(id, seed);
                    try
                    {
                        World recorded = World0Args.Make(StoryBattleFixture.T, Path.Combine(folder, fight, "world0"), 0, out SnapshotCodec codec);
                        lines.Append("            [\"").Append(fight).Append("\"] = \"").Append(Sha(recorded, codec)).Append("\",\n");
                    }
                    catch (Exception e)
                    {
                        TestContext.Progress.WriteLine(fight + ": the recorded call is not made in C#: " + e.GetType().Name + ": " + e.Message);
                    }
                }
            }
            File.WriteAllText(Path.Combine(folder, "setup-golden.txt"), lines.ToString());
        }
    }
}
