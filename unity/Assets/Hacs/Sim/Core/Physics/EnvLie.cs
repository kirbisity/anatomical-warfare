// Slice C7.1: the lie of the land under an open-air fight (src/env/lie.js envLieOf :76, envLieField :49, envLieHeight :35, envLieRoll :28,
// envLieLevelled :88; src/env/noise.js envFbm :45, envValueNoise :25, envHash :18), which createWorld's arenaOnItsGround (physics.js:2303)
// adds to an open-air place's floor as fieldworks `ground`. The physics stands on it, so it is the engine's; the viewer draws the land from
// its own copy (Viewer/Land/EnvLie.cs, EnvNoise.cs), which the simulation cannot reference.
//
// The place's terrain (env/config.js PLACE_ENV[place]: `own`, `terrain.seed`, `terrain.layers`) is the content's: WorldOptions.PlaceLie.
// Not kept: the source's process-wide memos (envLieMade by terrain and floor size, envLieLevelledMade by field), which only make two worlds
// share one field object (findings: arenasOnGround); a world asks once. envValueNoise's tiling (`wrap`) is the shared picture's, not the
// lie's (envFbm is called here with none), so it is not ported.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>PLACE_ENV[place] as envLieOf reads it: `own` (a place the system does not draw whole) and its `terrain`.</summary>
    public sealed class PlaceLie
    {
        public bool? Own;
        public LieTerrain Terrain;
    }

    /// <summary>PLACE_ENV[place].terrain as the lie reads it: its `seed` and its `layers` (null: none).</summary>
    public sealed class LieTerrain
    {
        public double Seed;
        public List<LieLayer> Layers;
    }

    /// <summary>One terrain layer as the lie reads it: `from` (m; null: absent), `length`, `height` (m) and `shape` (null: absent).</summary>
    public sealed class LieLayer
    {
        public double? From;
        public double Length;
        public double Height;
        public string Shape;
    }

    /// <summary>lie.js ENV_LIE, in the source's values.</summary>
    public sealed class EnvLieTable
    {
        /// <summary>ENV_LIE.fought: the share of the near rolls' height kept through the fought ground.</summary>
        public readonly double Fought = 0.5;
        /// <summary>ENV_LIE.cell (m): the field's cell.</summary>
        public readonly double Cell = 1;
        /// <summary>ENV_LIE.margin (m): how far past the floor's edge the field reaches.</summary>
        public readonly double Margin = 2;
    }

    public static class EnvLie
    {
        /// <summary>noise.js:18 envHash(x, z, seed): Math.imul's 32-bit products, as uint arithmetic (the same bits).</summary>
        private static double Hash(double x, double z, double seed)
        {
            unchecked
            {
                uint h = Js.ToUint32(x) * 374761393u ^ Js.ToUint32(z) * 668265263u ^ Js.ToUint32(seed) * 2147483647u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return (h ^ (h >> 16)) / 4294967296.0;
            }
        }

        /// <summary>noise.js:25 envValueNoise(x, z, seed) with no `wrap`: smooth lattice noise, 0..1.</summary>
        private static double ValueNoise(double x, double z, double seed)
        {
            double x0 = Math.Floor(x);
            double z0 = Math.Floor(z);
            double fx = x - x0;
            double fz = z - z0;
            // Quintic ease: no creases in the land's slope at the lattice lines.
            double ux = fx * fx * fx * (fx * (fx * 6 - 15) + 10);
            double uz = fz * fz * fz * (fz * (fz * 6 - 15) + 10);
            double a = Hash(x0, z0, seed);
            double b = Hash(x0 + 1, z0, seed);
            double c = Hash(x0, z0 + 1, seed);
            double d = Hash(x0 + 1, z0 + 1, seed);
            return a + (b - a) * ux + (c - a) * uz + (a - b - c + d) * ux * uz;
        }

        /// <summary>noise.js:45 envFbm(x, z, seed, octaves, ridge) with no `wrap`: noise summed over the octaves, 0..1.</summary>
        public static double Fbm(double x, double z, double seed, int octaves, bool ridge)
        {
            double sum = 0;
            double weight = 0.5;
            double total = 0;
            double scale = 1;
            for (int octave = 0; octave < octaves; octave += 1)
            {
                double n = ValueNoise(x * scale + octave * 17.3, z * scale - octave * 9.1, seed + octave * 101);
                if (ridge)
                {
                    n = 1 - Math.Abs(n * 2 - 1);
                    n *= n;
                }
                sum += n * weight;
                total += weight;
                weight *= 0.5;
                scale *= 2;
            }
            return sum / total;
        }

        /// <summary>lie.js:25 envLieNear(terrain): the layers that begin at the floor (`from === 0`), with their index among all.</summary>
        private static List<int> Near(LieTerrain terrain)
        {
            var near = new List<int>();
            for (int index = 0; index < terrain.Layers.Count; index++) if (terrain.Layers[index].From == 0) near.Add(index);
            return near;
        }

        /// <summary>lie.js:28 envLieRoll(terrain, layer, index, x, z): one near layer's roll at (x, z), at its full height.</summary>
        public static double Roll(LieTerrain terrain, LieLayer layer, int index, double x, double z)
        {
            int octaves = layer.Length > 200 ? 5 : 3;
            if (layer.Shape == "ridge") return layer.Height * Fbm(x / layer.Length, z / layer.Length, terrain.Seed + index * 7, octaves, true);
            return layer.Height * (Fbm(x / layer.Length, z / layer.Length, terrain.Seed + index * 7, octaves, false) - 0.5) * 2;
        }

        /// <summary>lie.js:35 envLieHeight(terrain, x, z): the near rolls at ENV_LIE.fought of their height.</summary>
        public static double Height(Tables t, LieTerrain terrain, double x, double z)
        {
            double y = 0;
            List<int> near = Near(terrain);
            for (int i = 0; i < near.Count; i++) y += t.EnvLie.Fought * Roll(terrain, terrain.Layers[near[i]], near[i], x, z);
            return y;
        }

        /// <summary>
        /// lie.js:49 envLieField(terrain, arena): the fought ground under a floor (centred on 0) as fieldworks `ground` takes it, `{ at, size,
        /// cells, heights, base }`; null for a terrain with no near rolls.
        /// </summary>
        public static Ground Field(Tables t, LieTerrain terrain, Arena arena)
        {
            if (terrain?.Layers == null || Near(terrain).Count == 0) return null;
            double cell = t.EnvLie.Cell;
            double margin = t.EnvLie.Margin;
            double nu = Math.Ceiling((2 * (arena.HalfX + margin)) / cell);
            double nv = Math.Ceiling((2 * (arena.HalfZ + margin)) / cell);
            double[] size = { nu * cell, nv * cell };
            var heights = new List<double>();
            for (double j = 0; j <= nv; j += 1) for (double i = 0; i <= nu; i += 1) heights.Add(Height(t, terrain, -size[0] / 2 + i * cell, -size[1] / 2 + j * cell));
            // (Set so the floor's ground lies at 0 on the mean, where the place's own buildings and fences stand.)
            double sum = 0;
            for (int k = 0; k < heights.Count; k++) sum += heights[k];
            double mean = sum / heights.Count;
            var lowered = new double[heights.Count];
            for (int k = 0; k < heights.Count; k++) lowered[k] = heights[k] - mean;
            return new Ground { At = new double[] { 0, 0 }, Size = size, Cells = new[] { nu, nv }, Heights = lowered, Base = mean };
        }

        /// <summary>lie.js:76 envLieOf(place, arena) given PLACE_ENV[place] (<paramref name="own"/>, null for none): the fought ground, or null.</summary>
        public static Ground Of(Tables t, PlaceLie own, Arena arena)
        {
            if (own == null || own.Own == true || arena == null || arena.Ring == true) return null;
            Ground field = Field(t, own.Terrain, arena);
            // A floor under a battle's mud and standing water (its works' soft ground, not a puddle's `bare` patch) lies level. (The census'
            // Soft has no `bare`: every soft area it can hold is not bare.)
            return field != null && arena.Works?.Soft != null && arena.Works.Soft.Count > 0 ? Levelled(t, field, arena) : field;
        }

        /// <summary>lie.js:88 envLieLevelled(field, arena): levelled to 0 over the floor, its rolls coming back across the margin beyond it.</summary>
        private static Ground Levelled(Tables t, Ground field, Arena arena)
        {
            double nu = field.Cells[0];
            double nv = field.Cells[1];
            var heights = new double[field.Heights.Length];
            for (int at = 0; at < heights.Length; at++)
            {
                double x = Math.Abs(-field.Size[0] / 2 + (at % (nu + 1)) * (field.Size[0] / nu));
                double z = Math.Abs(-field.Size[1] / 2 + Math.Floor(at / (nu + 1)) * (field.Size[1] / nv));
                double beyond = Js.Max(Js.Max(x - arena.HalfX, z - arena.HalfZ), 0);
                heights[at] = field.Heights[at] * Js.Min(1, beyond / t.EnvLie.Margin);
            }
            return new Ground { At = field.At, Size = field.Size, Cells = field.Cells, Heights = heights, Base = field.Base };
        }
    }
}
