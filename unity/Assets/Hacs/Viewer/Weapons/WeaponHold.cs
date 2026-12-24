using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>
    /// What a hand meets on a weapon as it is drawn (<see cref="WeaponMeshFile"/>): how thick it is at a place along it, a gun's stock being three times a haft; and a polearm's butt as long as the
    /// weapon tables have its haft, where the drawing let a spike or a cap run on past it, into the coat of the man who holds it. No UnityEngine here.
    /// </summary>
    public sealed class WeaponHold
    {
        /// <summary>A place's reach (m) along the weapon either way, as wide as a palm; what stands farther from its line than this is a guard, a lock or a head.</summary>
        private const double Palm = 0.045, Aside = 0.05;
        /// <summary>The least a hand closes on and the most (HandView.HandleMost).</summary>
        private const double Least = 0.012;
        /// <summary>From this far (m) over a haft's end its butt is drawn in, by no more than this share of what is there.</summary>
        private const float Butt = 0.2f;

        private readonly WeaponMeshFile _file;
        private readonly Dictionary<(string, int), double> _radius = new Dictionary<(string, int), double>();

        public WeaponHold(WeaponMeshFile file) { _file = file; }

        /// <summary>Half the thickness (m) of a kind of weapon <paramref name="along"/> it from the main hand towards the point; a haft's usual where it is not drawn.</summary>
        public double RadiusAt(string kind, double along)
        {
            int step = (int)Math.Round(along / 0.02);
            if (_radius.TryGetValue((kind, step), out double known)) return known;
            double radius = HandView.Handle;
            int at = _file.IndexOf(kind, 0);
            if (at >= 0)
            {
                float[] p = _file.Entries[at].Positions;
                double x0 = 9, x1 = -9, z0 = 9, z1 = -9, y = step * 0.02;
                // (its long faces have points at their ends only: every edge is asked where it crosses the palm)
                int[] index = _file.Entries[at].Indices;
                void Meet(double x, double z)
                {
                    if (Math.Abs(x) > Aside || Math.Abs(z) > Aside) return;
                    x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); z0 = Math.Min(z0, z); z1 = Math.Max(z1, z);
                }
                for (int t = 0; t < index.Length; t += 3)
                    for (int e = 0; e < 3; e++)
                    {
                        int a = index[t + e] * 3, b = index[t + (e + 1) % 3] * 3;
                        foreach (double level in new[] { y - Palm / 2, y, y + Palm / 2 })
                        {
                            double ya = p[a + 1] - level, yb = p[b + 1] - level;
                            if (ya * yb > 0 || ya == yb) continue;
                            double s = ya / (ya - yb);
                            Meet(p[a] + (p[b] - p[a]) * s, p[a + 2] + (p[b + 2] - p[a + 2]) * s);
                        }
                    }
                if (x1 > x0 && z1 > z0) radius = Math.Max(Least, Math.Min(HandView.HandleMost, (x1 - x0 + z1 - z0) / 4));
            }
            return _radius[(kind, step)] = radius;
        }

        /// <summary>A weapon's mesh with its butt no farther behind the main hand than <paramref name="handle"/> (m, the weapon table's), its end keeping its form; the entry itself where it is not longer.</summary>
        public static WeaponMeshFile.Entry Cut(WeaponMeshFile.Entry e, double handle)
        {
            float low = 0;
            for (int v = 1; v < e.Positions.Length; v += 3) low = Math.Min(low, e.Positions[v]);
            float over = (float)(-low - handle);
            if (over < 0.01f || -low <= Butt) return e;
            var positions = (float[])e.Positions.Clone();
            // (what lies past the haft's end is moved up whole, and the stretch over it drawn in to make room)
            float end = (float)-handle, from = end + Butt;
            for (int v = 1; v < positions.Length; v += 3)
                if (positions[v] < end) positions[v] += over;
                else if (positions[v] < from) positions[v] = from - (from - positions[v]) * (Butt - over) / Butt;
            return new WeaponMeshFile.Entry
            {
                Key = e.Key, Kind = e.Kind, DefaultTint = e.DefaultTint, Vertices = e.Vertices, Positions = positions, Normals = e.Normals, Rgba = e.Rgba, Smooth = e.Smooth, Metal = e.Metal, Indices = e.Indices,
                BodyAt = e.BodyAt, BodyLength = e.BodyLength,
            };
        }
    }
}
