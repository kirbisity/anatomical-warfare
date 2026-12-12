using Hacs.Prefs;
using System.Collections.Generic;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    public sealed class PrefKeysTests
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
        public void EveryKeyIsListed()
        {
            var names = new List<string>();
            foreach (PrefKey key in PrefKeys.All) names.Add(key.Current);
            Assert.That(names, Is.EquivalentTo(new[]
            {
                "anatomical-warfare.battleBranch", "anatomical-warfare.customBattle.v1", "anatomical-warfare.story.lang",
                "anatomical-warfare.story.v1", "anatomical-warfare.tutorialDone", "anatomical-warfare.lang", "anatomical-warfare.motion",
                "anatomical-warfare.audio", "anatomical-warfare.audioPageMix",
            }));
            Assert.That(PrefKeys.Lang, Is.EqualTo("anatomical-warfare.lang"));
            Assert.That(PrefKeys.Motion, Is.EqualTo("anatomical-warfare.motion"));
            Assert.That(PrefKeys.Audio, Is.EqualTo("anatomical-warfare.audio"));
            Assert.That(PrefKeys.AudioPageMix, Is.EqualTo("anatomical-warfare.audioPageMix"));
            var olds = new List<string>();
            foreach (PrefKey key in PrefKeys.All) olds.Add(key.Legacy);
            Assert.That(olds, Is.EquivalentTo(new[]
            {
                "gladiator.battleBranch", "gladiator.customBattle.v1", "gladiator.story.lang", "gladiator.story.v1", "gladiator.tutorialDone",
                "hacs.lang", "hacs.motion", "gladiator-audio", "hacs-audio-page-mix",
            }));
            Assert.That(PrefKeys.BattleBranch, Is.EqualTo("anatomical-warfare.battleBranch"));
            Assert.That(PrefKeys.TutorialDone, Is.EqualTo("anatomical-warfare.tutorialDone"));
            Assert.That(PrefKeys.CustomBattle, Is.EqualTo("anatomical-warfare.customBattle.v1"));
            Assert.That(PrefKeys.StoryLang, Is.EqualTo("anatomical-warfare.story.lang"));
            Assert.That(PrefKeys.StoryLife, Is.EqualTo("anatomical-warfare.story.v1"));
        }

        [Test]
        public void CopiesEveryOldKeyAndKeepsTheOld()
        {
            var prefs = new FakePrefs();
            foreach (PrefKey key in PrefKeys.All)
            {
                if (key.Kind == PrefKind.Int) prefs.SetInt(key.Legacy, 1); else prefs.SetString(key.Legacy, "old-" + key.Name);
            }
            Assert.That(PrefKeys.Migrate(prefs), Is.EqualTo(PrefKeys.All.Count));
            foreach (PrefKey key in PrefKeys.All)
            {
                if (key.Kind == PrefKind.Int)
                {
                    Assert.That(prefs.GetInt(key.Current), Is.EqualTo(1), key.Name);
                    Assert.That(prefs.GetInt(key.Legacy), Is.EqualTo(1), key.Name + " old kept");
                }
                else
                {
                    Assert.That(prefs.GetString(key.Current), Is.EqualTo("old-" + key.Name), key.Name);
                    Assert.That(prefs.GetString(key.Legacy), Is.EqualTo("old-" + key.Name), key.Name + " old kept");
                }
            }
        }

        [Test]
        public void NeverOverwritesANewKey()
        {
            var prefs = new FakePrefs();
            prefs.SetString(PrefKeys.BattleBranch, "new");
            prefs.SetString("gladiator.battleBranch", "old");
            prefs.SetInt(PrefKeys.TutorialDone, 0);
            prefs.SetInt("gladiator.tutorialDone", 1);
            Assert.That(PrefKeys.Migrate(prefs), Is.EqualTo(0));
            Assert.That(prefs.GetString(PrefKeys.BattleBranch), Is.EqualTo("new"));
            Assert.That(prefs.GetInt(PrefKeys.TutorialDone), Is.EqualTo(0));
        }

        [Test]
        public void CopiesNothingWhenThereIsNoOldKey()
        {
            var prefs = new FakePrefs();
            Assert.That(PrefKeys.Migrate(prefs), Is.EqualTo(0));
            Assert.That(prefs.Kept.Count, Is.EqualTo(0));
        }

        [Test]
        public void RunningItAgainChangesNothing()
        {
            var prefs = new FakePrefs();
            prefs.SetString("gladiator.story.v1", "{}");
            prefs.SetInt("gladiator.tutorialDone", 1);
            prefs.SetString("gladiator-audio", "{}");
            Assert.That(PrefKeys.Migrate(prefs), Is.EqualTo(3));
            var after = new Dictionary<string, object>(prefs.Kept);
            Assert.That(PrefKeys.Migrate(prefs), Is.EqualTo(0));
            Assert.That(prefs.Kept, Is.EquivalentTo(after));
        }
    }
}
