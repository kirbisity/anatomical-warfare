using System;
using Hacs.Viewer.Env;
using UnityEngine;

namespace Hacs.Viewer.Land
{
    /// <summary>
    /// One place's land, made: the lie of the fought ground, the height function, the near map, the disc mesh and its material. Everything about it is the JS's (<see cref="HeightField"/>,
    /// <see cref="NearMapBuilder"/>, <see cref="DiscBuilder"/>); the Unity objects are made here. Build time is a few seconds (the near map's 262,144 texels, the disc's 28,161 vertices):
    /// make it when a fight is loaded, never in a frame. <see cref="Activate"/> hands the near map and its cover to <see cref="EnvGlobals.SetNearMap"/> (the grass, the air walks and the
    /// bodies' shaders read those), and puts the place's straw share (uEnvDry) in.
    /// </summary>
    public sealed class LandView : IDisposable
    {
        public readonly LandPlace Place;
        public readonly LieField Lie;
        public readonly HeightField Height;
        public readonly GameObject Root;
        /// <summary>The sun the near map's baked shade was walked for (the JS's axes).</summary>
        public readonly double[] Sun;
        private readonly Mesh _mesh;
        private readonly Material _material;
        private Texture2D _mapTexture, _coverTexture;
        private static Texture2D _white;

        /// <summary>The near map as built (replaced by <see cref="SetStanding"/>).</summary>
        public NearMapData Map { get; private set; }

        /// <summary>The sun's unit direction (the JS's axes) of a place's own description: air.js envSunWay.</summary>
        public static double[] SunWay(LandPlace place)
        {
            double elevation = place.SunElevation * (Math.PI / 180);
            return new[] { Math.Cos(place.SunAzimuth) * Math.Cos(elevation), Math.Sin(elevation), Math.Sin(place.SunAzimuth) * Math.Cos(elevation) };
        }

        private static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        /// <summary>
        /// Make the land of <paramref name="placeName"/> under a fight's floor. <paramref name="sun"/> (the JS's axes; the air state's sun: null is the place's own) lights the near map's baked shade;
        /// <paramref name="shadows"/> and <paramref name="footprints"/> (L3's trees and rocks, the scene's props) are what stands over the ground; both may be empty and set later
        /// (<see cref="SetStanding"/>).
        /// </summary>
        public LandView(string placeName, LieArena arena, Shader shader, Transform parent, double[] sun = null, NearShadow[] shadows = null, NearFootprint[] footprints = null)
            : this(new Making(placeName, arena, sun, shadows, footprints), shader, parent) { }

        /// <summary>A land's arrays, begun on a worker (all of it plain arithmetic): <see cref="Work"/> done, the land may be made of it.</summary>
        public sealed class Making
        {
            internal readonly LandPlace Place;
            internal readonly double[] Sun;
            internal readonly LieField Lie;
            internal HeightField Height;
            internal DiscData Disc;
            internal NearMapData Map;
            public readonly System.Threading.Tasks.Task Work;

            public Making(string placeName, LieArena arena, double[] sun = null, NearShadow[] shadows = null, NearFootprint[] footprints = null)
            {
                Place = LandPlaces.Find(placeName) ?? throw new ArgumentException("no land for the place " + placeName);
                Sun = sun ?? SunWay(Place);
                // (the lies are kept in a table made as they are asked for: this thread's)
                Lie = EnvLie.Of(Place, arena);
                Work = System.Threading.Tasks.Task.Run(() => Make(arena, shadows, footprints));
            }

            private void Make(LieArena arena, NearShadow[] shadows, NearFootprint[] footprints)
            {
                // (index.js envFillSteps: the level ground is the scenery's own, and never less than the floor fought on.)
                double keepX = Math.Max(double.IsNaN(Place.KeepX) ? 0 : Place.KeepX, arena.HalfX + 2);
                double keepZ = Math.Max(double.IsNaN(Place.KeepZ) ? 0 : Place.KeepZ, arena.HalfZ + 2);
                long t = LoadLap.Now;
                Height = new HeightField(Place, keepX, keepZ, Lie);
                t = LoadLap.Add("place lit: land built (LandView): height field", t);
                Disc = DiscBuilder.Build(Place, Height, Sun);
                t = LoadLap.Add("place lit: land built (LandView): disc built", t);
                Map = NearMapBuilder.Build(Place, Height, Sun, shadows ?? new NearShadow[0], footprints ?? new NearFootprint[0]);
                LoadLap.Add("place lit: land built (LandView): near map", t);
            }
        }

