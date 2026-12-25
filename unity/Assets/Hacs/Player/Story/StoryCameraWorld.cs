// What stands in the camera's way in a story's place, any story's: the simulation's own solids (the rock, the walls, the floors over a man's
// head, the stairs) and the vaults over its covered rooms, so the chase camera is drawn in close in a low room and never stands in the rock.
// Made from the place file alone (StoryPlace), so a second story has it with no line of its own.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Story;
using Hacs.Viewer;

namespace Hacs.Player
{
    public sealed class StoryCameraWorld : ICameraWorld
    {
        private const double Cell = 4, Step = 0.1;
        // [x0, x1, z0, z1, bottom, top at x0/z0 end, top at the other end, 0 flat | 1 rising along x | 2 rising along z]
        private readonly List<double[]> _boxes = new List<double[]>();
        private readonly Dictionary<long, List<int>> _cells = new Dictionary<long, List<int>>();
        private readonly List<int> _wide = new List<int>();

        /// <summary>The camera's world of a place; null where it has no solid.</summary>
        public static StoryCameraWorld Of(StoryPlace place)
        {
            if (place == null || place.Ground.Count == 0) return null;
            var world = new StoryCameraWorld();
            foreach (SectionTerrain solid in place.Ground)
            {
                if (solid.At == null || solid.Size == null) continue;
                bool quarter = Math.Abs(Math.Abs(solid.Yaw) - Math.PI / 2) < 1e-6;
                double sx = quarter ? solid.Size[1] : solid.Size[0], sz = quarter ? solid.Size[0] : solid.Size[1];
                double bottom = solid.Bottom ?? 0;
                if (bottom <= 0.01) bottom = -1000;
                if (solid.Kind == "ramp")
                {
                    double from = solid.From ?? 0, to = solid.To ?? 0;
                    if (quarter && solid.Yaw < 0) { double t = from; from = to; to = t; }
                    world.Add(solid.At[0] - sx / 2, solid.At[0] + sx / 2, solid.At[1] - sz / 2, solid.At[1] + sz / 2, bottom, from, to, quarter ? 2 : 1);
                }
                else if (solid.Top != null) world.Add(solid.At[0] - sx / 2, solid.At[0] + sx / 2, solid.At[1] - sz / 2, solid.At[1] + sz / 2, bottom, solid.Top.Value, solid.Top.Value, 0);
            }
            // (a covered room's vault: a slab over it, from the top of its cover up)
            foreach (StoryBox roof in place.Covered)
                world.Add(roof.At[0] - roof.Size[0] / 2, roof.At[0] + roof.Size[0] / 2, roof.At[1] - roof.Size[1] / 2, roof.At[1] + roof.Size[1] / 2, roof.Y[1], roof.Y[1] + 1.5, roof.Y[1] + 1.5, 0);
            return world;
        }

        private void Add(double x0, double x1, double z0, double z1, double bottom, double a, double b, int rise)
        {
            int index = _boxes.Count;
            _boxes.Add(new[] { x0, x1, z0, z1, bottom, a, b, rise });
            int cx0 = (int)Math.Floor((x0 - 1) / Cell), cx1 = (int)Math.Floor((x1 + 1) / Cell), cz0 = (int)Math.Floor((z0 - 1) / Cell), cz1 = (int)Math.Floor((z1 + 1) / Cell);
            if ((cx1 - cx0 + 1) * (cz1 - cz0 + 1) > 64) { _wide.Add(index); return; }
            for (int cx = cx0; cx <= cx1; cx++)
                for (int cz = cz0; cz <= cz1; cz++)
                {
                    long key = ((long)cx << 32) ^ (uint)cz;
                    if (!_cells.TryGetValue(key, out List<int> list)) _cells[key] = list = new List<int>();
                    list.Add(index);
                }
        }

        private static bool In(double[] b, double x, double z, double y, double r)
        {
            if (x < b[0] - r || x > b[1] + r || z < b[2] - r || z > b[3] + r || y < b[4] - r) return false;
            double top = b[5];
            if (b[7] == 1) top = b[5] + (b[6] - b[5]) * Math.Min(1, Math.Max(0, (x - b[0]) / Math.Max(1e-6, b[1] - b[0])));
            else if (b[7] == 2) top = b[5] + (b[6] - b[5]) * Math.Min(1, Math.Max(0, (z - b[2]) / Math.Max(1e-6, b[3] - b[2])));
            return y < top + r;
        }

        // (the camera's axes are the page's: its z is the drawn z turned over)
        private bool Clear(double x, double y, double jz, double r)
        {
            double z = SimSpace.Z(-jz);
            foreach (int i in _wide) if (In(_boxes[i], x, z, y, r)) return false;
            long key = ((long)(int)Math.Floor(x / Cell) << 32) ^ (uint)(int)Math.Floor(z / Cell);
            if (_cells.TryGetValue(key, out List<int> list))
                foreach (int i in list) if (In(_boxes[i], x, z, y, r)) return false;
            return true;
        }

        public bool HasFree => true;
        public bool Free(double[] point, double radius) => Clear(point[0], point[1], point[2], Math.Min(radius, 0.9));

        /// <summary>A start inside something (a man against a wall, his chest within the ball of it) moved out: the nearest clear point up, or to a side.</summary>
        public double[] Pivot(double[] point, double radius)
        {
            if (Free(point, radius)) return null;
            for (double d = 0.1; d <= radius + 0.31; d += 0.1)
            {
                foreach (double[] way in Ways)
                {
                    var p = new[] { point[0] + way[0] * d, point[1] + way[1] * d, point[2] + way[2] * d };
                    if (Free(p, radius)) return p;
                }
            }
            return null;
        }

        private static readonly double[][] Ways = { new[] { 0.0, 1, 0 }, new[] { 1.0, 0, 0 }, new[] { -1.0, 0, 0 }, new[] { 0.0, 0, 1 }, new[] { 0.0, 0, -1 } };

        public double Reach(double[] from, double[] dir, double length, double radius)
        {
            // (a start the ball does not fit at: a smaller ball, down to a point; the arm is then as long as the point's way is clear)
            double r = Math.Min(radius, 0.9);
            while (r > 0.06 && !Clear(from[0], from[1], from[2], r)) r *= 0.5;
            if (!Clear(from[0], from[1], from[2], r)) r = 0;
            double clear = 0;
            for (double d = Step; d < length + Step; d += Step)
            {
                double at = Math.Min(d, length);
                if (!Clear(from[0] + dir[0] * at, from[1] + dir[1] * at, from[2] + dir[2] * at, r)) return Math.Max(0, clear - (radius - r));
                clear = at;
            }
            return length;
        }
    }
}
