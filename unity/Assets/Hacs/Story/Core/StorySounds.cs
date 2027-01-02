// The sounds of a place that are not steps: what the watch does (talk, mats lifted, a spear in straw) and what is no man at all (a beam that settles, a shutter, snow off a
// roof). Each comes from a place and carries a way, by the same rule as a step (less through a wall); the player hears those that reach him. A place's own sounds come at times
// drawn from the night's seed: the same night, the same sounds. They wake and call nobody: the watch knows its own noises, and the night's.
using Hacs.Sim.Foundation;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;

namespace Hacs.Story
{
    /// <summary>A sound now: what it is, where, how far it carries (m), when it was made, whose (a fighter's number; -1: nobody's).</summary>
    public sealed class StorySound
    {
        public string Kind;
        public double X, Y, Z, Reach, Time;
        public int Fighter = -1;
        /// <summary>Its number, rising: the screen plays each once.</summary>
        public int Id;
        /// <summary>How near to full the player hears it (1 at his ear, 0 at the edge); set for him (StoryMinds.Heard).</summary>
        public double Near;
    }

    /// <summary>A place's own sound (its `sounds`): what, where, how far, and how many seconds lie between two of them.</summary>
    public sealed class StoryAir
    {
        public string Kind;
        public double[] At;
        public double Y, Reach, Least, Most;

        internal static StoryAir Of(DataNode node) => new StoryAir
        {
            Kind = node["kind"].Text(), At = StoryStop.Point(node["at"]), Y = node.Has("y") ? node["y"].Number() : 1, Reach = node["reach"].Number(), Least = node["every"][0].Number(), Most = node["every"][1].Number(),
        };
    }

    /// <summary>Smoke that hangs (a place's `smoke`): a box, and how far one sees in it (m). It hides a man from the watch as it hides the watch from him.</summary>
    public sealed class StorySmoke
    {
        public StoryBox Box;
        public double Sight;

        internal static StorySmoke Of(DataNode node)
        {
            return new StorySmoke { Box = StoryPlace.Box(node), Sight = node["sight"].Number() };
        }

        /// <summary>How much of the way from a to b ([x, z], at a height) lies in it (0 to 1).</summary>
        public double Share(double ax, double az, double bx, double bz, double y)
        {
            if (Box.Y != null && (y < Box.Y[0] || y > Box.Y[1])) return 0;
            double from = 0, to = 1;
            for (int axis = 0; axis < 2; axis++)
            {
                double p = axis == 0 ? ax : az, d = axis == 0 ? bx - ax : bz - az, low = Box.At[axis] - Box.Size[axis] / 2, high = Box.At[axis] + Box.Size[axis] / 2;
                if (System.Math.Abs(d) < 1e-9) { if (p < low || p > high) return 0; continue; }
                double t0 = (low - p) / d, t1 = (high - p) / d;
                from = System.Math.Max(from, System.Math.Min(t0, t1));
                to = System.Math.Min(to, System.Math.Max(t0, t1));
            }
            return System.Math.Max(0, to - from);
        }
    }

    public sealed class StorySounds
    {
        /// <summary>The last sounds, oldest first (at most 24).</summary>
        public readonly List<StorySound> Last = new List<StorySound>();
        private int _made;
        private uint _seed = 1;
        private double[] _next;

        public void Begin(World world, StoryPlace place, uint seed)
        {
            _seed = unchecked(seed * 2654435761u) | 1u;
            _next = new double[place.Air.Count];
            for (int i = 0; i < _next.Length; i++) _next[i] = world.Time + place.Air[i].Most * Draw();
        }

        // (a small generator of its own: the world's is the fight's, and a sound must not change it)
        private double Draw()
        {
            unchecked { _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5; }
            return _seed / 4294967296.0;
        }

        public StorySound Make(World world, string kind, Fighter of, double reach) => Add(world, kind, StoryMinds.X(of), of.X[P.Pelvis * 3 + 1], StoryMinds.Z(of), reach, of.Id);

        public StorySound Add(World world, string kind, double x, double y, double z, double reach, int fighter = -1)
        {
            var sound = new StorySound { Kind = kind, X = x, Y = y, Z = z, Reach = reach, Time = world.Time, Fighter = fighter, Id = ++_made };
            if (Last.Count >= 24) Last.RemoveAt(0);
            Last.Add(sound);
            return sound;
        }

        // (When each man's horns last scraped, by his place among the men.)
        private double[] _scraped;
        /// <summary>How far a scrape is heard (m, an estimate: horn or gilt wood dragged along a beam, louder than a step and less than a slammed shutter), and how long one lasts before another (s).</summary>
        private const double ScrapeReach = 14, ScrapeEvery = 0.9;

