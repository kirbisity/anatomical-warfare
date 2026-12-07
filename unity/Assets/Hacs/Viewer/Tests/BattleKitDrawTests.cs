using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice P1c: why the dressed crowd was not seen in P1b's player runs (run3, walls2: `ArgumentOutOfRangeException: submeshIndex out of
    /// range` in BodyRenderer.Flush every frame, which ended the frame's body drawing at the first kit colouring with a man drawn far). Every
    /// skin of the 74-man battle built as the live game builds it is drawn with as many calls as its mesh has submeshes, near and far, and
    /// the cast has kit skins with a far body (the case that threw). Node needed, as <see cref="BattleKitTests"/>.
    /// </summary>
    public class BattleKitDrawTests
    {
        [Test]
        public void EverySkinIsDrawnWithItsOwnSubmeshes()
        {
            if (!File.Exists(LiveSim.NodePath) && LiveSim.NodePath != "node") Assert.Ignore("no Node at " + LiveSim.NodePath);
            Shader armour = Shader.Find(BattleViewer.ArmourShader);
            Assert.IsNotNull(armour, "Hacs/Armour");
            bool was = BodyRenderer.DressCrowd;
            var sim = new LiveSim(Path.Combine(Path.GetTempPath(), "hacs-livesim-kitdraw-test.log"));
            var bodies = new BodyRenderer(null, armour);
            try
            {
                Assert.IsTrue(sim.WaitHello(20000), "hello: " + sim.Failure);
                sim.StartBout("battle-pyongyang", 1593);
                Assert.IsTrue(sim.WaitStatus(60000), "the start's answer: " + sim.Failure);
                BodyRenderer.DressCrowd = true;
                bodies.Build(sim.Frames);
                Assert.Greater(bodies.CrowdKits, 0, "crowd templates in their kit");
                int kitFar = 0;
                for (int s = 0; s < bodies.SkinCount; s++)
                {
                    bodies.DrawCalls(s, far: false, out int nearSubmeshes, out int nearCalls);
                    Assert.AreEqual(nearSubmeshes, nearCalls, "skin " + s + " near: calls against submeshes");
                    bodies.DrawCalls(s, far: true, out int farSubmeshes, out int farCalls);
                    Assert.AreEqual(farSubmeshes, farCalls, "skin " + s + " far: calls against submeshes");
                    if (farSubmeshes > 0 && nearSubmeshes > 1) kitFar++;
                }
                Assert.Greater(kitFar, 0, "kit skins with a far body");
                TestContext.WriteLine($"{bodies.SkinCount} skins, {bodies.CrowdKits} crowd kits, {kitFar} kit skins with a far body");
            }
            finally
            {
                BodyRenderer.DressCrowd = was;
                bodies.Dispose();
                sim.Dispose();
            }
        }
    }
}
