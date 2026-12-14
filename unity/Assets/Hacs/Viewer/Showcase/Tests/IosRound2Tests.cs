using System.Collections.Generic;
using System.Linq;
using Hacs.Game.Host;
using Hacs.Viewer.Showcase.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Tests
{
    /// <summary>Lane 6, round 2: the touch controls' rules and their keys, the phone's noise texture, the data let go after decoding, the phone's frame rate.</summary>
    public sealed class IosRound2Tests
    {
        // a man standing facing the camera on a 1000 px tall panel (y down): head at the top, feet at the bottom
        private static readonly Vector2[] Man =
        {
            new Vector2(500, 100), new Vector2(500, 160),                         // head, neck
            new Vector2(440, 170), new Vector2(560, 170),                         // shoulders
            new Vector2(420, 260), new Vector2(580, 260),                         // elbows
            new Vector2(410, 340), new Vector2(590, 340),                         // hands
            new Vector2(500, 400),                                                // pelvis
            new Vector2(470, 410), new Vector2(530, 410),                         // hips
            new Vector2(465, 560), new Vector2(535, 560),                         // knees
            new Vector2(460, 700), new Vector2(540, 700),                         // feet
        };

        [Test]
        public void ATapLandsOnTheHeadTheBodyOrTheLegs()
        {
            Assert.That(TouchControls.ZoneAt(new Vector2(505, 105), Man, 60), Is.EqualTo(TouchZone.Head));
            Assert.That(TouchControls.ZoneAt(new Vector2(500, 300), Man, 60), Is.EqualTo(TouchZone.Body));
            Assert.That(TouchControls.ZoneAt(new Vector2(425, 300), Man, 60), Is.EqualTo(TouchZone.Body), "an arm is the body");
            Assert.That(TouchControls.ZoneAt(new Vector2(468, 600), Man, 60), Is.EqualTo(TouchZone.Legs));
            Assert.That(TouchControls.ZoneAt(new Vector2(900, 900), Man, 60), Is.EqualTo(TouchZone.None), "off him");
            Assert.That(TouchControls.ZoneAt(new Vector2(500, 300), new Vector2[3], 60), Is.EqualTo(TouchZone.None), "no drawn man");
        }

        [Test]
        public void ATapOnAPartThrowsTheStrikeThatGoesThere()
        {
            Assert.That(TouchControls.StrikeFor(TouchZone.Head), Is.EqualTo(FightAction.Jab));
            Assert.That(TouchControls.StrikeFor(TouchZone.Body), Is.EqualTo(FightAction.Teep));
            Assert.That(TouchControls.StrikeFor(TouchZone.Legs), Is.EqualTo(FightAction.LowKick));
            Assert.That(TouchControls.StrikeFor(TouchZone.None), Is.EqualTo(FightAction.None));
            // (the parts are the sim's, their words the HUD's)
            Assert.That(new[] { TouchZone.Head, TouchZone.Body, TouchZone.Legs }.Select(TouchControls.PartOf), Is.EqualTo(FightParts.All));
            Assert.That(TouchControls.Word(TouchZone.Head, Hacs.Menu.Lang.En), Is.EqualTo("Head"));
            Assert.That(TouchControls.Word(TouchZone.Legs, Hacs.Menu.Lang.Zh), Is.EqualTo(Hacs.Menu.HudWords.Of(Hacs.Menu.Lang.Zh, "part.legs")));
            StringAssert.Contains("Body", LiveTouch.Hint(Hacs.Menu.Lang.En));
            StringAssert.Contains(Hacs.Menu.HudWords.Of(Hacs.Menu.Lang.Zh, "action.Teep"), LiveTouch.Hint(Hacs.Menu.Lang.Zh));
        }

        [Test]
        public void TheStickHoldsTheFourMovesEightWays()
        {
            Assert.That(TouchControls.StickHeld(new Vector2(0, 50), 10), Is.EqualTo(new[] { FightAction.MoveForward }));
            Assert.That(TouchControls.StickHeld(new Vector2(-50, 0), 10), Is.EqualTo(new[] { FightAction.MoveLeft }));
            Assert.That(TouchControls.StickHeld(new Vector2(40, 40), 10), Is.EquivalentTo(new[] { FightAction.MoveForward, FightAction.MoveRight }));
            Assert.That(TouchControls.StickHeld(new Vector2(0, -50), 10), Is.EqualTo(new[] { FightAction.MoveBack }));
            Assert.That(TouchControls.StickHeld(new Vector2(3, 3), 10), Is.Empty, "inside the dead zone");
            foreach (FightAction a in TouchControls.StickActions) Assert.That(FightKeys.IsMove(a), a.ToString());
        }

        [Test]
        public void TheSchemeIsTheSettingsAndEveryButtonDoesSomethingInADuel()
        {
            Assert.That(TouchControls.Scheme("buttons"), Is.EqualTo(TouchControls.Buttons));
            Assert.That(TouchControls.Scheme("target"), Is.EqualTo(TouchControls.Target));
            Assert.That(TouchControls.Scheme("nonsense"), Is.EqualTo(TouchControls.Target), "an unknown value is the default");
            Assert.That(Hacs.Menu.DisplaySettings.Controls.Fallback, Is.EqualTo(TouchControls.Target));
            Assert.That(Hacs.Menu.DisplaySettings.Controls.Has(TouchControls.Buttons));
            foreach (FightAction a in TouchControls.AttackButtons)
            {
                string label = a.ToString();
                Assert.That(FightKeys.IsAttack(a), label + " is a strike");
                Assert.That(FightKeys.IsShadowed(a), Is.False, label + " is not shadowed in a duel");
                Assert.That(FightKeys.KeyOf(a), Is.Not.Null, label + " has a key");
            }
            foreach (FightAction a in TouchControls.CommonButtons)
            {
                string label = a.ToString();
                Assert.That(FightKeys.IsShadowed(a), Is.False, label);
                Assert.That(FightKeys.KeyOf(a), Is.Not.Null, label);
            }
            foreach (TouchZone z in new[] { TouchZone.Head, TouchZone.Body, TouchZone.Legs }) Assert.That(FightKeys.IsShadowed(TouchControls.StrikeFor(z)), Is.False, z.ToString());
            var offered = TouchControls.AttackButtons.ToList();
            // (every button's label is one of the hub's words, in both languages)
            foreach (FightAction a in TouchControls.AttackButtons.Concat(TouchControls.CommonButtons))
                foreach (Hacs.Menu.Lang lang in new[] { Hacs.Menu.Lang.En, Hacs.Menu.Lang.Zh })
                    Assert.That(TouchControls.Label(a, lang), Is.Not.EqualTo(TouchControls.WordKey(a)), a + " has a " + lang + " word");
            Assert.That(TouchControls.Label(FightAction.Teep, Hacs.Menu.Lang.En), Is.EqualTo(Hacs.Menu.HudWords.Of(Hacs.Menu.Lang.En, "action.Teep")));
            Assert.That(offered, Has.No.Member(FightAction.Hook).And.No.Member(FightAction.AimToggle), "dropped: shadowed in a duel");
            Assert.That(offered.Distinct().Count(), Is.EqualTo(offered.Count));
            Assert.That(FightKeys.IsHeld(FightAction.Guard) && FightKeys.IsHeld(FightAction.Run), "guard and run are held");
        }

        [Test]
        public void TouchesBecomeTheActionsKeysTapsPressedAndLetGoHeldOnesUntilLetGo()
        {
            var go = new GameObject("touch-test");
            try
            {
                LiveTouch touch = go.AddComponent<LiveTouch>();
                var keys = new LiveKeys();
                touch.TapZone(TouchZone.Body);
                touch.Poll(keys, 1.0);
                Assert.That(keys.Pending, Is.EqualTo(2), "teep down, teep up");
                Assert.That(keys.Held, Is.Empty);
                Assert.That(touch.LastZone, Is.EqualTo(TouchZone.Body));
                touch.Tap(FightAction.LockOn);
                touch.Poll(keys, 1.1);
                Assert.That(keys.Pending, Is.EqualTo(4));
                touch.Tap(FightAction.None);
                touch.Poll(keys, 1.2);
                Assert.That(keys.Pending, Is.EqualTo(4), "nothing for None");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void ThePhonesNoiseTextureHoldsTwoSlicesInOneFetch()
        {
            Texture2D noise = HacsPhoneShading.MakeNoise(7, true);
            try
            {
                Assert.That(noise.width, Is.EqualTo(HacsPhoneShading.Size));
                Assert.That(noise.wrapMode, Is.EqualTo(TextureWrapMode.Repeat));
                Assert.That(noise.filterMode, Is.EqualTo(FilterMode.Bilinear));
                Color32[] p = noise.GetPixels32();
                int n = HacsPhoneShading.Size;
                foreach ((int x, int y) in new[] { (0, 0), (10, 200), (250, 250), (100, 3) })
                {
                    byte r = p[y * n + x].r;
                    byte gOn = p[((y + HacsPhoneShading.OffsetY) % n) * n + (x + HacsPhoneShading.OffsetX) % n].g;
                    Assert.That(r, Is.EqualTo(gOn), "R is G 37, 17 texels on at " + x + "," + y);
                }
                Assert.That(p.Select(c => c.g).Distinct().Count(), Is.GreaterThan(200), "a noise, not a flat field");
            }
            finally { Object.DestroyImmediate(noise); }
            HacsPhoneShading.Apply(true);
            Assert.That(HacsPhoneShading.On, Is.True);
            HacsPhoneShading.Apply(false);
            Assert.That(HacsPhoneShading.On, Is.False);
        }

        [Test]
        public void BakedDataIsReadOnceAndLetGo()
        {
            byte[] bytes = ResourceBytes.Take("hacs-helmsheets");
            Assert.That(bytes, Is.Not.Null.And.Not.Empty);
            Assert.That(ResourceBytes.Take("no-such-resource"), Is.Null);
            ResourceBytes.ReleaseInEditor = true;
            try
            {
                byte[] again = ResourceBytes.Take("hacs-helmsheets");
                Assert.That(again.Length, Is.EqualTo(bytes.Length), "read again from disk after being let go");
            }
            finally { ResourceBytes.ReleaseInEditor = false; }
        }

        [Test]
        public void AMobilePlayerAsksFor60()
        {
            Assert.That(MobileFrameRate.For(true), Is.EqualTo(60));
            Assert.That(MobileFrameRate.For(false), Is.EqualTo(-1));
        }

        [Test]
        public void SteamAudioIsLeftOutOfTheIphoneBuild()
        {
            string asmdef = System.IO.File.ReadAllText("Assets/Plugins/SteamAudio/SteamAudioUnity.asmdef");
            StringAssert.Contains("\"iOS\"", asmdef, "the Steam Audio assembly excludes iOS");
            foreach (string meta in new[] { "libphonon.a", "libaudioplugin_phonon.a", "SteamAudioUnityAppController.mm" })
            {
                string path = "Assets/Plugins/SteamAudio/Binaries/iOS/" + meta + ".meta";
                if (!System.IO.File.Exists(path)) continue;   // (a checkout without the binaries: Unity deletes their metas)
                StringAssert.Contains("Exclude iOS: 1", System.IO.File.ReadAllText(path), meta);
            }
        }

        [Test]
        public void EveryButtonLabelFitsItsButton()
        {
            Assert.That(TouchControls.FontSizeFor("Jab", 76), Is.EqualTo(13f), "a short word keeps the full size");
            Assert.That(TouchControls.FontSizeFor("Roundhouse", 76), Is.LessThan(13f), "a long one shrinks");
            foreach (FightAction a in TouchControls.AttackButtons.Concat(TouchControls.CommonButtons))
                foreach (Hacs.Menu.Lang lang in new[] { Hacs.Menu.Lang.En, Hacs.Menu.Lang.Zh })
                {
                    string label = TouchControls.Label(a, lang);
                    float size = TouchControls.FontSizeFor(label, 76);
                    float ems = label.Sum(c => c >= 0x2E80 ? 1f : c == ' ' ? 0.3f : char.IsUpper(c) ? 0.66f : 0.56f);
                    Assert.That(ems * size, Is.LessThanOrEqualTo(66f), label + " at " + size);
                    Assert.That(size, Is.GreaterThanOrEqualTo(8f), label + " stays legible");
                }
        }

        [Test]
        public void TheIphonesAudioStreamsMusicAndKeepsShortEffectsDecoded()
        {
            Assert.IsTrue(IosAudioImport.Rule("Assets/Hacs/GameAssets/music/huns-come.mp3", 2_300_000, out var music));
            Assert.That(music.loadType, Is.EqualTo(AudioClipLoadType.Streaming));
            Assert.That(music.compressionFormat, Is.EqualTo(AudioCompressionFormat.Vorbis));
            Assert.IsTrue(IosAudioImport.Rule("Assets\\Hacs\\GameAssets\\samples\\gore-3.mp3", 3_000, out var shortOne), "a Windows path too");
            Assert.That(shortOne.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad));
            Assert.IsTrue(IosAudioImport.Rule("Assets/Hacs/GameAssets/samples/voice-male-hurt-10.mp3", 100_000, out var medium));
            Assert.That(medium.loadType, Is.EqualTo(AudioClipLoadType.CompressedInMemory));
            Assert.IsFalse(IosAudioImport.Rule("Assets/Plugins/Other/thing.wav", 100, out _), "only the game's own clips");
            // (the overrides written into the metas: the iOS section only, the PC's default untouched)
            var importer = (AudioImporter)AssetImporter.GetAtPath("Assets/Hacs/GameAssets/music/huns-come.mp3");
            Assert.That(importer.ContainsSampleSettingsOverride(IosAudioImport.Platform), Is.True);
            Assert.That(importer.GetOverrideSampleSettings(IosAudioImport.Platform).loadType, Is.EqualTo(AudioClipLoadType.Streaming));
            Assert.That(importer.defaultSampleSettings.quality, Is.EqualTo(0.8f).Within(0.01f), "the PC's music quality as before");
        }

        [Test]
        public void ThePhonesTreeMeshesTakeHalfFloatNormalsAndTheTuftsStayReadable()
        {
            var mesh = new Mesh();
            try
            {
                // (two blades of two triangles each: Thin can keep one in two)
                var v = new[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(1, 1, 0), new Vector3(3, 0, 0), new Vector3(4, 0, 0), new Vector3(3, 1, 0), new Vector3(4, 1, 0) };
                mesh.vertices = v;
                mesh.uv = v.Select(p => new Vector2(p.x, p.y)).ToArray();
                var tris = new[] { 0, 2, 1, 1, 2, 3, 4, 6, 5, 5, 6, 7 };
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals(); mesh.RecalculateBounds(); mesh.RecalculateTangents();
                ShowcaseForest.PhoneLayout(mesh, new List<int[]> { tris });
                Assert.That(mesh.GetVertexBufferStride(0), Is.EqualTo(ShowcaseForest.PhoneVertexBytes));
                Assert.That(mesh.GetVertexAttributeFormat(UnityEngine.Rendering.VertexAttribute.Normal), Is.EqualTo(UnityEngine.Rendering.VertexAttributeFormat.Float16));
                Assert.That(mesh.GetTriangles(0), Is.EqualTo(tris), "the parts kept over the new buffer");
                Assert.That(mesh.vertices[5].x, Is.EqualTo(4f).Within(1e-5f), "positions full precision");
                Assert.That(mesh.normals[0].z, Is.EqualTo(-1f).Within(0.01f).Or.EqualTo(1f).Within(0.01f));
                mesh.name = "phone-layout-test";
                Mesh thin = ShowcaseForest.Thin(mesh, 2, 1.4f);
                Assert.That(thin.vertexCount, Is.EqualTo(4), "Thin reads the half-float mesh");
                Object.DestroyImmediate(thin);
            }
            finally { Object.DestroyImmediate(mesh); }
            Assert.That(ShowcaseForest.KeepsCpuCopy("Assets/ThirdParty/PolyHaven/grass_medium_01/grass_medium_01_d.bytes"), Is.True);
            Assert.That(ShowcaseForest.KeepsCpuCopy("Assets\\ThirdParty\\PolyHaven\\grass_medium_02\\grass_medium_02_a.bytes"), Is.True, "a Windows path too");
            Assert.That(ShowcaseForest.KeepsCpuCopy("Assets/ThirdParty/PolyHaven/fir_tree_01/fir_tree_01_a.bytes"), Is.False);
        }

        [Test]
        public void PhoneLowIsLowWithThePostCutToTheGrade()
        {
            Assert.That(Fx.QualityRules.Parse("phonelow", out Fx.LookQuality q), Is.True);
            Assert.That(q, Is.EqualTo(Fx.LookQuality.Low));
            Assert.That(Fx.QualityRules.IsPhoneLow(" Phone-Low "), Is.True);
            Assert.That(Fx.QualityRules.IsPhoneLow("low"), Is.False);
            Assert.That(Hacs.Menu.DisplaySettings.Quality.Has("phonelow"), "the hub's Settings value is ours");
            Assert.That(Fx.QualityRules.IsPhoneLow(Hacs.Menu.DisplaySettings.Quality.Values.Last()), Is.True);
            Fx.QualityChoice c = Fx.QualityRules.Choose(key => key == Fx.QualityRules.QualityKey ? "phonelow" : null, true);
            Assert.That(c.Quality, Is.EqualTo(Fx.LookQuality.Low));
            Assert.That(c.GradingOnly, Is.True);
            Assert.That(Fx.QualityRules.Choose(key => null, true).GradingOnly, Is.True, "the iPhone's auto is Phone Low");
            Assert.That(Fx.QualityRules.Choose(key => key == Fx.QualityRules.QualityKey ? "auto" : null, true).GradingOnly, Is.True, "auto, as the Settings screen writes it");
            Assert.That(Fx.QualityRules.Choose(key => key == Fx.QualityRules.QualityKey ? "low" : null, true).GradingOnly, Is.False, "Low asked for keeps its post");
            Assert.That(Fx.QualityRules.Choose(key => null, false).GradingOnly, Is.False, "a PC's auto is High with its post");
        }

        [Test]
        public void TheMenusAndTheFacesPicturesOnThePhone()
        {
            IosTextureImport.Rule("Assets/Hacs/Viewer/Resources/Faces/afghan-m1-albedo.jpg", TextureImporterType.Default, TextureImporterShape.Texture2D, false, false, 4096, out var albedo);
            Assert.That(albedo.MaxSize, Is.EqualTo(IosTextureImport.FaceAlbedoMax));
            IosTextureImport.Rule("Assets/Hacs/Menu/Emblems/emblems.png", TextureImporterType.Sprite, TextureImporterShape.Texture2D, false, false, 8192, out var emblems);
            Assert.That(emblems.MaxSize, Is.EqualTo(IosTextureImport.MenuMax));
            Assert.That(emblems.Format, Is.EqualTo(TextureImporterFormat.ASTC_4x4));
        }
    }
}
