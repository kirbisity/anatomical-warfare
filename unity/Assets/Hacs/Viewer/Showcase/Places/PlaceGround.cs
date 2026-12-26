using System;
using System.Collections.Generic;
using Hacs.Viewer.Land;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A place's scanned ground on its stage's Terrains (slice L0): four CC0 layers (Poly Haven, ambientCG: unity/THIRD-PARTY.md) for the source's four ground colours
    /// (PLACE_ENV terrain: grass, its straw, the bare soil and the rock), each tinted so that its mean is the place's own colour, and the splat the source's land shader
    /// lays them by (HacsLand.shader, ENV_TERRAIN_FRAGMENT): the straw where envDryAt has it (the place's dry share over the noise picture), the bare soil where the
    /// near map has it worn (its paths, yards, trodden floor and the land's wear) and beyond it the land's far wear, the rock where the ground is too steep to hold soil
    /// (ENV.terrain.rockFrom..rockTo). The family gives the scanned grain (sand for the dust, mud and leaves for the mist, earth for the field); the place's numbers give
    /// the colours and where each lies. A place without a land of its own takes its family's root's (the field's where the root has none). A layer whose files are not
    /// there is left out.
    /// </summary>
    public static class PlaceGround
    {
        /// <summary>A role's layer: its colour and normal map (Assets/ThirdParty/...) and the metres one tile spans.</summary>
        public struct Role
        {
            public string Name, Colour, Normal;
            public float Tile;
            /// <summary>(final) How much of its normal map is laid flat (0: none).</summary>
            public float Flat;
        }

        /// <summary>The four roles in the splat's order.</summary>
        public const int Grass = 0, Dry = 1, Soil = 2, Rock = 3;
        private static readonly string[] Names = { "grass", "dry", "soil", "rock" };

        private static Role PolyHaven(string name, string id, float tile) => new Role { Name = name, Colour = "Assets/ThirdParty/PolyHaven/" + id + "/" + id + "_diff_2k.jpg", Normal = "Assets/ThirdParty/PolyHaven/" + id + "/" + id + "_nor_gl_2k.jpg", Tile = tile };
        private static Role AmbientCg(string name, string id, float tile) => new Role { Name = name, Colour = "Assets/ThirdParty/AmbientCG/" + id + "/" + id + "_2K-JPG_Color.jpg", Normal = "Assets/ThirdParty/AmbientCG/" + id + "/" + id + "_2K-JPG_NormalGL.jpg", Tile = tile };

        /// <summary>
        /// A family's four roles in the splat's order: the grass, the straw's ground, the bare soil, the rock. The straw's ground is a dry litter-and-dirt scan
        /// (forest_ground_04, a straw-brown already), not the green grass scan: tinted per channel to a straw colour, the green scan's leaves came out a saturated
        /// yellow and its shadows violet (Carrhae's dry: gains 3.2, 1.9, 4.2) and read as flat bright patches; on a scan near the straw's own hue the gains are
        /// even (2.7, 2.8, 2.3) and its grain holds. The straw itself is the blades stood there.
        /// </summary>
        public static Role[] RolesOf(string family)
        {
            Role grass = AmbientCg("grass", "Grass004", 6f), dry = PolyHaven("dry", "forest_ground_04", 4f);
            switch (family)
            {
                case PlaceFamilies.Dust: return new[] { grass, dry, PolyHaven("soil", "sand_01", 5f), PolyHaven("rock", "sandstone_cracks", 9f) };
                case PlaceFamilies.Mist: return new[] { grass, dry, PolyHaven("soil", "brown_mud_leaves_01", 4f), AmbientCg("rock", "Rock030", 9f) };
                default: return new[] { grass, dry, AmbientCg("soil", "Ground054", 5f), AmbientCg("rock", "Rock030", 9f) };
            }
        }

        /// <summary>The land whose numbers a place's ground takes: its own (PLACE_ENV terrain), else its family's root's, else the field's.</summary>
        public static LandPlace LandOf(string place, string family) =>
            LandPlaces.Find(place) ?? LandPlaces.Find(PlaceFamilies.RootOf(family)) ?? LandPlaces.Find("field");

        /// <summary>The land's four colours (sRGB, 0..1) in the roles' order: PLACE_ENV's grass, dry, soil and rock.</summary>
        public static Color[] ColoursOf(LandPlace land) => new[] { Hex(land.Grass), Hex(land.Dry), Hex(land.Soil), Hex(land.Rock) };

        /// <summary>
        /// The family's layers for a land (made now; the caller destroys them): each role whose colour map loads (ShowcaseForest.Load: the editor's assets or the player's
        /// table), tinted (TerrainLayer.diffuseRemapMax, URP's _DiffuseRemapScale) by the land's colour over the map's own mean, so the ground's colour is the place's.
        /// </summary>
        /// <summary>A place's four roles: its family's, with the grass and soil scans the place's dressing names (snow, sand, paving: PlaceDress).</summary>
        public static Role[] RolesFor(string place, string family)
        {
            Role[] roles = RolesOf(family);
            PlaceDress d = PlaceDress.For(place);
            Role Scan(string name, string id, float tile) => id.StartsWith("Grass0") || id.StartsWith("Ground0") || id.StartsWith("Rock0") ? AmbientCg(name, id, tile) : PolyHaven(name, id, tile);
            if (d.SoilMap == FlagsMap)
            {
                roles[Soil] = new Role { Name = "soil", Colour = FlagsMap, Normal = FlagsMap, Tile = (float)GiwaKit.FlagTile };
                // (seen live: where the paved ground falls to the water the rock's role drew a crag, white with wet, along the quay's edge: paved ground's rock is its paving)
                roles[Rock] = new Role { Name = "rock", Colour = FlagsMap, Normal = FlagsMap, Tile = (float)GiwaKit.FlagTile };
            }
            else if (d.SoilMap != null) roles[Soil] = Scan("soil", d.SoilMap, d.SoilTile);
            if (d.GrassMap != null) { roles[Grass] = Scan("grass", d.GrassMap, d.GrassTile); roles[Dry] = Scan("dry", d.GrassMap, d.DryTile > 0f ? d.DryTile : d.GrassTile); roles[Grass].Flat = roles[Dry].Flat = 1f - d.GrassRelief; }
            return roles;
        }

        /// <summary>The land a place's ground and cover take, with the place's own colours and blades over it where its dressing names them (PlaceDress): a copy, the
        /// table's land untouched.</summary>
        public static LandPlace DressedLand(string place, string family)
        {
            LandPlace land = LandOf(place, family);
            PlaceDress d = PlaceDress.For(place);
            if (d.Grass == 0 && d.Dry == 0 && d.Soil == 0 && d.Rock == 0 && double.IsNaN(d.BladeLow) && double.IsNaN(d.BladeHigh) && double.IsNaN(d.DryShare)) return land;
            var copy = (LandPlace)typeof(object).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(land, null);
            if (d.Grass != 0) copy.Grass = d.Grass;
            if (d.Dry != 0) copy.Dry = d.Dry;
            if (d.Soil != 0) copy.Soil = d.Soil;
            if (d.Rock != 0) copy.Rock = d.Rock;
            if (!double.IsNaN(d.BladeLow)) copy.BladeLow = d.BladeLow;
            if (!double.IsNaN(d.BladeHigh)) copy.BladeHigh = d.BladeHigh;
            if (!double.IsNaN(d.DryShare)) copy.DryShare = d.DryShare;
            return copy;
        }

        /// <summary>
        /// (desert 5) The land a place's cover (its tufts, blades and foot plants) is coloured from where the place has a land of its own (LandPlaces; null where it
        /// has none: the callers then take <see cref="DressedLand"/>): that land, with what the level now stood changes over it (PlaceDress.LevelGround). A copy
        /// when changed; with no level, or a level that changes no colour, the land itself, as before.
        /// </summary>
        public static LandPlace CoverLand(string place)
        {
            LandPlace land = LandPlaces.Find(place);
            PlaceDress g = land == null ? null : PlaceDress.LevelGround(place);
            if (g == null) return land;
            var copy = (LandPlace)typeof(object).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(land, null);
            if (g.Grass != 0) copy.Grass = g.Grass;
            if (g.Dry != 0) copy.Dry = g.Dry;
            if (g.Soil != 0) copy.Soil = g.Soil;
            if (g.Rock != 0) copy.Rock = g.Rock;
            if (!double.IsNaN(g.BladeLow)) copy.BladeLow = g.BladeLow;
            if (!double.IsNaN(g.BladeHigh)) copy.BladeHigh = g.BladeHigh;
            if (!double.IsNaN(g.DryShare)) copy.DryShare = g.DryShare;
            return copy;
        }

        /// <summary>
        /// The share of a place's ground that is green grass, as its land and dressing lay it (1 less the straw share, PlaceDress over the land's DryShare); NaN for a place
        /// with no land of its own (a hall, the Colosseum's sand, the ring: <see cref="LandPlaces.Find"/> null).
        /// </summary>
        public static double GreenShare(string place, string family) =>
            LandPlaces.Find(place) == null && double.IsNaN(PlaceDress.For(place).DryShare) ? double.NaN : 1 - Math.Min(1, Math.Max(0, DressedLand(place, family).DryShare));

        /// <summary>
        /// 12-20: the share of the open air's fill colour (the probe's: the family's clear sky, some 2.7 times as blue as red) a place keeps, 1 the probe's own. A family's
        /// grade was tuned on its root's own ground: the field's green grass takes that blue fill and the golden hour's magenta-warm grade back to the page's olive. A ground
        /// with less grass than its root's (Tumu's dry gravel steppe, Sarhu's straw) has nothing green for the grade to answer and drew lavender, as the walled towns'
        /// whitewash did (<paramref name="walled"/>, their share). The share is the place's grass over its root's, at least <paramref name="walled"/> and at most 1: the root,
        /// the meadow, the field's own battles and the wood's keep the fill as it is. A family whose root has no land of its own (the Colosseum's, the port's) is not moved.
        /// </summary>
        public static float FillColourKept(string place, string family, float walled)
        {
            string root = PlaceFamilies.RootOf(family);
            if (place == null || root == null || LandPlaces.Find(root) == null) return 1f;
            double mine = GreenShare(place, family), roots = GreenShare(root, family);
            if (double.IsNaN(mine) || !(roots > 1e-6)) return 1f;
            return (float)Math.Min(1, Math.Max(walled, mine / roots));
        }

        /// <summary>The bare ground of the place's dressing laid over a splat (PlaceDress.Bare: a square, a street, a beach): its share of the grass and straw moved to the soil.</summary>
        public static void Paint(float[,,] splat, double size, Func<double, double, double> bare)
        {
            if (bare == null) return;
            int a = splat.GetLength(0);
            double half = size / 2;
            for (int az = 0; az < a; az++)
                for (int ax = 0; ax < a; ax++)
                {
                    double x = -half + ax * size / (a - 1), z = -half + az * size / (a - 1);
                    float b = (float)Math.Min(1, Math.Max(0, bare(x, z)));
                    if (b <= 0) continue;
                    float g = splat[az, ax, Grass] * b, d = splat[az, ax, Dry] * b;
                    splat[az, ax, Grass] -= g; splat[az, ax, Dry] -= d; splat[az, ax, Soil] += g + d;
                }
        }

        /// <summary>(live1) The scans' normal maps' strength and the tiles' size, times these (1: the scans' own; the normals at 1.6: the ground's relief caught the low sun, judged live on the meadow).</summary>
        public static float NormalScale = 1.6f, TileScale = 1f;

        public static TerrainLayer[] Layers(string family, LandPlace land, Role[] roles = null, float dryGreen = 0f, float tile = 1f, float normals = 1f)
        {
            if (ShowcaseForest.Load == null) return Array.Empty<TerrainLayer>();
            roles ??= RolesOf(family);
            Color[] colours = ColoursOf(land);
            // (live1: a weather's finish moves the straw's colour toward the grass's: the meadow's dry patches drew a yellow camouflage over the green)
            if (dryGreen > 0f) colours[Dry] = Color.Lerp(colours[Dry], colours[Grass], Mathf.Clamp01(dryGreen));
            var layers = new List<TerrainLayer>();
            for (int k = 0; k < roles.Length; k++)
            {
                Texture2D colour = roles[k].Colour == FlagsMap ? Flags(false) : ShowcaseForest.Load(roles[k].Colour, typeof(Texture2D)) as Texture2D;
                if (colour == null) continue;
                var layer = new TerrainLayer { name = roles[k].Name, hideFlags = HideFlags.DontSave, diffuseTexture = colour, tileSize = new Vector2(roles[k].Tile, roles[k].Tile) * (TileScale * tile), smoothness = 0.05f, metallic = 0f,
                    smoothnessSource = TerrainLayerSmoothnessSource.ConstantOnly };  // (not the map's alpha: an opaque map read as smoothness 1 mirrored the sky across the ground)
                layer.diffuseRemapMin = Vector4.zero;
                // (the mean is read back in the project's colour space (linear: the sRGB map linearised as it is sampled) and the remap is a raw vector Unity never
                // converts: the land's sRGB colour is made linear to match. Divided as sRGB over a linear mean, the ground came out bright and blue-violet, the
                // channels the colour is darkest in (a soil's blue) lifted most)
                layer.diffuseRemapMax = Tint(QualitySettings.activeColorSpace == ColorSpace.Linear ? colours[k].linear : colours[k], MeanOf(roles[k].Colour, colour));
                if ((roles[k].Normal == FlagsMap ? Flags(true) : ShowcaseForest.Load(roles[k].Normal, typeof(Texture2D)) as Texture2D) is Texture2D normal) { layer.normalMapTexture = normal; layer.normalScale = NormalScale * normals * (1f - roles[k].Flat); }
                layers.Add(layer);
            }
            return layers.ToArray();
        }

        // (a dressing's soil map of this name is the made paving (Flags), not a scan)
        private const string FlagsMap = GiwaKit.FlagsMap;
        private static Texture2D _flagColour, _flagNormal;

        // (a value noise that repeats every `period` cells, so the made map tiles)
        private static float Lattice(int x, int z, int period, int seed)
        {
            x = (x % period + period) % period; z = (z % period + period) % period;
            uint h = (uint)(x * 374761393 + z * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }

        // (0 below a, 1 above b, eased: Mathf.SmoothStep is another thing, an eased lerp from a to b, and drew no joints at all)
        private static float Step(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        private static float Grain(double u, double v, int period, int seed)
        {
            double x = u * period, z = v * period;
            int ix = (int)Math.Floor(x), iz = (int)Math.Floor(z);
            float fx = (float)(x - ix), fz = (float)(z - iz);
            fx = fx * fx * (3f - 2f * fx); fz = fz * fz * (3f - 2f * fz);
            return Mathf.Lerp(Mathf.Lerp(Lattice(ix, iz, period, seed), Lattice(ix + 1, iz, period, seed), fx), Mathf.Lerp(Lattice(ix, iz + 1, period, seed), Lattice(ix + 1, iz + 1, period, seed), fx), fz);
        }

        /// <summary>
        /// (the canal town, round 5; the owner's reader: the scan's big blotched slabs, near white-yellow, filled half of every battle's opening and repeated) A town
        /// square's paving made here, not scanned: grey stone slabs in laid courses (GiwaKit.FlagAt: half a metre deep, 0.6 to 1.7 m long), each slab its own
        /// tone a little off the next and quiet inside (a fine grain, no blotches), dark open joints, the slabs' edges worn round and each lying a hair off level
        /// (the normal map). One 6.4 m tile of it; its colour is the dressing's soil colour (Layers tints by the map's mean).
        /// </summary>
        private static Texture2D Flags(bool normal)
        {
            if (_flagColour != null && _flagNormal != null) return normal ? _flagNormal : _flagColour;
            // (2048: 3 mm a texel, for a duel seen from a metre or two off; made once)
            const int n = 2048;
            double tile = GiwaKit.FlagTile, texel = tile / n;
            var height = new float[n * n];
            var px = new Color32[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    double x = (i + 0.5) * texel, z = (j + 0.5) * texel, u = x / tile, v = z / tile;
                    int id = GiwaKit.FlagAt(x, z, out double x0, out double x1, out double z0, out double z1);
                    float edge = (float)Math.Min(Math.Min(x - x0, x1 - x), Math.Min(z - z0, z1 - z)) + (Grain(u, v, 96, 3) - 0.5f) * 0.008f;
                    float a = Lattice(id, 1, 4096, 21), b = Lattice(id, 2, 4096, 22), c = Lattice(id, 3, 4096, 23);
                    // (the joints uneven, a tight one beside an open one, dirt lying along them and out over the slabs' worn edges)
                    // (seen live: 4 cm of black between the slabs drew a cartoon's grid. A finger's width of dark, uneven)
                    float open = 0.002f + 0.005f * Grain(u, v, 9, 8), dirt = Grain(u, v, 40, 9);
                    float joint = 1f - Step(open, open + 0.007f, edge), rim = (1f - Step(0f, 0.05f + 0.1f * dirt, edge)) * (0.4f + 0.6f * dirt);
                    float fine = Grain(u, v, 256, 5) * 0.45f + Grain(u, v, 512, 6) * 0.3f + Grain(u, v, 1024, 11) * 0.25f - 0.5f, broad = Grain(u, v, 24, 7) * 0.5f + Grain(u, v, 7, 10) * 0.5f - 0.5f;
                    // (seen live: at 0.07 and 0.1 the slabs drew as clean tiles, and most of the upright joints were lost)
                    float tone = (1f + 0.16f * (a - 0.5f) + 0.14f * fine + 0.16f * broad - 0.16f * rim) * (1f - 0.5f * joint);
                    float warm = 0.03f * (b - 0.5f);
                    px[j * n + i] = new Color32((byte)Mathf.Clamp(168f * tone * (1f + warm), 0, 255), (byte)Mathf.Clamp(168f * tone, 0, 255), (byte)Mathf.Clamp(168f * tone * (1f - warm), 0, 255), 255);
                    // (m: the slab a few millimetres off level and tilted along its length, its edge rounded, the joint a centimetre down, the stone's grain)
                    float along = (float)((x - x0) / Math.Max(0.1, x1 - x0) - 0.5);
                    height[j * n + i] = 0.004f * (c - 0.5f) + 0.005f * (a - 0.5f) * along - 0.004f * rim * rim - 0.006f * joint + 0.0012f * fine + 0.002f * broad;
                }
            var nx = new Color32[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float dx = (height[j * n + (i + 1) % n] - height[j * n + (i + n - 1) % n]) / (float)(2 * texel), dz = (height[((j + 1) % n) * n + i] - height[((j + n - 1) % n) * n + i]) / (float)(2 * texel);
                    var normalAt = new Vector3(-dx, -dz, 1f).normalized;
                    nx[j * n + i] = new Color32((byte)Mathf.Clamp(normalAt.x * 127.5f + 127.5f, 0, 255), (byte)Mathf.Clamp(normalAt.y * 127.5f + 127.5f, 0, 255), (byte)Mathf.Clamp(normalAt.z * 127.5f + 127.5f, 0, 255), 255);
                }
            _flagColour = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "flags", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            _flagColour.SetPixels32(px);
            _flagColour.Apply(true, false);
            _flagNormal = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "flags normal", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            _flagNormal.SetPixels32(nx);
            _flagNormal.Apply(true, false);
            return normal ? _flagNormal : _flagColour;
        }

        /// <summary>(live3) The far woods' paint (PlaceStage: the far Terrain's own layer in the bare earth's place, a canopy): its strength (0: none), from how far
        /// out it grows in (m from the middle, full at twice that), the canopy's colour (sRGB 0..255) and its crowns' grain.</summary>
        public static float FarWood = 1f, FarWoodFrom = 350f;
        public static float FarWoodRed = 52f, FarWoodGreen = 66f, FarWoodBlue = 40f, FarWoodGrain = 0.35f;

        /// <summary>(live3) The layers with a wood canopy's after them: a canopy's picture (<see cref="FarWoodRed"/>, green, blue).</summary>
        /// <para>(the meadow's variants) <paramref name="canopy"/>: the place's own canopy colour (sRGB hex; 0: the green above), an autumn wood's.</para>
        public static TerrainLayer[] WithWood(TerrainLayer[] layers, int canopy = 0)
        {
            float red = canopy != 0 ? (canopy >> 16) & 255 : FarWoodRed, green = canopy != 0 ? (canopy >> 8) & 255 : FarWoodGreen, blue = canopy != 0 ? canopy & 255 : FarWoodBlue;
            TerrainLayer grass = Array.Find(layers, l => l != null && l.name == Names[Grass]) ?? layers[0];
            // (its own picture, not the grass scan tinted: past the base map's distance the Terrain draws its base map, which takes no layer's tint, and a tinted
            // grass there stood as bright as the grass. The crowns a grain of darker and lighter over the canopy's colour)
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "wood canopy", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[n * n];
            var rng = new System.Random(7);
            for (int i = 0; i < px.Length; i++)
            {
                float g = 1f + FarWoodGrain * ((float)rng.NextDouble() * 2f - 1f);
                px[i] = new Color32((byte)Mathf.Clamp(red * g, 0, 255), (byte)Mathf.Clamp(green * g, 0, 255), (byte)Mathf.Clamp(blue * g, 0, 255), 255);
            }
            tex.SetPixels32(px);
            tex.Apply(true, false);
            var wood = new TerrainLayer { name = "wood", hideFlags = HideFlags.DontSave, diffuseTexture = tex, tileSize = new Vector2(24f, 24f), smoothness = 0.02f,
                metallic = 0f, smoothnessSource = TerrainLayerSmoothnessSource.ConstantOnly, diffuseRemapMin = Vector4.zero, diffuseRemapMax = Vector4.one };
            // (in the bare earth's place, so the far Terrain keeps four layers, one pass: a fifth layer's second pass drew nothing past the base map's distance;
            // the far land's bare earth goes to the grass (ToLayers))
            int soil = Array.FindIndex(layers, l => l != null && l.name == Names[Soil]);
            var all = new TerrainLayer[soil >= 0 ? layers.Length : layers.Length + 1];
            Array.Copy(layers, all, layers.Length);
            all[soil >= 0 ? soil : layers.Length] = wood;
            return all;
        }

        /// <summary>(live3) <paramref name="wood"/>'s share (0..1 at Unity x, z) of each texel of a Terrain <paramref name="size"/> m across centred on the floor given to layer <paramref name="at"/>, the rest scaled down.</summary>
        public static int WoodLayer(TerrainLayer[] layers) => Array.FindIndex(layers, l => l != null && l.name == "wood");
        public static void PaintWood(float[,,] splat, double size, int at, Func<double, double, double> wood)
        {
            int a = splat.GetLength(0), n = splat.GetLength(2);
            double half = size / 2;
            for (int az = 0; az < a; az++)
                for (int ax = 0; ax < a; ax++)
                {
                    double x = -half + ax * size / (a - 1), z = -half + az * size / (a - 1);
                    float w = (float)Math.Min(1, Math.Max(0, wood(x, z)));
                    if (w <= 0) continue;
                    for (int k = 0; k < n; k++) splat[az, ax, k] *= 1 - w;
                    splat[az, ax, at] += w;
                }
        }

        /// <summary>The bare ground's smoothness dry, and soaked (the weather's wet at 1): wet earth takes a dull sheen of the sky, the grass and straw do not.</summary>
        public const float DrySmooth = 0.05f, WetSmooth = 0.4f;

        /// <summary>
        /// Wet paving's colour as a share of its dry one at a soaking: under the open air's WetDarken (0.58) because the place's weathers lift the exposure
        /// (the canal town's mist +0.6 ev): at 0.58 its damp flags drew lighter than its dry ones; the web's and the photographs' wet granite is near black.
        /// </summary>
        public const float PavedWetDark = 0.3f;

        /// <summary>
        /// The share of its dry colour a ground role keeps under the weather's <paramref name="wet"/> (0..1), as the open air's land darkens it (terrain.js: colour times
        /// 1 - wet (1 - ENV.terrain.wetDarken) mix(0.35, 1, worn)): the bare soil and the rock (worn) to 0.58 at a soaking, the grass and the straw, which shed the rain, to 0.85.
        /// </summary>
        public static float WetShare(int role, double wet)
        {
            float w = Mathf.Clamp01((float)wet);
            float worn = role == Soil || role == Rock ? 1f : 0.35f;
            return 1f - w * (1f - (float)LandTune.TerrainWetDarken) * worn;
        }

        /// <summary>The soil's and the rock's sheen under the place's weather (<paramref name="wet"/>, 0..1: PlaceData.Wet; Agincourt's soaked plough is 1).</summary>
        /// <para><paramref name="darken"/> (PlaceDress.WetDark): the paving's colour darkened instead to <see cref="PavedWetDark"/> of its dry self at a soaking.</para>
        /// <para>12-20: every role's colour darkened as the open air's land darkens it (<see cref="WetShare"/>): Sanyuanli's rain-soaked grass drew as bright as Canton's
        /// sunny day, a vivid lawn where the page's is a dark wet green.</para>
        public static void Wetten(TerrainLayer[] layers, double wet, bool darken = false, float sheen = 0f)
        {
            float w = Mathf.Clamp01((float)wet);
            float dark = Mathf.Lerp(1f, PavedWetDark, w);
            foreach (TerrainLayer layer in layers)
            {
                if (layer == null) continue;
                int role = Array.IndexOf(Names, layer.name);
                if (role < 0) continue;
                bool bare = role == Soil || role == Rock;
                if (bare) layer.smoothness = Mathf.Lerp(DrySmooth, sheen > 0f ? sheen : WetSmooth, w);
                float share = darken && bare ? dark : WetShare(role, w);
                if (share < 1f) { Vector4 m = layer.diffuseRemapMax; layer.diffuseRemapMax = new Vector4(m.x * share, m.y * share, m.z * share, m.w); }
            }
        }

        /// <summary>(next20) Every layer's colour scaled by <paramref name="tint"/> (linear: the weather's warmth on the ground, PlaceLookApplier.GroundTint).</summary>
        /// <summary>(final) The bare earth's layer takes <paramref name="soil"/> of it (PlaceWeatherLook.SoilWarm).</summary>
        public static void Warm(TerrainLayer[] layers, Color tint, float soil = 1f)
        {
            if (tint == Color.white) return;
            foreach (TerrainLayer layer in layers)
            {
                if (layer == null) continue;
                Vector4 m = layer.diffuseRemapMax;
                Color t = layer.name == Names[Soil] ? Color.Lerp(new Color(tint.g, tint.g, tint.g, 1f), tint, soil) : tint;
                layer.diffuseRemapMax = new Vector4(m.x * t.r, m.y * t.g, m.z * t.b, m.w);
            }
        }

        /// <summary>The scale that brings a map whose mean is <paramref name="mean"/> to <paramref name="want"/> (per channel; 1 where the mean is not known).</summary>
        public static Vector4 Tint(Color want, Color? mean) =>
            mean is Color m ? new Vector4(want.r / Mathf.Max(0.02f, m.r), want.g / Mathf.Max(0.02f, m.g), want.b / Mathf.Max(0.02f, m.b), 1f) : new Vector4(1f, 1f, 1f, 1f);

        private static readonly Dictionary<string, Color?> Means = new Dictionary<string, Color?>();

        /// <summary>
        /// A colour map's mean as the shader reads it (in the project's colour space: linear values in a linear project), from the GPU: the map drawn to 64 x 64 (each texel its mip-5 mean),
        /// read back and averaged. Null without a graphics device (batch tests with -nographics): the layer is then left untinted.
        /// </summary>
        internal static Color? MeanOf(string path, Texture2D map)
        {
            if (Means.TryGetValue(path, out Color? known)) return known;
            Color? mean = null;
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                RenderTexture was = RenderTexture.active;
                var target = RenderTexture.GetTemporary(64, 64, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                Graphics.Blit(map, target);
                RenderTexture.active = target;
                var read = new Texture2D(64, 64, TextureFormat.RGBA32, false, true);
                read.ReadPixels(new Rect(0, 0, 64, 64), 0, 0);
                read.Apply(false);
                RenderTexture.active = was;
                RenderTexture.ReleaseTemporary(target);
                double r = 0, g = 0, b = 0, weight = 0;
                Color32[] pixels = read.GetPixels32();
                // (weighted by alpha: a cut-out map's clear texels (a grass card's, black or anything) are not its colour; an opaque map's mean as before)
                foreach (Color32 p in pixels) { r += p.r * (double)p.a; g += p.g * (double)p.a; b += p.b * (double)p.a; weight += p.a; }
                UnityEngine.Object.DestroyImmediate(read);
                double count = Math.Max(1.0, weight) * 255.0;
                mean = new Color((float)(r / count), (float)(g / count), (float)(b / count), 1f);
            }
            Means[path] = mean;
            return mean;
        }

        /// <summary>The near map's reach (ENV.terrain.mapHalf * 2) and where it fades to the far land (envInMap).</summary>
        private const double MapSpan = 2 * LandTune.TerrainMapHalf;

        /// <summary>
        /// The splat of a Terrain (alphamap rows by z, columns by x, a weight a role) of <paramref name="samples"/> heights a side over <paramref name="size"/> m centred on
        /// the floor, at <paramref name="resolution"/> texels a side. In Unity's world the source's z is turned over (LandMeshes): the source's (x, z) is (x, -z) here.
        /// <paramref name="rockFrom"/>, <paramref name="rockTo"/>: the slopes (rise over run) between which the ground goes from soil to bare rock (the land's own; a place
        /// of snowed crags takes them lower: PlaceDress.RockFrom).
        /// <paramref name="map"/>: the near map (envBuildNearMap) where the stage has the source's land, its bare share within its reach; null: the land's far wear everywhere.
        /// </summary>
        public static float[,,] Splat(int resolution, int samples, double size, double[] heights, LandPlace land, NearMapData map, double bladeShare = 1, double rockFrom = LandTune.TerrainRockFrom, double rockTo = LandTune.TerrainRockTo,
            double drift = 0, Func<double, double, double> track = null)
        {
            var splat = new float[resolution, resolution, 4];
            double step = size / (samples - 1), half = size / 2;
            double farWorn = Math.Min(1, Math.Max(0, (land.Wear - 0.5) * 2));
            bool fine = size / Math.Max(1, resolution - 1) <= 2.0;
            for (int az = 0; az < resolution; az++)
                for (int ax = 0; ax < resolution; ax++)
                {
                    double x = -half + ax * size / (resolution - 1), zUnity = -half + az * size / (resolution - 1), z = -zUnity;
                    int i = Math.Min(samples - 1, (int)Math.Round((x + half) / step)), j = Math.Min(samples - 1, (int)Math.Round((zUnity + half) / step));
                    double dx = (heights[j * samples + Math.Min(samples - 1, i + 1)] - heights[j * samples + Math.Max(0, i - 1)]) / (2 * step);
                    double dz = (heights[Math.Min(samples - 1, j + 1) * samples + i] - heights[Math.Max(0, j - 1) * samples + i]) / (2 * step);
                    double slope = Math.Sqrt(dx * dx + dz * dz);
                    double worn = farWorn;
                    if (map != null)
                    {
                        double inMap = 1 - EnvTerrain.Smooth(0.86, 0.98, Math.Max(Math.Abs(x), Math.Abs(z)) / (MapSpan * 0.5));
                        if (inMap > 0)
                        {
                            // (12-21: the terrain is the page's blades as well as its ground: a worn patch's short blades (grass.js: as tall as the map's sward) stand
                            // over its bare earth and hide most of it from the battle's camera, as only a lane trodden to nothing stays bare; Unity's own tufts are a
                            // few clumps near the floor, not the page's sward of blades over the whole land)
                            double near = MapAt(map, x, z, 3) * (1 - BladeCover(MapAt(map, x, z, 1) * (land.BladeLow + land.BladeHigh) * 0.5, bladeShare));
                            worn = farWorn + (near - farWorn) * inMap;
                        }
                    }
                    double dry = DryAt(x, z, land.DryShare);
                    if (fine && Mottle > 0)
                    {
                        // (live9) the sward's own grain at the middle distance, where the blades have ended and the scans' tiles average to one flat green: tussocks
                        // and drifts of the paler, drier grass a few metres across, and small trodden patches, so the land keeps a texture from 40 m to the floor's edge
                        double tuft = EnvNoise.Value(x / 3.1, z / 3.1, 71) * 0.55 + EnvNoise.Value(x / 9.0, z / 9.0, 72) * 0.45;
                        dry = Math.Min(1, Math.Max(0, dry + (tuft - 0.5) * 1.3 * Mottle));
                        // (the trodden patches small and few: at 17 m they joined the source's worn blobs into brown splashes)
                        double tread = EnvNoise.Value(x / 2.7, z / 2.7, 73) * 0.65 + EnvNoise.Value(x / 7.0, z / 7.0, 74) * 0.35;
                        worn = Math.Min(1, worn + EnvTerrain.Smooth(0.68, 0.84, tread) * 0.3 * Mottle);
                    }
                    double driftSand = -1, driftMix = 0;
                    if (drift > 0)
                    {
                        // (final: a dry ground is not one sheet of gravel: fine sand lies in drifts tens of metres across with smaller patches in them, the
                        // gravel in spreads between (PlaceDress.Drift: the share of the worn ground that is the fine one, the grass and straw roles' scan))
                        // (each octave on its own turned axes: a lattice noise's blotches line up along x and z, and three of them on the same axes drew a grid from high up)
                        double x1 = x * 0.829 - z * 0.559, z1 = x * 0.559 + z * 0.829, x2 = x * 0.454 + z * 0.891, z2 = -x * 0.891 + z * 0.454, x3 = x * 0.966 + z * 0.259, z3 = -x * 0.259 + z * 0.966;
                        double broad = EnvNoise.Value(x2 / 171.0, z2 / 171.0, 84) * 0.3 + EnvNoise.Value(x1 / 53.0, z1 / 53.0, 81) * 0.34 + EnvNoise.Value(x2 / 17.3, z2 / 17.3, 82) * 0.23 + EnvNoise.Value(x3 / 5.1, z3 / 5.1, 83) * 0.13;
                        driftSand = 0; driftMix = EnvNoise.Value(x3 / 29.0, z3 / 29.0, 85) * 0.6 + EnvNoise.Value(x1 / 7.3, z1 / 7.3, 86) * 0.4;
                        // (the noise sits about a half: the threshold moved so that about `drift` of the ground is over it)
                        double edge = 0.5 + (0.5 - drift) * 0.6;
                        double sand = EnvTerrain.Smooth(edge - 0.05, edge + 0.05, broad);
                        worn = Math.Max(worn, 1 - sand); driftSand = sand;
                    }
                    if (track != null)
                    {
                        // (a track: its ruts the fine ground, worn smooth; z in the source's sense)
                        double t = track(x, z);
                        if (t > 0) worn *= 1 - t;
                    }
                    double coarse = EnvNoise.At(x / 190.0, z / 190.0, 3);
                    double rock = EnvTerrain.Smooth(rockFrom, rockTo, slope + (coarse - 0.5) * 0.3);
                    splat[az, ax, Grass] = (float)((1 - worn) * (1 - dry) * (1 - rock));
                    splat[az, ax, Dry] = (float)((1 - worn) * dry * (1 - rock));
                    splat[az, ax, Soil] = (float)(worn * (1 - rock));
                    splat[az, ax, Rock] = (float)rock;
                    if (driftSand >= 0)
                    {
                        // (final: the three scans laid at three tile sizes and never one alone: the fine ground its two roles mixed by a noise, and the stony
                        // ground a third the second of them the same way. One scan alone over a plain shows its tile as a grid of pale blotches from high up)
                        double soft = 1 - worn, mix = EnvTerrain.Smooth(0.3, 0.7, driftMix);
                        double second = soft * (1 - mix) + worn * 0.4 * mix;
                        splat[az, ax, Grass] = (float)(soft * mix * (1 - rock));
                        splat[az, ax, Dry] = (float)(second * (1 - rock));
                        splat[az, ax, Soil] = (float)(worn * (1 - 0.4 * mix) * (1 - rock));
                    }
                }
            return splat;
        }

        /// <summary>
        /// The share of the ground the page's blades of <paramref name="tall"/> m hide, seen from the follow camera's pitch (FOLLOW_CAM.pitch): its sward is the finest blade
        /// layer's (ENV.grass.layers[0]: count over the tile's area, each blade a taper of its root's width, half of it as a triangle), and the blades' side seen against
        /// the ground's top (cot pitch), the cover 1 - exp(-that). A worn patch's blades a tenth of a metre tall hide some three quarters of it; a lane trodden to a centimetre, a tenth.
        /// </summary>
        public static double BladeCover(double tall, double share = 1)
        {
            Hacs.Viewer.Env.Plants.GrassLayer sward = Hacs.Viewer.Env.Plants.PlantTables.GrassLayers[0];
            // (next17: a share of the blades drawn, each widened by its inverse square root (PlaceDress.BladeShare): their cover by its square root)
            double side = sward.Count / (sward.Tile * sward.Tile) * sward.Width * 0.5 / Math.Tan(FollowCam.Pitch) * Math.Sqrt(Math.Max(0, Math.Min(1, share)));
            return 1 - Math.Exp(-side * Math.Max(0, tall));
        }

        /// <summary>The splat for a Terrain whose layers are some of the roles (a role whose layer is not there goes to the first layer's).</summary>
        public static float[,,] ToLayers(float[,,] roles, TerrainLayer[] layers) => ToLayers(roles, LayersAt(layers), layers.Length);

        /// <summary>Which layer each role's share goes to (Unity's names: the main thread's to read).</summary>
        public static int[] LayersAt(TerrainLayer[] layers)
        {
            var at = new int[4];
            for (int r = 0; r < 4; r++) at[r] = Math.Max(0, Array.FindIndex(layers, l => l != null && l.name == Names[r]));
            return at;
        }

        /// <summary>The same by the layers' places, plain arrays: a worker's.</summary>
        public static float[,,] ToLayers(float[,,] roles, int[] at, int layers)
        {
            int a = roles.GetLength(0);
            var splat = new float[a, a, Math.Max(1, layers)];
            for (int az = 0; az < a; az++)
                for (int ax = 0; ax < a; ax++)
                    for (int r = 0; r < 4; r++) splat[az, ax, at[r]] += roles[az, ax, r];
            return splat;
        }

        /// <summary>envDryAt: where the grass has gone to straw, 0..1, at the source's (x, z): broad patches and fine, more of them the drier the land.</summary>
        /// <summary>(live9) The sward's grain over a fine splat (a texel 2 m or less: the near Terrain): tussocks and drifts of drier grass and small trodden patches,
        /// metres across, times this (0: the source's land alone). The shared ground kit: every open-air place's near land.</summary>
        public static float Mottle = 1f;

        public static double DryAt(double x, double z, double dryShare)
        {
            double broad = EnvNoise.At(x / 620.0, z / 620.0, 2);
            double fine = EnvNoise.At(x / 61.0 + 0.13, z / 61.0 + 0.57, 3);
            return EnvTerrain.Smooth(-0.2, 0.2, broad * 0.6 + fine * 0.4 - 0.75 + 0.5 * dryShare);
        }

        /// <summary>A channel of the near map at the source's (x, z), read as the shader reads it (bilinear, uv = xz / span + 0.5): 0 the height, 1 the sward's share of the blades' height, 3 the bare share.</summary>
        public static double MapAt(NearMapData map, double x, double z, int channel)
        {
            int n = map.Size;
            double u = (x / MapSpan + 0.5) * n - 0.5, v = (z / MapSpan + 0.5) * n - 0.5;
            int u0 = (int)Math.Floor(u), v0 = (int)Math.Floor(v);
            double fu = u - u0, fv = v - v0;
            double At(int c, int r) => map.Values[(Math.Min(n - 1, Math.Max(0, r)) * n + Math.Min(n - 1, Math.Max(0, c))) * 4 + channel];
            double a = At(u0, v0) + (At(u0 + 1, v0) - At(u0, v0)) * fu, b = At(u0, v0 + 1) + (At(u0 + 1, v0 + 1) - At(u0, v0 + 1)) * fu;
            return a + (b - a) * fv;
        }

        internal static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
    }
}
