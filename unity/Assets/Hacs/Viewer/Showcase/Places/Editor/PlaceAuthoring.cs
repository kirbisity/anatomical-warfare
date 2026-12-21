using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places.Editor
{
    /// <summary>
    /// A place stood for a person to edit (PARITY D57: places are built in the Unity editor, then baked into what the sim reads). From the shared world system once
    /// (PlaceStage's ground: the land, the layers in the place's colours), saved as the place's own: a scene (PlaceAuthored.ScenePath) whose root holds the near and far
    /// Terrains and a Placed object for the prefabs a person drops in, the Terrains' data and layers as assets beside it to paint, and the land (PlaceAuthoredLand)
    /// the stage then stands in place of making the ground. A place already authored is never stood over: a person's work is theirs.
    /// </summary>
    public static class PlaceAuthoring
    {
        [MenuItem("Hacs/Places/Author the staged places (new ones only)")]
        public static void AuthorAll()
        {
            foreach (string key in PlaceLevels.Keys)
                if (!PlaceSpec.Drawn(key) && key != PlaceSpec.Colosseum) Author(key);
        }

        /// <summary>-placeKeys a,b [-placeAuthorRoot Assets/.../]: author those places (new ones only).</summary>
        public static void AuthorFromArgs()
        {
            string root = Argument("-placeAuthorRoot") ?? PlaceAuthored.Root;
            foreach (string key in (Argument("-placeKeys") ?? throw new ArgumentException("-placeKeys a,b is required")).Split(','))
                Debug.Log("[places] authored " + key + ": " + (Author(key, root) ?? "already authored, left as it is"));
        }

        /// <summary>Author <paramref name="key"/> under <paramref name="root"/>: the scene's path, or null where the place is authored already.</summary>
        public static string Author(string key, string root = PlaceAuthored.Root)
        {
            string folder = PlaceAuthored.Folder(key, root), scenePath = PlaceAuthored.ScenePath(key, root), landPath = PlaceAuthored.LandPath(key, root);
            if (File.Exists(scenePath) || File.Exists(landPath)) return null;
            // (the folder made through the asset database, so only it is imported: a whole refresh would import whatever else waits in the project)
            Folder(folder.TrimEnd('/'));
            PlaceArenaEntry arena = PlaceLevels.Arena(key);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var place = new GameObject("Place " + key);
            var land = ScriptableObject.CreateInstance<PlaceAuthoredLand>();
            land.Key = key;
            land.HalfX = (float)arena.HalfX;
            land.HalfZ = (float)arena.HalfZ;
            // (the ground only: no open air, no plants; its Terrains' data copied out before the stand is put away)
            PlaceStage stage = PlaceStage.Stand(key, arena.HalfX, arena.HalfZ, null, null, place.transform, null, false);
            try
            {
                land.Family = stage.Family;
                var layers = new Dictionary<TerrainLayer, TerrainLayer>();
                land.Near = Save(stage.Terrain.terrainData, folder, key + "-near", layers);
                land.NearAt = stage.Terrain.transform.localPosition;
                if (stage.FarTerrain != null)
                {
                    land.Far = Save(stage.FarTerrain.terrainData, folder, key + "-far", layers);
                    land.FarAt = stage.FarTerrain.transform.localPosition;
                }
            }
            finally { stage.Dispose(); }
            AssetDatabase.CreateAsset(land, landPath);
            var authored = place.AddComponent<PlaceAuthored>();
            authored.Land = land;
            authored.Near = StandTerrain(land.Near, land.NearAt, "Near terrain", place.transform, true);
            if (land.Far != null) authored.Far = StandTerrain(land.Far, land.FarAt, "Far terrain", place.transform, false);
            authored.Placed = new GameObject("Placed").transform;
            authored.Placed.SetParent(place.transform, false);
            // (the floor and the sim's margin re-stamped from the sim's own ground before the first save: PlaceFloorLocker, terrain design S1)
            PlaceFloorLock.Check floor = PlaceFloorLocker.Lock(authored, true);
            if (floor != null && !floor.Same) Debug.LogError("[places] " + key + ": " + floor);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, scenePath);
            return scenePath;
        }

        // a saved copy of a stand's Terrain data, its layers saved once beside it
        private static TerrainData Save(TerrainData made, string folder, string name, Dictionary<TerrainLayer, TerrainLayer> layers)
        {
            TerrainLayer[] own = made.terrainLayers;
            var kept = new TerrainLayer[own.Length];
            for (int k = 0; k < own.Length; k++)
            {
                if (!layers.TryGetValue(own[k], out kept[k]))
                {
                    kept[k] = UnityEngine.Object.Instantiate(own[k]);
                    kept[k].hideFlags = HideFlags.None;
                    AssetDatabase.CreateAsset(kept[k], folder + own[k].name + ".terrainlayer");
                    layers[own[k]] = kept[k];
                }
            }
            TerrainData data = UnityEngine.Object.Instantiate(made);
            data.hideFlags = HideFlags.None;
            data.name = name;
            data.terrainLayers = kept;
            AssetDatabase.CreateAsset(data, folder + name + ".asset");
            return data;
        }

        private static Terrain StandTerrain(TerrainData data, Vector3 at, string name, Transform parent, bool shadows)
        {
            GameObject go = UnityEngine.Terrain.CreateTerrainGameObject(data);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var terrain = go.GetComponent<Terrain>();
            terrain.drawInstanced = true;
            terrain.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return terrain;
        }

        private static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            Folder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }

        private static string Argument(string name)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }
    }
}
