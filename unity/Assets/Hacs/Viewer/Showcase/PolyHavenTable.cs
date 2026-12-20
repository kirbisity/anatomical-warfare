using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The flagships' Poly Haven assets in a player (slice LS7). The editor finds them by project path (AssetDatabase, set on <see cref="ShowcaseForest.Load"/> by LiveLook);
    /// a player has no AssetDatabase, so the player build puts each asset folder's textures and model files into one of these, saved under Resources/hacs-polyhaven/,
    /// and this answers a project path from it. A folder's table is loaded the first time one of its assets is asked for (the forest's and the Colosseum's are not
    /// both in memory until both are played). Nothing is made in the editor: the table is built by the player build and removed after it.
    /// </summary>
    public sealed class PolyHavenTable : ScriptableObject
    {
        public const string ResourcesFolder = "hacs-polyhaven";
        /// <summary>
        /// The scanned assets' roots a player answers from its tables: Poly Haven's and ambientCG's. The ambientCG scans (the ground's grass, earth and rock layers,
        /// PlaceGround.RolesOf) were not in the tables: a player found none, the field family's places (Agincourt) stood a Terrain with no layers and drew it white,
        /// and the dust's lost their grass. A folder's id is its name under its root (the ids do not overlap).
        /// </summary>
        public static readonly string[] Roots = { ShowcaseForest.Root, "Assets/ThirdParty/AmbientCG/" };
        public string[] Paths = Array.Empty<string>();
        public UnityEngine.Object[] Objects = Array.Empty<UnityEngine.Object>();

        private static readonly Dictionary<string, PolyHavenTable> Loaded = new Dictionary<string, PolyHavenTable>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            if (ShowcaseForest.Load != null) return;   // (the editor's AssetDatabase is already there)
            // (lane 6: no Resources.LoadAll here any more: it loaded every folder's table, and through their Objects every Poly Haven texture and mesh
            // file of the game, at boot. Find answers null for a build without tables, so the showcase stands without the scans as before)
            ShowcaseForest.Load = Find;
        }

        /// <summary>The asset at a project path ("Assets/ThirdParty/PolyHaven/&lt;id&gt;/&lt;file&gt;", or under another of <see cref="Roots"/>), or null.</summary>
        public static UnityEngine.Object Find(string path, Type type)
        {
            string root = null;
            foreach (string r in Roots) if (path.StartsWith(r, StringComparison.Ordinal)) { root = r; break; }
            if (root == null) return null;
            string rest = path.Substring(root.Length);
            int slash = rest.IndexOf('/');
            if (slash < 0) return null;
            string id = rest.Substring(0, slash);
            if (!Loaded.TryGetValue(id, out PolyHavenTable table))
            {
                table = Resources.Load<PolyHavenTable>(ResourcesFolder + "/" + id);
                Loaded[id] = table;
            }
            if (table == null) return null;
            int at = Array.IndexOf(table.Paths, path);
            if (at < 0) return null;
            UnityEngine.Object found = table.Objects[at];
            return found != null && type.IsInstanceOfType(found) ? found : null;
        }
    }
}
