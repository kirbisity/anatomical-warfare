using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A moor's ground stood as Unity's Terrain (12-25; ScotsMoorGround says what lies where): four scanned layers splatted by the ground's covers
    /// (the dark litter under heather, rough bleached grass, wet peaty earth for the ways and hollows, standing water as a dark smooth layer that
    /// takes the sky), the ground's own heights (the floor, heaved, sunk in the ruts), and over it the game's sward grown on the graphics card
    /// round the camera, in tussocks, a share of them heather's dark woody clumps, the wind in them (PlaceBlades, as the meadow's). Decoration
    /// only: the men walk the story's flat floor a few centimetres under it. NOT SEEN: written with no editor; every colour and number here is a
    /// first value to be judged on a still by night and by day.
    /// </summary>
    public sealed class ScotsMoorTerrain : IDisposable
    {
        /// <summary>The layers' colours by day (sRGB: each scan is tinted so that its mean is this), and how much of each a night keeps.</summary>
        public static Color HeathGround = new Color(0.2f, 0.17f, 0.14f), GrassGround = new Color(0.4f, 0.37f, 0.25f), EarthGround = new Color(0.34f, 0.27f, 0.2f), WaterGround = new Color(0.03f, 0.035f, 0.04f);
        public static float NightKept = 0.8f;
        /// <summary>The blades' colours by night against their colours by day: they take the page's sky light, far weaker by night than the fill the ground takes, and stood black on it.</summary>
        public static float NightBlade = 1.25f;
        /// <summary>The blades' colours raised at every hour (sRGB, so 5.5 is some forty times in light): in a story's place the page's sky light on them is that much weaker than the look's fill on the ground. Seen by day at 5.5: straw on green.</summary>
        public static float BladeRaise = 5.5f;
        /// <summary>And their hue by night: the night sky's light is blue, the ground under them is lit neutral; this takes the blue out of them.</summary>
        public static Color NightBladeHue = new Color(1f, 0.86f, 0.66f);
        /// <summary>A tile of each scan (m), the relief of their normals, and how smooth each lies in rain (the water's is a mirror's).</summary>
        public static float HeathTile = 3.2f, GrassTile = 2.6f, EarthTile = 2.2f, Relief = 1.5f;
        public static float HeathSmooth = 0.18f, GrassSmooth = 0.12f, EarthSmooth = 0.5f, WaterSmooth = 0.94f;
        /// <summary>The sward: bleached moor grass and its straw, heather's clumps (sRGB), and the tussocks' numbers (PlaceBlades.Own).</summary>
        public static Color Blade = new Color(0.36f, 0.34f, 0.2f), Straw = new Color(0.55f, 0.48f, 0.3f), HeatherClump = new Color(0.2f, 0.15f, 0.14f);
        public static float Spacing = 0.8f, Share = 0.85f, Radius = 0.4f, Low = 0.16f, High = 0.42f, Thick = 9f, Drift = 0.7f, DriftSize = 16f, HeatherShare = 0.4f, Reach = 60f;
        /// <summary>The sward on or off (off: the ground alone, for a frame-time reading).</summary>
        public static bool Sward = true;
        /// <summary>Heights a side (a sample every 0.4 m of a 100 m moor), and the splat's texels a side.</summary>
        public static int Samples = 257, Splat = 1024;

        public Terrain Terrain { get; private set; }
        public PlaceBlades Blades { get; private set; }
        /// <summary>The rain's pools in the moor's lows (the weather's: PlacePuddles.LayLows; null on a day too dry for any).</summary>
        public GameObject Pools { get; private set; }
        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();

        private static string PolyHaven(string id, string map) => "Assets/ThirdParty/PolyHaven/" + id + "/" + id + "_" + map + "_2k.jpg";
        private static string AmbientCg(string id, string map) => "Assets/ThirdParty/AmbientCG/" + id + "/" + id + "_2K-JPG_" + map + ".jpg";

        /// <summary>
        /// The Terrain of <paramref name="moor"/> under <paramref name="parent"/>. <paramref name="north"/> turns the plan's north into the picture's
        /// (its own inverse: a sign). Null where the scans are not there.
        /// </summary>
        public static ScotsMoorTerrain Stand(ScotsMoorGround moor, Func<double, double> north, Transform parent, string key, bool night)
        {
            if (ShowcaseForest.Load == null) return null;
            var stood = new ScotsMoorTerrain();
            float kept = night ? NightKept : 1f;
            var layers = new List<TerrainLayer>
            {
                stood.Layer("heath", PolyHaven("forest_ground_04", "diff"), PolyHaven("forest_ground_04", "nor_gl"), HeathGround * kept, HeathTile, HeathSmooth, Relief),
                stood.Layer("grass", AmbientCg("Grass004", "Color"), AmbientCg("Grass004", "NormalGL"), GrassGround * kept, GrassTile, GrassSmooth, Relief),
                stood.Layer("earth", PolyHaven("mud_forest", "diff"), PolyHaven("mud_forest", "nor_gl"), EarthGround * kept, EarthTile, EarthSmooth, Relief * 1.2f),
                stood.Layer("water", null, null, WaterGround, 4f, WaterSmooth, 0f),
            };
            if (layers.Contains(null)) { stood.Dispose(); return null; }

            // (the picture's z of the plan's two north edges: the Terrain's corner is the lesser)
            double za = north(moor.Z0), zb = north(moor.Z1), zLow = Math.Min(za, zb), zHigh = Math.Max(za, zb);
            int n = Samples;
            var heights = new float[n, n];
            float sx = (float)(moor.X1 - moor.X0), sz = (float)(zHigh - zLow);
            // (the Terrain's foot a quarter of a metre under the floor: the drawn ground dips under it; a metre of height, 15 micrometres a step)
            const float range = 1f, under = 0.25f;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    double x = moor.X0 + sx * i / (double)(n - 1), z = north(zLow + sz * j / (double)(n - 1));
                    heights[j, i] = Mathf.Clamp01(((float)(moor.High(x, z) - moor.Y) + under) / range);
                }
            var data = new TerrainData { name = "moor " + moor.Id, hideFlags = HideFlags.DontSave, heightmapResolution = n, alphamapResolution = Splat, baseMapResolution = 1024 };
            stood._owned.Add(data);
            data.size = new Vector3(sx, range, sz);
            data.SetHeights(0, 0, heights);
            data.terrainLayers = layers.ToArray();
            int a = data.alphamapResolution;
            var splat = new float[a, a, ScotsMoorGround.Covers];
            var cover = new float[ScotsMoorGround.Covers];
            for (int j = 0; j < a; j++)
                for (int i = 0; i < a; i++)
                {
                    moor.Cover(moor.X0 + sx * (i + 0.5) / a, north(zLow + sz * (j + 0.5) / a), cover);
                    for (int k = 0; k < cover.Length; k++) splat[j, i, k] = cover[k];
                }
            data.SetAlphamaps(0, 0, splat);

            var go = new GameObject("story moor " + moor.Id) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3((float)moor.X0, (float)moor.Y - under, (float)zLow);
            stood._owned.Add(go);
            Terrain terrain = go.AddComponent<Terrain>();
            terrain.terrainData = data;
            Material material = PlaceStage.TerrainMaterial();
            if (material != null) { terrain.materialTemplate = material; stood._owned.Add(material); }
            terrain.drawInstanced = true;
            terrain.heightmapPixelError = 4;
            terrain.basemapDistance = 150;
            terrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            stood.Terrain = terrain;

            // (the rain's puddles are the shared weather's: the ground hands it its lows, the ruts' low stretches and the hollows round the bog pools)
            double wet = PlaceLookApplier.Resolve(key)?.Data?.Wet ?? 0;
            stood.Pools = PlacePuddles.LayLows(terrain, (x, z) => moor.Lows(x, north(z)), wet, Mathf.Max(sx, sz), (float)(moor.X0 + moor.X1) / 2, (float)(zLow + zHigh) / 2, parent);

            Color raise = (night ? NightBladeHue * NightBlade : Color.white) * BladeRaise;
            if (Sward)
            {
                stood.Blades = PlaceBlades.Stand(key, terrain, new PlaceBlades.Own
                {
                    Spacing = Spacing, Share = Share, Radius = Radius, Low = Low, High = High, Density = Thick, Drift = Drift, DriftSize = DriftSize, ScrubShare = HeatherShare, Reach = Reach,
                    Grass = Blade * raise, Dry = Straw * raise, Scrub = HeatherClump * raise,
                    // (Unity's x and z to the plan's)
                    Thick = (x, z) => moor.Blades(x, north(z)),
                }, PlaceLookApplier.CapsFor(key));
            }
            Debug.Log("[places] a moor's ground: " + moor.Id + " " + sx.ToString("0") + " by " + sz.ToString("0") + " m on a Terrain of " + n + " heights, " + moor.Ways.Count + " ways worn into it, the sward "
                + (stood.Blades != null ? "to " + Reach.ToString("0") + " m" : "not stood") + ", the rain's pools " + (stood.Pools != null ? "laid at a wet of " + wet.ToString("0.00") : "none (wet " + wet.ToString("0.00") + ")"));
            return stood;
        }

        // one scanned layer tinted to its colour; a layer with no scan is a plain made map (the water)
        private TerrainLayer Layer(string name, string colourPath, string normalPath, Color want, float tile, float smooth, float relief)
        {
            Texture2D colour;
            Color? mean = null;
            if (colourPath == null)
            {
                colour = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "moor " + name, hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Repeat };
                var white = new Color32[16];
                for (int k = 0; k < white.Length; k++) white[k] = new Color32(255, 255, 255, 255);
                colour.SetPixels32(white);
                colour.Apply(false, true);
                _owned.Add(colour);
                mean = Color.white;
            }
            else
            {
                colour = ShowcaseForest.Load(colourPath, typeof(Texture2D)) as Texture2D;
                if (colour == null) { Debug.LogWarning("[places] a moor's ground: no scan at " + colourPath); return null; }
                mean = PlaceGround.MeanOf(colourPath, colour);
            }
            var layer = new TerrainLayer
            {
                name = name, hideFlags = HideFlags.DontSave, diffuseTexture = colour, tileSize = new Vector2(tile, tile), smoothness = smooth, metallic = 0f,
                smoothnessSource = TerrainLayerSmoothnessSource.ConstantOnly, diffuseRemapMin = Vector4.zero,
                diffuseRemapMax = PlaceGround.Tint(QualitySettings.activeColorSpace == ColorSpace.Linear ? want.linear : want, mean),
            };
            if (normalPath != null && ShowcaseForest.Load(normalPath, typeof(Texture2D)) is Texture2D normal) { layer.normalMapTexture = normal; layer.normalScale = relief; }
            _owned.Add(layer);
            return layer;
        }

        public void Dispose()
        {
            Blades?.Dispose();
            Blades = null;
            PlacePuddles.Remove(Pools);
            Pools = null;
            foreach (UnityEngine.Object o in _owned) if (o != null) UnityEngine.Object.Destroy(o);
            _owned.Clear();
            Terrain = null;
        }
    }
}
