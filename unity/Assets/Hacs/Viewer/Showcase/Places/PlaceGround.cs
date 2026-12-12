using System;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A family's scanned ground on its stage's Terrain (slice L0): three CC0 layers (Poly Haven, ambientCG: unity/THIRD-PARTY.md) for its roles, the ground's own, its
    /// worn patches and the rock its steep slopes bare, and the splat that lays them by slope and a patch noise. A layer whose files are not there is left out.
    /// </summary>
    public static class PlaceGround
    {
        /// <summary>A role's layer: its colour and normal map (Assets/ThirdParty/...) and the metres one tile spans.</summary>
        public struct Role
        {
            public string Name, Colour, Normal;
            public float Tile;
        }

        private static Role PolyHaven(string name, string id, float tile) => new Role { Name = name, Colour = "Assets/ThirdParty/PolyHaven/" + id + "/" + id + "_diff_2k.jpg", Normal = "Assets/ThirdParty/PolyHaven/" + id + "/" + id + "_nor_gl_2k.jpg", Tile = tile };
        private static Role AmbientCg(string name, string id, float tile) => new Role { Name = name, Colour = "Assets/ThirdParty/AmbientCG/" + id + "/" + id + "_2K-JPG_Color.jpg", Normal = "Assets/ThirdParty/AmbientCG/" + id + "/" + id + "_2K-JPG_NormalGL.jpg", Tile = tile };

        /// <summary>A family's three roles in the splat's order: the ground, its worn patches, the rock of its steep slopes.</summary>
        public static Role[] RolesOf(string family)
        {
            switch (family)
            {
                case PlaceFamilies.Dust: return new[] { PolyHaven("ground", "sand_01", 5f), PolyHaven("worn", "sandy_gravel_02", 4f), PolyHaven("rock", "sandstone_cracks", 9f) };
                case PlaceFamilies.Mist: return new[] { PolyHaven("ground", "forest_ground_04", 5f), PolyHaven("worn", "brown_mud_leaves_01", 4f), AmbientCg("rock", "Rock030", 9f) };
                default: return new[] { AmbientCg("ground", "Grass004", 6f), AmbientCg("worn", "Ground054", 5f), AmbientCg("rock", "Rock030", 9f) };
            }
        }

        /// <summary>The family's layers (made now; the caller destroys them): each role whose colour map loads (ShowcaseForest.Load: the editor's assets or the player's table).</summary>
        public static TerrainLayer[] Layers(string family)
        {
            if (ShowcaseForest.Load == null) return Array.Empty<TerrainLayer>();
            Role[] roles = RolesOf(family);
            var layers = new System.Collections.Generic.List<TerrainLayer>();
            for (int k = 0; k < roles.Length; k++)
            {
                if (!(ShowcaseForest.Load(roles[k].Colour, typeof(Texture2D)) is Texture2D colour)) continue;
                var layer = new TerrainLayer { name = roles[k].Name, hideFlags = HideFlags.DontSave, diffuseTexture = colour, tileSize = new Vector2(roles[k].Tile, roles[k].Tile), smoothness = 0.05f, metallic = 0f };
                if (ShowcaseForest.Load(roles[k].Normal, typeof(Texture2D)) is Texture2D normal) { layer.normalMapTexture = normal; layer.normalScale = 1f; }
                layers.Add(layer);
            }
            return layers.ToArray();
        }

        /// <summary>The role (0 the ground, 1 worn, 2 rock) a layer of <see cref="Layers"/> is, by its name.</summary>
        private static int RoleOf(TerrainLayer layer) => layer == null ? 0 : layer.name == "worn" ? 1 : layer.name == "rock" ? 2 : 0;

        /// <summary>
        /// The splat (alphamap rows by z, columns by x, a weight a layer): the rock where the ground is steep (rise over run from 0.42 to 0.8: 23 to 39 degrees), worn
        /// patches over the rest by a patch noise, the ground's own between.
        /// </summary>
        public static float[,,] Splat(TerrainData data, double[] heights, string family)
        {
            int a = data.alphamapResolution, n = PlaceRelief.Samples, layers = data.terrainLayers.Length;
            var splat = new float[a, a, layers];
            // (a role whose layer is not there is drawn as the first layer's)
            var at = new int[3];
            for (int r = 0; r < 3; r++) at[r] = Math.Max(0, Array.FindIndex(data.terrainLayers, l => RoleOf(l) == r));
            int seed = PlaceRelief.For(family).Seed + 401;
            for (int az = 0; az < a; az++)
                for (int ax = 0; ax < a; ax++)
                {
                    int i = Math.Min(n - 1, (int)Math.Round(ax * (n - 1) / (double)(a - 1))), j = Math.Min(n - 1, (int)Math.Round(az * (n - 1) / (double)(a - 1)));
                    double dx = heights[j * n + Math.Min(n - 1, i + 1)] - heights[j * n + Math.Max(0, i - 1)];
                    double dz = heights[Math.Min(n - 1, j + 1) * n + i] - heights[Math.Max(0, j - 1) * n + i];
                    double slope = Math.Sqrt(dx * dx + dz * dz) / 2;
                    double rock = Smooth(0.42, 0.8, slope);
                    double x = PlaceRelief.X(i), z = PlaceRelief.X(j);
                    // (run 3: at 0.75 over 38 m the worn patches read as pale blotches on the far hills; smaller and fainter)
                    double worn = 0.5 * Smooth(0.15, 0.6, PlaceRelief.Noise(x / 24, z / 24, seed) + 0.35 * PlaceRelief.Noise(x / 7, z / 7, seed + 1));
                    double[] w = { (1 - rock) * (1 - worn), (1 - rock) * worn, rock };
                    for (int r = 0; r < 3; r++) splat[az, ax, at[r]] += (float)w[r];
                }
            return splat;
        }

        private static double Smooth(double from, double to, double v)
        {
            double t = Math.Min(1, Math.Max(0, (v - from) / (to - from)));
            return t * t * (3 - 2 * t);
        }
    }
}
