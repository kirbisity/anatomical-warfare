using System;
using Hacs.Viewer.Env;
using Hacs.Viewer.Land;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A place the parity look does not draw, stood for the showcase (slice L0): the open air put on for a place it draws (EnvRig: the place's own day under its own
    /// weather, so the sun, the haze and the sky's light are the place's, and the director's look takes its sun from there as it does on the field), and the ground as a
    /// Unity Terrain (DESIGN-TERRAIN's layout: 513 samples over 512 m, centred on the floor). Over the fought floor and the margin the sim reads, the Terrain is the sim's
    /// own ground to the bit (the lie of LandView's height field where the source has a land, else level); beyond, the family's relief (PlaceRelief: hills, ridges, a rim
    /// of hills to the horizon, worn by erosion) blended in from the margin, painted with the family's scanned layers (CC0) by slope. Decoration only: the Terrain has no
    /// collider and the sim is never asked. Trees and grass on it are the family slices'.
    /// </summary>
    public sealed class PlaceStage : IDisposable
    {
        public readonly string Key;
        public EnvRig Rig { get; private set; }
        public LandView Land { get; private set; }
        public Terrain Terrain { get; private set; }
        /// <summary>The Terrain's heights (m, PlaceRelief's order) and the family whose relief and layers it has.</summary>
        public double[] Heights { get; private set; }
        public string Family { get; private set; }
        private TerrainData _data;
        private Material _material;
        private TerrainLayer[] _layers = Array.Empty<TerrainLayer>();
        private Camera _camera;
        private GameObject _viewerFloor;

        /// <summary>The open air is on for the place (its sun and haze are the env's).</summary>
        public bool OpenAir => Rig != null && Rig.OpenAir;

        private PlaceStage(string key) => Key = key;

        /// <summary>Stand <paramref name="key"/> round a floor of half sizes (m), lit for <paramref name="camera"/> with <paramref name="sun"/>, under <paramref name="parent"/>;
        /// <paramref name="viewerFloor"/> (the viewer's own floor for a place it does not draw: ArenaView's slab and field) is hidden while the stage stands.</summary>
        public static PlaceStage Stand(string key, double halfX, double halfZ, Camera camera, Light sun, Transform parent, GameObject viewerFloor = null)
        {
            var stage = new PlaceStage(key) { _camera = camera };
            if (viewerFloor != null && viewerFloor.activeSelf) { viewerFloor.SetActive(false); stage._viewerFloor = viewerFloor; }
            if (EnvPlaces.Place(key) != null)
            {
                stage.Rig = new EnvRig(Shader.Find("Hacs/SkyEnv"), Shader.Find("Hacs/SteelCube"));
                stage.Rig.Apply(key, camera, sun);
            }
            Func<double, double, double> ground = (x, z) => 0;
            Shader landShader = ShaderLookup.Find("Hacs/Land");
            if (LandPlaces.Find(key) != null && landShader != null)
            {
                // (the source's land: its height field holds the fought floor's lie (EnvLie) and the land beyond; its near map and globals stay on. Its own mesh is
                // hidden: the Terrain draws the ground)
                stage.Land = new LandView(key, LieArena.Of(halfX, halfZ), landShader, parent, stage.OpenAir ? stage.Rig.Air.Sun : null);
                stage.Land.Activate();
                if (stage.Land.Root.TryGetComponent(out MeshRenderer landMesh)) landMesh.enabled = false;
                ground = stage.Land.Height.At;
            }
            stage.Family = PlaceLookApplier.Resolve(key).Family;
            stage.StandTerrain(ground, halfX, halfZ, parent);
            return stage;
        }

        private void StandTerrain(Func<double, double, double> ground, double halfX, double halfZ, Transform parent)
        {
            int n = PlaceRelief.Samples;
            Heights = PlaceRelief.Heights(ground, halfX, halfZ, EnvLie.Margin, PlaceRelief.For(Family));
            double low = double.MaxValue, high = double.MinValue;
            foreach (double h in Heights) { low = Math.Min(low, h); high = Math.Max(high, h); }
            double range = Math.Max(1, high - low);
            var heights = new float[n, n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++) heights[j, i] = (float)((Heights[j * n + i] - low) / range);
            _data = new TerrainData { name = "Place stage " + Key, hideFlags = HideFlags.DontSave, heightmapResolution = n, alphamapResolution = 257, baseMapResolution = 512 };
            _data.size = new Vector3((float)PlaceRelief.Size, (float)range, (float)PlaceRelief.Size);
            _data.SetHeights(0, 0, heights);
            _layers = PlaceGround.Layers(Family);
            if (_layers.Length > 0)
            {
                _data.terrainLayers = _layers;
                _data.SetAlphamaps(0, 0, PlaceGround.Splat(_data, Heights, Family));
            }

            var go = new GameObject("Place stage terrain " + Key) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3((float)-PlaceRelief.Half, (float)low, (float)-PlaceRelief.Half);
            Terrain = go.AddComponent<Terrain>();
            Terrain.terrainData = _data;
            Shader lit = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if (lit != null) Terrain.materialTemplate = _material = new Material(lit) { hideFlags = HideFlags.DontSave };
            Terrain.drawInstanced = true;
            Terrain.heightmapPixelError = PlaceLookApplier.Tier == PlaceTier.Phone ? 8 : 3;
            Terrain.basemapDistance = 400;
            Terrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        public void Dispose()
        {
            if (_viewerFloor != null) _viewerFloor.SetActive(true);
            _viewerFloor = null;
            Land?.Dispose();
            Land = null;
            Rig?.Off(_camera);
            Rig = null;
            if (Terrain != null) UnityEngine.Object.DestroyImmediate(Terrain.gameObject);
            Terrain = null;
            if (_data != null) UnityEngine.Object.DestroyImmediate(_data);
            if (_material != null) UnityEngine.Object.DestroyImmediate(_material);
            foreach (TerrainLayer layer in _layers) if (layer != null) UnityEngine.Object.DestroyImmediate(layer);
            _layers = Array.Empty<TerrainLayer>();
        }
    }
}
