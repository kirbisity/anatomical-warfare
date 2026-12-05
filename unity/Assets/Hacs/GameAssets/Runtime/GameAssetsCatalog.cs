// A reference to every converted asset by key, for a player build (the Editor loads by path). Made by Hacs.GameAssets.Editor.GameAssetsCatalogBuilder
// (menu Hacs/Game Assets/Build Catalog); a test fails when it is out of date.

using System;
using UnityEngine;

namespace Hacs.Assets
{
    [Serializable]
    public struct GameAssetItem
    {
        public string key;
        public UnityEngine.Object asset;
    }

    public sealed class GameAssetsCatalog : ScriptableObject
    {
        public GameAssetItem[] items = new GameAssetItem[0];

        public UnityEngine.Object Find(string key)
        {
            for (int at = 0; at < items.Length; at += 1) if (items[at].key == key) return items[at].asset;
            return null;
        }
    }
}
