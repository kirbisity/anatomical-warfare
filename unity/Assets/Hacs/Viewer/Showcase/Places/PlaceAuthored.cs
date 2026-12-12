using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A place as a person edits it in the Unity editor (PARITY D57: places are built in the editor, then baked into what the sim reads): the root of the place's own
    /// scene, which PlaceAuthoring stands once from the shared world system and never over a person's work. Its <see cref="Land"/> holds the Terrains' saved data
    /// (to paint) and where they lie; <see cref="Near"/> and <see cref="Far"/> are the scene's Terrains drawing it; prefabs a person drops into the place go under
    /// <see cref="Placed"/>. The stage reads the land in place of making the ground (<see cref="PlaceStage"/>); a baker reads this root.
    /// </summary>
    public sealed class PlaceAuthored : MonoBehaviour
    {
        /// <summary>Where the authored places live: a folder a place, holding its scene, its land and its Terrains' data and layers.</summary>
        public const string Root = "Assets/Hacs/Viewer/Showcase/Places/Authored/";

        public PlaceAuthoredLand Land;
        public Terrain Near, Far;
        /// <summary>The placed objects: every prefab a person drops into the place, under this.</summary>
        public Transform Placed;

        public static string Folder(string key, string root = Root) => root + key + "/";
        public static string ScenePath(string key, string root = Root) => Folder(key, root) + key + ".unity";
        public static string LandPath(string key, string root = Root) => Folder(key, root) + key + "-land.asset";
    }
}
