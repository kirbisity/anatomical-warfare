using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The baked data files (TextAssets) read once and let go (lane 6, memory on the phone): a Resources TextAsset stays in memory as long as nothing
    /// unloads it, beside the managed copy its <c>bytes</c> makes and the meshes made from them, so the helmets' 41 MB and the trees' meshes were
    /// held two or three times over. <see cref="Take"/> gives the bytes and unloads the asset (a later Load reads it from disk again).
    /// In the editor the asset is kept (the asset database's own copy; other tools hold it) unless <see cref="ReleaseInEditor"/>.
    /// </summary>
    public static class ResourceBytes
    {
        /// <summary>Unload in the editor too (a test).</summary>
        public static bool ReleaseInEditor;

        /// <summary>The bytes of the Resources TextAsset <paramref name="name"/> (null if none), the asset unloaded once they are read.</summary>
        public static byte[] Take(string name)
        {
            var asset = Resources.Load<TextAsset>(name);
            if (asset == null) return null;
            byte[] bytes = asset.bytes;
            Release(asset);
            return bytes;
        }

        /// <summary>Unload an asset read from disk whose data has been made into something else (in a player; in the editor only if <see cref="ReleaseInEditor"/>).</summary>
        public static void Release(Object asset)
        {
            if (asset == null || (Application.isEditor && !ReleaseInEditor)) return;
            Resources.UnloadAsset(asset);
        }
    }
}
