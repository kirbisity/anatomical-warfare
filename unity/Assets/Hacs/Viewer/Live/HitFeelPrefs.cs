using Hacs.Prefs;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The player's hit feel as the fight reads it (hitfeel.js createHitFeel's `settings`, kept in PlayerPrefs as <see cref="HitFeelSettings"/>): one object, read once from
    /// the prefs and then shared, so a change on the Settings screen (its Hit feel rows write through <see cref="Save"/>) is what the next blow feels, as the page's
    /// settings are changed in place.
    /// </summary>
    public static class HitFeelPrefs
    {
        private sealed class Store : IPrefsStore
        {
            public bool HasKey(string key) => PlayerPrefs.HasKey(key);
            public string GetString(string key) => PlayerPrefs.GetString(key, "");
            public void SetString(string key, string value) => PlayerPrefs.SetString(key, value);
            public int GetInt(string key) => PlayerPrefs.GetInt(key, 0);
            public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);
        }

        private static HitFeelSettings _current;

        /// <summary>The settings kept (the defaults where none are), read the first time they are asked for.</summary>
        public static HitFeelSettings Current => _current ??= HitFeelSettings.Load(new Store());

        /// <summary>An effect's level now (hitfeel.js `level`: its intensity when on, else 0).</summary>
        public static float Level(string name) => (float)Current.Level(name);

        /// <summary>Keeps <see cref="Current"/> as it is now (hitfeel.js saveHitFeel).</summary>
        public static void Save()
        {
            Current.Save(new Store());
            PlayerPrefs.Save();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget() => _current = null;
    }
}
