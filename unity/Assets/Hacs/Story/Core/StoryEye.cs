// Where the camera stands to one who hides among walls: in the room he is in, always. It is drawn from him outward along the wanted line and stops a hand's breadth before the first wall, post, floor
// or ceiling; where that leaves no room behind him it stands beside him or over his head instead, looking the same way. Nothing solid ever lies between it and him. By the place's own solids
// (what the sim walks on), not by what is drawn; in the simulation's axes. Pure: no engine, and a test walks the story's ways with it.
using System;
using System.Collections.Generic;
using Hacs.Sim;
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

        // ---- Out of his own body and clothes

        /// <summary>
        /// How far his clothes stand off his body (m, an estimate from lastnight-2's stills: creeping, the coat and its skirts hang and spread a forearm's length round him, and an eye at a hand's breadth
        /// from his back looked out from inside them).
        /// </summary>
        public const double Cloth = 0.35;
        private readonly int[] Limbs =
        {
            P.Pelvis, P.Neck, P.Neck, P.Head, P.LShoulder, P.RShoulder, P.LHip, P.RHip, P.LShoulder, P.LElbow, P.LElbow, P.LHand, P.RShoulder, P.RElbow, P.RElbow, P.RHand,
            P.LHip, P.LKnee, P.LKnee, P.LFoot, P.RHip, P.RKnee, P.RKnee, P.RFoot,
        };
        private double[] _points, _thick;

        /// <summary>His body now: its points (x, y, z each) and how thick each is; null: not known, and the eye minds only the walls.</summary>
        public void Body(double[] points, double[] thick) { _points = points; _thick = thick; }

        /// <summary>How far the eye is from his body in its clothes (m); below 0: inside them.</summary>
        public double Gap(double[] eye)
        {
            if (_points == null) return double.PositiveInfinity;
            double least = double.PositiveInfinity;
            for (int i = 0; i + 1 < Limbs.Length; i += 2)
            {
                int a = Limbs[i] * 3, b = Limbs[i + 1] * 3;
                double ux = _points[b] - _points[a], uy = _points[b + 1] - _points[a + 1], uz = _points[b + 2] - _points[a + 2], length = ux * ux + uy * uy + uz * uz;
                double px = eye[0] - _points[a], py = eye[1] - _points[a + 1], pz = eye[2] - _points[a + 2];
                double along = length < 1e-9 ? 0 : Math.Max(0, Math.Min(1, (px * ux + py * uy + pz * uz) / length));
                double dx = px - ux * along, dy = py - uy * along, dz = pz - uz * along;
                double thick = _thick == null ? 0.1 : Math.Max(_thick[Limbs[i]], _thick[Limbs[i + 1]]);
                least = Math.Min(least, Math.Sqrt(dx * dx + dy * dy + dz * dz) - thick - Cloth);
            }
            return least;
        }

        /// <summary>He is not to be drawn: the eye is inside him. Once it is, till it is a little way out again, so that he does not flicker.</summary>
        public bool Within(double[] eye) => _within = Gap(eye) < (_within ? 0.05 : 0);
        private bool _within;

        // Another place for the eye, out of him by a hand's breadth and by nothing solid from him: round him on every side and from low by his flank to well over his shoulder. The farther out the better,
        // to 0.8 m; behind him before over him, and rather where it is now. Never before him nor well to his side: from there he is outside the picture, and whoever plays sees a yard and not where he is
        // (lastnight-3, by the door step: the eye stood a metre and a half beside him). Over him the view is tilted down to him (LivePad.InRoom). Null: none is free.
        private double[] Around(double[] him, double bx, double bz)
        {
            double[] best = null;
            double most = double.NegativeInfinity;
            for (int h = 0; h < Heights.Length; h++)
                for (int k = 0; k < 16; k++)
                    for (int r = 0; r < Reaches.Length; r++)
                    {
                        double turn = k * Math.PI / 8, cos = Math.Cos(turn), sin = Math.Sin(turn);
                        // (he is in the picture: within some 25 degrees of its middle, or right under it)
                        if (cos < 0.9 && Reaches[r] > 0.2) continue;
                        double[] to = { (bx * cos + bz * sin) * Reaches[r], Heights[h], (bz * cos - bx * sin) * Reaches[r] };
                        double free = Free(him, to);
                        to = Times(to, free);
                        double gap = Gap(new[] { him[0] + to[0], him[1] + to[1], him[2] + to[2] });
                        if (gap < Clear) continue;
                        double worth = Math.Min(gap, 0.8) - 0.35 * (1 - cos) / 2;
                        if (_offset != null) worth -= 0.15 * Math.Min(1, Math.Sqrt((to[0] - _offset[0]) * (to[0] - _offset[0]) + (to[1] - _offset[1]) * (to[1] - _offset[1]) + (to[2] - _offset[2]) * (to[2] - _offset[2])));
                        if (worth <= most) continue;
                        most = worth;
                        best = to;
                    }
            return best;
        }

        private readonly double[] Heights = { 0.35, 0.6, 0.9, 1.2, 0.1 }, Reaches = { 0.15, 0.5, 0.8, 1.2, 1.6 };

        /// <summary>Begin anew: the next eye stands at once where it should.</summary>
        public void Reset() { _offset = null; _way = 0; }

        // The places tried, each as (back, right, up) of him in metres, in the order they are liked: beside either shoulder, over his head, nearer and lower.
        private readonly double[][] Beside =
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
            // (it is out of the walls there, but in him or his clothes: anywhere round him that is out of both; where there is none it stays, and he is not drawn: Within)
            if (Gap(new[] { him[0] + goal[0], him[1] + goal[1], him[2] + goal[2] }) < Clear)
            {
                double flat = Math.Max(1e-6, Math.Sqrt(line[0] * line[0] + line[2] * line[2]));
                double[] other = Around(him, line[0] / flat, line[2] / flat);
                if (other != null) goal = other;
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
