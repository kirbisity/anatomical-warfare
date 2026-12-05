using System.IO;
using UnityEditor;
using UnityEngine;

namespace Hacs.Viewer.Editor
{
    /// <summary>
    /// Import settings of the photo faces' maps (Viewer/Resources/Faces, copied byte for byte from assets/faces by unity/Tools~/gen-faces.mjs): the
    /// shader reads each as numbers (relief, fine normal, roughness, pores, detail, wrinkles: linear, never compressed; their blue is a mask the
    /// eye is drawn by) or as colour (the albedo: compressed at high quality). Mipmapped, bilinear, clamped (the pores repeat down the head). The
    /// maps are read as they are by the shader, not as Unity's normal maps (no DXT5nm swizzle). <c>Hacs / Viewer / Reimport Face Maps</c> applies
    /// them to files imported before this ran.
    /// </summary>
    public sealed class FaceTextureImport : AssetPostprocessor
    {
        public const string Folder = "Assets/Hacs/Viewer/Resources/Faces/";
        private const int Version = 1;

        public override uint GetVersion() => Version;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (TextureImporter)assetImporter;
            string name = Path.GetFileName(assetPath);
            bool colour = name.EndsWith("-albedo.jpg");
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = colour;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapModeU = TextureWrapMode.Clamp;
            importer.wrapModeV = name == "pores.png" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            if (name == "pores.png") importer.wrapModeU = TextureWrapMode.Repeat;
            importer.isReadable = false;
            importer.maxTextureSize = 4096;
            importer.textureCompression = colour ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
        }

        [MenuItem("Hacs/Viewer/Reimport Face Maps")]
        public static void Reimport()
        {
            string[] files = Directory.GetFiles(Folder, "*.*");
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string file in files)
                {
                    if (file.EndsWith(".meta")) continue;
                    AssetDatabase.ImportAsset(file.Replace('\\', '/'), ImportAssetOptions.ForceUpdate);
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            Debug.Log("[viewer] reimported the face maps in " + Folder);
        }
    }
}
