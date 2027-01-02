// How a night begins that begins with somebody else's flight: the screen black, then lifting; one who is never seen runs away through the streets, screaming, a breath between;
// every scream is a noise the watch near it goes to look for, so they are drawn off and come back by themselves (StoryMinds.Sound: search, then home). The way, the times and the
// voices are the place's data (`opening`); who runs is the one of the two the player is not. Nobody is placed in the world for it: it is heard only.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Story
{
    /// <summary>One of the people a story can be played as (a level's `players`): the body, the fact that stands for it, and the voice of the one who runs when this one is played.</summary>
    public sealed class StoryPerson
    {
        public string Id, Preset, Flag;
        /// <summary>The other's voice: "female" or "male", and how long one scream of it lasts (s; CryVoice.FlightScreamSeconds of that body).</summary>
        public string Voice;
        public double Scream = 2;

        internal static StoryPerson Of(DataNode node) => new StoryPerson
        {
            Id = node["id"].Text(), Preset = node["preset"].Text(), Flag = node["flag"].Text(), Voice = node.Has("voice") ? node["voice"].Text() : null, Scream = node.Has("scream") ? node["scream"].Number() : 2,
        };
    }

    /// <summary>The one who runs, now: where, whether there is breath for a scream, which scream it is (from 1) and how long it has gone on (s).</summary>
    public sealed class StoryCry
    {
        public double X, Y, Z, Since;
        public bool On;
        public int Number;
        public string Voice;
    }

    public sealed class StoryOpening
    {
        /// <summary>The way of the flight ([x, z] each), its pace (m/s), when it begins (s), the breath between two screams (s).</summary>
        public readonly List<double[]> Path = new List<double[]>();
        public double Speed = 4, From = 4, Breath = 0.8;
        /// <summary>How far a scream calls the watch, and how far the player hears it over the roofs at night (m).</summary>
        public double Calls = 40, Heard = 170;
        /// <summary>The screen: black until, then lifting for (s); and the same after a death that begins the night again.</summary>
        public double Black = 7, Lift = 6, BlackAgain = 2, LiftAgain = 3;

        private StoryPerson _played;
        private double _began, _call;
        private int _screams;
        private bool _again, _on;

        /// <summary>The runner now; null before the flight and after it.</summary>
        public StoryCry Cry { get; private set; }

        internal static StoryOpening Of(DataNode node)
        {
            var o = new StoryOpening();
            for (int i = 0; i < node["path"].Count; i++) o.Path.Add(StoryStop.Point(node["path"][i]));
            if (node.Has("speed")) o.Speed = node["speed"].Number();
            if (node.Has("from")) o.From = node["from"].Number();
            if (node.Has("breath")) o.Breath = node["breath"].Number();
            if (node.Has("calls")) o.Calls = node["calls"].Number();
            if (node.Has("heard")) o.Heard = node["heard"].Number();
            if (node.Has("black")) { o.Black = node["black"][0].Number(); o.Lift = node["black"][1].Number(); }
            return o;
        }

        public double Length
        {
            get { double d = 0; for (int i = 1; i < Path.Count; i++) d += Apart(Path[i - 1], Path[i]); return d; }
        }

        private static double Apart(double[] a, double[] b) => Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]));

        /// <summary>The night begins now. `again`: it began before (a death with no fire to wake at).</summary>
        public void Begin(World world, StoryPerson played, bool again)
        {
            _played = played;
            _again = again;
            _began = world.Time;
            _call = _screams = 0;
            _on = true;
            Cry = null;
        }

        /// <summary>No beginning (a waking at a fire, a save).</summary>
        public void Skip() { _on = false; Cry = null; }

        /// <summary>How black the screen is now (1 to 0).</summary>
        public double Dark(World world)
        {
            if (!_on) return 0;
            double t = world.Time - _began, black = _again ? BlackAgain : Black, lift = _again ? LiftAgain : Lift;
            return t < black ? 1 : Math.Max(0, 1 - (t - black) / Math.Max(0.01, lift));
        }

        internal void Step(World world, StoryMinds minds)
        {
            Cry = null;
            if (!_on || _played?.Voice == null || Path.Count < 2) return;
            double t = world.Time - _began - From, along = t * Speed;
            if (t < 0 || along > Length) return;
            double x = Path[0][0], z = Path[0][1], left = along;
            for (int i = 1; i < Path.Count; i++)
            {
                double leg = Apart(Path[i - 1], Path[i]), share = leg < 1e-9 ? 0 : Math.Min(1, left / leg);
                x = Path[i - 1][0] + (Path[i][0] - Path[i - 1][0]) * share;
                z = Path[i - 1][1] + (Path[i][1] - Path[i - 1][1]) * share;
                left -= leg;
                if (left <= 0) break;
            }
            double round = _played.Scream + Breath, since = t % round;
            int number = (int)(t / round) + 1;
            Cry = new StoryCry { X = x, Y = 1.4, Z = z, On = since < _played.Scream, Since = since, Number = number, Voice = _played.Voice };
            if (!Cry.On) return;
            if (number > _screams) { _screams = number; minds.Sounds.Add(world, "scream", x, 1.4, z, Heard); }
            if (t < _call) return;
            _call = t + 1;
            minds.Sound(world, x, z, 0, Calls, "heard a scream in the street");
        }
    }
}
