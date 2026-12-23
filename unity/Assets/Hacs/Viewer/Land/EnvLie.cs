using System;
using System.Collections.Generic;
using Hacs.Sim.Physics;

namespace Hacs.Viewer.Land
{
    /// <summary>The fought floor a place's lie is made for: the arena of a fight (its half sizes, whether it is the ring, and whether its works lay soft ground, mud or standing water, that is not a puddle's `bare` patch).</summary>
    public struct LieArena
    {
        public double HalfX, HalfZ;
        public bool Ring;
        public bool SoftGround;
        public bool Valid;

        public static LieArena Of(double halfX, double halfZ, bool ring = false, bool softGround = false) =>
            new LieArena { HalfX = halfX, HalfZ = halfZ, Ring = ring, SoftGround = softGround, Valid = true };
    }

    /// <summary>The fought ground as a height field in the shape of fieldworks `ground` and terrain.js's `field`: { at, size, cells, heights, base }.</summary>
    public sealed class LieField
    {
        public double AtX, AtZ;
        public double[] Size;
        public double[] Cells;
        public double[] Heights;
        public double Base;
    }

    /// <summary>
    /// src/env/lie.js: the lie of the land under an open-air fight. The place's own near rolls (layers that begin at the floor, `from: 0`) run on through the fought ground, gentler
    /// there. The physics stands on this field in the page (physics.js createWorld asks envLieOf), and the land is drawn from it (<see cref="HeightField"/>), so a foot meets the ground.
    /// </summary>
    public static class EnvLie
    {
        /// <summary>ENV_LIE: the share of the near rolls' height kept through the fought ground; the field's cell (m); m past the floor's edge the field still reaches.</summary>
        public const double Fought = 0.5, Cell = 1, Margin = 2;

        private static bool IsNear(LandLayer layer) => layer.From == 0;

        private static bool HasNear(LandPlace place)
        {
            for (int i = 0; i < place.Layers.Length; i++) if (IsNear(place.Layers[i])) return true;
            return false;
        }

        /// <summary>envLieRoll: one near layer's roll at (x, z), at its full height.</summary>
        public static double Roll(LandPlace place, LandLayer layer, int index, double x, double z)
        {
            int octaves = layer.Length > 200 ? 5 : 3;
            if (layer.Ridge) return layer.Height * EnvNoise.Fbm(x / layer.Length, z / layer.Length, place.Seed + index * 7, octaves, true);
            return layer.Height * (EnvNoise.Fbm(x / layer.Length, z / layer.Length, place.Seed + index * 7, octaves, false) - 0.5) * 2;
        }

        /// <summary>envLieHeight: the fought ground's height at (x, z): the near rolls at <see cref="Fought"/> of their height.</summary>
        public static double Height(LandPlace place, double x, double z)
        {
            double y = 0;
            for (int i = 0; i < place.Layers.Length; i++)
            {
                if (!IsNear(place.Layers[i])) continue;
                y += Fought * Roll(place, place.Layers[i], i, x, z);
            }
            return y;
        }

        private static readonly Dictionary<string, LieField> Made = new Dictionary<string, LieField>();
        private static readonly Dictionary<LieField, LieField> Levelled = new Dictionary<LieField, LieField>();

        /// <summary>envLieField: the fought ground of a place under a floor centred on 0, null for a terrain with no near rolls. Made once for each terrain and floor size.</summary>
        public static LieField Field(LandPlace place, double halfX, double halfZ)
        {
            if (place == null || !HasNear(place)) return null;
            string key = place.Name + "|" + place.Layers.Length + "|" + halfX.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" + halfZ.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            if (Made.TryGetValue(key, out LieField made)) return made;
            double nu = Math.Ceiling(2 * (halfX + Margin) / Cell);
            double nv = Math.Ceiling(2 * (halfZ + Margin) / Cell);
            double sizeU = nu * Cell, sizeV = nv * Cell;
            var raw = new double[(int)((nu + 1) * (nv + 1))];
            int n = 0;
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++)
                    raw[n++] = Height(place, -sizeU / 2 + i * Cell, -sizeV / 2 + j * Cell);
            double sum = 0;
            for (int i = 0; i < raw.Length; i++) sum += raw[i];
            double mean = sum / raw.Length;
            var heights = new double[raw.Length];
            for (int i = 0; i < raw.Length; i++) heights[i] = raw[i] - mean;
            var field = new LieField { AtX = 0, AtZ = 0, Size = new[] { sizeU, sizeV }, Cells = new[] { nu, nv }, Heights = heights, Base = mean };
            Made[key] = field;
            return field;
        }

