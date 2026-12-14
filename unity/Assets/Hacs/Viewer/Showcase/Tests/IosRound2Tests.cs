using System.Collections.Generic;
using System.Linq;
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
        public void ATapSetsTheAimThenStrikes()
        {
            Assert.That(TouchControls.KeysForTap(TouchZone.Head, false, out bool a1), Is.EqualTo(new[] { "j" }));
            Assert.That(a1, Is.False);
            Assert.That(TouchControls.KeysForTap(TouchZone.Body, false, out bool a2), Is.EqualTo(new[] { "b", "j" }), "the aim to the body first");
            Assert.That(a2, Is.True);
            Assert.That(TouchControls.KeysForTap(TouchZone.Body, true, out _), Is.EqualTo(new[] { "j" }));
            Assert.That(TouchControls.KeysForTap(TouchZone.Head, true, out bool a3), Is.EqualTo(new[] { "b", "j" }), "the aim back to the head");
            Assert.That(a3, Is.False);
            Assert.That(TouchControls.KeysForTap(TouchZone.Legs, true, out bool a4), Is.EqualTo(new[] { "o" }), "the low kick: its zone is the legs whatever the aim");
            Assert.That(a4, Is.True);
            Assert.That(TouchControls.KeysForTap(TouchZone.None, false, out _), Is.Empty);
        }

        [Test]
        public void TheStickHoldsWasdEightWays()
        {
            Assert.That(TouchControls.StickHeld(new Vector2(0, 50), 10), Is.EqualTo(new[] { "w" }));
            Assert.That(TouchControls.StickHeld(new Vector2(-50, 0), 10), Is.EqualTo(new[] { "a" }));
            Assert.That(TouchControls.StickHeld(new Vector2(40, 40), 10), Is.EquivalentTo(new[] { "w", "d" }));
            Assert.That(TouchControls.StickHeld(new Vector2(0, -50), 10), Is.EqualTo(new[] { "s" }));
            Assert.That(TouchControls.StickHeld(new Vector2(3, 3), 10), Is.Empty, "inside the dead zone");
        }

        [Test]
        public void TheSchemeIsTheSettingsAndEveryKeyIsOneThePageAnswers()
        {
            Assert.That(TouchControls.Scheme("buttons"), Is.EqualTo(TouchControls.Buttons));
            Assert.That(TouchControls.Scheme("target"), Is.EqualTo(TouchControls.Target));
            Assert.That(TouchControls.Scheme("nonsense"), Is.EqualTo(TouchControls.Target), "an unknown value is the default");
            Assert.That(Hacs.Menu.DisplaySettings.Controls.Fallback, Is.EqualTo(TouchControls.Target));
            Assert.That(Hacs.Menu.DisplaySettings.Controls.Has(TouchControls.Buttons));
            // (HostPad's KeyOrder and its other keys: the table names nothing the pad does not answer)
            const string attackKeys = "jkhuloinm,crqezxbyg";
            foreach ((string label, string key) in TouchControls.AttackButtons) Assert.That(attackKeys.Contains(key), label + " " + key);
            var others = new[] { "t", "tab", " ", "shift", "w", "a", "s", "d" };
            foreach ((string label, string key, bool _) in TouchControls.CommonButtons) Assert.That(others, Does.Contain(key), label);
            Assert.That(TouchControls.AttackButtons.Select(b => b.Key).Distinct().Count(), Is.EqualTo(TouchControls.AttackButtons.Length));
        }

        [Test]
        public void TouchesBecomeTheKeysEventsTapsPressedAndLetGoHeldOnesUntilLetGo()
        {
            var go = new GameObject("touch-test");
            try
            {
                LiveTouch touch = go.AddComponent<LiveTouch>();
                var keys = new LiveKeys();
                touch.TapZone(TouchZone.Body);
                touch.Poll(keys, 1.0);
                Assert.That(keys.Pending, Is.EqualTo(4), "b down, b up, j down, j up");
                Assert.That(keys.Held, Is.Empty);
                Assert.That(touch.LastZone, Is.EqualTo(TouchZone.Body));
                touch.TapZone(TouchZone.Body);
                touch.Poll(keys, 1.1);
                Assert.That(keys.Pending, Is.EqualTo(6), "the aim is already the body: only the jab");
                touch.Tap("tab");
                touch.Poll(keys, 1.2);
                Assert.That(keys.Pending, Is.EqualTo(8));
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
