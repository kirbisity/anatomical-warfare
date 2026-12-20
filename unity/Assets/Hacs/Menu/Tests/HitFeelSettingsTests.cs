using System.Collections.Generic;
using Hacs.Prefs;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>D56 G4: the hit feel's settings as hitfeel.js keeps them (HITFEEL.effects, loadHitFeel, saveHitFeel, level).</summary>
    public sealed class HitFeelSettingsTests
    {
        private sealed class FakePrefs : IPrefsStore
        {
            public readonly Dictionary<string, object> Kept = new Dictionary<string, object>();
            public bool HasKey(string key) => Kept.ContainsKey(key);
            public string GetString(string key) => Kept.TryGetValue(key, out object v) && v is string s ? s : "";
            public void SetString(string key, string value) => Kept[key] = value;
            public int GetInt(string key) => Kept.TryGetValue(key, out object v) && v is int i ? i : 0;
            public void SetInt(string key, int value) => Kept[key] = value;
        }

        [Test]
        public void TheDefaults_AreThePages_EveryEffectOnAtOne()
        {
            Assert.That(HitFeelSettings.Names, Is.EqualTo(new[] { "kick", "hitStop", "puff", "vignette", "dim", "haptic", "thump", "fov", "sparks", "trail", "screen", "frame" }));
            var settings = new HitFeelSettings();
            foreach (string name in HitFeelSettings.Names)
            {
                Assert.That(settings.On(name), Is.True, name);
                Assert.That(settings.Intensity(name), Is.EqualTo(1), name);
                Assert.That(settings.Level(name), Is.EqualTo(1), name);
            }
        }

        [Test]
        public void ALevel_IsTheIntensityWhenOn_ElseNothing_AndTheIntensityIsHeldTo0To2()
        {
            var settings = new HitFeelSettings();
            settings.SetIntensity("kick", 1.5);
            Assert.That(settings.Level("kick"), Is.EqualTo(1.5));
            settings.SetOn("kick", false);
            Assert.That(settings.Level("kick"), Is.EqualTo(0));
            Assert.That(settings.Intensity("kick"), Is.EqualTo(1.5), "off keeps the intensity for when it is on again");
            settings.SetIntensity("sparks", 7);
            Assert.That(settings.Intensity("sparks"), Is.EqualTo(2));
            settings.SetIntensity("sparks", -1);
            Assert.That(settings.Intensity("sparks"), Is.EqualTo(0));
            Assert.Throws<System.ArgumentException>(() => settings.Level("nope"));
        }

        [Test]
        public void KeptSettings_ReadBack_OverTheDefaults_TheBrokenPartsSkipped()
        {
            var store = new FakePrefs();
            var settings = new HitFeelSettings();
            settings.SetOn("hitStop", false);
            settings.SetIntensity("trail", 0.35);
            settings.Save(store);
            HitFeelSettings again = HitFeelSettings.Load(store);
            Assert.That(again.ToJson(), Is.EqualTo(settings.ToJson()));
            Assert.That(again.Level("hitStop"), Is.EqualTo(0));
            Assert.That(again.Level("trail"), Is.EqualTo(0.35));

            HitFeelSettings odd = HitFeelSettings.FromJson("{\"kick\":{\"on\":\"no\",\"intensity\":9},\"nope\":{\"on\":false},\"puff\":3,\"dim\":{\"on\":false,\"intensity\":\"x\"}}");
            Assert.That(odd.On("kick"), Is.True, "an `on` that is no boolean is skipped");
            Assert.That(odd.Intensity("kick"), Is.EqualTo(2), "an intensity is held to 0..2");
            Assert.That(odd.On("puff"), Is.True);
            Assert.That(odd.On("dim"), Is.False);
            Assert.That(odd.Intensity("dim"), Is.EqualTo(1));
            Assert.That(HitFeelSettings.FromJson("{broken").ToJson(), Is.EqualTo(new HitFeelSettings().ToJson()), "broken JSON: the defaults");
        }

        [Test]
        public void ThePagesOwnKey_IsCopiedOnce_AndRead()
        {
            var store = new FakePrefs();
            store.SetString("gladiator-hitfeel", "{\"fov\":{\"on\":false,\"intensity\":1}}");
            HitFeelSettings settings = HitFeelSettings.Load(store);
            Assert.That(settings.On("fov"), Is.False);
            Assert.That(store.HasKey(PrefKeys.HitFeel), Is.True);
            Assert.That(PrefKeys.HitFeel, Is.EqualTo("anatomical-warfare.hitfeel"));
            Assert.That(HitFeelSettings.Load(new FakePrefs()).ToJson(), Is.EqualTo(new HitFeelSettings().ToJson()), "none kept: the defaults");
        }
    }
}
