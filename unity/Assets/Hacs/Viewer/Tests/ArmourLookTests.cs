using System;
using System.IO;
using System.Threading.Tasks;
using Hacs.Sim;
using Hacs.Viewer.Env;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The drawn armour's look and its cost at open (slice G4-W1d). Each test holds a number or a rule of the page's against what the viewer does with it:
    /// the skin part is single-sided and the rest double-sided (render.js skinParts: toon.js doubleSided is applied to everything but skinMesh), the official look's steel
    /// roughness (probe-lite.js steel(): `options.roughness ?? 0.24`, the lacquer's 0.3 if a lacquered kit), the hall's steel picture's schedule (probe-lite.js beforeFrame:
    /// frames 3 and 90, then eight metres on and ninety frames on), and the build on worker threads making the pipeline's arrays exactly.
    /// </summary>
    public class ArmourLookTests
    {
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");
        private static RecordedJsFrames Replay(string key) => RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", key + ".bytes"));
        private static Shader ArmourShader => Shader.Find(BattleViewer.ArmourShader) ?? throw new InvalidOperationException("no Hacs/Armour");

        /// <summary>The duel's men as the renderer builds them (their materials live until <paramref name="act"/> returns).</summary>
        private static void Build(bool parallel, Action<ArmourSkin[]> act)
        {
            RecordedJsFrames source = Replay("duel");
            bool was = BodyRenderer.ParallelArmour;
            BodyRenderer.ParallelArmour = parallel;
            var bodies = new BodyRenderer(null, ArmourShader);
            try
            {
                bodies.Build(source);
                var skins = new ArmourSkin[source.FighterCount];
                for (int i = 0; i < skins.Length; i++) skins[i] = bodies.ArmourOf(i);
                act(skins);
            }
            finally
            {
                BodyRenderer.ParallelArmour = was;
                bodies.Dispose();
            }
        }

        [Test]
        public void OnlyTheBodysSkinPartIsSingleSided()
        {
            int body = 0, others = 0;
            Build(true, skins =>
            {
                foreach (ArmourSkin skin in skins)
                {
                    Assert.NotNull(skin);
                    for (int p = 0; p < skin.Materials.Length; p++)
                    {
                        float cull = skin.Materials[p].GetFloat("_Cull");
                        if (skin.Split.Parts[p].Role == SplitRole.Body) { Assert.AreEqual((float)CullMode.Back, cull, "the skin: three's FrontSide (render.js skinMesh)"); body++; }
                        else { Assert.AreEqual((float)CullMode.Off, cull, skin.Split.Parts[p].Role + ": doubleSided (render.js :3047, :3082, :3094, :3100, :3108)"); others++; }
                    }
                }
            });
            Assert.Greater(others, 0, "the duel's armour has parts that are double-sided");
            Debug.Log($"ArmourLook: {body} skin part(s) single-sided, {others} other parts double-sided");
        }

        [Test]
        public void TheOfficialLooksSteelIsTheProbeLitesRoughnessNotTheClassics()
        {
            // the page's numbers: steelMaterial (wardrobe.js :230) metalness 0.9 and WARDROBE.steel roughness 0.26 for the classic look; probe-lite.js steel() 0.9 and
            // clamp(options.roughness ?? 0.24, 0.1, 1) for the official one, options.roughness the lacquered kit's 0.3 (render.js :2713)
            Assert.AreEqual(0.24, ArmourSkins.OfficialSteelRoughness(false), 0);
            Assert.AreEqual(0.3, ArmourSkins.OfficialSteelRoughness(true), 0);
            Assert.AreEqual(0.26, SplitMaterials.SteelRoughness, 0, "the classic look's (WARDROBE.steel)");
            Assert.AreEqual(0.9, SplitMaterials.SteelMetalness, 0);
            // (the duel's two men wear tiles throughout, so the steel material is made here as the draw makes it)
            foreach (bool lacquer in new[] { false, true })
            {
                var steel = SplitMaterials.Make(ArmourShader, SplitRole.Steel, null, null, false, lacquer);
                ArmourSkins.DrawState(steel, SplitRole.Steel, lacquer);
                Assert.AreEqual(1f, steel.GetFloat("_Mode"));
                Assert.AreEqual((float)(lacquer ? 0.3 : 0.24), steel.GetFloat("_OfficialRoughness"), 0, "the official look's steel (lacquer: " + lacquer + ")");
                Assert.AreEqual((float)(lacquer ? SplitMaterials.LacquerRoughness : SplitMaterials.SteelRoughness), steel.GetFloat("_Roughness"), 0, "and the classic look's, as the material carries it");
                UnityEngine.Object.DestroyImmediate(steel);
            }
            Build(true, skins =>
            {
                foreach (ArmourSkin skin in skins)
                    foreach (Material m in skin.Materials)
                        if (m.GetFloat("_Mode") != 1f) Assert.Less(m.GetFloat("_OfficialRoughness"), 0f, "only steel has an official roughness of its own (a tile's is the polish, the same in both looks)");
            });
        }

        [Test]
        public void AHallsSteelIsPicturedAtTheFirstAndNinetiethFrameAndWhenTheFightMovesOn()
        {
            Vector2? shotAt = null;
            int shotFrame = 0;
            var taken = new System.Collections.Generic.List<int>();
            for (int frame = 1; frame <= 400; frame++)
            {
                // the fight walks 0.1 m a frame along x: eight metres is 80 frames
                var fight = new Vector2(0.1f * frame, 0);
                if (!EnvRig.MirrorDue(frame, shotFrame, shotAt, fight)) continue;
                taken.Add(frame);
                shotAt = fight;
                shotFrame = frame;
            }
            // the first and the ninetieth, then the first frame more than ninety on from the last with the fight over eight metres from where it was (91 frames, 9.1 m), and so on
            Assert.AreEqual(EnvRig.MirrorFirstA, taken[0]);
            Assert.AreEqual(EnvRig.MirrorFirstB, taken[1]);
            for (int k = 2; k < taken.Count; k++)
            {
                Assert.Greater(taken[k] - taken[k - 1], EnvRig.MirrorRest, "ninety frames between two, at the least");
                Assert.Greater(0.1f * (taken[k] - taken[k - 1]), EnvRig.MirrorMoved, "and the fight eight metres on");
            }
            Assert.GreaterOrEqual(taken.Count, 4);
            // a fight that stays does not take another
            Assert.IsFalse(EnvRig.MirrorDue(300, 90, new Vector2(0, 0), new Vector2(7.9f, 0)));
            Assert.IsTrue(EnvRig.MirrorDue(300, 90, new Vector2(0, 0), new Vector2(8.1f, 0)));
            Assert.IsFalse(EnvRig.MirrorDue(150, 90, new Vector2(0, 0), new Vector2(50, 0)), "not within the ninety frames");
        }

        private static void Same(float[] a, float[] b, string what)
        {
            if (a == null || b == null) { Assert.AreEqual(a == null, b == null, what + " null"); return; }
            Assert.AreEqual(a.Length, b.Length, what + " length");
            for (int i = 0; i < a.Length; i++)
                if (BitConverter.SingleToInt32Bits(a[i]) != BitConverter.SingleToInt32Bits(b[i])) Assert.Fail(what + "[" + i + "] " + a[i] + " against " + b[i]);
        }

        [Test]
        public void TheArmourBuiltOnWorkerThreadsIsTheArraysOfTheMainThread()
        {
            ArmourSkin[] one = null, many = null;
            // (the arrays outlive the renderer; the materials do not, and are not read)
            Build(false, skins => one = skins);
            Build(true, skins => many = skins);
            int men = 0;
            for (int i = 0; i < one.Length; i++)
            {
                Assert.AreEqual(one[i] == null, many[i] == null, "man " + i);
                if (one[i] == null) continue;
                FitFinal a = one[i].Paint.Final, b = many[i].Paint.Final;
                string k = "man " + i + " ";
                Assert.AreEqual(a.Vertices, b.Vertices, k + "vertices");
                Assert.AreEqual(a.HiddenTriangles, b.HiddenTriangles, k + "hidden triangles");
                Assert.AreEqual(a.Indices, b.Indices, k + "indices");
                Assert.AreEqual(a.Regions, b.Regions, k + "regions");
                Assert.AreEqual(a.Rigid, b.Rigid, k + "rigid");
                Assert.AreEqual(a.SkinIndex, b.SkinIndex, k + "skin indices");
                Same(a.Positions, b.Positions, k + "positions");
                Same(a.Normals, b.Normals, k + "normals");
                Same(a.Uvs, b.Uvs, k + "uvs");
                Same(a.SkinWeight, b.SkinWeight, k + "skin weights");
                Same(a.Sway, b.Sway, k + "sway");
                Same(a.Air, b.Air, k + "air");
                Same(a.FallOff, b.FallOff, k + "fall off");
                Same(a.FallWay, b.FallWay, k + "fall way");
                Same(one[i].Paint.Colors, many[i].Paint.Colors, k + "painted colours");
                Assert.AreEqual(one[i].Paint.Parts.TriangleTarget, many[i].Paint.Parts.TriangleTarget, k + "each triangle's part");
                men++;
            }
            Assert.AreEqual(2, men, "the knight and the samurai");
        }

        [Test]
        public void TwoMenBuiltAtOnceAreEachWhatTheyAreBuiltAlone()
        {
            // the pipeline itself (not the renderer's use of it): two threads at once against one then the other
            RecordedJsFrames duel = Replay("duel");
            BaseRig[] rigs = BaseRig.Shared();
            FighterInfo[] info = { duel.Fighter(0), duel.Fighter(1) };
            ArmourDress[] dress = { ArmourPipeline.DressOf(info[0].Dress), ArmourPipeline.DressOf(info[1].Dress) };
            BaseRig Rig(int i) => rigs[info[i].Body.Has(BodyRecord.Female) ? 1 : 0];
            FitFinal[] alone = { ArmourPipeline.Build(info[0].Body, dress[0], Rig(0)), ArmourPipeline.Build(info[1].Body, dress[1], Rig(1)) };
            for (int round = 0; round < 3; round++)
            {
                Task<FitFinal> a = Task.Run(() => ArmourPipeline.Build(info[0].Body, dress[0], Rig(0)));
                Task<FitFinal> b = Task.Run(() => ArmourPipeline.Build(info[1].Body, dress[1], Rig(1)));
                FitFinal[] both = { a.Result, b.Result };
                for (int i = 0; i < 2; i++)
                {
                    Same(alone[i].Positions, both[i].Positions, "round " + round + " man " + i + " positions");
                    Same(alone[i].Normals, both[i].Normals, "round " + round + " man " + i + " normals");
                    Same(alone[i].SkinWeight, both[i].SkinWeight, "round " + round + " man " + i + " weights");
                    Same(alone[i].Sway, both[i].Sway, "round " + round + " man " + i + " sway");
                    Assert.AreEqual(alone[i].Indices, both[i].Indices, "round " + round + " man " + i + " indices");
                    Assert.AreEqual(alone[i].Regions, both[i].Regions, "round " + round + " man " + i + " regions");
                }
            }
        }
    }
}