        /// <summary>envLieFieldAt: the field's height at (x, z), or false outside its rectangle.</summary>
        public static bool At(LieField field, double x, double z, out double height)
        {
            double su = (x - field.AtX + field.Size[0] / 2) / field.Size[0];
            double sv = (z - field.AtZ + field.Size[1] / 2) / field.Size[1];
            if (su < 0 || su > 1 || sv < 0 || sv > 1) { height = 0; return false; }
            height = Terrain.FieldHeight(field.Heights, field.Cells[0], field.Cells[1], su, sv);
            return true;
        }

        /// <summary>
        /// (12-22) The ground a level's works make (its ditches, banks and fields), the sim's own relief of them at the sim's (x, z): the viewer's seam to it, for what is drawn
        /// where men go down and climb (Showcase/Places/PlaceTrench).
        /// </summary>
        public static Func<double, double, double> Relief(global::Hacs.Sim.Engine.Works works)
        {
            var compiled = Compiled(works);
            return (x, z) => FieldWorks.ReliefAt(compiled, x, z);
        }

        /// <summary>(12-22) A level's works as the sim compiles them: each stake's foot and point, each stretch of wall that stands between its gaps, for what is drawn of them (Showcase/Places/PlaceWorks).</summary>
        public static global::Hacs.Sim.Engine.GridWorks Compiled(global::Hacs.Sim.Engine.Works works) =>
            FieldWorks.WorksOf(new global::Hacs.Sim.Engine.MemoTables(), new global::Hacs.Sim.Engine.Arena { Works = works });

        /// <summary>How far (m) a compiled wall stands out from its line on either side, as the sim stops men on it (0 for a palisade).</summary>
        public static double HalfThick(global::Hacs.Sim.Engine.Wall wall) => FieldWorks.HalfThick(wall);

        /// <summary>envLieOf: the fought ground of an open-air place under `arena`, or null (the ring, a place with no near rolls, a place that draws itself).</summary>
        public static LieField Of(LandPlace place, LieArena arena)
        {
            if (place == null || !arena.Valid || arena.Ring) return null;
            LieField field = Field(place, arena.HalfX, arena.HalfZ);
            return field != null && arena.SoftGround ? Level(field, arena) : field;
        }

        /// <summary>envLieLevelled: `field` levelled to 0 over the floor, its rolls coming back across the margin beyond it.</summary>
        private static LieField Level(LieField field, LieArena arena)
        {
            // (The JS caches by the floor too; a field is made for one floor size, so the field alone keys it.)
            if (Levelled.TryGetValue(field, out LieField made)) return made;
            double nu = field.Cells[0], nv = field.Cells[1];
            var heights = new double[field.Heights.Length];
            for (int at = 0; at < heights.Length; at++)
            {
                double x = Math.Abs(-field.Size[0] / 2 + (at % (nu + 1)) * (field.Size[0] / nu));
                double z = Math.Abs(-field.Size[1] / 2 + Math.Floor(at / (nu + 1)) * (field.Size[1] / nv));
                double outside = Math.Max(Math.Max(x - arena.HalfX, z - arena.HalfZ), 0);
                heights[at] = field.Heights[at] * Math.Min(1, outside / Margin);
            }
            var levelled = new LieField { AtX = field.AtX, AtZ = field.AtZ, Size = field.Size, Cells = field.Cells, Heights = heights, Base = field.Base };
            Levelled[field] = levelled;
            return levelled;
        }
    }
}
