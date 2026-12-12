using System;
using Hacs.Viewer.Env;
using Hacs.Viewer.Land;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A place the parity look does not draw, stood for the showcase (slice L0): the open air put on for a place it draws (EnvRig: the place's own day under its own
    /// weather, so the sun, the haze and the sky's light are the place's, and the director's look takes its sun from there as it does on the field), and the ground as two
    /// Unity Terrains (PlaceRelief: DESIGN-TERRAIN's near one, 513 samples over 512 m centred on the floor, and a far one to the source's reach). Over the fought floor and
    /// the margin the sim reads, the near Terrain is the sim's own ground to the bit (the lie of LandView's height field where the source has a land, else level); beyond,
    /// the source's land itself (its swells, ridges, scarps, mountains and fall) worn by the family's erosion, or for a place without one its family's hills; painted with
    /// the family's scanned layers in the place's own colours, laid as the source's land shader lays them (PlaceGround); and on it what the source
    /// plants there and its grass, in the flagship wood's models (PlacePlants). Decoration only: the Terrains have no collider, the plants are no solids, and the sim
    /// is never asked.
    /// </summary>
    public sealed class PlaceStage : IDisposable
    {
        public readonly string Key;
        public EnvRig Rig { get; private set; }
        public LandView Land { get; private set; }
        public Terrain Terrain { get; private set; }
        /// <summary>The far Terrain (PlaceRelief's far layout: the land to the source's reach), under and round the near one.</summary>
        public Terrain FarTerrain { get; private set; }
        /// <summary>The Terrains' heights (m, PlaceRelief's order) and the family whose relief and layers they have.</summary>
        public double[] Heights { get; private set; }
        public double[] FarHeights { get; private set; }
        /// <summary>The Terrains' grids, sized by the floor (PlaceRelief.NearFor and FarFor).</summary>
        public PlaceRelief.Grid Near { get; private set; }
        public PlaceRelief.Grid Far { get; private set; }
        /// <summary>The Terrains are a person's authored land (PlaceAuthoredLand), not made here.</summary>
        public bool Authored { get; private set; }
        public string Family { get; private set; }
        /// <summary>The plants stood on the near Terrain (PlacePlants: the source's planting and grass in the wood's models), or null where the place has no land.</summary>
        public PlacePlants Plants { get; private set; }
        private TerrainData _data, _farData;
        private Material _material;
        private TerrainLayer[] _layers = Array.Empty<TerrainLayer>();
        private Camera _camera;
        private GameObject _viewerFloor;

        /// <summary>The open air is on for the place (its sun and haze are the env's).</summary>
        public bool OpenAir => Rig != null && Rig.OpenAir;

        private PlaceStage(string key) => Key = key;

        /// <summary>Stand <paramref name="key"/> round a floor of half sizes (m), lit for <paramref name="camera"/> with <paramref name="sun"/>, under <paramref name="parent"/>;
        /// <paramref name="viewerFloor"/> (the viewer's own floor for a place it does not draw: ArenaView's slab and field) is hidden while the stage stands.
        /// <paramref name="live"/> false: the ground only, without the open air and the plants (PlaceAuthoring's, to save).</summary>
        public static PlaceStage Stand(string key, double halfX, double halfZ, Camera camera, Light sun, Transform parent, GameObject viewerFloor = null, bool live = true)
        {
            var stage = new PlaceStage(key) { _camera = camera };
            if (viewerFloor != null && viewerFloor.activeSelf) { viewerFloor.SetActive(false); stage._viewerFloor = viewerFloor; }
            if (live && EnvPlaces.Place(key) != null)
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
                // (the source's (x, z) is Unity's (x, -z): LandMeshes turns z over)
                HeightField height = stage.Land.Height;
                ground = (x, z) => height.At(x, -z);
            }
            stage.Family = PlaceLookApplier.Resolve(key).Family;
            // (a place a person has authored (PARITY D57) is its saved land as painted; the ground is made only for a place without one)
            if (ShowcaseForest.Load?.Invoke(PlaceAuthored.LandPath(key), typeof(PlaceAuthoredLand)) is PlaceAuthoredLand authored && authored.Near != null)
                stage.StandAuthored(authored, parent);
            else
                stage.StandTerrain(ground, halfX, halfZ, parent);
            if (live && stage.Land != null && PlacePlants.PlantedOf(key) is Hacs.Viewer.Env.Plants.PlantPlace planted)
            {
                // (the day's sun the source plants for: the open air's, else the place's own)
                double[] day = stage.OpenAir ? stage.Rig.Air.Sun : EnvAir.SunWay(planted.SunAzimuth, planted.SunElevation);
                float share = PlaceLookApplier.Tier == PlaceTier.Phone ? PlaceLookApplier.Family(stage.Family).PhoneCaps.GrassShare : 1f;
                Terrain near = stage.Terrain;
                stage.Plants = new PlacePlants(key, stage.Land.Height, stage.Land.Map, day, halfX, halfZ, at => near.SampleHeight(at) + near.GetPosition().y, share);
            }
            return stage;
        }

        /// <summary>The authored land stood as it is: copies of its saved Terrains' data (the stage never writes the assets), where they were saved to lie.</summary>
        private void StandAuthored(PlaceAuthoredLand authored, Transform parent)
        {
            Authored = true;
            bool phone = PlaceLookApplier.Tier == PlaceTier.Phone;
            _data = UnityEngine.Object.Instantiate(authored.Near);
            _data.hideFlags = HideFlags.DontSave;
            Terrain = Place("Place stage terrain " + Key + " (authored)", _data, authored.NearAt, phone ? 8 : 3, true, parent);
            if (authored.Far != null)
            {
                _farData = UnityEngine.Object.Instantiate(authored.Far);
                _farData.hideFlags = HideFlags.DontSave;
                FarTerrain = Place("Place stage far terrain " + Key + " (authored)", _farData, authored.FarAt, phone ? 16 : 6, false, parent);
            }
        }

        private void StandTerrain(Func<double, double, double> ground, double halfX, double halfZ, Transform parent)
        {
            LandPlace land = PlaceGround.LandOf(Key, Family);
            PlaceRelief.Recipe recipe = PlaceRelief.For(Family, Land != null);
            // (the grids are the floor's (PlaceRelief.NearFor, FarFor), not fixed: a larger place a larger grid at the same metres a sample, and its splat at the same
            // metres a texel: one a metre near, two samples' worth far)
            Near = PlaceRelief.NearFor(halfX, halfZ, EnvLie.Margin);
            Heights = PlaceRelief.Heights(ground, halfX, halfZ, EnvLie.Margin, recipe);
            FarHeights = PlaceRelief.FarHeights(ground, Heights, recipe);
            Far = PlaceRelief.FarFor(Near);
            int nearSplat = Near.Samples, farSplat = (Far.Samples - 1) / 2 + 1;
            _layers = PlaceGround.Layers(Family, land);
            bool phone = PlaceLookApplier.Tier == PlaceTier.Phone;
            Terrain = Lay("Place stage terrain " + Key, Heights, Near, nearSplat, PlaceGround.Splat(nearSplat, Near.Samples, Near.Size, Heights, land, Land?.Map),
                phone ? 8 : 3, true, parent, out _data);
            FarTerrain = Lay("Place stage far terrain " + Key, FarHeights, Far, farSplat, PlaceGround.Splat(farSplat, Far.Samples, Far.Size, FarHeights, land, null),
                phone ? 16 : 6, false, parent, out _farData);
        }

        /// <summary>
        /// A Terrain of <paramref name="grid"/>'s heights (m), centred on the floor, its layers the stage's with <paramref name="roles"/>' splat. One Terrain a grid, up to
        /// Unity's largest heightmap (4097 a side, 4 km at a metre a sample); a grid past it is the place to cut into tiles of the same heights (their shared edges, and
        /// Terrain.SetNeighbors), nothing above this needing to change.
        /// </summary>
        private Terrain Lay(string name, double[] heights, PlaceRelief.Grid grid, int splatSize, float[,,] roles, float pixelError, bool shadows, Transform parent, out TerrainData data)
        {
            int samples = grid.Samples;
            double size = grid.Size;
            double low = double.MaxValue, high = double.MinValue;
            foreach (double h in heights) { low = Math.Min(low, h); high = Math.Max(high, h); }
            double range = Math.Max(1, high - low);
            var unit = new float[samples, samples];
            for (int j = 0; j < samples; j++)
                for (int i = 0; i < samples; i++) unit[j, i] = (float)((heights[j * samples + i] - low) / range);
            data = new TerrainData { name = name, hideFlags = HideFlags.DontSave, heightmapResolution = samples, alphamapResolution = splatSize, baseMapResolution = 512 };
            data.size = new Vector3((float)size, (float)range, (float)size);
            data.SetHeights(0, 0, unit);
            if (_layers.Length > 0)
            {
                data.terrainLayers = _layers;
                data.SetAlphamaps(0, 0, PlaceGround.ToLayers(roles, _layers));
            }
            return Place(name, data, new Vector3((float)(-size / 2), (float)low, (float)(-size / 2)), pixelError, shadows, parent);
        }

        /// <summary>A Terrain of <paramref name="data"/> with its corner at <paramref name="at"/> (m from the floor's middle) under <paramref name="parent"/>.</summary>
        private Terrain Place(string name, TerrainData data, Vector3 at, float pixelError, bool shadows, Transform parent)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            Terrain terrain = go.AddComponent<Terrain>();
            terrain.terrainData = data;
            if (_material == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Terrain/Lit");
                if (lit != null) _material = new Material(lit) { hideFlags = HideFlags.DontSave };
            }
            if (_material != null) terrain.materialTemplate = _material;
            terrain.drawInstanced = true;
            terrain.heightmapPixelError = pixelError;
            terrain.basemapDistance = 400;
            terrain.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return terrain;
        }

        public void Dispose()
        {
            Plants?.Dispose();
            Plants = null;
            if (_viewerFloor != null) _viewerFloor.SetActive(true);
            _viewerFloor = null;
            Land?.Dispose();
            Land = null;
            Rig?.Off(_camera);
            Rig = null;
            if (Terrain != null) UnityEngine.Object.DestroyImmediate(Terrain.gameObject);
            if (FarTerrain != null) UnityEngine.Object.DestroyImmediate(FarTerrain.gameObject);
            Terrain = FarTerrain = null;
            if (_data != null) UnityEngine.Object.DestroyImmediate(_data);
            if (_farData != null) UnityEngine.Object.DestroyImmediate(_farData);
            if (_material != null) UnityEngine.Object.DestroyImmediate(_material);
            foreach (TerrainLayer layer in _layers) if (layer != null) UnityEngine.Object.DestroyImmediate(layer);
            _layers = Array.Empty<TerrainLayer>();
        }
    }
}
