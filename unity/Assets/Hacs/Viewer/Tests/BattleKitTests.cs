using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice P1b, the men's kit: the Pyongyang flagship's cast as the sidecar makes it (Node needed), every man's body built as the live game builds it
    /// (<see cref="BodyRenderer.DressCrowd"/>): each crowd template stands in its lofted kit, none is left in the bare crowd skin, and so every outfit
    /// kind of the cast is drawn.
    /// </summary>
    public class BattleKitTests
    {
        private static Shader ArmourShader => Shader.Find(BattleViewer.ArmourShader) ?? throw new InvalidOperationException("no Hacs/Armour");

        [TestCase("battle-pyongyang", 74)]
        [TestCase("battle-pyongyang-walls", 510)]
        public void EveryOutfitKindOfTheCastIsDrawn(string fight, int men)
        {
            if (!File.Exists(LiveSim.NodePath) && LiveSim.NodePath != "node") Assert.Ignore("no Node at " + LiveSim.NodePath);
            bool was = BodyRenderer.DressCrowd;
            var sim = new LiveSim(Path.Combine(Path.GetTempPath(), "hacs-livesim-kit-test.log"));
            var bodies = new BodyRenderer(null, ArmourShader);
            try
            {
                Assert.IsTrue(sim.WaitHello(20000), "hello: " + sim.Failure);
                sim.StartBout(fight, 1593);
                Assert.IsTrue(sim.WaitStatus(60000), "the start's answer: " + sim.Failure);
                LiveJsFrames bout = sim.Frames;
                Assert.IsTrue(bout.Opened);
                Assert.AreEqual(men, bout.FighterCount);
                BodyRenderer.DressCrowd = true;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                bodies.Build(bout);
                long ms = watch.ElapsedMilliseconds;
                var templates = new HashSet<int>();
                var kinds = new SortedDictionary<string, int>();
                int crowd = 0;
                for (int i = 0; i < bout.FighterCount; i++)
                {
                    FighterInfo info = bout.Fighter(i);
                    Assert.IsNotNull(info.Body, info.Name + " has a body record");
                    Assert.IsNotNull(info.Dress, info.Name + " has a dress record");
                    string kind = KindOf(info);
                    kinds[kind] = kinds.TryGetValue(kind, out int count) ? count + 1 : 1;
                    if (!bodies.CrowdMan(i)) { Assert.IsNotNull(bodies.ArmourOf(i), info.Name + " (a lead) in his kit: " + bodies.ArmourNote(i)); continue; }
                    crowd++;
                    templates.Add(info.Colouring);
                }
                TestContext.WriteLine($"{fight}: {men} men, {crowd} of the crowd on {templates.Count} templates, {bodies.CrowdKits} in their kit, built in {ms} ms, {bodies.Vertices} vertices; outfit kinds: {string.Join(", ", KindLines(kinds))}");
                CollectionAssert.IsEmpty(bodies.CrowdKitNotes, "templates the armour pipeline would not make");
                Assert.AreEqual(templates.Count, bodies.CrowdKits, "every crowd template in its kit");
                Assert.Greater(kinds.Count, 3, "the cast's outfit kinds");
            }
            finally
            {
                BodyRenderer.DressCrowd = was;
                bodies.Dispose();
                sim.Dispose();
            }
        }

        private static IEnumerable<string> KindLines(SortedDictionary<string, int> kinds)
        {
            foreach (KeyValuePair<string, int> kind in kinds) yield return kind.Key + " " + kind.Value;
        }

        private static string KindOf(FighterInfo info) => info.Dress.Kind.Length > 0 ? info.Dress.Kind : "(none)";
    }
}
