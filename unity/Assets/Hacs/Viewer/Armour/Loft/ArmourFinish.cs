using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>
    /// What the Unity look adds to a lofted kit's surfaces past the page's numbers (Fable review 1, part B; owner rule D61: build the look the Unity way):
    /// <list type="bullet">
    /// <item>the riot and SWAT kits' hard pads are polymer, not steel (B #4; reference-images clothing/modern-uniforms riot-police-clear-shields-line-01):
    /// no metal, a satin shine (smoothness 0.5), so the suit reads as matt black cloth with harder pads on it, not a grey mannequin;</item>
    /// <item>a lacquered kit's tiles (kozane, lamellar, okegawa) are lacquer, smoothness 0.7 (B #6), not the polished-metal tile's roughness;</item>
    /// <item>occlusion where one layer lies over another (B #5): a plate's lower lame under the one above it, the cop over the elbow, the skirt's
    /// top under the belt, worked out once per man from his bind pose (<see cref="Overlap"/>) and carried in the vertex colour's alpha.</item>
    /// </list>
    /// No UnityEngine here (a test runs it on plain arrays).
    /// </summary>
    public static class ArmourFinish
    {
        /// <summary>The polymer pads' roughness (smoothness 0.5) and metalness.</summary>
        public const double PolymerRoughness = 0.5, PolymerMetalness = 0;
        /// <summary>A lacquered tile's roughness (smoothness 0.7).</summary>
        public const double LacquerTileRoughness = 0.3;

        /// <summary>Whether an armour kind's "steel" is a modern hard polymer (riot suit, heavy riot suit): <c>armor.kind</c> of the look.</summary>
        public static bool Polymer(string armourKind) => armourKind == "riot" || armourKind == "heavyRiot";

        /// <summary>
        /// The look of a part with the Unity look's finish on it (<paramref name="look"/>: <see cref="SplitMaterials.LookOf"/>'s): a polymer kit's steel is
        /// polymer, a lacquered kit's tile is lacquer. <paramref name="steelRoughness"/>: the official look's roughness for a steel part (or NaN: unchanged).
        /// </summary>
        public static SplitMaterials.Look Finish(SplitMaterials.Look look, SplitRole role, string armourKind, bool lacquer, out double steelRoughness, string tile = null)
        {
            steelRoughness = double.NaN;
            if (role == SplitRole.Steel && Polymer(armourKind))
            {
                look.Metalness = PolymerMetalness;
                look.Roughness = PolymerRoughness;
                steelRoughness = PolymerRoughness;
            }
            else if (role == SplitRole.Tile && (lacquer || Lacquered(tile)) && look.Roughness < 1)
            {
                // (lacquer over iron: the lacquer's shine, the metal under it half seen; a matte kit, roughness 1, is left)
                look.Roughness = LacquerTileRoughness;
                look.Metalness = Math.Min(look.Metalness, SplitMaterials.LacquerMetalness);
            }
            return look;
        }

        /// <summary>The riot kits' cloth and pads as matt black as the reference (albedo ~0.05): their paints, near black as the page gives them, are
        /// drawn as the page draws them (a colour taken as linear), read mid grey, and a riot kit's worn points were taken to 0.38 of it. Since D61 the
        /// paints reach the shader linear (<see cref="LookColor"/>): a near black is drawn near black (#2a2a2c about 0.02), and the darkening, which made
        /// up for the old reading, is off (1).</summary>
        public const float RiotBlack = 1f;

        public static void Darken(ArmourPaint paint)
        {
            if (paint?.Colors == null || !Polymer(paint.Kind)) return;
            string[] regions = paint.Final.Regions;
            for (int v = 0; v < regions.Length; v++)
            {
                if (regions[v] == "skin") continue;
                for (int k = 0; k < 3; k++) paint.Colors[v * 3 + k] *= RiotBlack;
            }
        }

        /// <summary>The Japanese tiles, lacquered whatever the kit's kind: kozane (scales), yokohagi and sugake (laced plates).</summary>
        public static bool Lacquered(string tile) => tile == "kozane" || tile == "yokohagi" || tile == "sugake";

        // ---- occlusion where layers overlap ----------------------------------------------------------------------------------------------------------

        /// <summary>How far above a point (along its normal) another layer still shades it, and how far across.</summary>
        public const float Above = 0.045f, Across = 0.035f, Floor = 0.004f;
        /// <summary>The darkest an overlapped point goes.</summary>
        public const float Darkest = 0.35f;

        /// <summary>
        /// Each vertex's occlusion (1: open, down to <see cref="Darkest"/>) from the layers lying over it: another point of the kit between
        /// <see cref="Floor"/> and <see cref="Above"/> out along its normal, within <see cref="Across"/> of its normal's line, and facing the same way
        /// (an outer layer, not the far side of a thin shell). Only the points <paramref name="shaded"/> says are shaded (null: all), but every point shades.
        /// Positions and normals: x, y, z a vertex (the bind pose).
        /// </summary>
        public static float[] Overlap(float[] positions, float[] normals, bool[] shaded = null)
        {
            int n = positions.Length / 3;
            var result = new float[n];
            const float cell = Above;
            var grid = new Dictionary<long, List<int>>();
            long Key(int x, int y, int z) => ((long)(x & 0x1FFFFF) << 42) | ((long)(y & 0x1FFFFF) << 21) | (long)(z & 0x1FFFFF);
            for (int v = 0; v < n; v++)
            {
                long k = Key((int)Math.Floor(positions[v * 3] / cell), (int)Math.Floor(positions[v * 3 + 1] / cell), (int)Math.Floor(positions[v * 3 + 2] / cell));
                if (!grid.TryGetValue(k, out List<int> list)) grid[k] = list = new List<int>();
                list.Add(v);
            }
            for (int v = 0; v < n; v++)
            {
                result[v] = 1f;
                if (shaded != null && !shaded[v]) continue;
                float px = positions[v * 3], py = positions[v * 3 + 1], pz = positions[v * 3 + 2];
                float nx = normals[v * 3], ny = normals[v * 3 + 1], nz = normals[v * 3 + 2];
                int cx = (int)Math.Floor(px / cell), cy = (int)Math.Floor(py / cell), cz = (int)Math.Floor(pz / cell);
                float cover = 0;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dz = -1; dz <= 1; dz++)
                        {
                            if (!grid.TryGetValue(Key(cx + dx, cy + dy, cz + dz), out List<int> list)) continue;
                            for (int i = 0; i < list.Count; i++)
                            {
                                int u = list[i];
                                if (u == v) continue;
                                float ux = positions[u * 3] - px, uy = positions[u * 3 + 1] - py, uz = positions[u * 3 + 2] - pz;
                                float h = ux * nx + uy * ny + uz * nz;
                                if (h < Floor || h > Above) continue;
                                float lx = ux - h * nx, ly = uy - h * ny, lz = uz - h * nz;
                                float lateral = (float)Math.Sqrt(lx * lx + ly * ly + lz * lz);
                                if (lateral > Across) continue;
                                if (normals[u * 3] * nx + normals[u * 3 + 1] * ny + normals[u * 3 + 2] * nz < 0.3f) continue;
                                cover += (1f - h / Above) * (1f - lateral / Across);
                            }
                        }
                // (a few points of an overlying layer make it whole: about three inside the cone shade a point fully)
                float shade = Math.Min(1f, cover / 3f);
                result[v] = 1f - (1f - Darkest) * shade;
            }
            return result;
        }
    }
}
