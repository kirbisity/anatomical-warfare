// Following by the snow: the player leaves prints where he goes over snow, and a man of the place who tracks (a man's `tracks`) goes from print to print, along the line
// they make: he finds a line by its freshest print, but by torchless night he cannot tell a print of a minute from one of three, so whoever goes back in his own steps sends him to the end of the
// line and back again. He knows nothing but what lies in the snow: on boards, stone or ash there is none, and where he creeps through a hole the tracker is too big for, the way is
// shut to him. Then he stands, listens, looks round about the last print for a while, and goes back to his round; if his round crosses the prints he takes them up again.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;

namespace Hacs.Story
{
    /// <summary>The player's prints in the snow, oldest first: where [x, z], and when.</summary>
    public sealed class StoryPrints
    {
        public const double Stride = 0.65;
        /// <summary>How many are kept (a kilometre and more of them); the oldest go first.</summary>
        public const int Most = 2000;
        public readonly List<double[]> Prints = new List<double[]>();
        /// <summary>Where so many have gone that one man's foot shows nothing (place `trodden`).</summary>
        public List<StoryBox> Trodden = new List<StoryBox>();
        private double[] _was;
        /// <summary>Where the wind comes from, as [x, z] steps on the ground (place `lee`): close under a wall that stands on that side of him the snow lies thin and keeps no print. Null: it lies the same everywhere.</summary>
        public double[] Lee;
        /// <summary>How near the wall (m), and how many feet of others in a square metre leave one man's print unreadable: a pair that has gone there once. Both estimates.</summary>
        public const double Under = 0.7;
        public const int Many = 3;
        private readonly Dictionary<long, int> _feet = new Dictionary<long, int>();
        private double[][] _others;

        private static long Cell(double x, double z) => ((long)Math.Floor(x) << 32) ^ ((long)Math.Floor(z) & 0xffffffffL);

        /// <summary>Whether so many others have gone here that his print is not to be told from theirs.</summary>
        private bool Lost(double x, double z) => _feet.TryGetValue(Cell(x, z), out int feet) && feet >= Many;

        /// <summary>Whether another's foot has gone there too.</summary>
        public bool Crossed(double x, double z) => _feet.TryGetValue(Cell(x, z), out int feet) && feet > 0;

        // The feet of all the others, a step at a time.
        private void Others(World world)
        {
            if (_others == null || _others.Length != world.Fighters.Count) _others = new double[world.Fighters.Count][];
            for (int i = 1; i < _others.Length; i++)
            {
                Fighter man = world.Fighters[i];
                if (man.State != "up" || man.Dormant == true) continue;
                double x = StoryMinds.X(man), z = StoryMinds.Z(man);
                if (_others[i] != null && (x - _others[i][0]) * (x - _others[i][0]) + (z - _others[i][1]) * (z - _others[i][1]) < Stride * Stride) continue;
                if (_others[i] != null) { long cell = Cell(x, z); _feet.TryGetValue(cell, out int feet); _feet[cell] = feet + 1; }
                _others[i] = new[] { x, z };
            }
        }

        // A wall on the side the wind comes from, close by him.
        private bool Sheltered(World world, double x, double z, double feet)
        {
            if (Lee == null || world.Arena?.Terrain == null) return false;
            double hips = feet + 0.7;
            return (Lee[0] != 0 && Terrain.RayBlocked(world.Arena.Terrain, new[] { x, z }, new[] { x + Math.Sign(Lee[0]) * Under, z }, hips, hips))
                || (Lee[1] != 0 && Terrain.RayBlocked(world.Arena.Terrain, new[] { x, z }, new[] { x, z + Math.Sign(Lee[1]) * Under }, hips, hips));
        }

        /// <summary>Whether one man's print would show there among the others': snow, and not where many feet have gone. Any man sees that of the ground he is about to walk on.</summary>
        public bool Tells(World world, double x, double z, double hips)
        {
            string ground = Surface.SurfaceAt(world, x, hips, z);
            if (ground == null || ground.IndexOf("snow", StringComparison.OrdinalIgnoreCase) < 0 || Lost(x, z)) return false;
            for (int i = 0; i < Trodden.Count; i++) if (Trodden[i].Holds(x, z, hips)) return false;
            return true;
        }

        public void Step(World world)
        {
            Others(world);
            Fighter me = world.Fighters[0];
            if (me.State == "out" || me.Air == true) return;
            double x = StoryMinds.X(me), z = StoryMinds.Z(me);
            if (_was != null && (x - _was[0]) * (x - _was[0]) + (z - _was[1]) * (z - _was[1]) < Stride * Stride) return;
            _was = new[] { x, z };
            string ground = Surface.SurfaceAt(world, x, me.X[P.Pelvis * 3 + 1], z);
            if (ground == null || ground.IndexOf("snow", StringComparison.OrdinalIgnoreCase) < 0) return;
            for (int i = 0; i < Trodden.Count; i++) if (Trodden[i].Holds(x, z, me.X[P.Pelvis * 3 + 1])) return;
            if (Sheltered(world, x, z, me.Lift ?? 0)) return;
            if (Prints.Count >= Most) Prints.RemoveAt(0);
            Prints.Add(new[] { x, z, world.Time });
        }

        /// <summary>The freshest print within `far` of a point that is newer than `after`; -1: none.</summary>
        public int Freshest(double x, double z, double far, double after)
        {
            for (int i = Prints.Count - 1; i >= 0; i--)
            {
                double[] p = Prints[i];
                if (p[2] <= after) return -1;
                if ((p[0] - x) * (p[0] - x) + (p[1] - z) * (p[1] - z) <= far * far && !Lost(p[0], p[1])) return i;
            }
            return -1;
        }

