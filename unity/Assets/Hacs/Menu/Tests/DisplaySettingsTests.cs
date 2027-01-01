using System.Collections.Generic;
using Hacs.Prefs;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    public sealed class DisplaySettingsTests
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
        public void EachDefaultIsThePagesAndItsOwnPref()
        {
            var prefs = new FakePrefs();
            // quality.js readQuality 'auto'; adaptres.js on unless 'off'; motionblur.js desk 'subtle'; breath on; followcam CAMERA_VIEWS[0]; fightui FIGHT_UI_CHOICE.fallback
            Assert.That(DisplaySettings.Read(prefs, DisplaySettings.Quality), Is.EqualTo("auto"));
            Assert.That(DisplaySettings.Read(prefs, DisplaySettings.DynamicResolution), Is.EqualTo("on"));
            Assert.That(DisplaySettings.Read(prefs, DisplaySettings.MotionBlur), Is.EqualTo("subtle"));
            Assert.That(DisplaySettings.Read(prefs, DisplaySettings.CameraBreath), Is.EqualTo("on"));
            Assert.That(DisplaySettings.Read(prefs, DisplaySettings.CameraView), Is.EqualTo("left"));
            Assert.That(DisplaySettings.Read(prefs, DisplaySettings.Controls), Is.EqualTo("target"));
            Assert.That(prefs.Kept.Count, Is.EqualTo(0), "reading keeps nothing");
            var keys = new List<string>();
            foreach (DisplaySetting s in DisplaySettings.All) keys.Add(s.PrefKey);
            Assert.That(keys, Is.EqualTo(new[]
            {
                "anatomical-warfare.brightness",
                "anatomical-warfare.quality", "anatomical-warfare.dynamicResolution", "anatomical-warfare.motionBlur", "anatomical-warfare.cloth",
                "anatomical-warfare.cameraBreath", "anatomical-warfare.flashes", "anatomical-warfare.cameraView", "anatomical-warfare.fightControls",
            }));
        }

        [Test]
        public void TheValuesAreThePagesInItsOrder()
        {
            Assert.That(DisplaySettings.Quality.Values, Is.EqualTo(new[] { "auto", "high", "low", "phonelow" }));
            Assert.That(DisplaySettings.DynamicResolution.Values, Is.EqualTo(new[] { "on", "off" }));
            Assert.That(DisplaySettings.MotionBlur.Values, Is.EqualTo(new[] { "off", "subtle", "cinematic" }));
            Assert.That(DisplaySettings.CameraBreath.Values, Is.EqualTo(new[] { "on", "off" }));
            Assert.That(DisplaySettings.CameraView.Values, Is.EqualTo(new[] { "left", "behind", "right" }));
            Assert.That(DisplaySettings.Controls.Values, Is.EqualTo(new[] { "target", "buttons" }));
        }

        [Test]
        public void AValueKeptComesBackAndAnUnknownOneIsTheDefault()
        {
            var prefs = new FakePrefs();
            foreach (DisplaySetting s in DisplaySettings.All)
                foreach (string v in s.Values)
                {
                    Assert.That(DisplaySettings.Write(prefs, s, v), Is.True);
                    Assert.That(DisplaySettings.Read(prefs, s), Is.EqualTo(v), s.Id + " " + v);
                }
            Assert.That(DisplaySettings.Write(prefs, DisplaySettings.Quality, "ultra"), Is.False);
            Assert.That(DisplaySettings.Read(prefs, DisplaySettings.Quality), Is.EqualTo(DisplaySettings.Quality.Values[DisplaySettings.Quality.Values.Count - 1]), "the refused write kept nothing: the last value written stands");
            prefs.SetString(PrefKeys.Quality, "ultra");
            Assert.That(DisplaySettings.Read(prefs, DisplaySettings.Quality), Is.EqualTo("auto"));
            prefs.SetString(PrefKeys.FightControls, "");
            Assert.That(DisplaySettings.Read(prefs, DisplaySettings.Controls), Is.EqualTo("target"));
        }

        [Test]
        public void ReducedMotionTurnsTheBreathsDefaultOffButNotAChoice()
        {
            var prefs = new FakePrefs();
            Assert.That(DisplaySettings.Read(prefs, DisplaySettings.CameraBreath, reducedMotion: true), Is.EqualTo("off"));
            Assert.That(DisplaySettings.Read(prefs, DisplaySettings.Quality, reducedMotion: true), Is.EqualTo("auto"));
            // (the storm's flashes: full by default, soft under reduced motion, and a choice kept is the choice)
            Assert.That(DisplaySettings.Read(prefs, DisplaySettings.Flashes), Is.EqualTo("full"));
            Assert.That(DisplaySettings.Read(prefs, DisplaySettings.Flashes, reducedMotion: true), Is.EqualTo("soft"));
            DisplaySettings.Write(prefs, DisplaySettings.Flashes, "full");
            Assert.That(DisplaySettings.Read(prefs, DisplaySettings.Flashes, reducedMotion: true), Is.EqualTo("full"));
            DisplaySettings.Write(prefs, DisplaySettings.CameraBreath, "on");
            Assert.That(DisplaySettings.Read(prefs, DisplaySettings.CameraBreath, reducedMotion: true), Is.EqualTo("on"));
        }

        [Test]
        public void TheWebsKeysAreCopiedOnceAndKept()
        {
            var prefs = new FakePrefs();
            prefs.SetString("gladiator.quality", "low");
            prefs.SetString("gladiator.dynamicResolution", "off");
            prefs.SetString("hacs.motionBlur", "cinematic");
            prefs.SetString("hacs.cameraBreath", "off");
            prefs.SetString("hacs.cameraView", "behind");
            prefs.SetString("gladiator.fightControls", "buttons");
            Assert.That(PrefKeys.Migrate(prefs), Is.EqualTo(6));
            Assert.That(DisplaySettings.Read(prefs, DisplaySettings.Quality), Is.EqualTo("low"));
            Assert.That(DisplaySettings.Read(prefs, DisplaySettings.DynamicResolution), Is.EqualTo("off"));
            Assert.That(DisplaySettings.Read(prefs, DisplaySettings.MotionBlur), Is.EqualTo("cinematic"));
            Assert.That(DisplaySettings.Read(prefs, DisplaySettings.CameraBreath), Is.EqualTo("off"));
            Assert.That(DisplaySettings.Read(prefs, DisplaySettings.CameraView), Is.EqualTo("behind"));
            Assert.That(DisplaySettings.Read(prefs, DisplaySettings.Controls), Is.EqualTo("buttons"));
            Assert.That(prefs.GetString("gladiator.quality"), Is.EqualTo("low"), "old kept");
            Assert.That(PrefKeys.Migrate(prefs), Is.EqualTo(0));
        }

        [Test]
        public void EveryWordTheRowsNeedIsInBothLanguages()
        {
            foreach (Lang lang in new[] { Lang.En, Lang.Zh })
            {
                Strings strings = TestData.LoadStrings(lang);
                foreach (DisplaySetting s in DisplaySettings.All)
                {
                    Assert.That(strings.T(s.TitleKey), Is.Not.EqualTo(s.TitleKey), s.TitleKey);
                    foreach (string v in s.Values)
                    {
                        string name = DisplaySettings.NameKey(s, v), note = s.NoteKeyOf(v);
                        Assert.That(strings.T(name), Is.Not.EqualTo(name), name + " " + lang);
                        Assert.That(strings.T(note), Is.Not.EqualTo(note), note + " " + lang);
                    }
                }
                Assert.That(strings.T("settings.bench"), Is.Not.EqualTo("settings.bench"));
            }
        }
    }
}
