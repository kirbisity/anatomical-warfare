// Where the camera stands to one who hides among walls: in the room he is in, always. It is drawn from him outward along the wanted line and stops a hand's breadth before the first wall, post, floor
// or ceiling; where that leaves no room behind him it stands beside him or over his head instead, looking the same way. Nothing solid ever lies between it and him. By the place's own solids
// (what the sim walks on), not by what is drawn; in the simulation's axes. Pure: no engine, and a test walks the story's ways with it.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;

namespace Hacs.Story
{
    public sealed class StoryEye
    {
        /// <summary>How the eye stands to him (m, rad): Player/Story/StoryLastNight.cs gives the follow camera the same.</summary>
        public const double Distance = 1.6, Pitch = 0.04, AboveHips = 0.5, LowAboveHips = 0.18, Shoulder = 0.45;
        /// <summary>What it keeps from any solid (m): a hand's breadth, and more than the camera's near plane needs.</summary>
        public const double Clear = 0.1;
        /// <summary>The least room behind him the wanted place is still taken with (m).</summary>
        public const double Least = 0.7;
        // How fast it goes over to another place beside him, and how fast back out (a share of the way, 1/s).
        private const double Moves = 5;
        // What the place held now is favoured by (m of room behind him), so that it does not go to and fro.
        private const double Keeps = 0.15;

        private readonly StoryPlace _place;
        private readonly List<SectionTerrain> _near = new List<SectionTerrain>();
        private readonly List<SectionTerrain> _soft = new List<SectionTerrain>();
        private double[] _offset;
        private int _way;

        public StoryEye(StoryPlace place)
        {
            _place = place;
            foreach (StoryBox s in place.Soft) _soft.Add(new SectionTerrain { Kind = "wall", Id = "soft", At = s.At, Size = s.Size, Bottom = s.Y?[0], Top = s.Y?[1] ?? 0 });
        }

        /// <summary>Begin anew: the next eye stands at once where it should.</summary>
        public void Reset() { _offset = null; _way = 0; }

        // The places tried, each as (back, right, up) of him in metres, in the order they are liked: beside either shoulder, over his head, nearer and lower.
        private static readonly double[][] Beside =
        {
            new[] { 0.35, 0.45, 0.25 }, new[] { 0.35, -0.45, 0.25 }, new[] { 0.3, 0, 0.6 }, new[] { 0.1, 0, 0.6 }, new[] { 0, 0.45, 0.1 }, new[] { 0, -0.45, 0.1 }, new[] { 0, 0, 0.35 }, new[] { 0.3, 0, 0.05 },
        };

        /// <summary>
        /// The eye ([x, y, z]) for one whose breast (or back, lying) is at `him`, wanted at `wanted`; after `dt` s since the last. The view keeps its direction: whoever asks moves what it looks at by as much.
        /// </summary>
        public double[] Stand(double[] him, double[] wanted, double dt)
        {
            Gather(him);
            double[] line = { wanted[0] - him[0], wanted[1] - him[1], wanted[2] - him[2] };
            double length = Math.Sqrt(line[0] * line[0] + line[1] * line[1] + line[2] * line[2]);
            if (length < 1e-6) return wanted;
            // The wanted line itself, as far as it goes.
            double room = Free(him, line) * length;
            int way = 0;
            double[] goal = Times(line, room / length);
            if (room < Math.Min(length, Least + (_way == 0 ? -Keeps : Keeps)))
            {
                // (the ground's plane of the view: back is away from what he looks at, right is his right hand as the picture has it)
                double flat = Math.Max(1e-6, Math.Sqrt(line[0] * line[0] + line[2] * line[2]));
                double bx = line[0] / flat, bz = line[2] / flat;
                double best = room * 0.6;
                for (int i = 0; i < Beside.Length; i++)
                {
                    double[] o = Beside[i];
                    double[] to = { bx * o[0] + bz * o[1], o[2], bz * o[0] - bx * o[1] };
                    double whole = Math.Sqrt(to[0] * to[0] + to[1] * to[1] + to[2] * to[2]), free = Free(him, to) * whole;
                    double worth = free - 0.03 * i + (_way == i + 1 ? Keeps : 0);
                    if (worth <= best) continue;
                    best = worth; way = i + 1; goal = Times(to, free / whole);
                }
            }
            _way = way;
            if (_offset == null) _offset = goal;
            else
            {
                double share = 1 - Math.Exp(-Math.Max(0, dt) * Moves);
                for (int k = 0; k < 3; k++) _offset[k] += (goal[k] - _offset[k]) * share;
            }
            // (on the way from one place to the other as well)
            double left = Free(him, _offset);
            if (left < 1) _offset = Times(_offset, left);
            return new[] { him[0] + _offset[0], him[1] + _offset[1], him[2] + _offset[2] };
        }

