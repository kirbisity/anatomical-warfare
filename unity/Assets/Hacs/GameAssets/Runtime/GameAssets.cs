// The loader for the web game's converted assets, keyed by the JS's own names (manifest.json "key"):
//   GameAssets.Texture("skyball/meadow/band")   GameAssets.Audio("samples/clash-1")   GameAssets.Text("music/cues")
// In the Editor each asset is loaded from its file by the manifest (lazy, nothing else is read). In a player build the assets come from
// the catalog (Resources/HacsGameAssetsCatalog, made by Hacs.GameAssets.Editor.GameAssetsCatalogBuilder), which holds a reference to each.
// An unknown key throws: a port that asks for a picture the JS does not have should fail where it asks.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Assets
{
    public static class GameAssets
    {
        public const string CatalogResource = "HacsGameAssetsCatalog";

        static Dictionary<string, GameAssetEntry> entries;
        static List<string> keys;
        static GameAssetsCatalog catalog;

        /// <summary>Drops what was read (a test that changes the manifest, or a domain reload without one, starts clean).</summary>
        public static void Reset()
        {
            entries = null;
            keys = null;
            catalog = null;
        }

        static void Load()
        {
            if (entries != null) return;
            entries = new Dictionary<string, GameAssetEntry>();
            keys = new List<string>();
#if UNITY_EDITOR
            GameAssetManifest manifest = GameAssetManifest.ReadFile();
            if (manifest != null)
            {
                for (int at = 0; at < manifest.assets.Length; at += 1)
                {
                    entries[manifest.assets[at].key] = manifest.assets[at];
                    keys.Add(manifest.assets[at].key);
                }
                return;
            }
#endif
            catalog = Resources.Load<GameAssetsCatalog>(CatalogResource);
            if (catalog == null) return;
            for (int at = 0; at < catalog.items.Length; at += 1)
            {
                entries[catalog.items[at].key] = null;
                keys.Add(catalog.items[at].key);
            }
        }

        /// <summary>Every key, in the manifest's order (sorted by key).</summary>
        public static IReadOnlyList<string> Keys
        {
            get
            {
                Load();
                return keys;
            }
        }

        public static bool Has(string key)
        {
            Load();
            return entries.ContainsKey(key);
        }

        /// <summary>The keys of a group, or of any prefix ("samples/", "skyball/meadow/"), in order.</summary>
        public static List<string> KeysWithPrefix(string prefix)
        {
            Load();
            List<string> found = new List<string>();
            for (int at = 0; at < keys.Count; at += 1) if (keys[at].StartsWith(prefix, StringComparison.Ordinal)) found.Add(keys[at]);
            return found;
        }

        /// <summary>The manifest entry of a key (null from a player build, which has the catalog only).</summary>
        public static GameAssetEntry Entry(string key)
        {
            Load();
            return entries.TryGetValue(key, out GameAssetEntry entry) ? entry : null;
        }

        public static Texture2D Texture(string key) => Get<Texture2D>(key);

        public static AudioClip Audio(string key) => Get<AudioClip>(key);

        public static TextAsset Text(string key) => Get<TextAsset>(key);

        public static T Get<T>(string key) where T : UnityEngine.Object
        {
            Load();
            if (!entries.TryGetValue(key, out GameAssetEntry entry)) throw new KeyNotFoundException($"GameAssets has no asset '{key}'");
            UnityEngine.Object asset = null;
#if UNITY_EDITOR
            if (entry != null) asset = UnityEditor.AssetDatabase.LoadAssetAtPath<T>(entry.target);
#endif
            if (asset == null && catalog != null) asset = catalog.Find(key);
            if (asset is T typed) return typed;
            throw new InvalidOperationException($"GameAssets '{key}' is not a {typeof(T).Name} (or is not imported)");
        }
    }
}
