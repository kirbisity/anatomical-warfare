using System;
using System.IO;
using Hacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The JS renderer's rules for what of a man is drawn and how often he is posed (crowdlod.js, crowdview.js CROWD_VIEW, viewbudget.js,
    /// main.js rebuildViews and poseNowFor), as <see cref="CrowdLod"/> ports them, and <see cref="BodyRenderer"/> keeping them on the recorded fights.
    /// </summary>
    public class CrowdLodTests
    {
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");
        // (what the men are drawn in: with a graphics device a draw without a material throws)
        private static Material SkinMaterial() => new Material(Shader.Find("Hacs/Skinned")) { enableInstancing = true };
        private static RecordedJsFrames Load(string key) => RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", key + ".bytes"));

        // ---- crowdlod.js

        [Test]
        public void PastALimitStaysPastUntilTheMarginInside()
        {
            Assert.IsFalse(CrowdLod.PastLimit(12, false, 12, 1.5), "at the line: not past");
            Assert.IsTrue(CrowdLod.PastLimit(12.01, false, 12, 1.5));
            Assert.IsTrue(CrowdLod.PastLimit(11, true, 12, 1.5), "once past, still past inside the line");
            Assert.IsFalse(CrowdLod.PastLimit(10.5, true, 12, 1.5), "back at the margin");
        }

        [Test]
        public void ACrowdManGoesFarPast12MetresAndComesBackAt10AndAHalf()
        {
            var draw = new CrowdDraw { Shadow = true };
            CrowdLod.ChooseDraw(ref draw, 11, fallen: false, safe: false, inView: true, inShadow: true);
            Assert.IsFalse(draw.Far);
            CrowdLod.ChooseDraw(ref draw, 13, false, false, true, true);
            Assert.IsTrue(draw.Far, "past CROWD_VIEW.lodDistance");
            CrowdLod.ChooseDraw(ref draw, 11, false, false, true, true);
            Assert.IsTrue(draw.Far, "inside it by less than lodMargin");
            CrowdLod.ChooseDraw(ref draw, 10.4, false, false, true, true);
            Assert.IsFalse(draw.Far);
            CrowdLod.ChooseDraw(ref draw, 7, fallen: true, false, true, true);
            Assert.IsTrue(draw.Far, "a fallen man is far from fallenLodDistance, 6 m");
            CrowdLod.ChooseDraw(ref draw, 30, false, safe: true, true, true);
            Assert.IsFalse(draw.Far, "a protected man is never simplified");
            Assert.IsTrue(draw.Shadow);
        }

        [Test]
        public void ACrowdManOffScreenIsCulledAndFarMenCastNoShadow()
        {
            var draw = new CrowdDraw { Shadow = true };
            CrowdLod.ChooseDraw(ref draw, 5, false, false, inView: false, inShadow: true);
            Assert.IsTrue(draw.Culled);
            CrowdLod.ChooseDraw(ref draw, 5, false, safe: true, inView: false, inShadow: true);
            Assert.IsFalse(draw.Culled, "the protected are drawn wherever they are");
            CrowdLod.ChooseDraw(ref draw, 21, false, false, true, true);
            Assert.IsFalse(draw.Shadow, "past CROWD_VIEW.shadowDistance, 20 m");
            CrowdLod.ChooseDraw(ref draw, 19, false, false, true, true);
            Assert.IsFalse(draw.Shadow, "and stays shadowless within the margin");
            CrowdLod.ChooseDraw(ref draw, 18, false, false, true, true);
            Assert.IsTrue(draw.Shadow);
            CrowdLod.ChooseDraw(ref draw, 8, fallen: true, false, true, true);
            Assert.IsFalse(draw.Shadow, "a fallen man's shadow goes at 7 m");
            CrowdLod.ChooseDraw(ref draw, 5, false, false, true, inShadow: false);
            Assert.IsFalse(draw.Shadow, "outside the shadow camera's box");
        }

        // ---- viewbudget.js

        [Test]
        public void AManIsPosedByHisHeightOnTheScreen()
        {
            PoseBudget high = PoseBudget.High;
            Assert.AreEqual(1, CrowdLod.PoseEvery(high, 200));
            Assert.AreEqual(1, CrowdLod.PoseEvery(high, 80));
            Assert.AreEqual(2, CrowdLod.PoseEvery(high, 79.9));
            Assert.AreEqual(2, CrowdLod.PoseEvery(high, 36));
            Assert.AreEqual(3, CrowdLod.PoseEvery(high, 35));
            Assert.AreEqual(3, CrowdLod.PoseEvery(high, 16));
            Assert.AreEqual(4, CrowdLod.PoseEvery(high, 15));
            Assert.AreEqual(4, CrowdLod.PoseEvery(high, 0));
            Assert.AreEqual(6, CrowdLod.PoseEvery(PoseBudget.Low, 1));
            // on his own beat: (frame + id) % every
            Assert.IsTrue(CrowdLod.PoseDue(1, 7, 3));
            Assert.IsTrue(CrowdLod.PoseDue(3, 7, 2));
            Assert.IsFalse(CrowdLod.PoseDue(3, 7, 3));
            // a fallen man no more often than fallenEvery; the stale and the protected every frame
            Assert.IsFalse(CrowdLod.PoseNow(high, 50, fallen: true, stale: false, safe: false, frame: 1, id: 1), "every 3 when down, not 2");
            Assert.IsTrue(CrowdLod.PoseNow(high, 50, fallen: true, stale: false, safe: false, frame: 2, id: 1));
            Assert.IsTrue(CrowdLod.PoseNow(high, 100, fallen: true, stale: false, safe: false, frame: 1, id: 1), "posed every frame stays so down");
            Assert.IsTrue(CrowdLod.PoseNow(high, 1, false, stale: true, safe: false, frame: 1, id: 0));
            Assert.IsTrue(CrowdLod.PoseNow(high, 1, false, stale: false, safe: true, frame: 1, id: 0));
        }

        [Test]
        public void ScreenSizeIsTheJsLens()
        {
            // viewbudget.js: a 900 px view at the JS's 40 degrees: 900 / (2 tan 20°) px a metre at a metre
            double scale = CrowdLod.ScreenScale(900, 40);
            Assert.AreEqual(900 / (2 * Math.Tan(20 * Math.PI / 180)), scale, 1e-9);
            Assert.AreEqual(scale * 1.8 / 20, CrowdLod.ScreenPx(scale, 1.8, 20), 1e-12);
            Assert.AreEqual(scale * 1.8 / 0.05, CrowdLod.ScreenPx(scale, 1.8, 0), 1e-9, "no nearer than 5 cm");
        }

        // ---- main.js rebuildViews: who is drawn as a crowd

        [Test]
        public void AFightOfEightOrFewerIsDrawnInFull_ABattleAsACrowdWithTwoLeads()
        {
            Assert.IsFalse(CrowdLod.Crowded(8));
            Assert.IsTrue(CrowdLod.Crowded(9));
            var bodies = new BodyRenderer(null);
            try
            {
                bodies.Build(Load("2v2"));
                for (int i = 0; i < 4; i++)
                {
                    Assert.IsTrue(bodies.Lofted(i));
                    Assert.IsFalse(bodies.CrowdMan(i), "a 2v2 is drawn in full");
                }
                Assert.AreEqual(4, bodies.SkinCount);
                RecordedJsFrames battle = Load("sarhu60");
                int red = CrowdLod.LeadOf(battle, 0), blue = CrowdLod.LeadOf(battle, 1);
                Assert.AreEqual(0, battle.Fighter(red).Corner);
                Assert.AreEqual(1, battle.Fighter(blue).Corner);
                for (int i = 0; i < red; i++) Assert.AreNotEqual(0, battle.Fighter(i).Corner, "the lead is the side's first man");
                bodies.Build(battle);
                var templates = new System.Collections.Generic.HashSet<int>();
                for (int i = 0; i < battle.FighterCount; i++)
                {
                    Assert.IsTrue(bodies.Lofted(i));
                    Assert.AreEqual(i != red && i != blue, bodies.CrowdMan(i), "fighter " + i);
                    if (i != red && i != blue) templates.Add(battle.Fighter(i).Template);
                }
                // (crowdview.js crowdShapeKey keeps each man's aptitude and training, so at Sarhu every crowd man is a shape of his own, in the JS too)
                Assert.AreEqual(2 + templates.Count, bodies.SkinCount, "the leads' own skins and one a template");
            }
            finally { bodies.Dispose(); }
        }

        [Test]
        public void TheRendererPosesAndChoosesAsTheJs()
        {
            RecordedJsFrames battle = Load("sarhu60");
            Material skin = SkinMaterial();
            var bodies = new BodyRenderer(skin);
            var cameraObject = new GameObject("test camera");
            try
            {
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.fieldOfView = OrbitRig.FieldOfView;
                camera.aspect = 16f / 9f;
                bodies.Build(battle);
                FrameBuffer frame = battle.CreateBuffer();
                battle.ReadFrame(420, frame);
                // stand back 15 m from the red lead, looking at him
                Vector3 lead = frame.Particle(CrowdLod.LeadOf(battle, 0), P.Pelvis);
                camera.transform.position = lead + new Vector3(0, 3, -15);
                camera.transform.LookAt(lead);
                bodies.Draw(battle, frame, camera);
                int far = 0, near = 0;
                for (int i = 0; i < battle.FighterCount; i++)
                {
                    float distance = (frame.Particle(i, P.Pelvis) - camera.transform.position).magnitude;
                    if (bodies.Culled(i)) continue;
                    if (!bodies.CrowdMan(i)) { Assert.IsFalse(bodies.Far(i), "a lead is never far"); continue; }
                    // (the first choice: no hysteresis yet)
                    bool fallen = FrameFlags.State(frame.Flags[i]) != FrameFlags.Up;
                    Assert.AreEqual(distance > (fallen ? CrowdLod.FallenLodDistance : CrowdLod.LodDistance), bodies.Far(i), "fighter " + i + " at " + distance + " m");
                    if (bodies.Far(i)) far++; else near++;
                }
                TestContext.WriteLine("near " + near + ", far " + far + ", culled " + Culled(bodies, battle) + ", posed " + bodies.PosedMen);
                Assert.Greater(far, 0);
                Assert.Greater(near, 0);
                Assert.AreEqual(battle.FighterCount - Culled(bodies, battle), bodies.PosedMen, "after a seek every man drawn is posed");
                // the next frame: the far, small men rest on their beat
                battle.ReadFrame(421, frame);
                bodies.Draw(battle, frame, camera);
                Assert.Less(bodies.PosedMen, battle.FighterCount - Culled(bodies, battle), "the view budget lets the small men rest");
                bodies.BudgetOn = false;
                battle.ReadFrame(422, frame);
                bodies.Draw(battle, frame, camera);
                Assert.AreEqual(battle.FighterCount - Culled(bodies, battle), bodies.PosedMen, "the budget off: everyone, every frame");
            }
            finally
            {
                bodies.Dispose();
                UnityEngine.Object.DestroyImmediate(cameraObject);
                UnityEngine.Object.DestroyImmediate(skin);
            }
        }

        private static int Culled(BodyRenderer bodies, IFrameSource source)
        {
            int n = 0;
            for (int i = 0; i < source.FighterCount; i++) if (bodies.Culled(i)) n++;
            return n;
        }

        [Test]
        public void TheGpuRowsAreTheJsSkinningMatricesMirrored()
        {
            // the duel, drawn at frame 150 after a seek: the renderer's rows for the first man against his bones worked here as the seek
            // works them (the 30 frames before, then 150) and skinned as three.js does, in the JS's axes
            RecordedJsFrames duel = Load("duel");
            Material skin = SkinMaterial();
            var bodies = new BodyRenderer(skin);
            var cameraObject = new GameObject("test camera");
            try
            {
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.transform.position = new Vector3(0, 2, -6);
                camera.transform.LookAt(new Vector3(0, 1, 0));
                bodies.Build(duel);
                FrameBuffer frame = duel.CreateBuffer();
                duel.ReadFrame(150, frame);
                bodies.Draw(duel, frame, camera);
                BodyRecord knight = duel.Fighter(0).Body;
                var rig = new Rig(knight);
                // (the renderer draws a man in full on the base body when his replay has its record, as the duel's does)
                Assert.NotNull(knight.Base);
                double[] inverses = Skinning.Inverses(BaseBody.Build(knight, BaseRig.Shared()[knight.Has(BodyRecord.Female) ? 1 : 0]).BindFrames);
                BoneFrame[] now = new BoneFrame[Rig.BoneCount], previous = new BoneFrame[Rig.BoneCount];
                var points = new D3[P.Count];
                int from = 150 - BodyRenderer.WarmFrames;
                for (int k = from; k <= 150; k++)
                {
                    duel.ReadFrame(k, frame);
                    for (int p = 0; p < P.Count; p++) points[p] = new D3(frame.Particles[p * 3], frame.Particles[p * 3 + 1], Hacs.Sim.SimSpace.Z(frame.Particles[p * 3 + 2]));
                    rig.BoneFrames(points, now);
                    Rig.CoherentFrames(now, k == from ? null : previous);
                    Array.Copy(now, previous, Rig.BoneCount);
                }
                var matrices = new float[Rig.BoneCount * 16];
                Skinning.BoneMatrices(now, inverses, matrices, 0, new double[32]);
                var rows = new float[Rig.BoneCount * 12];
                bodies.BoneRows(0, rows);
                for (int bone = 0; bone < Rig.BoneCount; bone++)
                {
                    Matrix4x4 js = Matrix4x4.identity, gpu = Matrix4x4.identity;
                    for (int c = 0; c < 4; c++)
                        for (int r = 0; r < 3; r++)
                        {
                            js[r, c] = matrices[bone * 16 + c * 4 + r];
                            gpu[r, c] = rows[bone * 12 + r * 4 + c];
                        }
                    // a point of the JS world, skinned there and drawn (SimSpace), is the drawn point skinned by the GPU's rows
                    var p = new Vector3(0.1f, 1.2f, 0.3f);
                    Vector3 there = js.MultiplyPoint3x4(p);
                    Vector3 here = gpu.MultiplyPoint3x4(new Vector3(p.x, p.y, Hacs.Sim.SimSpace.Z(p.z)));
                    Assert.AreEqual(there.x, here.x, 1e-6f, Rig.Names[bone]);
                    Assert.AreEqual(there.y, here.y, 1e-6f, Rig.Names[bone]);
                    Assert.AreEqual(Hacs.Sim.SimSpace.Z(there.z), here.z, 1e-6f, Rig.Names[bone]);
                }
            }
            finally
            {
                bodies.Dispose();
                UnityEngine.Object.DestroyImmediate(cameraObject);
                UnityEngine.Object.DestroyImmediate(skin);
            }
        }
    }
}
