// Sets the import settings of every converted asset from manifest.json (written by unity/Tools~/assets/convert.mjs), as the JS treats it:
// colour space, wrap, filter, mipmaps, anisotropy, readability and compression for pictures; load type and format for sounds.
// An asset the manifest does not list is left alone.

using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Hacs.Assets.Editor
{
    public sealed class GameAssetsPostprocessor : AssetPostprocessor
    {
        static Dictionary<string, GameAssetEntry> byTarget;
        static DateTime readAt;
        static uint manifestVersion;

        static string ManifestFile => Path.Combine(Application.dataPath, "Hacs/GameAssets/manifest.json");

        static void Refresh()
        {
            string file = ManifestFile;
            if (!File.Exists(file)) { byTarget = new Dictionary<string, GameAssetEntry>(); manifestVersion = 0; return; }
            DateTime stamp = File.GetLastWriteTimeUtc(file);
            if (byTarget != null && stamp == readAt) return;
            string text = File.ReadAllText(file);
            GameAssetManifest manifest = GameAssetManifest.Parse(text);
            byTarget = new Dictionary<string, GameAssetEntry>(manifest.assets.Length);
            foreach (GameAssetEntry entry in manifest.assets) byTarget[entry.target] = entry;
            uint hash = 2166136261;
            foreach (char c in text) hash = (hash ^ c) * 16777619;
            manifestVersion = hash;
            readAt = stamp;
        }

        /// <summary>The entry of a project path, or null.</summary>
        public static GameAssetEntry EntryOf(string assetPath)
        {
            Refresh();
            return byTarget.TryGetValue(assetPath, out GameAssetEntry entry) ? entry : null;
        }

        // A changed manifest (a setting changed in convert.mjs) re-imports what it lists.
        public override uint GetVersion()
        {
            Refresh();
            return manifestVersion ^ 1u;
        }

        static TextureWrapMode Wrap(string name) => name == "Repeat" ? TextureWrapMode.Repeat : name == "Mirror" ? TextureWrapMode.Mirror : TextureWrapMode.Clamp;

        static FilterMode Filter(string name) => name == "Point" ? FilterMode.Point : name == "Trilinear" ? FilterMode.Trilinear : FilterMode.Bilinear;

        /// <summary>Applies an entry's texture settings to its importer (also what the tests expect it to have done).</summary>
        public static void Apply(TextureImporter importer, GameAssetImport settings)
        {
            importer.textureType = settings.normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.sRGBTexture = settings.srgb && !settings.normal;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = settings.alphaIsTransparency;
            importer.wrapModeU = Wrap(settings.wrapU);
            importer.wrapModeV = Wrap(settings.wrapV);
            importer.filterMode = Filter(settings.filter);
            importer.mipmapEnabled = settings.mipmaps;
            importer.anisoLevel = settings.aniso;
            importer.isReadable = settings.readable;
            importer.maxTextureSize = settings.maxSize;
            // The picture's own size (the JS draws it as it is): no rounding to a power of two.
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.crunchedCompression = false;
            importer.textureCompression = settings.compression == "None" ? TextureImporterCompression.Uncompressed
                : settings.compression == "High" ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed;
        }

        static AudioClipLoadType LoadType(string name) => name == "Streaming" ? AudioClipLoadType.Streaming : name == "CompressedInMemory" ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;

        static AudioCompressionFormat Format(string name) => name == "Pcm" ? AudioCompressionFormat.PCM : name == "Adpcm" ? AudioCompressionFormat.ADPCM : AudioCompressionFormat.Vorbis;

        public static void Apply(AudioImporter importer, GameAssetImport settings)
        {
            AudioImporterSampleSettings sample = importer.defaultSampleSettings;
            sample.loadType = LoadType(settings.loadType);
            sample.compressionFormat = Format(settings.compressionFormat);
            sample.quality = settings.quality;
            sample.preloadAudioData = settings.preload;
            sample.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            importer.defaultSampleSettings = sample;
            importer.forceToMono = settings.forceToMono;
            importer.loadInBackground = settings.loadInBackground;
        }

        void OnPreprocessTexture()
        {
            GameAssetEntry entry = EntryOf(assetPath);
            if (entry != null && entry.IsTexture) Apply((TextureImporter)assetImporter, entry.import);
        }

        void OnPreprocessAudio()
        {
            GameAssetEntry entry = EntryOf(assetPath);
            if (entry != null && entry.IsAudio) Apply((AudioImporter)assetImporter, entry.import);
        }
    }
}
