// Slice G10: what a watcher of the C#'s battle would see go wrong, read off the world after each step without writing to it (record
// --watch writes watch.json beside cs.json; the viewer's batch run makes a still of the first of each kind, watch.jpg):
//   frozen    a man up and on his feet, not dormant and not asleep (a man who fled is dormant, not moved by design: ai.js:3749
//             leaveField; physics.js:7080 asleep), whose 15 particles have not moved by a single bit for 3 s (a body no longer stepped);
//   floating  a man not on a horse, not on a ladder, not dormant or asleep, up or fallen, every particle at least 0.3 m above the floor
//             the ground contact has under it (physics.js floorUnder on world.arena: a place's lie, terrain, works), for 2 s;
//   still     a side none of whose men has gone 1 m from where he started, by the end (a side that never moves).
// A candidate, not a verdict: each is looked at in its still before it is called an engine bug.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;

namespace Hacs.Battles
{
    internal sealed class Watch
    {
        public const int FrozenSteps = 180, FloatingSteps = 120, Most = 12;
        public const double FloatingGap = 0.3, SideMoves = 1.0;

        private sealed class Man
        {
            public double[] Last = new double[45];
            public int Same, Above;
            public bool FrozenSaid, FloatingSaid;
            public double StartX, StartZ, Farthest;
        }

        private readonly List<Man> _men = new List<Man>();
        private readonly StringBuilder _found = new StringBuilder();
        private readonly Dictionary<string, int> _counts = new Dictionary<string, int>();
        private int _step;

        private void Say(string kind, Fighter fighter, int step, string what)
        {
            _counts.TryGetValue(kind, out int count);
            _counts[kind] = count + 1;
            if (count >= Most) return;
            if (_found.Length > 0) _found.Append(',');
            _found.Append("{\"kind\":\"").Append(kind).Append("\",\"fighter\":").Append(fighter?.Id ?? -1).Append(",\"corner\":\"").Append(fighter?.Corner ?? "").Append("\",\"step\":").Append(step)
                .Append(",\"x\":").Append(F(fighter?.X[P.Pelvis * 3] ?? 0)).Append(",\"z\":").Append(F(fighter?.X[P.Pelvis * 3 + 2] ?? 0)).Append(",\"what\":\"").Append(what.Replace("\"", "'")).Append("\"}");
        }

        private static string F(double x) => x.ToString("0.00", CultureInfo.InvariantCulture);

        /// <summary>
        /// The floor under a point as the sim's ground contact has it: physics.js floorUnder on the world's arena (SolverPhases collides every
        /// man with world.arena, whose works carry a place's lie; a fighter's own arena is the one before the lie). On fieldworks its compiled
        /// works are the world's memo, which the ground contact has already made, so the read writes nothing (the records with --watch and
        /// without are the same bytes).
        /// </summary>
        private static double Floor(World world, double x, double y, double z) =>
            GroundContact.FloorUnder(world.Tables.Config, world.Arena, z, x, y, world.Memo);

        /// <summary>After a step (the steps so far): each man looked at.</summary>
        public void After(World world)
        {
            _step++;
            for (int f = 0; f < world.Fighters.Count; f++)
            {
                Fighter fighter = world.Fighters[f];
                if (_men.Count <= f)
                {
                    var made = new Man { StartX = fighter.X[P.Pelvis * 3], StartZ = fighter.X[P.Pelvis * 3 + 2] };
                    Array.Copy(fighter.X, made.Last, 45);
                    _men.Add(made);
                    continue;
                }
                Man man = _men[f];
                double dx = fighter.X[P.Pelvis * 3] - man.StartX, dz = fighter.X[P.Pelvis * 3 + 2] - man.StartZ;
                man.Farthest = Math.Max(man.Farthest, Math.Sqrt(dx * dx + dz * dz));
                bool same = true;
                for (int i = 0; i < 45 && same; i++) same = fighter.X[i] == man.Last[i];
                Array.Copy(fighter.X, man.Last, 45);
                // (a man dormant, as one who fled is, is not moved by design: ai.js:3749 leaveField, "not drawn or moved")
                bool dormant = fighter.Dormant == true || fighter.Fled == true || Solver.Asleep(world.Tables, fighter);
                man.Same = same && fighter.State == "up" && !dormant ? man.Same + 1 : 0;
                if (man.Same >= FrozenSteps && !man.FrozenSaid)
                {
                    man.FrozenSaid = true;
                    Say("frozen", fighter, _step - FrozenSteps + 1, "up, and not a particle moved for " + FrozenSteps / 60 + " s");
                }
                bool above = fighter.Mount == null && fighter.Climbing == null && fighter.LadderPost == null && !dormant;
                double lowest = double.PositiveInfinity;
                for (int i = 0; i < 15 && above; i++)
                {
                    double x = fighter.X[i * 3], y = fighter.X[i * 3 + 1], z = fighter.X[i * 3 + 2];
                    double floor = Floor(world, x, y, z);
                    double gap = y - fighter.Radius[i] - floor;
                    lowest = Math.Min(lowest, gap);
                    above = gap >= FloatingGap;
                }
                man.Above = above ? man.Above + 1 : 0;
                if (man.Above >= FloatingSteps && !man.FloatingSaid)
                {
                    man.FloatingSaid = true;
                    // (what he is over: the pelvis's height and the floor under it, the arena's ground, a horse that names him its rider)
                    double px = fighter.X[P.Pelvis * 3], py = fighter.X[P.Pelvis * 3 + 1], pz = fighter.X[P.Pelvis * 3 + 2];
                    string ground = world.Arena?.Terrain != null ? "terrain" : world.Arena?.Works != null ? "works" : world.Arena?.Drop != null ? "drop" : "flat";
                    string horse = "";
                    for (int h = 0; world.Horses != null && h < world.Horses.Count; h++) if (world.Horses[h].Rider == fighter.Id) horse = ", horse " + world.Horses[h].Id + " names him its rider";
                    Say("floating", fighter, _step - FloatingSteps + 1, fighter.State + ", every particle " + F(lowest) + " m or more above the floor for " + FloatingSteps / 60 + " s (pelvis at "
                        + F(py) + " m over a floor at " + F(Floor(world, px, py, pz)) + ", the arena's ground " + ground + horse + ")");
                }
                if (man.Above == 0) man.FloatingSaid = false;
            }
        }

        /// <summary>watch.json: the candidates (the first <see cref="Most"/> of each kind) and the count of each.</summary>
        public string Json(World world)
        {
            foreach (string corner in new[] { "red", "blue" }) // js-for-of
            {
                double farthest = 0;
                int men = 0;
                for (int f = 0; f < world.Fighters.Count && f < _men.Count; f++)
                {
                    if (world.Fighters[f].Corner != corner) continue;
                    men++;
                    farthest = Math.Max(farthest, _men[f].Farthest);
                }
                if (men > 0 && farthest < SideMoves) Say("still", null, _step, corner + ": none of its " + men + " men went " + F(SideMoves) + " m from his start (the farthest " + F(farthest) + " m)");
            }
            var counts = new StringBuilder();
            var said = new StringBuilder();
            foreach (KeyValuePair<string, int> count in _counts) // js-for-of
            {
                counts.Append(counts.Length > 0 ? "," : "").Append('"').Append(count.Key).Append("\":").Append(count.Value);
                said.Append(said.Length > 0 ? ", " : "").Append(count.Key).Append(' ').Append(count.Value);
            }
            return "{\"steps\":" + _step + ",\"said\":\"" + said + "\",\"counts\":{" + counts + "},\"found\":[" + _found + "]}\n";
        }
    }
}
