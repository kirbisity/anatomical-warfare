// What one who hides in The Last Night hears and could see, second by second, written down for whoever judges the night by reading it (the tests' output).
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;

namespace Hacs.Story.Tests
{
    internal sealed class NightTale
    {
        /// <summary>Until when what he sees is written (s).</summary>
        public double Sees = 120;
        public int Told => _told.Count;

        private readonly StoryStage _stage;
        private readonly StoryLevel _level;
        private readonly List<string> _tale;
        private readonly HashSet<int> _told = new HashSet<int>();
        private readonly Dictionary<string, int> _done = new Dictionary<string, int>();
        private readonly Dictionary<string, double> _steps = new Dictionary<string, double>();
        private readonly Dictionary<int, double> _sights = new Dictionary<int, double>();
        private double _next, _lampAt = -9;

        public NightTale(StoryStage stage, StoryLevel level, List<string> tale) { _stage = stage; _level = level; _tale = tale; }

        // (In the town's own numbers, as the files and the plan have them.)
        private static string Plan(double x, double z) { double[] p = StorySpace.Plan(x, z); return p[0].ToString("0.0") + "," + p[1].ToString("0.0"); }

        // How loud it is at his ear (dB): what is heard at the edge of its reach is as loud as the night, 25 dB, and 20 dB more for a tenfold of what is left of the way.
        private static string Loud(double near) => (25 - 20 * Math.Log10(Math.Max(1e-3, 1 - near))).ToString("0") + " dB";

        public void Look(World w)
        {
            Fighter me = w.Fighters[0];
            foreach (StorySound s in _stage.Minds.Heard(w, 0.1)) if (_told.Add(s.Id) && (s.Kind != "talk" || w.Time > _next)) { if (s.Kind == "talk") _next = w.Time + 6; _tale.Add(w.Time.ToString("0") + " s hears " + (s.Kind == "talk" && s.Reach > 100 ? "a cough" : s.Kind) + ", " + Loud(s.Near) + ", at " + Plan(s.X, s.Z)); }
            foreach (StorySearch search in _stage.Minds.Searches)
                if (search.Pair.Id == "a" || search.Pair.Id == "late")
                {
                    _done.TryGetValue(search.Pair.Id, out int was);
                    for (int k = was; k < search.Log.Count; k++) _tale.Add("   " + search.Log[k]);
                    _done[search.Pair.Id] = search.Log.Count;
                }
            // (whose steps come to him, and from when to when)
            foreach (StoryStep step in _stage.Minds.Steps(w))
            {
                if (!_steps.TryGetValue(step.Id, out double last) || w.Time - last > 2) _tale.Add(w.Time.ToString("0") + " s steps of " + step.Id + " from " + Plan(step.X, step.Z) + ", " + Loud(step.Near));
                _steps[step.Id] = w.Time;
            }
            // (whom he could see from where his head is: nothing solid between it and the man's breast or his feet, the man near enough or lit)
            for (int i = 1; i < w.Fighters.Count; i++)
            {
                Fighter man = w.Fighters[i];
                int eye = P.Head * 3;
                double away = Math.Sqrt(Math.Pow(man.X[P.Pelvis * 3] - me.X[eye], 2) + Math.Pow(man.X[P.Pelvis * 3 + 2] - me.X[eye + 2], 2));
                if (away > 40 || w.Time > Sees || man.State == "out") continue;
                bool Clear(double y) => !Terrain.RayBlocked(w.Arena.Terrain, new[] { me.X[eye], me.X[eye + 2] }, new[] { man.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 2] }, me.X[eye + 1], y);
                double foot = Math.Min(man.X[P.LFoot * 3 + 1], man.X[P.RFoot * 3 + 1]);
                bool breast = Clear(foot + 1.3), feet = Clear(foot + 0.2);
                double light = breast || feet ? _stage.Minds.LitOn(w, _level, man) : 0;
                if (!(breast || feet) || (away > 12 && light < 0.2)) continue;
                if (!_sights.TryGetValue(i, out double last) || w.Time - last > 2)
                    _tale.Add(w.Time.ToString("0") + " s SEES " + _stage.Place.Men[i - 1].Id + (breast ? feet ? "" : " from the knees up" : " his feet") + " at " + Plan(man.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 2]) + ", " + away.ToString("0") + " m, light on him " + light.ToString("0.00"));
                _sights[i] = w.Time;
            }
            // (a carried light near the front of the house: 8 m of the door)
            foreach (double[] lamp in _stage.Minds.Lanterns(w))
            {
                double[] p = StorySpace.Plan(lamp[0], lamp[2]);
                bool near = Math.Sqrt(Math.Pow(p[0] - 21.85, 2) + Math.Pow(p[1] - 26.7, 2)) < 8 && p[1] < 30;
                if (near && w.Time - _lampAt > 2) _tale.Add(w.Time.ToString("0") + " s a torch at " + Plan(lamp[0], lamp[2]) + ", light on him " + _stage.Minds.LitOn(w, _level, me).ToString("0.00"));
                if (near) _lampAt = w.Time;
            }
        }
    }
}
