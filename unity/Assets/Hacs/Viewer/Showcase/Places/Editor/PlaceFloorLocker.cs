using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places.Editor
{
    /// <summary>
    /// The floor lock in the editor (terrain design S1, section 2.2; the maths is PlaceFloorLock's): an authored place's near Terrain over the fought floor and the
    /// sim's margin is re-stamped from the sim's own ground when it is authored, every time its scene is saved, and from the menu; the baker refuses a place whose
    /// floor is not the sim's (<see cref="Check"/>). The sim's ground is createWorld's arena at the place with HACS's content (PlaceBakeScenes.HandBuilt: the lie,
    /// levelled under soft ground, or the place's .hland), so the drawn floor is the fought one and the sim never changes. Beyond the margin the land is a person's.
    /// </summary>
    public static class PlaceFloorLocker
    {
        /// <summary>The sim's ground at <paramref name="key"/> (the sim's frame) and the area it locks, or null where the sim has no ground there (the ring, a place that draws itself).</summary>
        public static Func<double, double, double> SimGround(string key, out PlaceFloorLock.Area area)
        {
            Arena arena = PlaceBakeScenes.HandBuilt(key);
            area = new PlaceFloorLock.Area(arena.HalfX, arena.HalfZ, CSharpSim.Data.T.EnvLie.Margin);
            return PlaceFloorLock.SimGround(arena);
        }

        /// <summary>
        /// Lock <paramref name="authored"/>'s floor: re-stamp its near Terrain from the sim where <paramref name="restamp"/> (undoable), then check it. Null where there is
        /// nothing to lock (no land, no near Terrain, no sim ground at the place).
        /// </summary>
        public static PlaceFloorLock.Check Lock(PlaceAuthored authored, bool restamp)
        {
            if (authored == null || authored.Land == null || authored.Near == null || authored.Near.terrainData == null || string.IsNullOrEmpty(authored.Land.Key)) return null;
            Func<double, double, double> sim = SimGround(authored.Land.Key, out PlaceFloorLock.Area area);
            if (sim == null) return null;
            UnityEngine.Terrain near = authored.Near;
            TerrainData data = near.terrainData;
            Vector3 origin = authored.transform.position;
            if (restamp)
            {
                PlaceFloorLock.Unit stamped = PlaceFloorLock.Restamp(Held(near, origin, out PlaceFloorLock.Lattice grid), grid, area, sim);
                Undo.RecordObjects(new UnityEngine.Object[] { data, near.transform, authored.Land }, "Lock the floor of " + authored.Land.Key);
                Vector3 size = data.size;
                data.size = new Vector3(size.x, (float)stamped.Range, size.z);
                data.SetHeights(0, 0, stamped.Heights);
                Vector3 at = near.transform.position;
                near.transform.position = new Vector3(at.x, (float)(origin.y + stamped.Low), at.z);
                authored.Land.NearAt = near.transform.localPosition;
                EditorUtility.SetDirty(data);
                EditorUtility.SetDirty(near.transform);
                EditorUtility.SetDirty(authored.Land);
            }
            PlaceFloorLock.Unit held = Held(near, origin, out PlaceFloorLock.Lattice lattice);
            return PlaceFloorLock.SameFloor(held, lattice, area, sim);
        }

        /// <summary>Throws where <paramref name="authored"/>'s floor is not the sim's (the baker's gate); nothing where there is nothing to lock.</summary>
        public static void Check(PlaceAuthored authored)
        {
            PlaceFloorLock.Check check = Lock(authored, false);
            if (check != null && !check.Same)
                throw new InvalidOperationException(authored.name + ": " + check + ". Re-stamp it (Hacs/Places/Lock the floor of the open places) or save the scene, which re-stamps it.");
        }

        // the Terrain's heights as it holds them, its grid about the place root (the floor's middle)
        private static PlaceFloorLock.Unit Held(UnityEngine.Terrain near, Vector3 origin, out PlaceFloorLock.Lattice grid)
        {
            TerrainData data = near.terrainData;
            int r = data.heightmapResolution;
            Vector3 size = data.size, corner = near.GetPosition() - origin;
            if (Math.Abs(size.x - size.z) > 1e-3f) throw new InvalidOperationException(near.name + ": the floor lock reads a square Terrain (" + size.x + " x " + size.z + " m)");
            grid = new PlaceFloorLock.Lattice(r, (double)size.x / (r - 1), corner.x, corner.z);
            return new PlaceFloorLock.Unit { Heights = data.GetHeights(0, 0, r, r), Low = corner.y, Range = size.y };
        }

        /// <summary>The place roots of the open scenes.</summary>
        private static IEnumerable<PlaceAuthored> Open()
        {
            for (int s = 0; s < EditorSceneManager.sceneCount; s++)
            {
                var scene = EditorSceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;
                foreach (GameObject go in scene.GetRootGameObjects())
                    if (go.TryGetComponent(out PlaceAuthored authored)) yield return authored;
            }
        }

        [MenuItem("Hacs/Places/Lock the floor of the open places")]
        public static void LockOpen()
        {
            foreach (PlaceAuthored authored in Open()) Report(authored, Lock(authored, true));
        }

        [MenuItem("Hacs/Places/Check the floor of the open places")]
        public static void CheckOpen()
        {
            foreach (PlaceAuthored authored in Open()) Report(authored, Lock(authored, false));
        }

        private static void Report(PlaceAuthored authored, PlaceFloorLock.Check check)
        {
            if (check == null) Debug.Log("[places] " + authored.name + ": no floor to lock (no near Terrain, or the sim has no ground there)");
            else if (check.Same) Debug.Log("[places] " + authored.name + ": " + check);
            else Debug.LogError("[places] " + authored.name + ": " + check);
        }

        /// <summary>Every save of a place's scene re-stamps its floor first (a person's sculpting over the floor is undone there, and said so).</summary>
        private sealed class OnSave : AssetModificationProcessor
        {
            private static bool _busy;

            private static string[] OnWillSaveAssets(string[] paths)
            {
                if (_busy) return paths;
                _busy = true;
                var saving = new List<string>(paths);
                try
                {
                    foreach (PlaceAuthored authored in Open())
                    {
                        if (!saving.Contains(authored.gameObject.scene.path)) continue;
                        PlaceFloorLock.Check check = Lock(authored, true);
                        if (check == null) continue;
                        Report(authored, check);
                        // (the Terrain's data and the land are assets of their own: saved with the scene)
                        foreach (UnityEngine.Object asset in new UnityEngine.Object[] { authored.Near.terrainData, authored.Land })
                        {
                            string path = AssetDatabase.GetAssetPath(asset);
                            if (!string.IsNullOrEmpty(path) && !saving.Contains(path)) saving.Add(path);
                        }
                    }
                }
                catch (Exception e) { Debug.LogException(e); }
                finally { _busy = false; }
                return saving.ToArray();
            }
        }
    }
}
