using System.IO;
using Hacs.Viewer.Showcase.Editor;
using Hacs.Viewer.Showcase.Places;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Hacs.Viewer.Showcase.Tests
{
    /// <summary>Lane 6, the iPhone build: the tier a phone draws at, its quality level, the texture and shader rules, where the build goes.</summary>
    public sealed class IosBuildTests
    {
        [Test]
        public void APhonePlayerDrawsAtThePhoneTierUnlessTheCommandLineSaysOtherwise()
        {
            Assert.That(PlaceLookApplier.TierFor(new string[0], true), Is.EqualTo(PlaceTier.Phone));
            Assert.That(PlaceLookApplier.TierFor(new string[0], false), Is.EqualTo(PlaceTier.Pc));
            Assert.That(PlaceLookApplier.TierFor(null, true), Is.EqualTo(PlaceTier.Phone));
            Assert.That(PlaceLookApplier.TierFor(new[] { "x", "-placeTier", "pc" }, true), Is.EqualTo(PlaceTier.Pc));
            Assert.That(PlaceLookApplier.TierFor(new[] { "-placeTier", "phone" }, false), Is.EqualTo(PlaceTier.Phone));
        }

        [Test]
        public void TheIphoneHasOneQualityLevelPhoneWithNoPipelineOfItsOwn()
        {
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            SerializedProperty levels = settings.FindProperty("m_QualitySettings");
            int phone = -1, forIphone = 0;
            for (int i = 0; i < levels.arraySize; i++)
            {
                SerializedProperty level = levels.GetArrayElementAtIndex(i);
                string name = level.FindPropertyRelative("name").stringValue;
                SerializedProperty excluded = level.FindPropertyRelative("excludedTargetPlatforms");
                bool off = false;
                for (int j = 0; j < excluded.arraySize; j++) if (excluded.GetArrayElementAtIndex(j).stringValue == "iPhone") off = true;
                if (!off) forIphone++;
                if (name != "Phone") continue;
                phone = i;
                Assert.That(off, Is.False, "Phone is built for the iPhone");
                Assert.That(level.FindPropertyRelative("customRenderPipeline").objectReferenceValue, Is.Null, "the build's default pipeline (the iPhone tier's URP) draws it");
                Assert.That(level.FindPropertyRelative("skinWeights").intValue, Is.EqualTo(4));
                Assert.That(level.FindPropertyRelative("vSyncCount").intValue, Is.EqualTo(0));
            }
            Assert.That(phone, Is.GreaterThanOrEqualTo(0), "a Phone quality level");
            Assert.That(forIphone, Is.EqualTo(1), "only Phone is built for the iPhone");
            Assert.That(QualitySettings.GetQualityLevel() >= 0);
            string text = File.ReadAllText("ProjectSettings/QualitySettings.asset").Replace("\r", ""); // a Windows checkout has CRLF
            StringAssert.Contains("    iPhone: " + phone + "\n", text, "the iPhone's default level is Phone");
        }

        [Test]
        public void ThePhoneTiersUrpDropsWhatThePhoneDoesNotDraw()
        {
            var phone = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PlayerBuild.PhonePipelinePath);
            Assert.That(phone, Is.Not.Null);
            var o = new SerializedObject(phone);
            Assert.That(o.FindProperty("m_SupportDataDrivenLensFlare").boolValue, Is.False);
            Assert.That(o.FindProperty("m_SupportScreenSpaceLensFlare").boolValue, Is.False);
            Assert.That(o.FindProperty("m_AdditionalLightsCookieResolution").intValue, Is.EqualTo(1024));
            Assert.That(phone.supportsHDR, Is.True);
            Assert.That(phone.supportsAdditionalLightShadows, Is.False, "the showcase's shaders light by the sun and sky alone");
            Assert.That(phone.useSRPBatcher, Is.True);
        }

        [Test]
        public void TheMacsPicturesGetAstcAtAPhonesSize()
        {
            Assert.That(IosTextureImport.Rule("Assets/Hacs/Sim/x.png", TextureImporterType.Default, TextureImporterShape.Texture2D, false, false, 2048, out _), Is.False, "outside the art folders: left alone");
            Assert.That(IosTextureImport.Rule("Assets/Hacs/Menu/Posters/tumu.png", TextureImporterType.Default, TextureImporterShape.Texture2D, false, false, 8192, out var menu), Is.True, "the Menu's pictures (the hub's ruling)");
            Assert.That(menu.MaxSize, Is.EqualTo(2048));
            Assert.That(menu.Format, Is.EqualTo(TextureImporterFormat.ASTC_6x6));
            IosTextureImport.Rule(IosTextureImport.CardSheet, TextureImporterType.Default, TextureImporterShape.Texture2D, false, false, 2048, out var sheet);
            Assert.That(sheet.MaxSize, Is.EqualTo(4096), "the portrait card sheet at 4096");
            Assert.That(IosTextureImport.Rule("Assets/Other/x.png", TextureImporterType.Default, TextureImporterShape.Texture2D, false, false, 2048, out _), Is.False);

            Assert.That(IosTextureImport.Rule("Assets/ThirdParty/PolyHaven/sand_01/sand_01_diff_2k.jpg", TextureImporterType.Default, TextureImporterShape.Texture2D, false, false, 2048, out var colour), Is.True);
            Assert.That(colour.MaxSize, Is.EqualTo(1024));
            Assert.That(colour.Format, Is.EqualTo(TextureImporterFormat.ASTC_6x6));

            IosTextureImport.Rule("Assets/ThirdParty/AmbientCG/Ground/Ground_NormalGL.jpg", TextureImporterType.NormalMap, TextureImporterShape.Texture2D, false, false, 2048, out var normal);
            Assert.That(normal.Format, Is.EqualTo(TextureImporterFormat.ASTC_5x5));
            Assert.That(normal.MaxSize, Is.EqualTo(1024));

            IosTextureImport.Rule("Assets/ThirdParty/PolyHaven/misty_pines/misty_pines_4k.hdr", TextureImporterType.Default, TextureImporterShape.Texture2D, false, true, 4096, out var sky);
            Assert.That(sky.Format, Is.EqualTo(TextureImporterFormat.ASTC_HDR_6x6));
            Assert.That(sky.MaxSize, Is.EqualTo(2048));

            IosTextureImport.Rule("Assets/Hacs/GameAssets/portraits/card.png", TextureImporterType.Sprite, TextureImporterShape.Texture2D, false, false, 4096, out var ui);
            Assert.That(ui.Format, Is.EqualTo(TextureImporterFormat.ASTC_4x4));
            Assert.That(ui.MaxSize, Is.EqualTo(IosTextureImport.SheetMax), "the portrait card sheet alone keeps 4096 (the hub's answer)");

            IosTextureImport.Rule("Assets/Hacs/Viewer/Resources/Faces/afghan-m1-normal.jpg", TextureImporterType.Default, TextureImporterShape.Texture2D, true, false, 4096, out var data);
            Assert.That(data.Uncompressed, Is.False, "a large map the PC keeps uncompressed is the finest ASTC on the phone");
            Assert.That(data.Format, Is.EqualTo(TextureImporterFormat.ASTC_4x4));
            Assert.That(data.MaxSize, Is.EqualTo(1024));

            IosTextureImport.Rule("Assets/Hacs/Viewer/Resources/Faces/pores.png", TextureImporterType.Default, TextureImporterShape.Texture2D, true, false, 128, out var lookup);
            Assert.That(lookup.Uncompressed, Is.True, "a small one stays uncompressed");
            Assert.That(lookup.Format, Is.EqualTo(TextureImporterFormat.Automatic));

            IosTextureImport.Rule("Assets/Hacs/Viewer/Kit/small.png", TextureImporterType.Default, TextureImporterShape.Texture2D, false, false, 256, out var small);
            Assert.That(small.MaxSize, Is.EqualTo(256), "never larger than the PC's");
        }

        [Test]
        public void ANonPowerOfTwoPictureIsCappedToAPowerOfTwoOnThePhone()
        {
            Assert.That(IosTextureImport.PowerOfTwoCap(768, 384, 1024), Is.EqualTo(512), "the faces' normal maps: 512x256");
            Assert.That(IosTextureImport.PowerOfTwoCap(1024, 512, 1024), Is.EqualTo(1024), "a power of two keeps its cap");
            Assert.That(IosTextureImport.PowerOfTwoCap(3600, 2400, 2048), Is.EqualTo(2048));
            Assert.That(IosTextureImport.PowerOfTwoCap(300, 200, 1024), Is.EqualTo(256));
            Assert.That(IosTextureImport.PowerOfTwoCap(190, 120, 1024), Is.EqualTo(1024), "a small icon keeps its size");
            Assert.That(IosTextureImport.PowerOfTwoCap(0, 0, 1024), Is.EqualTo(1024), "no size known: the cap");
        }

        [Test]
        public void TheIphoneBuildDropsOnlyFeaturesThePhoneTierNeverDraws()
        {
            Assert.That(IosShaderStrip.Strips(new[] { "_MAIN_LIGHT_SHADOWS_CASCADE", "_SCREEN_SPACE_OCCLUSION" }), Is.True);
            Assert.That(IosShaderStrip.Strips(new[] { "_DBUFFER_MRT3" }), Is.True);
            Assert.That(IosShaderStrip.Strips(new[] { "_MAIN_LIGHT_SHADOWS_CASCADE", "_SHADOWS_SOFT", "_SHADOWS_SOFT_MEDIUM", "_NORMALMAP", "INSTANCING_ON", "_DECAL" }), Is.False);
            Assert.That(IosShaderStrip.Strips(new string[0]), Is.False);
            Assert.That(IosShaderStrip.Strips(null), Is.False);
        }

        [Test]
        public void TheXcodeProjectGoesOutsideTheRepo()
        {
            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            Assert.That(PlayerBuild.IsInside(PlayerBuild.IosDefaultOut, repo), Is.False);
            Assert.That(PlayerBuild.IsInside(Path.Combine(repo, "unity", "Builds"), repo), Is.True);
            Assert.That(PlayerBuild.IsInside(repo, repo), Is.True);
            Assert.That(PlayerBuild.IsInside(repo + "-other", repo), Is.False);
            StringAssert.EndsWith(Path.Combine("aw-logs", "ios", "xcode"), PlayerBuild.IosDefaultOut);
        }

        [Test]
        public void TheIconIsSquareAt1024AndTheLaunchPictureIsLandscape()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(PlayerBuild.IconPath);
            var launch = AssetDatabase.LoadAssetAtPath<Texture2D>(PlayerBuild.LaunchPath);
            Assert.That(icon, Is.Not.Null, PlayerBuild.IconPath);
            Assert.That(launch, Is.Not.Null, PlayerBuild.LaunchPath);
            // (the import's own size, before the iPhone's cap: what the icon slots are made from)
            var iconImport = (TextureImporter)AssetImporter.GetAtPath(PlayerBuild.IconPath);
            iconImport.GetSourceTextureWidthAndHeight(out int w, out int h);
            Assert.That(w, Is.EqualTo(1024));
            Assert.That(h, Is.EqualTo(1024));
            ((TextureImporter)AssetImporter.GetAtPath(PlayerBuild.LaunchPath)).GetSourceTextureWidthAndHeight(out w, out h);
            Assert.That(w, Is.GreaterThan(h));
        }

        [Test]
        public void TheAppArtIsImportedWholeForTheIphone()
        {
            foreach (string path in new[] { PlayerBuild.IconPath, PlayerBuild.LaunchPath })
            {
                Assert.That(IosTextureImport.IsAppArt(path), Is.True, path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.GetSourceTextureWidthAndHeight(out int w, out int h);
                TextureImporterPlatformSettings phone = importer.GetPlatformTextureSettings("iPhone");
                Assert.That(phone.overridden, Is.True, path);
                Assert.That(phone.maxTextureSize, Is.GreaterThanOrEqualTo(Mathf.Max(w, h)), path + ": no cap under its own size (round 5's launch picture came out 1024 wide)");
                Assert.That(phone.format, Is.EqualTo(TextureImporterFormat.RGBA32), path);
                Assert.That(importer.npotScale, Is.EqualTo(TextureImporterNPOTScale.None), path);
                Assert.That(AssetDatabase.LoadAssetAtPath<Texture2D>(path).width, Is.EqualTo(w), path + ": imported at its own width");
            }
        }

        [Test]
        public void TheHdriSkyHoldsItsRadianceUnderHalfPrecisionsTop()
        {
            // (the HDRIs' sun reaches 117248; past half's 65504 it was infinity on the iPhone and blew the fight's reflection probe out)
            Assert.That(Shader.Find(ShowcaseForest.SkyShaderName), Is.Not.Null, ShowcaseForest.SkyShaderName);
            Assert.That(ShowcaseForest.SkyShader().name, Is.EqualTo(ShowcaseForest.SkyShaderName));
            string text = File.ReadAllText("Assets/Hacs/Viewer/Showcase/Shaders/SkyPanorama.shader").Replace("\r\n", "\n");
            StringAssert.Contains("#define HACS_SKY_MOST 60000.0", text);
            StringAssert.Contains("#define HACS_SKY_MOST_PHONE 512.0", text);
            StringAssert.Contains("min(sky, _HacsPhone > 0.5 ? HACS_SKY_MOST_PHONE : HACS_SKY_MOST)", text);
        }
    }
}