        /// <summary>The point on the way from him to `eye` past which something solid comes nearer than a hand's breadth; `eye` itself where nothing does.</summary>
        public double[] Held(double[] him, double[] eye)
        {
            Gather(him);
            double[] line = { eye[0] - him[0], eye[1] - him[1], eye[2] - him[2] };
            double free = Free(him, line);
            return new[] { him[0] + line[0] * free, him[1] + line[1] * free, him[2] + line[2] * free };
        }

        /// <summary>The solid that lies between two points, by its id or kind; null: none. For a test: no hand's breadth, the solids as they are.</summary>
        public string Between(double[] a, double[] b)
        {
            Gather(a);
            double[] line = { b[0] - a[0], b[1] - a[1], b[2] - a[2] };
            for (int i = 0; i < _near.Count; i++)
                if (Cut(_near[i], a, line, 0, out double enter, out double leave) && Math.Min(1, leave) - Math.Max(0, enter) > 1e-6) return _near[i].Id ?? _near[i].Kind;
            return null;
        }

        private static double[] Times(double[] v, double by) => new[] { v[0] * by, v[1] * by, v[2] * by };

        // The solids within a few metres of him.
        private void Gather(double[] him)
        {
            _near.Clear();
            for (int i = 0; i < _soft.Count; i++)
            {
                double dx = _soft[i].At[0] - him[0], dz = _soft[i].At[1] - him[2];
                if (dx * dx + dz * dz < 36) _near.Add(_soft[i]);
            }
            for (int i = 0; i < _place.Ground.Count; i++)
            {
                SectionTerrain s = _place.Ground[i];
                if (s.At == null || s.Size == null || s.Size.Length < 2 || s.Kind == "field") continue;
                double far = Math.Sqrt(s.Size[0] * s.Size[0] + s.Size[1] * s.Size[1]) / 2 + 4, dx = s.At[0] - him[0], dz = s.At[1] - him[2];
                if (dx * dx + dz * dz < far * far) _near.Add(s);
            }
        }

        // How much of the line from `from` is free (0 to 1), a hand's breadth before whatever it meets.
        private double Free(double[] from, double[] line)
        {
            double free = 1, length = Math.Sqrt(line[0] * line[0] + line[1] * line[1] + line[2] * line[2]);
            if (length < 1e-9) return 1;
            for (int i = 0; i < _near.Count; i++)
            {
                // (he stands in it: a ramp or a stair taken as its box; it says nothing)
                if (_near[i].Kind != "wall" && Cut(_near[i], from, line, 0, out double enter, out double leave) && enter <= 0) continue;
                if (!Cut(_near[i], from, line, Clear, out enter, out leave)) continue;
                // (he is himself nearer to it than a hand's breadth: only a way that goes into it is stopped)
                if (enter <= 0) { if (Cut(_near[i], from, line, 0, out enter, out leave)) free = Math.Min(free, Math.Max(0, enter - Clear / length)); continue; }
                free = Math.Min(free, enter);
            }
            return Math.Max(0, free);
        }

        // The part of the line in a solid's box grown by `by`: enter and leave as shares of it, enter below 0 where the line starts in it; false: it misses, or meets it past its end.
        private static bool Cut(SectionTerrain s, double[] from, double[] line, double by, out double enter, out double leave)
        {
            enter = double.NegativeInfinity;
            leave = double.PositiveInfinity;
            double c = 1, n = 0, yaw = s.Yaw;
            if (Math.Abs(yaw) > 1e-9) { c = Math.Cos(yaw); n = Math.Sin(yaw); }
            double x = from[0] - s.At[0], z = from[2] - s.At[1];
            double low = s.Bottom ?? -100, high = s.Kind == "ramp" || s.Kind == "stairs" ? Math.Max(s.Top ?? -100, Math.Max(s.From ?? 0, s.To ?? 0)) : s.Top ?? 0;
            return Side(x * c - z * n, line[0] * c - line[2] * n, -s.Size[0] / 2 - by, s.Size[0] / 2 + by, ref enter, ref leave)
                && Side(x * n + z * c, line[0] * n + line[2] * c, -s.Size[1] / 2 - by, s.Size[1] / 2 + by, ref enter, ref leave)
                && Side(from[1], line[1], low - by, high + by, ref enter, ref leave) && enter < 1 && leave > 0;
        }

        private static bool Side(double at, double along, double low, double high, ref double enter, ref double leave)
        {
            if (Math.Abs(along) < 1e-12) return at > low && at < high;
            double one = (low - at) / along, two = (high - at) / along;
            enter = Math.Max(enter, Math.Min(one, two));
            leave = Math.Min(leave, Math.Max(one, two));
            return enter < leave;
        }
    }
}
