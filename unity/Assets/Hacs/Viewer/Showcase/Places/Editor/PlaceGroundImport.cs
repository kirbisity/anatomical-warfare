using UnityEditor;

namespace Hacs.Viewer.Showcase.Places.Editor
{
    /// <summary>
    /// The families' ambientCG ground maps (fetch-assets.mjs: Assets/ThirdParty/AmbientCG/) imported as the Terrain's layers want them: the OpenGL normal maps as
    /// normal maps (linear), the colour maps as colour; both mipmapped, repeating, at most 2048.
    /// </summary>
    public sealed class PlaceGroundImport : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/ThirdParty/AmbientCG/", System.StringComparison.Ordinal)) return;
            var importer = (TextureImporter)assetImporter;
            bool normal = assetPath.Contains("_NormalGL");
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !normal;
            importer.mipmapEnabled = true;
            importer.wrapMode = UnityEngine.TextureWrapMode.Repeat;
            importer.maxTextureSize = 2048;
        }
    }
}
