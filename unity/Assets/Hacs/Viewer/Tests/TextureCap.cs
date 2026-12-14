using UnityEditor;
using UnityEditor.Build;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// A picture's largest side as the active build target imports it (lane 6): the target's own override if it has one (the iPhone's ASTC caps,
    /// IosTextureImport), else the importer's default. Tests that read an imported picture's size compare against this, so they hold on the PC and
    /// the iPhone target alike.
    /// </summary>
    public static class TextureCap
    {
        public static int Of(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return int.MaxValue;
            string platform = NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget)).TargetName;
            TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings(platform);
            return settings != null && settings.overridden ? settings.maxTextureSize : importer.maxTextureSize;
        }
    }
}
