using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Blood.Tests
{
    /// <summary>
    /// Lane 5, round 6: the blood's projectors are on from when they are made and parked under the ground when not shown (round 5: turning one on cost
    /// 3 to 10 ms in the fight). Played through a record, every projector stays on and enabled and keeps its own material; one moved into place from where
    /// it was parked is drawn as one turned on was.
    /// </summary>
    public sealed class BloodDecalTests
    {
        [TestCase("duel-colosseum", "mark", 400, false)]
        [TestCase("sarhu60", "stain", 600, true)]
        public void A_parked_projector_moved_into_place_is_on_and_on_its_material(string name, string kind, int frames, bool openAir)
        {
            // (sarhu60 is fought in the open air, as the battle view puts it. Its pools need the place's real ground, which a test has not: its stains are
            // checked here, the pools by FxCapture's fx18 still)
            float openWas = Shader.GetGlobalFloat(Hacs.Viewer.Env.EnvGlobals.On);
            Shader.SetGlobalFloat(Hacs.Viewer.Env.EnvGlobals.On, openAir ? 1f : 0f);
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Hacs/Viewer/Replays/" + name + ".bytes");
            Assert.NotNull(asset, name);
            IFrameSource source = RecordedJsFrames.FromBytes(asset.bytes);
            var parent = new GameObject("blood test") { hideFlags = HideFlags.DontSave };
            var blood = new ShowcaseBlood(parent.transform) { On = true };
            // (a camera over the fight, as the battle view's: the blood sheds its pools near the camera)
            var eye = new GameObject("blood test eye") { hideFlags = HideFlags.DontSave }.AddComponent<Camera>();
            eye.enabled = false;
            FrameBuffer frame = source.CreateBuffer();
            var decals = new List<ShowcaseBlood.Decal>();
            try
            {
                int shownAt = -1, last = Mathf.Min(frames, source.FrameCount - 1);
                for (int f = 0; f <= last; f++)
                {
                    source.ReadFrame(f, frame);
                    Vector3 middle = Vector3.zero;
                    for (int i = 0; i < frame.FighterCount; i++) middle += frame.Particle(i, Hacs.Sim.P.Pelvis);
                    eye.transform.position = middle / Mathf.Max(1, frame.FighterCount) + new Vector3(0f, 6f, -8f);
                    blood.Update(source, f * source.FrameSeconds, eye);
                    if (blood.Player == null) Assert.Fail(name + ": no wounds record, so no blood to check");
                    blood.Decals(decals);
                    Assert.Greater(decals.Count, 0, name + ": no projectors made");
                    foreach (ShowcaseBlood.Decal d in decals)
                    {
                        if (!d.Live) Assert.Fail($"{name} frame {f}: a {d.Kind} projector was turned off");
                        if (d.Material != d.Expected) Assert.Fail($"{name} frame {f}: a {d.Kind} projector on {d.Material}, not {d.Expected}");
                        if (d.Shown && d.At.y < -1000f) Assert.Fail($"{name} frame {f}: a {d.Kind} projector shown under the ground");
                    }
                    if (shownAt < 0) foreach (ShowcaseBlood.Decal d in decals) if (d.Kind.StartsWith(kind) && d.Shown) { shownAt = f; break; }
                }
                int active = 0; foreach (BloodSim.Pool pool in blood.Player.Blood.Pools) if (pool.Active) active++;
                Assert.GreaterOrEqual(shownAt, 0, $"{name}: no {kind} moved into place in {last} frames ({active} pools active, {blood.PoolsDrawn} drawn, {blood.Player.Blood.StainCount} stains, {blood.Player.Blood.DropCount} drops, time {blood.Player.Time:0.0})");
                // (round 6: taken up again by a new decal manager, every projector stays on, on its material, where it was)
                var before = new List<ShowcaseBlood.Decal>(decals);
                blood.Rebind();
                blood.Decals(decals);
                Assert.AreEqual(before.Count, decals.Count);
                for (int k = 0; k < decals.Count; k++)
                {
                    Assert.IsTrue(decals[k].Live, $"{decals[k].Kind} {k} off after a rebind");
                    Assert.AreEqual(before[k].Material, decals[k].Material);
                    Assert.AreEqual(before[k].At, decals[k].At);
                }
                int parked = 0;
                foreach (ShowcaseBlood.Decal d in decals) if (!d.Shown) parked++;
                Assert.Greater(parked, 0, name + ": nothing parked");
            }
            finally
            {
                blood.Destroy();
                Object.DestroyImmediate(parent);
                Object.DestroyImmediate(eye.gameObject);
                Shader.SetGlobalFloat(Hacs.Viewer.Env.EnvGlobals.On, openWas);
            }
        }

        [Test]
        public void The_blood_can_see_URPs_decal_manager()
        {
            // (round 6: the parked projectors are taken up again only when the blood sees a new manager; a URP that moved it would leave them undrawn)
            Assert.IsTrue(ShowcaseBlood.CanSeeManager, "DecalRendererFeature.sharedDecalEntityManager.m_DecalEntityManager not found");
        }
    }
}