        /// <summary>Where the line goes on after the print made at `after`: the first later one he can make out from there (over a gap, a board, a stone), and on along the line as far as he sees it unbroken; -1: none.</summary>
        public int Along(double x, double z, double far, double after)
        {
            int at = -1;
            for (int i = 0; i < Prints.Count; i++)
            {
                double[] p = Prints[i];
                if (p[2] <= after) continue;
                bool sees = (p[0] - x) * (p[0] - x) + (p[1] - z) * (p[1] - z) <= far * far && !Lost(p[0], p[1]);
                if (sees) at = i;
                else if (at >= 0) break;
            }
            return at;
        }
    }

    /// <summary>One man's tracking (kept on his mind).</summary>
    public sealed class StoryTracker
    {
        /// <summary>From how far he makes out a print in the dark (m), how old one may be that he still takes up (s), when he sets out (s after the night begins), how often he stops to listen (m).</summary>
        public double Sees = 2.4, Old = 420, After, Stops = 14;
        /// <summary>How long he looks about where they end (s).</summary>
        public double Casts = 18;

        private double _print = double.NegativeInfinity, _nearer, _left = double.NaN, _stands, _walked, _lost = double.NaN;
        private double[] _to, _at;
        private bool _home;
        /// <summary>He is on the prints now.</summary>
        public bool On => _to != null;
        /// <summary>He stands and listens now (he hears further: minds.listens).</summary>
        public bool Listening(double now) => now < _stands;
        /// <summary>The share of his round's pace at which he follows prints: he has no light and reads each of them bent down (1: at his full pace, eyes up). Below 1 he also stands where others' feet cross them, and
        /// sees only the ground some steps before him (`Down`, m) except when he stops and looks up. Estimates.</summary>
        public double Reads = 1;
        public const double Down = 4;
        private double _crossed;
        /// <summary>He goes bent over the prints now, his eyes on the ground.</summary>
        public bool Bent(double now) => Reads < 1 && _to != null && double.IsNaN(_lost) && now >= _stands;

        /// <summary>What he does this look; false: nothing to follow, he is on his round.</summary>
        internal bool Move(World world, StoryMinds minds, StoryMind mind, Fighter fighter)
        {
            double now = world.Time, x = StoryMinds.X(fighter), z = StoryMinds.Z(fighter);
            // (till then he keeps his post: at a fire, say; and afterwards goes his round until he comes on prints)
            if (now < After)
            {
                var post = new[] { mind.Post[0], mind.Post[2] };
                if (StoryMinds.Flat(fighter, post) > 0.7) StoryMinds.Go(fighter, post, minds.Config.PatrolPace, false);
                else StoryMinds.Stand(fighter, mind.Facing);
                return true;
            }
            if (_at != null) _walked += Math.Sqrt((x - _at[0]) * (x - _at[0]) + (z - _at[1]) * (z - _at[1]));
            _at = new[] { x, z };
            if (now < _stands) { StoryMinds.Stand(fighter, fighter.Yaw); return true; }
            if (!double.IsNaN(_lost))
            {
                int again = minds.Prints.Along(x, z, Sees, _print);
                if (again >= 0) { _lost = double.NaN; Take(minds, again, now); }
                else if (now > _lost + Casts) { _lost = double.NaN; _to = null; _home = true; minds.Tell(world, mind, "lost the prints"); return true; }
                else
                {
                    // (a turn about the last print, looking down)
                    double turn = (now - _lost) * 0.7;
                    StoryMinds.Go(fighter, new[] { _to[0] + Math.Cos(turn) * 2, _to[1] + Math.Sin(turn) * 2 }, minds.Config.PatrolPace * 0.7, false);
                    return true;
                }
            }
            if (_to == null)
            {
                int found = minds.Prints.Freshest(x, z, Sees, Math.Max(_print, now - Old));
                // (nothing: back by the way he came to where his round lay, and on with it)
                if (found < 0) return _home && (_home = mind.Trail.Back(world, fighter, minds.Config.PatrolPace));
                _home = false;
                Take(minds, found, now);
                minds.Tell(world, mind, "on the prints");
            }
            mind.Trail.Keep(fighter);
            double left = StoryMinds.Flat(fighter, _to);
            if (!(left > _left - 0.2)) { _left = left; _nearer = now; }
            if (left < 0.9)
            {
                int next = minds.Prints.Along(x, z, Sees, _print);
                if (next >= 0) Take(minds, next, now);
                else { _lost = now; _stands = now + 4; return true; }
                if (_walked > Stops) { _walked = 0; _crossed = 0; _stands = now + 3; }
                // (others' feet across them: which are his? Once in some four metres)
                else if (Reads < 1 && next >= 0 && _walked - _crossed > 4 && minds.Prints.Crossed(_to[0], _to[1])) { _crossed = _walked; _stands = now + 3; }
            }
            // (Something he cannot get through: a hole, a low beam.)
            else if (now - _nearer > 6) { _lost = now; _stands = now + 4; return true; }
            StoryMinds.Go(fighter, _to, minds.Config.PatrolPace * Reads, false);
            return true;
        }

        private void Take(StoryMinds minds, int index, double now)
        {
            double[] p = minds.Prints.Prints[index];
            _to = new[] { p[0], p[1] };
            _print = p[2];
            _left = double.NaN;
            _nearer = now;
        }
    }
}
