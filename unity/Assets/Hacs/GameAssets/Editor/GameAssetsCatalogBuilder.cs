// Builds the catalog a player build loads the converted assets through (Resources/HacsGameAssetsCatalog.asset): one reference per manifest key.
// Menu Hacs/Game Assets/Build Catalog, or: Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Assets.Editor.GameAssetsCatalogBuilder.Build -quit

using System.IO;
using UnityEditor;
using UnityEngine;

namespace Hacs.Assets.Editor
{
    public static class GameAssetsCatalogBuilder
    {
        public const string CatalogPath = GameAssetManifest.AssetsFolder + "Resources/" + GameAssets.CatalogResource + ".asset";

        [MenuItem("Hacs/Game Assets/Build Catalog")]
        public static void Build()
        {
            GameAssetManifest manifest = GameAssetManifest.ReadFile();
            if (manifest == null) throw new FileNotFoundException("no manifest.json: run node unity/Tools~/assets/convert.mjs");
            GameAssetItem[] items = new GameAssetItem[manifest.assets.Length];
            for (int at = 0; at < items.Length; at += 1)
            {
                GameAssetEntry entry = manifest.assets[at];
                Object asset = entry.IsTexture ? AssetDatabase.LoadAssetAtPath<Texture2D>(entry.target)
                    : entry.IsAudio ? (Object)AssetDatabase.LoadAssetAtPath<AudioClip>(entry.target)
                    : AssetDatabase.LoadAssetAtPath<TextAsset>(entry.target);
                if (asset == null) throw new FileNotFoundException($"{entry.key}: {entry.target} is not imported");
                items[at] = new GameAssetItem { key = entry.key, asset = asset };
            }
            GameAssetsCatalog catalog = AssetDatabase.LoadAssetAtPath<GameAssetsCatalog>(CatalogPath);
            if (catalog == null)
            {
                Directory.CreateDirectory(Path.Combine(Application.dataPath, "Hacs/GameAssets/Resources"));
                catalog = ScriptableObject.CreateInstance<GameAssetsCatalog>();
                catalog.items = items;
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            else
            {
                catalog.items = items;
                EditorUtility.SetDirty(catalog);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"GameAssets catalog: {items.Length} assets");
        }

        [MenuItem("Hacs/Game Assets/Reimport All")]
        public static void ReimportAll() => AssetDatabase.ImportAsset("Assets/Hacs/GameAssets", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
    }
}
