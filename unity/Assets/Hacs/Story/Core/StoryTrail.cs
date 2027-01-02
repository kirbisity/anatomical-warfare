// The way a man of the watch went when something called him from his post or his round: he goes back by it, for it is a way he knows can be walked (through the gate he came out of, not
// at the wall between him and his post). Where he can see a further piece of it with nothing between and the floor even, he cuts across.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;

namespace Hacs.Story
{
    public sealed class StoryTrail
    {
        private const double Every = 1.2, Most = 300;
        private readonly List<double[]> _points = new List<double[]>();
        private int _next = -1;
        private double _left, _nearer;

        public bool Any => _points.Count > 0;

        /// <summary>He is away from his work and moving: where he goes is kept.</summary>
        internal void Keep(Fighter fighter)
        {
            _next = -1;
            double x = StoryMinds.X(fighter), z = StoryMinds.Z(fighter);
            if (_points.Count > 0 && StoryMinds.Flat(fighter, _points[_points.Count - 1]) < Every) return;
            if (_points.Count < Most) _points.Add(new[] { x, z });
        }

        /// <summary>One look of the way back; false: he is back where he was called from.</summary>
        internal bool Back(World world, Fighter fighter, double pace)
        {
            if (_points.Count == 0) return false;
            if (_next < 0 || _next >= _points.Count) Pick(world, fighter);
            double left = StoryMinds.Flat(fighter, _points[_next]);
            // (Not to a stop at every piece of it: the next is taken while he is still walking.)
            if (left < (_next > 0 ? 1.6 : 0.8))
            {
                _points.RemoveRange(_next, _points.Count - _next);
                if (_points.Count == 0) { _next = -1; return false; }
                Pick(world, fighter);
                left = StoryMinds.Flat(fighter, _points[_next]);
            }
            if (left < _left - 0.2) { _left = left; _nearer = world.Time; }
            // (Held up: by the piece he last came by, not the short way; and in the end he lets it be.)
            else if (world.Time - _nearer > 8)
            {
                if (_next < _points.Count - 1) Aim(world, fighter, _points.Count - 1);
                else { _points.RemoveAt(_points.Count - 1); _next = -1; return _points.Count > 0; }
            }
            StoryMinds.Go(fighter, _points[_next], pace, false);
            return true;
        }

        private void Aim(World world, Fighter fighter, int index)
        {
            _next = index;
            _left = StoryMinds.Flat(fighter, _points[index]);
            _nearer = world.Time;
        }

        private void Pick(World world, Fighter fighter)
        {
            for (int i = 0; i < _points.Count - 1; i++)
                if (Open(world, fighter, _points[i])) { Aim(world, fighter, i); return; }
            Aim(world, fighter, Math.Max(0, _points.Count - 3));
        }

        // Whether he can walk straight there: nothing in the way of his hips or his knees on either side of him, and the floor no step off his all along.
        internal static bool Open(World world, Fighter fighter, double[] to)
        {
            TerrainData terrain = world.Arena?.Terrain;
            if (terrain == null) return true;
            double x = StoryMinds.X(fighter), z = StoryMinds.Z(fighter), feet = fighter.X[P.Pelvis * 3 + 1] - 0.9;
            double dx = to[0] - x, dz = to[1] - z, far = Math.Sqrt(dx * dx + dz * dz);
            if (far > 30) return false;
            if (far < 0.3) return true;
            double sx = -dz / far * 0.4, sz = dx / far * 0.4;
            foreach (double high in new[] { 0.5, 1.4 })
                for (int side = -1; side <= 1; side += 2)
                    if (Terrain.RayBlocked(terrain, new[] { x + sx * side, z + sz * side }, new[] { to[0] + sx * side, to[1] + sz * side }, feet + high, feet + high)) return false;
            // (level all the way: over a step he goes by its middle, from the point before it, and not slantwise from where he happens to be)
            double under = Terrain.FloorAt(terrain, x, z, feet + 0.3);
            for (double along = 0.25; along < far; along += 0.25)
            {
                double floor = Terrain.FloorAt(terrain, x + dx * along / far, z + dz * along / far, feet + 0.6);
                if (!(Math.Abs(floor - under) < 0.2)) return false;
            }
            return true;
        }
    }
}
