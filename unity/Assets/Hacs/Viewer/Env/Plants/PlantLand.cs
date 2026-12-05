using System;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Viewer.Env.Plants
{
    /// <summary>The fought ground as the physics stands on it (src/env/lie.js envLieField): a grid of heights, `Cells` cells, corners at i + j * (nu + 1).</summary>
    public sealed class LieField
    {
        public double AtX, AtZ, SizeX, SizeZ;
        public int Nu, Nv;
        public double[] Heights;
        public double Base;
    }

    /// <summary>
    /// The land's height at a point, as the planting asks it (terrain.js envHeightField, lie.js), and the other two functions of terrain.js the planting
    /// calls: envWoodsAt and envSunPast. Slice L2 owns the land; this is the part of it that planting needs to run on its own (the same arithmetic, golden
    /// checked here too), and <c>Plants.Planting</c> takes the height as a delegate so that L2's can be passed instead once merged.
    /// </summary>
    public static class PlantLand
    {
        public static double Smooth(double from, double to, double value)
        {
            double t = Math.Min(1, Math.Max(0, (value - from) / (to - from)));
            return t * t * (3 - 2 * t);
        }

        private static bool Near(TerrainLayer layer) => layer.From == 0;

        /// <summary>One near layer's roll at (x, z), at its full height (lie.js envLieRoll).</summary>
        public static double LieRoll(PlantPlace place, TerrainLayer layer, int index, double x, double z)
        {
            int octaves = layer.Length > 200 ? 5 : 3;
            if (layer.Ridge) return layer.Height * PlantNoise.Fbm(x / layer.Length, z / layer.Length, place.Seed + index * 7, octaves, true);
            return layer.Height * (PlantNoise.Fbm(x / layer.Length, z / layer.Length, place.Seed + index * 7, octaves, false) - 0.5) * 2;
        }

        /// <summary>The fought ground's height at (x, z): the near rolls at ENV_LIE.fought of their height (lie.js envLieHeight).</summary>
        public static double LieHeight(PlantPlace place, double x, double z)
        {
            double y = 0;
            for (int i = 0; i < place.Layers.Length; i++)
                if (Near(place.Layers[i])) y += PlantTables.LieFought * LieRoll(place, place.Layers[i], i, x, z);
            return y;
        }

        /// <summary>The place's fought ground under a floor centred on 0 (lie.js envLieField); null for a land with no near rolls.</summary>
        public static LieField MakeLieField(PlantPlace place, double halfX, double halfZ)
        {
            bool any = false;
            for (int i = 0; i < place.Layers.Length; i++) any |= Near(place.Layers[i]);
            if (!any) return null;
            double cell = PlantTables.LieCell;
            double margin = PlantTables.LieMargin;
            int nu = (int)Math.Ceiling((2 * (halfX + margin)) / cell);
            int nv = (int)Math.Ceiling((2 * (halfZ + margin)) / cell);
            double sizeX = nu * cell, sizeZ = nv * cell;
            var heights = new double[(nu + 1) * (nv + 1)];
            int at = 0;
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++) heights[at++] = LieHeight(place, -sizeX / 2 + i * cell, -sizeZ / 2 + j * cell);
            double sum = 0;
            for (int i = 0; i < heights.Length; i++) sum += heights[i];
            double mean = sum / heights.Length;
            for (int i = 0; i < heights.Length; i++) heights[i] -= mean;
            return new LieField { AtX = 0, AtZ = 0, SizeX = sizeX, SizeZ = sizeZ, Nu = nu, Nv = nv, Heights = heights, Base = mean };
        }

        /// <summary>The field's height at (x, z); false outside its rectangle (lie.js envLieFieldAt).</summary>
        public static bool LieFieldAt(LieField field, double x, double z, out double y)
        {
            double su = (x - field.AtX + field.SizeX / 2) / field.SizeX;
            double sv = (z - field.AtZ + field.SizeZ / 2) / field.SizeZ;
            y = 0;
            if (su < 0 || su > 1 || sv < 0 || sv > 1) return false;
            y = Terrain.FieldHeight(field.Heights, field.Nu, field.Nv, su, sv);
            return true;
        }

        /// <summary>
        /// The land's height function for a place (terrain.js envHeightField): flat at y = 0 over the floor (<c>keepOut</c> + the flat margin), the
        /// fought ground (<c>field</c>, from <see cref="MakeLieField"/>, or null) through it, and the land's rolls beyond.
        /// </summary>
        public static Func<double, double, double> HeightField(PlantPlace place, double keepOutX, double keepOutZ, LieField field)
        {
            double margin = PlantTables.FlatMargin;
            TerrainLayer[] layers = place.Layers;
            return (x, z) =>
            {
                double fought;
                if (!(field != null && LieFieldAt(field, x, z, out fought)))
                    fought = LieHeight(place, x, z) - (field != null ? field.Base : 0);
                double outX = Math.Max(0, Math.Abs(x) - keepOutX - margin);
                double outZ = Math.Max(0, Math.Abs(z) - keepOutZ - margin);
                double outer = JsMath.Hypot(outX, outZ);
                if (outer <= 0) return fought;
                double y = fought;
                if (place.HasFall) y -= place.FallDrop * Smooth(place.FallFrom, place.FallTo, outer);
                for (int index = 0; index < layers.Length; index++)
                {
                    TerrainLayer layer = layers[index];
                    double share = layer.From == 0 ? Math.Max(0, Smooth(layer.From, layer.Full, outer) - PlantTables.LieFought) : Smooth(layer.From, layer.Full, outer);
                    if (share <= 0) continue;
                    y += share * LieRoll(place, layer, index, x, z);
                }
                return y;
            };
        }

        /// <summary>Where woods stand, 0..1 at a point: broad stands with gaps (terrain.js envWoodsAt).</summary>
        public static double WoodsAt(double x, double z, double seed)
        {
            double broad = PlantNoise.Fbm(x / 420, z / 420, seed + 900, 3, false);
            double fine = PlantNoise.ValueNoise(x / 60, z / 60, seed + 901);
            return Smooth(0.44, 0.6, broad * 0.8 + fine * 0.2);
        }

        /// <summary>How much of the sun reaches (x, y, z) past the land itself, 0..1 (terrain.js envSunPast); <c>sun</c> is the unit vector toward it.</summary>
        public static double SunPast(Func<double, double, double> height, double[] sun, double x, double y, double z)
        {
            int steps = PlantTables.ShadowSteps;
            double reach = PlantTables.ShadowReach;
            double soft = PlantTables.ShadowSoft;
            double flat = JsMath.Hypot(sun[0], sun[2]);
            if (flat < 1e-3) return 1;
            double rise = sun[1] / flat;
            double lit = 1;
            double ratio = JsMath.Pow(reach / 4, 1.0 / (steps - 1));
            double walked = 4;
            for (int step = 0; step < steps; step++)
            {
                double clear = y + walked * rise - height(x + (sun[0] / flat) * walked, z + (sun[2] / flat) * walked);
                lit = Math.Min(lit, 0.5 + clear / (soft * walked));
                if (lit <= 0) return 0;
                walked *= ratio;
            }
            return Math.Min(1, Math.Max(0, lit));
        }

        /// <summary>The unit vector toward the sun for an azimuth (rad) and elevation (degrees) (air.js envSunWay; ENV_DEG = PI / 180).</summary>
        public static double[] SunWay(double azimuth, double elevationDegrees)
        {
            double elevation = elevationDegrees * (Math.PI / 180);
            return new[] { RoundedSin.Cos(azimuth) * RoundedSin.Cos(elevation), RoundedSin.Sin(elevation), RoundedSin.Sin(azimuth) * RoundedSin.Cos(elevation) };
        }
    }
}
