using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hacs.Viewer.Showcase.Tests
{
    /// <summary>
    /// The showcase look (slice S1) must leave the parity look as it is: the built-in pipeline stays the project's, and only the "Showcase" quality level has a render
    /// pipeline. And what it adds must work: its shaders compile, its assets exist, its looks differ.
    /// </summary>
    public sealed class ShowcaseTests
    {
        private static readonly string[] Shaders =
        {
            "Hacs/Showcase/Skinned", "Hacs/Showcase/Horse", "Hacs/Showcase/Instanced", "Hacs/Showcase/Props", "Hacs/Showcase/Ground", "Hacs/Showcase/Overlay", "Hacs/Showcase/SkyHidden",
            "Hacs/Showcase/Face", "Hacs/Showcase/Helm", "Hacs/Showcase/Armour",
            "Hacs/Showcase/Land", "Hacs/Showcase/Grass", "Hacs/Showcase/Crowns", "Hacs/Showcase/Trunks", "Hacs/Showcase/Rocks",
        };

        [Test]
        [Timeout(1800000)]   // (every variant of fifteen shaders is compiled now: minutes)
        public void TheShowcaseShadersCompile()
        {
            foreach (string name in Shaders)
            {
                Shader shader = Shader.Find(name);
                Assert.NotNull(shader, name);
                string errors = Editor.ShaderCompile.Errors(shader);   // (compiles every variant now: Unity 6 compiles on first use)
                Assert.IsFalse(ShaderUtil.ShaderHasError(shader), name + ":\n" + errors);
            }
        }

        [Test]
        public void ThePipelineAssetIsOnlyTheShowcaseQualityLevelsAndTheDefaultIsBuiltIn()
        {
            Assert.IsNull(GraphicsSettings.defaultRenderPipeline, "the project default must stay the built-in pipeline");
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            SerializedProperty levels = settings.FindProperty("m_QualitySettings");
            int showcase = 0;
            for (int i = 0; i < levels.arraySize; i++)
            {
                SerializedProperty level = levels.GetArrayElementAtIndex(i);
                string name = level.FindPropertyRelative("name").stringValue;
                Object pipeline = level.FindPropertyRelative("customRenderPipeline").objectReferenceValue;
                if (name == Editor.ShowcaseBuilder.QualityName) { showcase++; Assert.IsInstanceOf<UniversalRenderPipelineAsset>(pipeline, "the Showcase level's pipeline"); }
                else Assert.IsNull(pipeline, "quality level " + name + " must keep the built-in pipeline");
            }
            Assert.AreEqual(1, showcase, "one Showcase quality level");
        }

        [Test]
        public void TheShowcaseSceneAndItsAssetsExist()
        {
            Assert.NotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(Editor.ShowcaseBuilder.ScenePath));
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Editor.ShowcaseBuilder.PipelinePath);
            Assert.NotNull(pipeline);
            Assert.AreEqual(4, pipeline.shadowCascadeCount, "4 cascades");
            Assert.IsTrue(pipeline.supportsSoftShadows);
            Assert.AreEqual(4, pipeline.msaaSampleCount, "4x MSAA");
            Assert.AreEqual(4096, pipeline.mainLightShadowmapResolution, "a 4096 shadow map");
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Editor.ShowcaseBuilder.RendererPath);
            Assert.NotNull(renderer);
            bool ssao = false;
            foreach (var f in renderer.rendererFeatures) if (f is ScreenSpaceAmbientOcclusion) ssao = true;
            Assert.IsTrue(ssao, "the renderer has screen space ambient occlusion");
        }

        [Test]
        public void TheLooksDifferAndEachHasItsPostEffects()
        {
            for (int look = 0; look < ShowcaseLooks.Count; look++)
            {
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                ShowcaseLooks.Fill(profile, look);
                Assert.IsTrue(profile.TryGet(out Tonemapping tone) && tone.mode.value == TonemappingMode.ACES, "ACES in look " + look);
                Assert.IsTrue(profile.Has<Bloom>() && profile.Has<ColorAdjustments>() && profile.Has<WhiteBalance>() && profile.Has<Vignette>() && profile.Has<FilmGrain>(), "post effects in look " + look);
                Object.DestroyImmediate(profile);
            }
            for (int a = 0; a < ShowcaseLooks.Count; a++)
                for (int b = a + 1; b < ShowcaseLooks.Count; b++)
                {
                    ShowcaseLook x = ShowcaseLooks.Spec(a), y = ShowcaseLooks.Spec(b);
                    Assert.AreNotEqual(x.Name, y.Name);
                    Assert.AreNotEqual(x.SunColour, y.SunColour);
                    Assert.AreNotEqual(x.SunElevation, y.SunElevation);
                }
        }

        [Test]
        public void TheLookOfAFightIsReadFromItsPlaceOrItsKeyAsTheReplayAndTheLiveWatchBothDo()
        {
            // (the Colosseum's record names no place: only its key says it is the Colosseum's, and ShowcaseLooks.For is the one way both the replay and a live bout are given
            // the look: reading Arena.Place alone left the live duel in golden hour, the amphitheatre standing in the wrong grade, tan and light)
            RecordedJsFrames Replay(string name) => RecordedJsFrames.FromBytes(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Hacs/Viewer/Replays/" + name + ".bytes").bytes);
            RecordedJsFrames colosseum = Replay("duel-colosseum");
            Assert.AreEqual("colosseum", ShowcaseLooks.PlaceOf(colosseum));
            Assert.AreEqual(ShowcaseLooks.Dust, ShowcaseLooks.For(colosseum), "the Colosseum's duel is given the dust look");
            Assert.AreEqual(ShowcaseLooks.Mist, ShowcaseLooks.For(Replay("duel-sengoku")), "the wood stays in mist");
            Assert.AreEqual(ShowcaseLooks.GoldenHour, ShowcaseLooks.For(Replay("duel-field")));
            Assert.AreEqual(ShowcaseLooks.GoldenHour, ShowcaseLooks.For(null));
            Assert.IsTrue(System.IO.File.Exists(ShowcaseDirector.TuningFileFor("colosseum")), "the place's kept look is a file of its own");
            Assert.AreNotEqual(ShowcaseDirector.TuningFileFor("colosseum"), ShowcaseDirector.TuningFileFor("sengoku"));
        }
    }
}
