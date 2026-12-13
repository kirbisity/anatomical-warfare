using System;
using UnityEditor;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// The iPhone's texture overrides (lane 6) for the Mac's art folders: every picture under Viewer, GameAssets and ThirdParty gets an iPhone platform setting of
    /// ASTC at a phone's size, beside what the other postprocessors (FaceTextureImport, PlaceGroundImport, GameAssetsPostprocessor) set for every platform.
    /// It runs after them (its order) and only touches the iPhone's settings, so the PC's import is as it was. The rule is <see cref="Rule"/> (tested).
    /// </summary>
    public sealed class IosTextureImport : AssetPostprocessor
    {
        public const string Platform = "iPhone";
        /// <summary>The Mac's art folders (the hub's Menu keeps its own import settings: needs/mac-iphone.md).</summary>
        public static readonly string[] Folders = { "Assets/Hacs/Viewer/", "Assets/Hacs/GameAssets/", "Assets/ThirdParty/" };
        /// <summary>The longest side on the phone: a tiled surface, a model's map, a face map; skies and UI pictures keep more.</summary>
        public const int SurfaceMax = 1024, SkyMax = 2048, UiMax = 2048;

        public struct IosTexture
        {
            public int MaxSize;
            public TextureImporterFormat Format;
            public bool Uncompressed;
        }

        private const int Version = 1;
        public override uint GetVersion() => Version;
        public override int GetPostprocessOrder() => 1000;

        private void OnPreprocessTexture()
        {
            var importer = (TextureImporter)assetImporter;
            bool hdr = assetPath.EndsWith(".hdr", StringComparison.OrdinalIgnoreCase) || assetPath.EndsWith(".exr", StringComparison.OrdinalIgnoreCase);
            if (!Rule(assetPath, importer.textureType, importer.textureShape, importer.textureCompression == TextureImporterCompression.Uncompressed, hdr, importer.maxTextureSize, out IosTexture rule)) return;
            TextureImporterPlatformSettings phone = importer.GetPlatformTextureSettings(Platform);
            phone.overridden = true;
            phone.maxTextureSize = rule.MaxSize;
            phone.format = rule.Format;
            phone.textureCompression = rule.Uncompressed ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            phone.resizeAlgorithm = TextureResizeAlgorithm.Mitchell;
            importer.SetPlatformTextureSettings(phone);
        }

        /// <summary>
        /// The iPhone's setting for a picture at <paramref name="path"/>, or false when it is not one of the Mac's (left to Unity's iOS default). ASTC by kind: 6x6 for
        /// colour, 5x5 for normal maps, 4x4 for UI and sprites (flat colours band at 6x6), HDR 6x6 for the skies; a picture the PC keeps uncompressed (a face's data maps)
        /// stays uncompressed and is only made smaller. Never larger than the PC's own size.
        /// </summary>
        public static bool Rule(string path, TextureImporterType type, TextureImporterShape shape, bool uncompressed, bool hdr, int pcMax, out IosTexture rule)
        {
            rule = default;
            if (string.IsNullOrEmpty(path)) return false;
            bool ours = false;
            foreach (string folder in Folders) if (path.StartsWith(folder, StringComparison.Ordinal)) ours = true;
            if (!ours) return false;
            string lower = path.ToLowerInvariant();
            bool sky = hdr || shape == TextureImporterShape.TextureCube || lower.Contains("/skyball/") || lower.Contains("sky");
            bool ui = type == TextureImporterType.Sprite || type == TextureImporterType.GUI;
            int cap = sky ? SkyMax : ui ? UiMax : SurfaceMax;
            rule.MaxSize = Math.Min(pcMax > 0 ? pcMax : cap, cap);
            rule.Uncompressed = uncompressed;
            rule.Format = uncompressed ? TextureImporterFormat.Automatic
                : hdr ? TextureImporterFormat.ASTC_HDR_6x6
                : type == TextureImporterType.NormalMap ? TextureImporterFormat.ASTC_5x5
                : ui ? TextureImporterFormat.ASTC_4x4
                : TextureImporterFormat.ASTC_6x6;
            return true;
        }
    }
}
