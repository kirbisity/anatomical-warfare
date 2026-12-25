// What lies between a sound and the ear, from the place's own solids: the walls, floors and shut doors a straight line from one to the other goes through, what they are made of and how
// thick, and so how much of the sound is left and how dull it is. For any story: a snore behind a wall, a voice behind a paper screen, a step on the boards overhead. Pure; the rule the
// watch's ears go by is the minds' own (half through a wall); this one is for the player's.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;

namespace Hacs.Story
{
    /// <summary>What a sound has gone through to be heard.</summary>
    public struct StoryBetween
    {
        /// <summary>How much of it is lost (dB), and the pitch above which it is dulled (Hz; NaN: nothing in the way).</summary>
        public double Loss, Dull;
        /// <summary>How many walls, floors and shut doors, and the metres of stuff in all.</summary>
        public int Walls, Floors, Doors;
        public double Metres;

        public bool Open => Walls + Floors + Doors == 0;
    }

    public sealed class StoryEar
    {
        /// <summary>The most a sound loses to what is in the way: past it, it comes round by some other way (dB); less where both are under the open sky, for it goes over.</summary>
        public double Most = 30, MostOutside = 14;

        /// <summary>A thing narrower than this both ways (a post, a pillar, m) takes nothing: a voice goes round it. 0: everything counts.</summary>
        public double Posts;

        private readonly StoryPlace _place;
        private readonly List<double[]> _through = new List<double[]>();

        public StoryEar(StoryPlace place) { _place = place; }

        // What a stuff takes: at its face (dB), for each metre of it (dB), and what is left of the high pitches (Hz).
        private static void Stuff(string stone, out double face, out double metre, out double dull)
        {
            switch (stone)
            {
                case "paper": face = 3; metre = 0; dull = 5000; return;
                case "timber": case "wood": case "darkwood": case "planks": face = 9; metre = 14; dull = 1600; return;
                case "mud": case "plaster": case "thatch": face = 11; metre = 14; dull = 1200; return;
                case "iron": face = 5; metre = 0; dull = 4000; return;     // (a grille, a yett of bars: the most of it is gaps)
                case "snow": case "turf": case "earth": face = 14; metre = 16; dull = 500; return;
                default: face = 15; metre = 10; dull = 700; return;
            }
        }

        /// <summary>What lies between a sound at `from` and the ear at `to` ([x, y, z]); `open`: the ways standing open now (their links' keys).</summary>
        public StoryBetween Between(double[] from, double[] to, string[] open)
        {
            var found = new StoryBetween { Dull = double.NaN };
            double length = Math.Sqrt((to[0] - from[0]) * (to[0] - from[0]) + (to[1] - from[1]) * (to[1] - from[1]) + (to[2] - from[2]) * (to[2] - from[2]));
            if (length < 0.05) return found;
            _through.Clear();
            double loss = 0, dull = double.PositiveInfinity;
            // (stuff that touches is one wall: each stretch counts once, by the first solid that has it)
            for (int i = 0; i < _place.Ground.Count; i++)
            {
                SectionTerrain solid = _place.Ground[i];
                if (solid.At == null || solid.Size == null) continue;
                if (Posts > 0 && solid.Size.Length > 1 && solid.Size[0] < Posts && solid.Size[1] < Posts) continue;
                double low = solid.Bottom ?? -100, high = solid.Kind == "ramp" ? Math.Max(solid.From ?? 0, solid.To ?? 0) : solid.Top ?? 0;
                if (!Clip(from, to, solid.At, solid.Size, solid.Yaw, low, high, out double enter, out double leave)) continue;
                bool wall = solid.Kind == "wall";
                double metres = New(enter, leave) * length;
                if (metres < 0.02) continue;
                Stuff(i < _place.Stones.Count ? _place.Stones[i] : null, out double face, out double metre, out double muffles);
                // (a face is paid for once: a stretch that goes on from another is only more of it)
                loss += (Alone(enter, leave, length) ? face : 0) + metre * metres;
                dull = Math.Min(dull, muffles);
                if (Alone(enter, leave, length)) { if (wall) found.Walls++; else found.Floors++; }
                found.Metres += metres;
                _through.Add(new[] { enter, leave });
            }
            foreach (StoryDoor door in _place.Doors)
            {
                if (open != null && Array.IndexOf(open, door.Link) >= 0) continue;
                if (!Clip(from, to, door.At, door.Size, door.Yaw, door.Bottom, door.Top, out double enter, out double leave) || New(enter, leave) <= 0) continue;
                Stuff(door.Stone ?? "timber", out double face, out double _, out double muffles);
                loss += face;
                dull = Math.Min(dull, muffles);
                found.Doors++;
            }
            if (found.Open) return found;
            bool outside = !_place.CoveredAt(from[0], from[2], from[1]) && !_place.CoveredAt(to[0], to[2], to[1]);
            found.Loss = Math.Min(outside ? MostOutside : Most, loss);
            found.Dull = outside ? Math.Max(1800, dull) : dull;
            return found;
        }

        // How much of the stretch is not in what was gone through already.
        private double New(double enter, double leave)
        {
            double at = enter, sum = 0;
            while (at < leave - 1e-9)
            {
                double next = leave;
                bool inside = false;
                for (int i = 0; i < _through.Count; i++)
                {
                    double[] had = _through[i];
                    if (had[0] <= at + 1e-9 && had[1] > at + 1e-9) { at = Math.Min(leave, had[1]); inside = true; break; }
                    if (had[0] > at) next = Math.Min(next, had[0]);
                }
                if (inside) continue;
                sum += next - at;
                at = next;
            }
            return sum;
        }

        // Whether nothing gone through already lies against this stretch (within three centimetres).
        private bool Alone(double enter, double leave, double length)
        {
            double near = 0.03 / length;
            for (int i = 0; i < _through.Count; i++) if (_through[i][0] <= leave + near && _through[i][1] >= enter - near) return false;
            return true;
        }

        // The share of the line that lies in a box standing square or turned: [enter, leave] of 0..1; false where it misses.
        private static bool Clip(double[] a, double[] b, double[] at, double[] size, double yaw, double low, double high, out double enter, out double leave)
        {
            enter = 0;
            leave = 1;
            double c = 1, s = 0;
            if (Math.Abs(yaw) > 1e-9) { c = Math.Cos(yaw); s = Math.Sin(yaw); }
            double ax = a[0] - at[0], az = a[2] - at[1], bx = b[0] - at[0], bz = b[2] - at[1];
            return Side(ax * c - az * s, bx * c - bz * s, -size[0] / 2, size[0] / 2, ref enter, ref leave)
                && Side(ax * s + az * c, bx * s + bz * c, -size[1] / 2, size[1] / 2, ref enter, ref leave)
                && Side(a[1], b[1], low, high, ref enter, ref leave) && leave - enter > 1e-9;
        }

        private static bool Side(double from, double to, double low, double high, ref double enter, ref double leave)
        {
            double along = to - from;
            if (Math.Abs(along) < 1e-12) return from > low && from < high;
            double one = (low - from) / along, two = (high - from) / along;
            enter = Math.Max(enter, Math.Min(one, two));
            leave = Math.Min(leave, Math.Max(one, two));
            return enter < leave;
        }
    }
}
