using System.IO;
using UnityEditor;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// The iPhone's audio import (lane 6, round 3): an iOS override on each of the game's clips, the PC's settings (GameAssetsPostprocessor's, from
    /// the manifest) left as they are. Music streams as Vorbis at a phone's quality; a short effect is decompressed when loaded (no decoding while it
    /// plays, little memory at its length); a longer one stays compressed in memory. "Short" is read from the source file's size, as the importer
    /// runs before the clip's length is known.
    /// </summary>
    public sealed class IosAudioImport : AssetPostprocessor
    {
        public const string Platform = "iOS";
        private const int Version = 1;
        public const string MusicFolder = "Assets/Hacs/GameAssets/music/";
        public const string GameAssetsFolder = "Assets/Hacs/GameAssets/";
        /// <summary>An effect's source below this (bytes; about a second of mp3) is short.</summary>
        public const long ShortBytes = 32 * 1024;
        public const float MusicQuality = 0.45f, EffectQuality = 0.6f;

        public override int GetPostprocessOrder() => 1000;
        public override uint GetVersion() => Version;

        /// <summary>The iOS settings for the clip at <paramref name="path"/> whose source is <paramref name="bytes"/> long; false for a clip that keeps the PC's.</summary>
        public static bool Rule(string path, long bytes, out AudioImporterSampleSettings settings)
        {
            settings = new AudioImporterSampleSettings { sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate, compressionFormat = AudioCompressionFormat.Vorbis };
            string p = path.Replace('\\', '/');
            if (!p.StartsWith(GameAssetsFolder, System.StringComparison.Ordinal)) return false;
            if (p.StartsWith(MusicFolder, System.StringComparison.Ordinal))
            {
                settings.loadType = AudioClipLoadType.Streaming;
                settings.quality = MusicQuality;
                settings.preloadAudioData = false;
                return true;
            }
            bool shortClip = bytes < ShortBytes;
            settings.loadType = shortClip ? AudioClipLoadType.DecompressOnLoad : AudioClipLoadType.CompressedInMemory;
            settings.quality = EffectQuality;
            settings.preloadAudioData = true;
            return true;
        }

        private void OnPreprocessAudio()
        {
            var importer = (AudioImporter)assetImporter;
            long bytes = File.Exists(assetPath) ? new FileInfo(assetPath).Length : 0;
            if (Rule(assetPath, bytes, out AudioImporterSampleSettings settings))
            {
                // (a clip loaded only when it is wanted on the PC, the stories' own, waits on the phone too)
                settings.preloadAudioData &= importer.defaultSampleSettings.preloadAudioData;
                importer.SetOverrideSampleSettings(Platform, settings);
            }
        }
    }
}