        /// <summary>The land of arrays made (waited for here if they are not).</summary>
        public LandView(Making made, Shader shader, Transform parent)
        {
            made.Work.GetAwaiter().GetResult();
            Place = made.Place;
            Sun = made.Sun;
            Lie = made.Lie;
            Height = made.Height;
            Map = made.Map;
            long t = LoadLap.Now;
            _mesh = LandMeshes.Disc(made.Disc);
            _mapTexture = LandMeshes.NearMapTexture(Map);
            _coverTexture = LandMeshes.CoverTexture(Map);
            LoadLap.Add("place lit: land built (LandView): its mesh and textures", t);
            string placeName = Place.Name;
            _material = new Material(shader) { name = "Land " + placeName };
            _material.SetColor("uGrass", Hex(Place.Grass));
            _material.SetColor("uDry", Hex(Place.Dry));
            _material.SetColor("uSoil", Hex(Place.Soil));
            _material.SetColor("uRock", Hex(Place.Rock));
            _material.SetColor("uWoodsColour", Hex(Place.WoodsColour));
            _material.SetVector("uEnvLoose", new Vector4((float)Place.Loose, (float)Place.Ripple, (float)Math.Min(1, Math.Max(0, (Place.Wear - 0.5) * 2)), 0));

            Root = new GameObject("Land " + placeName);
            if (parent != null) Root.transform.SetParent(parent, false);
            Root.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = Root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
        }

        /// <summary>
        /// Lay what stands over the ground (trees' and rocks' shadows, what stands on it) into the near map and its cover: the map is built again (a second or two) and handed
        /// to the globals again if this land is the one active.
        /// </summary>
        public void SetStanding(NearShadow[] shadows, NearFootprint[] footprints)
        {
            bool active = _mapTexture != null && Shader.GetGlobalTexture(EnvGlobals.Map) == _mapTexture;
            Map = NearMapBuilder.Build(Place, Height, Sun, shadows ?? new NearShadow[0], footprints ?? new NearFootprint[0]);
            if (_mapTexture != null) UnityEngine.Object.DestroyImmediate(_mapTexture);
            if (_coverTexture != null) UnityEngine.Object.DestroyImmediate(_coverTexture);
            _mapTexture = LandMeshes.NearMapTexture(Map);
            _coverTexture = LandMeshes.CoverTexture(Map);
            if (active) Activate();
        }

        /// <summary>The near map and its cover (null until built).</summary>
        public Texture2D MapTexture => _mapTexture;
        public Texture2D CoverTexture => _coverTexture;

        /// <summary>Show this land and hand its near map to the shared globals (L1's <see cref="EnvGlobals.SetNearMap"/>), with the place's straw share (uEnvDry) and a plain skyline where L3 has set none.</summary>
        public void Activate()
        {
            Root.SetActive(true);
            EnvGlobals.SetNearMap(_mapTexture, _coverTexture);
            Shader.SetGlobalFloat(EnvGlobals.Dry, (float)Place.DryShare);
            if (Shader.GetGlobalTexture("uEnvSkyline") == null)
            {
                if (_white == null) { _white = new Texture2D(1, 1, TextureFormat.RGBA32, false, true) { hideFlags = HideFlags.HideAndDontSave }; _white.SetPixel(0, 0, Color.white); _white.Apply(); }
                Shader.SetGlobalTexture("uEnvSkyline", _white);
            }
        }

        /// <summary>Hide this land (the neutral near map goes back in if this was the one shown).</summary>
        public void Deactivate()
        {
            Root.SetActive(false);
            if (Shader.GetGlobalTexture(EnvGlobals.Map) == _mapTexture) EnvGlobals.SetNearMap(null, null);
        }

        /// <summary>The ground's height (m) at a point of the JS's axes (x, z): the lie the feet stand on in a fight that has one, the rolls and ridges beyond the floor.</summary>
        public double GroundAt(double x, double z) => Height.At(x, z);

        public void Dispose()
        {
            if (Shader.GetGlobalTexture(EnvGlobals.Map) == _mapTexture) EnvGlobals.SetNearMap(null, null);
            if (Root != null) UnityEngine.Object.DestroyImmediate(Root);
            UnityEngine.Object.DestroyImmediate(_mesh);
            UnityEngine.Object.DestroyImmediate(_material);
            UnityEngine.Object.DestroyImmediate(_mapTexture);
            UnityEngine.Object.DestroyImmediate(_coverTexture);
        }
    }
}
