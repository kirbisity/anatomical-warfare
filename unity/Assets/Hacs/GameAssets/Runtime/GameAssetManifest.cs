// The manifest convert.mjs writes (Assets/Hacs/GameAssets/manifest.json): one entry per converted asset, with where it came from, where it
// went, hashes, its format and dimensions, and the import settings it needs. Read by the importer (Editor), the loader and the tests.
// JsonUtility reads it, so the classes are flat and every field has the default an absent one should have.

using System;
using System.IO;
using UnityEngine;

namespace Hacs.Assets
{
    [Serializable]
    public sealed class GameAssetSource
    {
        /// <summary>The file in the repository (assets/..., src/...), for an asset that is a file there.</summary>
        public string path = "";
        /// <summary>The module and export (src/...js, NAME.field) of an asset embedded in a module.</summary>
        public string module = "";
        public string export = "";
    }

    [Serializable]
    public sealed class GameAssetAudio
    {
        public int sampleRate;
        public int channels;
        public int frames;
        public float seconds;
        public int bitrateKbps;
    }

    /// <summary>The import settings: the texture ones and the sound ones side by side (an entry uses the ones of its kind).</summary>
    [Serializable]
    public sealed class GameAssetImport
    {
        // Textures. Wrap: Clamp, Repeat. Filter: Point, Bilinear, Trilinear. Compression: None, Compressed, High.
        public bool srgb = true;
        public bool normal;
        public string wrapU = "Clamp";
        public string wrapV = "Clamp";
        public string filter = "Bilinear";
        public bool mipmaps;
        public int aniso;
        public int maxSize = 2048;
        public string compression = "Compressed";
        public bool readable;
        public bool alphaIsTransparency;
        // Sounds. Load type: DecompressOnLoad, CompressedInMemory, Streaming. Format: Vorbis, Pcm, Adpcm.
        public string loadType = "DecompressOnLoad";
        public string compressionFormat = "Vorbis";
        public float quality = 1f;
        public bool preload = true;
        public bool forceToMono;
        public bool loadInBackground;
    }

    [Serializable]
    public sealed class GameAssetEntry
    {
        /// <summary>The JS's own name for it, for example "skyball/meadow/band" or "samples/clash-1".</summary>
        public string key = "";
        public string group = "";
        /// <summary>texture, audio or text.</summary>
        public string kind = "";
        public GameAssetSource source = new GameAssetSource();
        /// <summary>The asset's path in the Unity project (Assets/Hacs/GameAssets/...).</summary>
        public string target = "";
        public string sourceSha256 = "";
        public string targetSha256 = "";
        public string format = "";
        public string sourceFormat = "";
        public string decodedFormat = "";
        public long bytes;
        public int width;
        public int height;
        /// <summary>SHA-256 of the picture as straight RGBA8, rows top to bottom (for a WebP, of the decoded WebP: the PNG must give the same).</summary>
        public string pixelsSha256 = "";
        public GameAssetAudio audio = new GameAssetAudio();
        public GameAssetImport import = new GameAssetImport();

        public bool IsTexture => kind == "texture";
        public bool IsAudio => kind == "audio";
        public bool IsText => kind == "text";
    }

    [Serializable]
    public sealed class GameAssetManifest
    {
        public const string AssetsFolder = "Assets/Hacs/GameAssets/";
        public const string ManifestPath = AssetsFolder + "manifest.json";

        public int version;
        public string generator = "";
        public int count;
        public GameAssetEntry[] assets = new GameAssetEntry[0];

        public static GameAssetManifest Parse(string json) => JsonUtility.FromJson<GameAssetManifest>(json);

        /// <summary>The manifest on disk (the project's own, read as a file: it is the importer's source of truth, not an imported asset).</summary>
        public static GameAssetManifest ReadFile()
        {
            string path = Path.Combine(Application.dataPath, "Hacs/GameAssets/manifest.json");
            return File.Exists(path) ? Parse(File.ReadAllText(path)) : null;
        }
    }
}