        // (When the boards next give under each man who stands on them.)
        private double[] _shifts;
        /// <summary>A man in armour who stands still on boards shifts his weight, and they give: how far that is heard (m, an estimate: less than a step on them), how long between two (s, least and most).</summary>
        private const double ShiftReach = 8, ShiftLeast = 3, ShiftMost = 6;

        // (When each man next coughs, by his place among the men.)
        private double[] _coughs;
        /// <summary>How far a cough is heard (m): the minds' own number, StoryMindsConfig.Cough; 0: nobody coughs.</summary>
        public double CoughReach;

        // A man who stands on his feet at peace clears his throat at times drawn from the night's seed, wherever he is.
        private void Coughs(World world, StoryPlace place)
        {
            if (!(CoughReach > 0)) return;
            if (_coughs == null || _coughs.Length != place.Men.Count) _coughs = new double[place.Men.Count];
            for (int i = 0; i < place.Men.Count && i + 1 < world.Fighters.Count; i++)
            {
                double[] every = place.Men[i].Coughs;
                if (every == null) continue;
                bool due = _coughs[i] > 0 && world.Time >= _coughs[i];
                if (due && world.Fighters[i + 1].State == "up") Make(world, "talk", world.Fighters[i + 1], CoughReach);
                if (due || _coughs[i] == 0) _coughs[i] = world.Time + every[0] + (every[1] - every[0]) * Draw();
            }
        }

        // Over the player it is by this, and his breath, that he knows where above him the man is.
        private void Shifts(World world, StoryPlace place)
        {
            if (_shifts == null || _shifts.Length != place.Men.Count) _shifts = new double[place.Men.Count];
            for (int i = 0; i < place.Men.Count && i + 1 < world.Fighters.Count; i++)
            {
                Fighter man = world.Fighters[i + 1];
                double vx = man.RootVelocity[0], vz = man.RootVelocity[1], feet = man.Lift ?? 0;
                string ground = man.State == "up" && vx * vx + vz * vz < 0.04 ? place.NoiseAt(StoryMinds.X(man), StoryMinds.Z(man), feet + 0.5)?.Name : null;
                if (ground == null || ground.IndexOf("board", System.StringComparison.OrdinalIgnoreCase) < 0) { _shifts[i] = 0; continue; }
                if (_shifts[i] == 0) { _shifts[i] = world.Time + ShiftLeast * (0.5 + 0.5 * Draw()); continue; }
                if (world.Time < _shifts[i]) continue;
                _shifts[i] = world.Time + ShiftLeast + (ShiftMost - ShiftLeast) * Draw();
                Add(world, "creak", StoryMinds.X(man), feet, StoryMinds.Z(man), ShiftReach, man.Id);
            }
        }

        // What stands on a helmet against what hangs over it: heard while he goes under it, for as long as he goes.
        private void Scrapes(World world, StoryPlace place)
        {
            if (_scraped == null || _scraped.Length != place.Men.Count) _scraped = new double[place.Men.Count];
            for (int i = 0; i < place.Men.Count && i + 1 < world.Fighters.Count; i++)
            {
                if (world.Time < _scraped[i]) continue;
                Fighter man = world.Fighters[i + 1];
                if (man.State != "up" || man.Crawling == true || double.IsInfinity(man.LowOver) || !(man.CrestHigh > man.HelmetHigh)) continue;
                double vx = man.RootVelocity[0], vz = man.RootVelocity[1];
                if (vx * vx + vz * vz < 0.04) continue;
                int head = P.Head * 3;
                double floor = man.Lift ?? 0, over = Hacs.Sim.Physics.Terrain.UndersideAt(world.Arena.Terrain, man.X[head], man.X[head + 2], floor, 1.2, 0.45);
                if (!(man.X[head + 1] + man.Radius[P.Head] + man.CrestHigh > over)) continue;
                _scraped[i] = world.Time + ScrapeEvery;
                Add(world, "horns", man.X[head], over, man.X[head + 2], ScrapeReach, man.Id);
            }
        }

        public void Step(World world, StoryPlace place)
        {
            Scrapes(world, place);
            Shifts(world, place);
            Coughs(world, place);
            if (_next == null) return;
            for (int i = 0; i < _next.Length; i++)
            {
                if (world.Time < _next[i]) continue;
                StoryAir air = place.Air[i];
                _next[i] = world.Time + air.Least + (air.Most - air.Least) * Draw();
                Add(world, air.Kind, air.At[0], air.Y, air.At[1], air.Reach);
            }
        }
    }
}
