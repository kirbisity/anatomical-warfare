using System;
using UnityEngine;

namespace Hacs.Viewer.Land
{
    /// <summary>
    /// The globals the land's shader (and L3's grass, which reads the same near map) takes by their JS names. <see cref="BindMap"/> sets what this slice owns (the near map, its cover, the
    /// noise picture); <see cref="Neutral"/> stands in, for phase 1, for the air's uniforms L1's EnvGlobals will own (a plain overhead sun, a plain sky, no wind, no wet): phase 2 deletes it.
    /// </summary>
    public static class LandGlobals
    {
        private static Texture2D _white;

        public static void BindMap(Texture2D map, Texture2D cover, Texture2D noise, Texture2D skyline = null)
        {
            Shader.SetGlobalTexture("uEnvMap", map);
            Shader.SetGlobalTexture("uEnvCover", cover);
            Shader.SetGlobalTexture("uEnvNoise", noise);
            if (skyline == null)
            {
                if (_white == null) { _white = new Texture2D(1, 1, TextureFormat.RGBA32, false, true); _white.SetPixel(0, 0, Color.white); _white.Apply(); }
                skyline = _white;
            }
            Shader.SetGlobalTexture("uEnvSkyline", skyline);
        }

        /// <summary>L1 STUB: air.js envUniforms' defaults, and the place's own sun (Unity's world) and light colours given.</summary>
        public static void Neutral(Vector3 sunUnity, Color sunColour, Color skyLight, Color bounce)
        {
            Shader.SetGlobalVector("uEnvSunDir", sunUnity);
            Shader.SetGlobalVector("uEnvSunColour", sunColour);
            Shader.SetGlobalVector("uEnvSkyLight", skyLight);
            Shader.SetGlobalVector("uEnvBounce", bounce);
            Shader.SetGlobalVector("uEnvWet", Vector4.zero);
            Shader.SetGlobalVector("uEnvWind", new Vector4(1, 0, 0, 0));
            Shader.SetGlobalVector("uEnvWindTravel", Vector4.zero);
            Shader.SetGlobalVector("uEnvShadeSway", Vector4.zero);
            Shader.SetGlobalFloat("uEnvDry", 0);
            Shader.SetGlobalVectorArray("uEnvBodies", new Vector4[(int)LandTune.ShadowBodyCount]);
            Shader.SetGlobalVector("uEnvBodiesAt", Vector4.zero);
        }
    }

    /// <summary>
    /// One place's land, made: the lie of the fought ground, the height function, the near map, the disc mesh and its material. Everything about it is the JS's (<see cref="HeightField"/>,
    /// <see cref="NearMapBuilder"/>, <see cref="DiscBuilder"/>); the Unity objects are made here. Build time is a few seconds (the near map's 262,144 texels, the disc's 28,161 vertices):
    /// make it when a fight is loaded, never in a frame.
    /// </summary>
    public sealed class LandView : IDisposable
    {
        public readonly LandPlace Place;
        public readonly LieField Lie;
        public readonly HeightField Height;
        public readonly NearMapData Map;
        public readonly GameObject Root;
        private readonly Mesh _mesh;
        private readonly Material _material;
        private readonly Texture2D _mapTexture, _coverTexture, _noiseTexture;

        /// <summary>The sun's unit direction (the JS's axes) of a place's own description: air.js envSunWay.</summary>
        public static double[] SunWay(LandPlace place)
        {
            double elevation = place.SunElevation * (Math.PI / 180);
            return new[] { Math.Cos(place.SunAzimuth) * Math.Cos(elevation), Math.Sin(elevation), Math.Sin(place.SunAzimuth) * Math.Cos(elevation) };
        }

        private static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        /// <summary>
        /// Make the land of <paramref name="placeName"/> under a fight's floor. <paramref name="sun"/> (the JS's axes; null: the place's own) lights the near map's baked shade;
        /// <paramref name="shadows"/> and <paramref name="footprints"/> (L3's trees and rocks, the scene's props) are what stands over the ground; both may be empty.
        /// </summary>
        public LandView(string placeName, LieArena arena, Shader shader, Transform parent, double[] sun = null, NearShadow[] shadows = null, NearFootprint[] footprints = null)
        {
            Place = LandPlaces.Find(placeName) ?? throw new ArgumentException("no land for the place " + placeName);
            sun = sun ?? SunWay(Place);
            Lie = EnvLie.Of(Place, arena);
            // (index.js envFillSteps: the level ground is the scenery's own, and never less than the floor fought on.)
            double keepX = Math.Max(double.IsNaN(Place.KeepX) ? 0 : Place.KeepX, arena.HalfX + 2);
            double keepZ = Math.Max(double.IsNaN(Place.KeepZ) ? 0 : Place.KeepZ, arena.HalfZ + 2);
            Height = new HeightField(Place, keepX, keepZ, Lie);
            Map = NearMapBuilder.Build(Place, Height, sun, shadows ?? new NearShadow[0], footprints ?? new NearFootprint[0]);
            DiscData disc = DiscBuilder.Build(Place, Height, sun);
            _mesh = LandMeshes.Disc(disc);
            _mapTexture = LandMeshes.NearMapTexture(Map);
            _coverTexture = LandMeshes.CoverTexture(Map);
            _noiseTexture = LandMeshes.NoiseTexture();
            _material = new Material(shader) { name = "Land " + placeName };
            _material.SetColor("uGrass", Hex(Place.Grass));
            _material.SetColor("uDry", Hex(Place.Dry));
            _material.SetColor("uSoil", Hex(Place.Soil));
            _material.SetColor("uRock", Hex(Place.Rock));
            _material.SetColor("uWoodsColour", Hex(Place.WoodsColour));
            _material.SetVector("uEnvLoose", new Vector4((float)Place.Loose, (float)Place.Ripple, (float)Math.Min(1, Math.Max(0, (Place.Wear - 0.5) * 2)), 0));
            Shader.SetGlobalFloat("uEnvDry", (float)Place.DryShare);

            Root = new GameObject("Land " + placeName);
            if (parent != null) Root.transform.SetParent(parent, false);
            Root.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = Root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            LandGlobals.BindMap(_mapTexture, _coverTexture, _noiseTexture);
        }

        /// <summary>The ground's height (m) at a point of the JS's axes (x, z): the lie the feet stand on in a fight that has one, the rolls and ridges beyond the floor.</summary>
        public double GroundAt(double x, double z) => Height.At(x, z);

        public void Dispose()
        {
            if (Root != null) UnityEngine.Object.DestroyImmediate(Root);
            UnityEngine.Object.DestroyImmediate(_mesh);
            UnityEngine.Object.DestroyImmediate(_material);
            UnityEngine.Object.DestroyImmediate(_mapTexture);
            UnityEngine.Object.DestroyImmediate(_coverTexture);
            UnityEngine.Object.DestroyImmediate(_noiseTexture);
        }
    }
}
