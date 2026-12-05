// A1: the converted web assets. Every manifest entry exists, hashes as recorded, and imported with the settings the manifest asks for; a WebP's
// PNG holds exactly the decoded WebP's pixels; the loader answers by the JS's names; convert.mjs --check finds nothing out of date.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Hacs.Assets.Tests
{
    public sealed class GameAssetsTests
    {
        static GameAssetManifest manifest;

        static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        static string RepoRoot => Path.GetFullPath(Path.Combine(ProjectRoot, ".."));

        static string Hex(byte[] bytes)
        {
            StringBuilder text = new StringBuilder(bytes.Length * 2);
            for (int at = 0; at < bytes.Length; at += 1) text.Append(bytes[at].ToString("x2"));
            return text.ToString();
        }

        static string Sha(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create()) return Hex(sha.ComputeHash(bytes));
        }

        [OneTimeSetUp]
        public void Load()
        {
            manifest = GameAssetManifest.ReadFile();
            Assert.NotNull(manifest, "manifest.json is missing: run node unity/Tools~/assets/convert.mjs");
            GameAssets.Reset();
        }

        [Test]
        public void The_manifest_is_whole_and_its_keys_are_unique()
        {
            Assert.AreEqual(1, manifest.version);
            Assert.AreEqual(manifest.count, manifest.assets.Length);
            Assert.Greater(manifest.assets.Length, 400);
            HashSet<string> keys = new HashSet<string>();
            HashSet<string> targets = new HashSet<string>();
            foreach (GameAssetEntry entry in manifest.assets)
            {
                Assert.IsTrue(keys.Add(entry.key), "duplicate key " + entry.key);
                Assert.IsTrue(targets.Add(entry.target), "duplicate target " + entry.target);
                Assert.IsTrue(entry.IsTexture || entry.IsAudio || entry.IsText, entry.key + ": kind " + entry.kind);
                Assert.IsTrue(entry.source.path.Length > 0 || entry.source.module.Length > 0, entry.key + ": no source");
            }
        }

        [Test]
        public void Every_entry_exists_and_hashes_as_recorded()
        {
            foreach (GameAssetEntry entry in manifest.assets)
            {
                string path = Path.Combine(ProjectRoot, entry.target);
                Assert.IsTrue(File.Exists(path), entry.key + ": " + entry.target + " is missing");
                byte[] bytes = File.ReadAllBytes(path);
                if (entry.IsText) bytes = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(bytes).Replace("\r\n", "\n"));
                Assert.AreEqual(entry.bytes, bytes.LongLength, entry.key + ": size");
                Assert.AreEqual(entry.targetSha256, Sha(bytes), entry.key + ": sha256");
                Assert.IsTrue(File.Exists(path + ".meta"), entry.key + ": not imported (no .meta)");
            }
        }

        [Test]
        public void Files_copied_whole_are_the_source_files()
        {
            int checkedFiles = 0;
            foreach (GameAssetEntry entry in manifest.assets)
            {
                if (entry.source.path.Length == 0 || entry.sourceFormat == "webp" || entry.IsText) continue;
                byte[] source = File.ReadAllBytes(Path.Combine(RepoRoot, entry.source.path));
                Assert.AreEqual(entry.sourceSha256, Sha(source), entry.key + ": the source changed (run convert.mjs)");
                Assert.AreEqual(entry.targetSha256, entry.sourceSha256, entry.key + ": a copy must be byte for byte");
                checkedFiles += 1;
            }
            Assert.Greater(checkedFiles, 300);
        }

        [Test]
        public void Every_texture_imported_with_its_settings_and_size()
        {
            int textures = 0;
            foreach (GameAssetEntry entry in manifest.assets)
            {
                if (!entry.IsTexture) continue;
                textures += 1;
                TextureImporter importer = AssetImporter.GetAtPath(entry.target) as TextureImporter;
                Assert.NotNull(importer, entry.key + ": no texture importer");
                GameAssetImport want = entry.import;
                Assert.AreEqual(want.normal ? TextureImporterType.NormalMap : TextureImporterType.Default, importer.textureType, entry.key + ": type");
                Assert.AreEqual(want.srgb && !want.normal, importer.sRGBTexture, entry.key + ": sRGB");
                Assert.AreEqual(want.wrapU, importer.wrapModeU.ToString(), entry.key + ": wrap U");
                Assert.AreEqual(want.wrapV, importer.wrapModeV.ToString(), entry.key + ": wrap V");
                Assert.AreEqual(want.filter, importer.filterMode.ToString(), entry.key + ": filter");
                Assert.AreEqual(want.mipmaps, importer.mipmapEnabled, entry.key + ": mipmaps");
                Assert.AreEqual(want.aniso, importer.anisoLevel, entry.key + ": aniso");
                Assert.AreEqual(want.readable, importer.isReadable, entry.key + ": readable");
                Assert.AreEqual(want.maxSize, importer.maxTextureSize, entry.key + ": max size");
                Assert.AreEqual(want.alphaIsTransparency, importer.alphaIsTransparency, entry.key + ": alpha is transparency");
                Assert.AreEqual(TextureImporterNPOTScale.None, importer.npotScale, entry.key + ": npot");
                TextureImporterCompression compression = want.compression == "None" ? TextureImporterCompression.Uncompressed : want.compression == "High" ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed;
                Assert.AreEqual(compression, importer.textureCompression, entry.key + ": compression");
                Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(entry.target);
                Assert.NotNull(texture, entry.key + ": did not import as a texture");
                Assert.AreEqual(entry.width, texture.width, entry.key + ": width");
                Assert.AreEqual(entry.height, texture.height, entry.key + ": height");
            }
            Assert.Greater(textures, 100);
        }

        [Test]
        public void Every_sound_imported_with_its_settings_and_length()
        {
            int sounds = 0;
            foreach (GameAssetEntry entry in manifest.assets)
            {
                if (!entry.IsAudio) continue;
                sounds += 1;
                AudioImporter importer = AssetImporter.GetAtPath(entry.target) as AudioImporter;
                Assert.NotNull(importer, entry.key + ": no audio importer");
                GameAssetImport want = entry.import;
                AudioImporterSampleSettings sample = importer.defaultSampleSettings;
                Assert.AreEqual(want.loadType, sample.loadType.ToString(), entry.key + ": load type");
                Assert.AreEqual(want.compressionFormat == "Pcm" ? "PCM" : want.compressionFormat, sample.compressionFormat.ToString(), entry.key + ": format");
                Assert.AreEqual(want.quality, sample.quality, 1e-6, entry.key + ": quality");
                Assert.AreEqual(want.preload, sample.preloadAudioData, entry.key + ": preload");
                Assert.AreEqual(want.forceToMono, importer.forceToMono, entry.key + ": mono");
                Assert.AreEqual(want.loadInBackground, importer.loadInBackground, entry.key + ": background");
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(entry.target);
                Assert.NotNull(clip, entry.key + ": did not import as a clip");
                Assert.AreEqual(entry.audio.sampleRate, clip.frequency, entry.key + ": sample rate");
                Assert.AreEqual(entry.audio.channels, clip.channels, entry.key + ": channels");
                // The MP3's frames say how long it is; Unity may trim the encoder's delay (a few tens of ms), no more.
                Assert.AreEqual(entry.audio.seconds, clip.length, 0.12, entry.key + ": length");
            }
            Assert.Greater(sounds, 300);
        }

        /// <summary>The PNG's pixels as straight RGBA8, rows top to bottom (a Unity texture is bottom up), hashed.</summary>
        static string PixelsOf(string path, out int width, out int height)
        {
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.IsTrue(ImageConversion.LoadImage(texture, File.ReadAllBytes(path), false), path);
                width = texture.width;
                height = texture.height;
                Color32[] pixels = texture.GetPixels32();
                byte[] rgba = new byte[width * height * 4];
                int to = 0;
                for (int y = height - 1; y >= 0; y -= 1)
                {
                    for (int x = 0; x < width; x += 1)
                    {
                        Color32 pixel = pixels[y * width + x];
                        rgba[to] = pixel.r;
                        rgba[to + 1] = pixel.g;
                        rgba[to + 2] = pixel.b;
                        rgba[to + 3] = pixel.a;
                        to += 4;
                    }
                }
                return Sha(rgba);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void A_webp_and_its_png_hold_the_same_pixels()
        {
            int webps = 0;
            foreach (GameAssetEntry entry in manifest.assets)
            {
                if (entry.sourceFormat != "webp") continue;
                webps += 1;
                // pixelsSha256 is the hash of the WebP as Windows' codec decoded it (webp2png.ps1), made when the PNG was.
                string hash = PixelsOf(Path.Combine(ProjectRoot, entry.target), out int width, out int height);
                Assert.AreEqual(entry.width, width, entry.key + ": width");
                Assert.AreEqual(entry.height, height, entry.key + ": height");
                Assert.AreEqual(entry.pixelsSha256, hash, entry.key + ": the PNG's pixels are not the decoded WebP's");
            }
            Assert.AreEqual(61, webps);
        }

        [Test]
        public void The_loader_answers_by_the_JS_names()
        {
            Assert.IsTrue(GameAssets.Has("skyball/meadow/band"));
            Texture2D band = GameAssets.Texture("skyball/meadow/band");
            Assert.AreEqual(4096, band.width);
            Assert.AreEqual(TextureWrapMode.Repeat, band.wrapModeU);
            Assert.AreEqual(TextureWrapMode.Clamp, band.wrapModeV);
            Assert.AreEqual(58, GameAssets.KeysWithPrefix("battles/").Count);
            AudioClip clash = GameAssets.Audio("samples/clash-1");
            Assert.AreEqual(32000, clash.frequency);
            Assert.AreEqual(1, clash.channels);
            StringAssert.Contains("<html", GameAssets.Text("docs/armour").text);
            StringAssert.Contains("\"meadow\"", GameAssets.Text("skyball/photo-meta").text);
            Assert.Throws<KeyNotFoundException>(() => GameAssets.Texture("skyball/nowhere"));
            Assert.Throws<InvalidOperationException>(() => GameAssets.Audio("battles/mohi"));
            Assert.AreEqual(manifest.assets.Length, GameAssets.Keys.Count);
        }

        [Test]
        public void The_catalog_holds_every_asset()
        {
            GameAssetsCatalog catalog = AssetDatabase.LoadAssetAtPath<GameAssetsCatalog>(Hacs.Assets.Editor.GameAssetsCatalogBuilder.CatalogPath);
            Assert.NotNull(catalog, "no catalog: run Hacs/Game Assets/Build Catalog");
            Assert.AreEqual(manifest.assets.Length, catalog.items.Length);
            for (int at = 0; at < catalog.items.Length; at += 1)
            {
                Assert.AreEqual(manifest.assets[at].key, catalog.items[at].key);
                Assert.AreEqual(manifest.assets[at].target, AssetDatabase.GetAssetPath(catalog.items[at].asset), manifest.assets[at].key);
            }
        }

        [Test]
        public void Convert_check_finds_nothing_out_of_date()
        {
            string node = @"C:\Program Files\nodejs\node.exe";
            if (!File.Exists(node)) Assert.Inconclusive("node is not installed at " + node);
            ProcessStartInfo start = new ProcessStartInfo(node, "unity/Tools~/assets/convert.mjs --check")
            {
                WorkingDirectory = RepoRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using (Process process = Process.Start(start))
            {
                string output = process.StandardOutput.ReadToEnd();
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();
                Debug.Log(output);
                Assert.AreEqual(0, process.ExitCode, output + error);
            }
        }
    }
}
