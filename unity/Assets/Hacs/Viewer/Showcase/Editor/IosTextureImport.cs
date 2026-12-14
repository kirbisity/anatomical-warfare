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
        public static readonly string[] Folders = { "Assets/Hacs/Viewer/", "Assets/Hacs/GameAssets/", "Assets/ThirdParty/", MenuFolder };
        /// <summary>The hub's Menu pictures (the hub's ruling, 2026-12-13): ASTC at most <see cref="MenuMax"/>, and the portrait card sheet at <see cref="SheetMax"/>.</summary>
        public const string MenuFolder = "Assets/Hacs/Menu/", CardSheet = "Assets/Hacs/GameAssets/portraits/card.png";
        public const int MenuMax = 2048, SheetMax = 4096;
        /// <summary>A face photo's albedo on the phone (round 2: a face is a few hundred pixels tall on a phone's screen at the closest; 232 ship).</summary>
        public const int FaceAlbedoMax = 512;
        /// <summary>The longest side on the phone: a tiled surface, a model's map, a face map; skies and UI pictures keep more.</summary>
        public const int SurfaceMax = 1024, SkyMax = 2048, UiMax = 2048;
        /// <summary>A picture the PC keeps uncompressed stays so on the phone only at or below this size (a lookup, a small mask); a larger one is ASTC 4x4.</summary>
        public const int UncompressedMax = 256;

        public struct IosTexture
        {
            public int MaxSize;
            public TextureImporterFormat Format;
            public bool Uncompressed;
        }

        private const int Version = 6;
        public override uint GetVersion() => Version;
        public override int GetPostprocessOrder() => 1000;

        /// <summary>
        /// The app's icon and launch picture (PlayerBuild.IconPath, LaunchPath): kept whole on every platform, at their own size (no power-of-two scaling,
        /// up to <see cref="AppArtMax"/>), uncompressed and without mips. Xcode's icons and launch screen are made from the imported picture, so round 5's
        /// 1024 cap left a 2360-wide launch picture at 1024 x 512, soft on a phone's screen.
        /// </summary>
        public const string AppArtFolder = "Assets/Hacs/Viewer/Showcase/Ios/";
        public const int AppArtMax = 4096;

        public static bool IsAppArt(string path) => path != null && path.Replace('\\', '/').StartsWith(AppArtFolder, StringComparison.Ordinal);

        private void OnPreprocessTexture()
        {
            var importer = (TextureImporter)assetImporter;
            if (IsAppArt(assetPath))
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = AppArtMax;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                TextureImporterPlatformSettings art = importer.GetPlatformTextureSettings(Platform);
                art.overridden = true;
                art.maxTextureSize = AppArtMax;
                art.format = TextureImporterFormat.RGBA32;
                art.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SetPlatformTextureSettings(art);
                return;
            }
            bool hdr = assetPath.EndsWith(".hdr", StringComparison.OrdinalIgnoreCase) || assetPath.EndsWith(".exr", StringComparison.OrdinalIgnoreCase);
            if (!Rule(assetPath, importer.textureType, importer.textureShape, importer.textureCompression == TextureImporterCompression.Uncompressed, hdr, importer.maxTextureSize, out IosTexture rule)) return;
            if (importer.npotScale == TextureImporterNPOTScale.None && assetPath != CardSheet)
            {
                importer.GetSourceTextureWidthAndHeight(out int width, out int height);
                rule.MaxSize = PowerOfTwoCap(width, height, rule.MaxSize);
            }
            TextureImporterPlatformSettings phone = importer.GetPlatformTextureSettings(Platform);
            phone.overridden = true;
            phone.maxTextureSize = rule.MaxSize;
            phone.format = rule.Format;
            phone.textureCompression = rule.Uncompressed ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            phone.resizeAlgorithm = TextureResizeAlgorithm.Mitchell;
            importer.SetPlatformTextureSettings(phone);
        }

        /// <summary>
        /// The size cap that makes a picture kept at its own size (no power-of-two scaling) a power of two on the phone, where the build stored a non-power-of-two
        /// picture uncompressed whatever its ASTC setting (the faces' 768x384 normal maps came out RGBA32, 1.5 MB each): the largest power of two not above its
        /// longer side and <paramref name="cap"/>. A power-of-two picture keeps <paramref name="cap"/>, and so does a small one (at most
        /// <see cref="UncompressedMax"/> a side: an icon is worth more sharp and uncompressed than shrunk).
        /// </summary>
        public static int PowerOfTwoCap(int width, int height, int cap)
        {
            int longest = Math.Max(width, height);
            if (longest <= UncompressedMax || ((width & (width - 1)) == 0 && (height & (height - 1)) == 0)) return cap;
            int pot = 1;
            while (pot * 2 <= longest) pot *= 2;
            return Math.Min(cap, Math.Max(32, pot));
        }

        /// <summary>
        /// The iPhone's setting for a picture at <paramref name="path"/>, or false when it is not one of the Mac's (left to Unity's iOS default). ASTC by kind: 6x6 for
        /// colour, 5x5 for normal maps, 4x4 for UI and sprites (flat colours band at 6x6), HDR 6x6 for the skies. A picture the PC keeps uncompressed (the faces' fine
        /// normal maps, the armour's tiles: read by the shader as numbers) is ASTC 4x4 on the phone, the format's finest (8 bits a pixel, a quarter of RGBA32: the first
        /// build's 232 face normal maps alone were 350 MB uncompressed); only a small one stays uncompressed. Never larger than the PC's own size.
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
            int cap = path == CardSheet ? SheetMax : path.StartsWith(MenuFolder, StringComparison.Ordinal) ? MenuMax : sky ? SkyMax : ui ? UiMax : SurfaceMax;
            if (path.Contains("/Resources/Faces/") && lower.EndsWith("-albedo.jpg")) cap = FaceAlbedoMax;
            rule.MaxSize = Math.Min(pcMax > 0 ? Math.Max(pcMax, path == CardSheet ? SheetMax : 0) : cap, cap);
            rule.Uncompressed = uncompressed && rule.MaxSize <= UncompressedMax;
            rule.Format = rule.Uncompressed ? TextureImporterFormat.Automatic
                : uncompressed ? TextureImporterFormat.ASTC_4x4
                : hdr ? TextureImporterFormat.ASTC_HDR_6x6
                : type == TextureImporterType.NormalMap ? TextureImporterFormat.ASTC_5x5
                : ui ? TextureImporterFormat.ASTC_4x4
                : TextureImporterFormat.ASTC_6x6;
            return true;
        }
    }
}
